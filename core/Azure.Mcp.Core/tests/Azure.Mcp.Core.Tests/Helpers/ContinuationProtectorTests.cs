// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// cspell:ignore Dpapi ciphertext

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Helpers;

public sealed class ContinuationProtectorTests
{
    private static readonly ContinuationBinding Binding = new("servicebus.queue-list.v1", "test-tenant:test-caller", "test-namespace:page-size=10");
    private static readonly JsonElement State = JsonDocument.Parse(
        """{"sdkCursor":"private-sdk-cursor","withinPageOffset":7}""").RootElement.Clone();

    [Fact]
    public void Host_ConfiguredDirectorySupportsIndependentProviders()
    {
        using var fixture = new Fixture();
        using var provider = fixture.OpenProvider(hostManaged: true, useHostDirectory: true);
        var protector = provider.GetRequiredService<IContinuationProtector>();
        var issued = protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Single(fixture.Keys.GetAllKeys());
        if (OperatingSystem.IsWindows())
        {
            Assert.IsType<DpapiXmlEncryptor>(provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor);
        }
        using var reopened = fixture.OpenProvider(hostManaged: true, useHostDirectory: true);
        var restored = reopened.GetRequiredService<IContinuationProtector>().Unprotect(issued.Token, Binding);
        Assert.Equal(7, restored.GetProperty("withinPageOffset").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative-keys")]
    public void Host_RelativeKeyDirectoryIsRejected(string directory)
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentException>(() => services.AddHostProtectedContinuations(directory));
    }

    [Fact]
    public void Host_InitializesPersistentKeysAndReopensWithoutIssuingAnotherKey()
    {
        using var fixture = new Fixture();
        using var provider = fixture.OpenProvider(hostManaged: true);
        Assert.Empty(fixture.Keys.GetAllKeys());
        var protector = provider.GetRequiredService<IContinuationProtector>();
        Assert.Empty(fixture.Keys.GetAllKeys());
        var issued = protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        var key = Assert.Single(fixture.Keys.GetAllKeys());
        Assert.True(issued.ExpiresOn <= key.ExpirationDate);
        using var reopened = fixture.OpenProvider(hostManaged: true);
        var restored = reopened.GetRequiredService<IContinuationProtector>().Unprotect(issued.Token, Binding);
        Assert.Equal(7, restored.GetProperty("withinPageOffset").GetInt32());
        reopened.GetRequiredService<IContinuationProtector>().Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Single(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void Host_SharedRepositoryDoesNotPermitCrossApplicationRedemption()
    {
        using var fixture = new Fixture();
        using var first = fixture.OpenProvider(hostManaged: true, configure: builder => builder.SetApplicationName("first"));
        using var other = fixture.OpenProvider(hostManaged: true, configure: builder => builder.SetApplicationName("other"));
        var issued = first.GetRequiredService<IContinuationProtector>()
            .Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Throws<CryptographicException>(() => other.GetRequiredService<IContinuationProtector>()
            .Unprotect(issued.Token, Binding));
        Assert.Single(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void Host_RevocationRejectsOldTokenAndFreshProviderCreatesReplacement()
    {
        using var fixture = new Fixture();
        using var provider = fixture.OpenProvider(hostManaged: true);
        var protector = provider.GetRequiredService<IContinuationProtector>();
        var issued = protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        provider.GetRequiredService<IKeyManager>().RevokeKey(Assert.Single(fixture.Keys.GetAllKeys()).KeyId);
        Assert.Throws<CryptographicException>(() => protector.Unprotect(issued.Token, Binding));
        using var reopened = fixture.OpenProvider(hostManaged: true);
        var replacement = reopened.GetRequiredService<IContinuationProtector>()
            .Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Equal(7, protector.Unprotect(replacement.Token, Binding).GetProperty("withinPageOffset").GetInt32());
        Assert.Equal(2, fixture.Keys.GetAllKeys().Count);
    }

    [Fact]
    public void Host_DisabledKeyGenerationDoesNotCreateFallbackKeys()
    {
        using var fixture = new Fixture();
        using var provider = fixture.OpenProvider(hostManaged: true,
            configure: builder => builder.DisableAutomaticKeyGeneration());
        Assert.Throws<CryptographicException>(() => provider.GetRequiredService<IContinuationProtector>()
            .Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10)));
        Assert.Empty(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void Host_InvalidRedemptionAndExpiredCredentialDoNotGenerateKeys()
    {
        using var fixture = new Fixture();
        using var provider = fixture.OpenProvider(hostManaged: true);
        var protector = provider.GetRequiredService<IContinuationProtector>();
        Assert.Throws<CryptographicException>(() => protector.Unprotect("invalid", Binding));
        Assert.Throws<CryptographicException>(() => protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddSeconds(-1)));
        Assert.Empty(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void Host_CertificateProtectedRepositoryReopensAndRejectsAnotherCertificate()
    {
        using var fixture = new Fixture();
        using var certificate = CreateCertificate();
        using var otherCertificate = CreateCertificate();
        using var provider = fixture.OpenProvider(hostManaged: true,
            configure: builder => builder.ProtectKeysWithCertificate(certificate));
        var issued = provider.GetRequiredService<IContinuationProtector>()
            .Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        var xml = File.ReadAllText(Assert.Single(Directory.EnumerateFiles(fixture.DirectoryPath, "key-*.xml")));
        Assert.Contains("<encryptedSecret", xml);
        Assert.DoesNotContain("<masterKey", xml);

        using var reopened = fixture.OpenProvider(hostManaged: true,
            configure: builder => builder.ProtectKeysWithCertificate(certificate));
        Assert.Equal(7, reopened.GetRequiredService<IContinuationProtector>()
            .Unprotect(issued.Token, Binding).GetProperty("withinPageOffset").GetInt32());
        using var wrongCertificate = fixture.OpenProvider(hostManaged: true,
            configure: builder => builder.ProtectKeysWithCertificate(otherCertificate));
        Assert.Throws<CryptographicException>(() => wrongCertificate.GetRequiredService<IContinuationProtector>()
            .Unprotect(issued.Token, Binding));
        Assert.Single(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void Host_RevocationByAnotherProviderRejectsOutstandingContinuation()
    {
        using var fixture = new Fixture();
        using var first = fixture.OpenProvider(hostManaged: true, useHostDirectory: true);
        var protector = first.GetRequiredService<IContinuationProtector>();
        var issued = protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10));
        using var second = fixture.OpenProvider(hostManaged: true, useHostDirectory: true);
        second.GetRequiredService<IKeyManager>().RevokeKey(Assert.Single(fixture.Keys.GetAllKeys()).KeyId);
        Assert.Throws<CryptographicException>(() => protector.Unprotect(issued.Token, Binding));
    }

    [Fact]
    public void Host_UnavailableConfiguredRepositoryDoesNotFallBack()
    {
        using var fixture = new Fixture();
        var blockedDirectory = Path.Combine(fixture.DirectoryPath, "not-a-directory");
        File.WriteAllText(blockedDirectory, "repository-unavailable");
        using var provider = CreateProvider(blockedDirectory, TimeProvider.System, hostManaged: true, useHostDirectory: true);
        Assert.Throws<CryptographicException>(() => provider.GetRequiredService<IContinuationProtector>()
            .Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10)));
        Assert.Equal("repository-unavailable", File.ReadAllText(blockedDirectory));
        Assert.Empty(Directory.EnumerateFiles(fixture.DirectoryPath, "key-*.xml"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Host_RepositorySurvivesProcessExitAndSharesRevocation(bool certificateProtected)
    {
        Assert.SkipWhen(!certificateProtected && !OperatingSystem.IsWindows(), "DPAPI requires Windows.");
        var directory = Directory.CreateTempSubdirectory("mcp-continuation-process-").FullName;
        try
        {
            if (certificateProtected)
            {
                using var certificate = CreateCertificate();
                File.WriteAllBytes(Path.Combine(directory, "test-certificate.pfx"), certificate.Export(X509ContentType.Pkcs12));
            }

            var issuer = await RunRepositoryWorkerAsync(directory, "issue");
            var xml = File.ReadAllText(Assert.Single(Directory.EnumerateFiles(directory, "key-*.xml")));
            Assert.Contains("<encryptedSecret", xml);
            Assert.DoesNotContain("<masterKey", xml);
            var reader = await RunRepositoryWorkerAsync(directory, "redeem");
            Assert.NotEqual(issuer, reader);
            Assert.Single(Directory.EnumerateFiles(directory, "key-*.xml"));
            await RunRepositoryWorkerAsync(directory, "revoke");
            await RunRepositoryWorkerAsync(directory, "reject");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact(Explicit = true)]
    public void Host_RepositoryProcessWorker()
    {
        var directory = Environment.GetEnvironmentVariable("MCP_CONTINUATION_TEST_DIRECTORY");
        var stage = Environment.GetEnvironmentVariable("MCP_CONTINUATION_TEST_STAGE");
        Assert.SkipWhen(string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(stage), "Requires the parent process test.");
        var certificatePath = Path.Combine(directory!, "test-certificate.pfx");
        // macOS requires temporary key storage when importing a PKCS#12 certificate.
        var keyStorageFlags = OperatingSystem.IsMacOS()
            ? X509KeyStorageFlags.DefaultKeySet
            : X509KeyStorageFlags.EphemeralKeySet;
        using var certificate = File.Exists(certificatePath)
            ? X509CertificateLoader.LoadPkcs12FromFile(certificatePath, null, keyStorageFlags)
            : null;
        using var provider = CreateProvider(directory!, TimeProvider.System, hostManaged: true, useHostDirectory: true,
            configure: certificate is null ? null : builder => builder.ProtectKeysWithCertificate(certificate)
                .PersistKeysToFileSystem(new DirectoryInfo(directory!)));
        var protector = provider.GetRequiredService<IContinuationProtector>();
        var tokenPath = Path.Combine(directory!, "token");
        switch (stage)
        {
            case "issue":
                File.WriteAllText(tokenPath, protector.Protect(State, Binding, DateTimeOffset.UtcNow.AddMinutes(10)).Token);
                break;
            case "redeem":
                Assert.Equal(7, protector.Unprotect(File.ReadAllText(tokenPath), Binding)
                    .GetProperty("withinPageOffset").GetInt32());
                break;
            case "revoke":
                var keys = provider.GetRequiredService<IKeyManager>();
                keys.RevokeKey(Assert.Single(keys.GetAllKeys()).KeyId);
                break;
            case "reject":
                Assert.Throws<CryptographicException>(() => protector.Unprotect(File.ReadAllText(tokenPath), Binding));
                break;
            default:
                Assert.Fail($"Unexpected repository worker stage: {stage}");
                break;
        }

        File.WriteAllText(Path.Combine(directory!, $"{stage}.pid"),
            Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
    }

    private static async Task<int> RunRepositoryWorkerAsync(string directory, string stage)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
        {
            typeof(ContinuationProtectorTests).Assembly.Location,
            "--filter-method", $"{typeof(ContinuationProtectorTests).FullName}.{nameof(Host_RepositoryProcessWorker)}",
            "--explicit", "only"
        })
        {
            startInfo.ArgumentList.Add(argument);
        }
        startInfo.Environment["MCP_CONTINUATION_TEST_DIRECTORY"] = directory;
        startInfo.Environment["MCP_CONTINUATION_TEST_STAGE"] = stage;
        using var process = new Process { StartInfo = startInfo };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        Assert.True(process.Start());
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, $"Repository worker {stage} failed:\n{await output}\n{await error}");
            var pid = int.Parse(await File.ReadAllTextAsync(Path.Combine(directory, $"{stage}.pid")), CultureInfo.InvariantCulture);
            Assert.Equal(process.Id, pid);
            Assert.NotEqual(Environment.ProcessId, pid);
            return pid;
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=mcp-continuation-test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    [Fact]
    public void ConfiguredRepository_ReopensAcrossIndependentProvidersWithoutCreatingKeys()
    {
        using var fixture = new Fixture();
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)).Token;
        byte[] encoded = Convert.FromBase64String(token);
        Assert.DoesNotContain("private-sdk-cursor", System.Text.Encoding.UTF8.GetString(encoded));
        Assert.NotEqual(token, fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)).Token);

        using var reopened = fixture.OpenProvider();
        var protector = reopened.GetRequiredService<IContinuationProtector>();
        var restored = protector.Unprotect(token, Binding);
        Assert.Equal("private-sdk-cursor", restored.GetProperty("sdkCursor").GetString());
        Assert.Equal(7, restored.GetProperty("withinPageOffset").GetInt32());
        Assert.Single(fixture.Keys.GetAllKeys());
        Assert.Equal(restored.GetRawText(), protector.Unprotect(token, Binding).GetRawText());
    }

    [Theory]
    [InlineData("purpose")]
    [InlineData("caller")]
    [InlineData("scope")]
    public void DifferentBinding_IsRejected(string field)
    {
        using var fixture = new Fixture();
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)).Token;
        var other = field switch
        {
            "purpose" => Binding with { Purpose = "servicebus.queue-peek.v1" },
            "caller" => Binding with { Caller = "test-tenant:another-caller" },
            _ => Binding with { Scope = "another-namespace:page-size=10" }
        };
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(token, other));
    }

    [Fact]
    public void ScopeWithoutCaller_AuthenticatesTheAbsenceOfCallerBinding()
    {
        using var fixture = new Fixture();
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        var withoutCaller = Binding with { Caller = null };
        var issued = fixture.Protector.Protect(State, withoutCaller, fixture.Clock.Now.AddHours(1));
        Assert.Equal(7, fixture.Protector.Unprotect(issued.Token, withoutCaller).GetProperty("withinPageOffset").GetInt32());
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(issued.Token, Binding));

        var callerBound = fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1));
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(callerBound.Token, withoutCaller));
    }

    [Theory]
    [InlineData("ciphertext")]
    [InlineData("key")]
    [InlineData("version")]
    [InlineData("truncated")]
    [InlineData("invalid-base64")]
    public void TamperedOrUnsupportedToken_IsRejected(string field)
    {
        using var fixture = new Fixture();
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)).Token;
        byte[] bytes = Convert.FromBase64String(token);
        switch (field)
        {
            case "ciphertext":
                bytes[^1] ^= 1;
                break;
            case "key":
                bytes[1] ^= 1;
                break;
            case "version":
                bytes[0] = 2;
                break;
            case "truncated":
                bytes = bytes[..17];
                break;
            default:
                token = "not base64!";
                break;
        }

        if (field != "invalid-base64")
        {
            token = Convert.ToBase64String(bytes);
        }

        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(token, Binding));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExactCredentialOrKeyExpiry_IsRejected(bool credentialExpiresFirst)
    {
        using var fixture = new Fixture();
        var initial = fixture.Clock.Now;
        var keyExpiry = initial.AddMinutes(credentialExpiresFirst ? 10 : 1);
        var credentialExpiry = initial.AddMinutes(credentialExpiresFirst ? 1 : 10);
        fixture.Keys.CreateNewKey(initial.AddMinutes(-1), keyExpiry);
        var issued = fixture.Protector.Protect(State, Binding, credentialExpiry);
        string token = issued.Token;
        Assert.Equal(initial.AddMinutes(1), issued.ExpiresOn);
        fixture.Clock.Now = initial.AddMinutes(1).AddTicks(-1);
        Assert.Equal(7, fixture.Protector.Unprotect(token, Binding).GetProperty("withinPageOffset").GetInt32());
        fixture.Clock.Now = initial.AddMinutes(1);
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(token, Binding));
    }

    [Fact]
    public void Rotation_PreservesOldContinuationUntilRetirement_AndUsesActiveReplacement()
    {
        using var fixture = new Fixture();
        var initial = fixture.Clock.Now;
        fixture.Keys.CreateNewKey(initial.AddMinutes(-1), initial.AddMinutes(1));
        string oldToken = fixture.Protector.Protect(State, Binding, initial.AddMinutes(10)).Token;
        var replacement = fixture.Keys.CreateNewKey(initial.AddSeconds(1), initial.AddMinutes(10));
        fixture.Clock.Now = initial.AddSeconds(2);
        string newToken = fixture.Protector.Protect(State, Binding, initial.AddMinutes(10)).Token;
        Assert.Equal(replacement.KeyId, new Guid(Convert.FromBase64String(newToken).AsSpan(1, 16)));
        Assert.Equal(7, fixture.Protector.Unprotect(oldToken, Binding).GetProperty("withinPageOffset").GetInt32());
        fixture.Clock.Now = initial.AddMinutes(1);
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(oldToken, Binding));
        Assert.Equal(7, fixture.Protector.Unprotect(newToken, Binding).GetProperty("withinPageOffset").GetInt32());
    }

    [Fact]
    public void Revocation_RejectsOutstandingContinuation()
    {
        using var fixture = new Fixture();
        var key = fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)).Token;
        fixture.Keys.RevokeKey(key.KeyId);
        Assert.Throws<CryptographicException>(() => fixture.Protector.Unprotect(token, Binding));
        Assert.Throws<CryptographicException>(() => fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)));
    }

    [Fact]
    public void MissingOrFutureKeys_DoNotGenerateFallbackKeys()
    {
        using var fixture = new Fixture();
        Assert.Throws<CryptographicException>(() => fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)));
        Assert.Empty(fixture.Keys.GetAllKeys());
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(1), fixture.Clock.Now.AddHours(2));
        Assert.Throws<CryptographicException>(() => fixture.Protector.Protect(State, Binding, fixture.Clock.Now.AddHours(1)));
        Assert.Single(fixture.Keys.GetAllKeys());
    }

    [Fact]
    public void ExpiredCredential_DoesNotIssueContinuation()
    {
        using var fixture = new Fixture();
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        Assert.Throws<CryptographicException>(() => fixture.Protector.Protect(State, Binding, fixture.Clock.Now));
    }

    [Fact]
    public void RepositoryRead_DoesNotFreezeTheExpiryDecision()
    {
        using var fixture = new Fixture();
        var expiresOn = fixture.Clock.Now.AddMinutes(1);
        fixture.Keys.CreateNewKey(fixture.Clock.Now.AddMinutes(-1), fixture.Clock.Now.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, expiresOn).Token;
        var delayedKeys = Substitute.For<IKeyManager>();
        delayedKeys.GetAllKeys().Returns(_ =>
        {
            fixture.Clock.Now = expiresOn;
            return fixture.Keys.GetAllKeys();
        });
        var protector = new ContinuationProtector(delayedKeys, fixture.Clock);
        Assert.Throws<CryptographicException>(() => protector.Unprotect(token, Binding));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cryptography_DoesNotFreezeTheExpiryDecision(bool issuing)
    {
        using var fixture = new Fixture();
        var initial = fixture.Clock.Now;
        var expiresOn = initial.AddMinutes(1);
        fixture.Keys.CreateNewKey(initial.AddMinutes(-1), initial.AddHours(2));
        string token = fixture.Protector.Protect(State, Binding, expiresOn).Token;
        var advancingClock = Substitute.For<TimeProvider>();
        advancingClock.GetUtcNow().Returns(initial, expiresOn);
        var protector = new ContinuationProtector(fixture.Keys, advancingClock);
        if (issuing)
        {
            Assert.Throws<CryptographicException>(() => protector.Protect(State, Binding, expiresOn));
        }
        else
        {
            Assert.Throws<CryptographicException>(() => protector.Unprotect(token, Binding));
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mcp-continuation-test-{Guid.NewGuid():N}");
        private readonly ServiceProvider _provider;

        public Fixture()
        {
            Directory.CreateDirectory(_directory);
            _provider = OpenProvider();
            Keys = _provider.GetRequiredService<IKeyManager>();
            Protector = _provider.GetRequiredService<IContinuationProtector>();
        }

        public Clock Clock { get; } = new();
        public IKeyManager Keys { get; }
        public IContinuationProtector Protector { get; }
        public string DirectoryPath => _directory;

        public ServiceProvider OpenProvider(bool hostManaged = false, Action<IDataProtectionBuilder>? configure = null,
            bool useHostDirectory = false) =>
            CreateProvider(_directory, hostManaged ? TimeProvider.System : Clock, hostManaged, configure, useHostDirectory);

        public void Dispose()
        {
            _provider.Dispose();
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static ServiceProvider CreateProvider(string directory, TimeProvider clock, bool hostManaged,
        Action<IDataProtectionBuilder>? configure = null, bool useHostDirectory = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddDataProtection();
        if (!useHostDirectory)
        {
            builder.PersistKeysToFileSystem(new DirectoryInfo(directory));
        }
        configure?.Invoke(builder);
        services.AddSingleton(clock);
        if (hostManaged)
        {
            services.AddHostProtectedContinuations(useHostDirectory ? directory : null);
        }
        else
        {
            services.AddProtectedContinuations();
        }
        return services.BuildServiceProvider();
    }
}
