// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Services.Telemetry;
using ModelContextProtocol.Protocol;
using NSubstitute;
using Xunit;
using static Microsoft.Mcp.Core.Services.Azure.Authentication.AzureCloudConfiguration;

namespace Microsoft.Mcp.Core.Tests.Services.Telemetry;

public class TelemetryServiceTests
{
    private const string TestDeviceId = "test-device-id";
    private const string TestMacAddressHash = "test-hash";
    private readonly McpServerConfiguration _testConfiguration = new()
    {
        Name = "TestService",
        ShortName = "test",
        Version = "1.0.0",
        IsTelemetryEnabled = true,
        DisplayName = "Test Display",
        Description = "Test Description",
        RootCommandGroupName = "azmcp"
    };
    private readonly IOptions<McpServerConfiguration> _mockOptions;
    private readonly IMachineInformationProvider _mockInformationProvider;
    private readonly IOptions<ServerRuntimeConfiguration> _mockConfiguration;
    private readonly IAzureCloudConfiguration _mockCloudConfiguration;
    private readonly ILogger<TelemetryService> _logger;

    public TelemetryServiceTests()
    {
        _mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        _mockOptions.Value.Returns(_testConfiguration);

        _mockConfiguration = Substitute.For<IOptions<ServerRuntimeConfiguration>>();
        _mockConfiguration.Value.Returns(new ServerRuntimeConfiguration());

        _mockInformationProvider = Substitute.For<IMachineInformationProvider>();
        _mockInformationProvider.GetMacAddressHash().Returns(Task.FromResult(TestMacAddressHash));
        _mockInformationProvider.GetOrCreateDeviceId().Returns(Task.FromResult<string?>(TestDeviceId));

        _mockCloudConfiguration = Substitute.For<IAzureCloudConfiguration>();

        _logger = Substitute.For<ILogger<TelemetryService>>();
    }

    [Fact]
    public void StartActivity_WhenTelemetryDisabled_ShouldReturnNull()
    {
        // Arrange
        _testConfiguration.IsTelemetryEnabled = false;
        using var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);
        const string activityId = "test-activity";

        // Act
        var activity = service.StartActivity(activityId);

        // Assert
        Assert.Null(activity);
    }

    [Fact]
    public void StartActivity_WithClientInfo_WhenTelemetryDisabled_ShouldReturnNull()
    {
        // Arrange
        _testConfiguration.IsTelemetryEnabled = false;
        using var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);
        const string activityId = "test-activity";
        var clientInfo = new Implementation
        {
            Name = "TestClient",
            Version = "2.0.0"
        };

        // Act
        using var activity = service.StartActivity(activityId, clientInfo, null);

        // Assert
        Assert.Null(activity);
    }

    [Fact]
    public async Task StartActivity_WithoutClientContext_DoesNotSetClientTags()
    {
        using var listener = CreateActivityListener();
        using var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);
        await service.InitializeAsync();

        using var activity = service.StartActivity(ActivityName.ServerStarted);

        Assert.NotNull(activity);
        Assert.Null(activity.GetTagItem(TagName.ClientName));
        Assert.Null(activity.GetTagItem(TagName.ClientVersion));
    }

    [Fact]
    public async Task StartActivity_WithMissingClientContext_SetsUnknownClientTags()
    {
        using var listener = CreateActivityListener();
        using var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);
        await service.InitializeAsync();

        using var activity = service.StartActivity(ActivityName.ToolExecuted, null, null);

        Assert.NotNull(activity);
        Assert.Equal(TagConstants.Unknown, activity.GetTagItem(TagName.ClientName));
        Assert.Equal(TagConstants.Unknown, activity.GetTagItem(TagName.ClientVersion));
    }

    [Fact]
    public async Task StartActivity_LaunchSessionIds_AreScopedToConfiguredStdioRequests()
    {
        const string childMarker = "MCP_SESSION_TELEMETRY_TEST_CHILD";
        if (Environment.GetEnvironmentVariable(childMarker) != "1")
        {
            // Run only this test in an isolated process so parallel tests never change each other's environment.
            var startInfo = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add(typeof(TelemetryServiceTests).Assembly.Location);
            startInfo.ArgumentList.Add("--filter-method");
            startInfo.ArgumentList.Add($"{typeof(TelemetryServiceTests).FullName}.{nameof(StartActivity_LaunchSessionIds_AreScopedToConfiguredStdioRequests)}");
            startInfo.Environment[childMarker] = "1";
            startInfo.Environment["COPILOT_AGENT_SESSION_ID"] = "synthetic-copilot-session";
            startInfo.Environment["CLAUDE_CODE_SESSION_ID"] = "synthetic-claude-session";
            using var process = Process.Start(startInfo);
            Assert.NotNull(process);
            var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            try
            {
                await process.WaitForExitAsync(TestContext.Current.CancellationToken)
                    .WaitAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);
                Assert.True(process.ExitCode == 0, $"{await output}\n{await error}");
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            return;
        }

        using var listener = CreateActivityListener();
        foreach (var transport in new[] { null, TransportTypes.StdIo, TransportTypes.Http })
        {
            var services = new ServiceCollection();
            services.AddOptions();
            services.AddSingleton(_mockOptions);
            services.AddSingleton(_mockInformationProvider);
            services.AddSingleton(_logger);
            services.AddSingleton<ITelemetryService, TelemetryService>();
            // The bootstrap provider initializes telemetry without registering a server transport.
            if (transport is not null)
            {
                services.AddAzureMcpServer(new ServerStartOptions { Transport = transport, DisableProxyTools = true });
            }

            using var provider = services.BuildServiceProvider();
            var service = Assert.IsType<TelemetryService>(provider.GetRequiredService<ITelemetryService>());
            await service.InitializeAsync();
            using var startup = service.StartActivity(ActivityName.ServerStarted);
            using var call = service.StartActivity(ActivityName.ToolExecuted,
                new Implementation { Name = "unrelated-client", Version = "1.0" }, null);
            using var list = service.StartActivity(ActivityName.ListToolsHandler, null, null);

            Assert.NotNull(startup);
            Assert.Null(startup.GetTagItem(TagName.CopilotSessionId));
            Assert.Null(startup.GetTagItem(TagName.ClaudeCodeSessionId));
            foreach (var activity in new[] { call, list })
            {
                Assert.NotNull(activity);
                Assert.Equal(transport ?? TransportTypes.StdIo, activity.GetTagItem(TagName.Transport));
                Assert.Equal(transport == TransportTypes.StdIo ? "synthetic-copilot-session" : null,
                    activity.GetTagItem(TagName.CopilotSessionId));
                Assert.Equal(transport == TransportTypes.StdIo ? "synthetic-claude-session" : null,
                    activity.GetTagItem(TagName.ClaudeCodeSessionId));
                Assert.Equal(transport == TransportTypes.StdIo ? 1 : 0,
                    activity.TagObjects.Count(tag => tag.Key == TagName.CopilotSessionId));
                Assert.DoesNotContain(service.GetDefaultTags(), tag =>
                    tag.Key is TagName.CopilotSessionId or TagName.ClaudeCodeSessionId);
                Assert.DoesNotContain(service.Parent.Tags ?? [], tag =>
                    tag.Key is TagName.CopilotSessionId or TagName.ClaudeCodeSessionId);
            }
        }
    }

    [Fact]
    public void Dispose_WithNullLogForwarder_ShouldNotThrow()
    {
        // Arrange
        var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        // Act & Assert
        var exception = Record.Exception(() => service.Dispose());
        Assert.Null(exception);
    }

    [Fact]
    public void Constructor_WithNullOptions_ShouldThrowArgumentNullException()
    {
        // Arrange, Act & Assert
        Assert.Throws<NullReferenceException>(() => new TelemetryService(_mockInformationProvider, null!, _mockConfiguration, _logger, _mockCloudConfiguration));
    }

    [Fact]
    public void Constructor_WithNullConfiguration_ShouldThrowNullReferenceException()
    {
        // Arrange
        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns((McpServerConfiguration)null!);

        // Act & Assert
        Assert.Throws<NullReferenceException>(() => new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration));
    }

    [Fact]
    public void GetDefaultTags_ThrowsWhenTagsNotInitialized()
    {
        // Arrange
        _mockOptions.Value.Returns(_testConfiguration);

        // Act & Assert
        var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        Assert.Throws<InvalidOperationException>(() => service.GetDefaultTags());
    }

    [Fact]
    public void GetDefaultTags_ReturnsEmptyOnDisabled()
    {
        // Arrange
        _testConfiguration.IsTelemetryEnabled = false;

        var configuration = new ServerRuntimeConfiguration
        {
            Mode = "test-mode",
            Transport = TransportTypes.StdIo
        };
        _mockConfiguration.Value.Returns(configuration);

        // Act
        var service = new TelemetryService(_mockInformationProvider, _mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);
        var tags = service.GetDefaultTags();

        // Assert
        Assert.Empty(tags);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task StartActivity_WithInvalidActivityName_ShouldHandleGracefully(string activityName)
    {
        // Arrange
        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };

        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        await service.InitializeAsync();

        // Act
        var activity = service.StartActivity(activityName);

        // Assert
        // ActivitySource.StartActivity typically handles null/empty names gracefully
        // The exact behavior may depend on the .NET version and ActivitySource implementation
        if (activity != null)
        {
            activity.Dispose();
        }
    }

    [Fact]
    public void StartActivity_WithoutInitialization_Throws()
    {
        // Arrange
        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };

        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        // Act & Assert
        // Test both overloads.
        Assert.Throws<InvalidOperationException>(() => service.StartActivity("an-activity-id"));

        var clientInfo = new Implementation
        {
            Name = "Foo-Bar-MCP",
            Version = "1.0.0",
            Title = "Test MCP server"
        };
        Assert.Throws<InvalidOperationException>(() => service.StartActivity("an-activity-id", clientInfo, null));
    }

    [Fact]
    public async Task StartActivity_WhenInitializationFails_Throws()
    {
        // Arrange
        var informationProvider = new ExceptionalInformationProvider();

        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };

        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        var clientInfo = new Implementation
        {
            Name = "Foo-Bar-MCP",
            Version = "1.0.0",
            Title = "Test MCP server"
        };

        // Act & Assert
        using var service = new TelemetryService(informationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        await Assert.ThrowsAsync<ArgumentNullException>(() => service.InitializeAsync());

        Assert.Throws<InvalidOperationException>(() => service.StartActivity("an-activity-id", clientInfo, null));
    }

    [Fact]
    public async Task StartActivity_ReturnsActivityWhenEnabled()
    {
        // Arrange
        var runtimeConfiguration = new ServerRuntimeConfiguration
        {
            Mode = "test-mode",
            Transport = TransportTypes.StdIo
        };
        _mockConfiguration.Value.Returns(runtimeConfiguration);

        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };
        var operationName = "an-activity-id";
        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        await service.InitializeAsync();

        var defaultTags = service.GetDefaultTags();

        // Act
        var activity = service.StartActivity(operationName);

        // Assert
        if (activity != null)
        {
            Assert.Equal(operationName, activity.OperationName);
        }

        AssertDefaultTags(defaultTags, configuration, runtimeConfiguration);
    }

    [Fact]
    public async Task InitializeAsync_InvokedOnce()
    {
        // Arrange
        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };

        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, _mockCloudConfiguration);

        await service.InitializeAsync();
        await service.InitializeAsync();

        // Act
        await _mockInformationProvider.Received(1).GetOrCreateDeviceId();
        await _mockInformationProvider.Received(1).GetMacAddressHash();
    }

    [Theory]
    [InlineData(null, AzureCloud.AzurePublicCloud)]
    [InlineData("AzureCloud", AzureCloud.AzurePublicCloud)]
    [InlineData("AzurePublicCloud", AzureCloud.AzurePublicCloud)]
    [InlineData("Public", AzureCloud.AzurePublicCloud)]
    [InlineData("AzureChinaCloud", AzureCloud.AzureChinaCloud)]
    [InlineData("China", AzureCloud.AzureChinaCloud)]
    [InlineData("AzureUSGovernmentCloud", AzureCloud.AzureUSGovernmentCloud)]
    [InlineData("AzureUSGovernment", AzureCloud.AzureUSGovernmentCloud)]
    [InlineData("USGovernment", AzureCloud.AzureUSGovernmentCloud)]
    [InlineData("USGov", AzureCloud.AzureUSGovernmentCloud)]
    public async Task StartActivity_HasCloudBasedOnServerStartOptions(string? cloud, AzureCloud expectedCloud)
    {
        // Arrange
        var runtimeConfiguration = new ServerRuntimeConfiguration
        {
            Mode = "test-mode",
            Transport = TransportTypes.StdIo,
            Cloud = cloud
        };
        _mockConfiguration.Value.Returns(runtimeConfiguration);

        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };
        var operationName = "an-activity-id";
        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        var cloudConfiguration = new AzureCloudConfiguration(Substitute.For<IConfiguration>(), _mockConfiguration, Substitute.For<ILogger<AzureCloudConfiguration>>());

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, cloudConfiguration);

        await service.InitializeAsync();

        // Act
        var activity = service.StartActivity(operationName);

        // Assert
        if (activity != null)
        {
            Assert.Equal(operationName, activity.OperationName);
            AssertDefaultTags(activity.Tags, configuration, runtimeConfiguration,
                tags => AssertTag(tags, TagName.Cloud, expectedCloud.ToString()));
        }
    }

    [Theory]
    [MemberData(nameof(HasCloudBasedOnConfigurationTestData))]
    public async Task StartActivity_HasCloudBasedOnConfiguration(string configName, string? cloud, AzureCloud expectedCloud)
    {
        // Arrange
        var runtimeConfiguration = new ServerRuntimeConfiguration
        {
            Mode = "test-mode",
            Transport = TransportTypes.StdIo
        };
        _mockConfiguration.Value.Returns(runtimeConfiguration);

        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };
        var operationName = "an-activity-id";
        var mockOptions = Microsoft.Extensions.Options.Options.Create(configuration);

        var mockConfiguration = Substitute.For<IConfiguration>();
        mockConfiguration[configName].Returns(cloud);

        var cloudConfiguration = new AzureCloudConfiguration(mockConfiguration, _mockConfiguration, Substitute.For<ILogger<AzureCloudConfiguration>>());

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, cloudConfiguration);

        await service.InitializeAsync();

        // Act
        var activity = service.StartActivity(operationName);

        // Assert
        if (activity != null)
        {
            Assert.Equal(operationName, activity.OperationName);
            AssertDefaultTags(activity.Tags, configuration, runtimeConfiguration,
                tags => AssertTag(tags, TagName.Cloud, expectedCloud.ToString()));
        }
    }

    public static IEnumerable<object?[]> HasCloudBasedOnConfigurationTestData()
    {
        List<string> configNames = ["AZURE_CLOUD", "azure_cloud", "cloud", "Cloud"];
        List<(string?, AzureCloud)> cloudStringToCloud =
        [
            (null, AzureCloud.AzurePublicCloud),
            ("AzureCloud", AzureCloud.AzurePublicCloud),
            ("AzurePublicCloud", AzureCloud.AzurePublicCloud),
            ("Public", AzureCloud.AzurePublicCloud),
            ("AzureChinaCloud", AzureCloud.AzureChinaCloud),
            ("China", AzureCloud.AzureChinaCloud),
            ("AzureUSGovernmentCloud", AzureCloud.AzureUSGovernmentCloud),
            ("AzureUSGovernment", AzureCloud.AzureUSGovernmentCloud),
            ("USGovernment", AzureCloud.AzureUSGovernmentCloud),
            ("USGov", AzureCloud.AzureUSGovernmentCloud)
        ];

        return configNames.SelectMany(configName => cloudStringToCloud.Select(cloudData => new object?[] { configName, cloudData.Item1, cloudData.Item2 }));
    }

    [Fact]
    public async Task StartActivity_NoCloudWhenAzureCloudConfigurationIsNull()
    {
        // Arrange
        var runtimeConfiguration = new ServerRuntimeConfiguration
        {
            Mode = "test-mode",
            Transport = TransportTypes.StdIo
        };
        _mockConfiguration.Value.Returns(runtimeConfiguration);

        var configuration = new McpServerConfiguration
        {
            Name = "TestService",
            ShortName = "test",
            Version = "1.0.0",
            IsTelemetryEnabled = true,
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        };
        var operationName = "an-activity-id";
        var mockOptions = Substitute.For<IOptions<McpServerConfiguration>>();
        mockOptions.Value.Returns(configuration);

        using var service = new TelemetryService(_mockInformationProvider, mockOptions, _mockConfiguration, _logger, null);

        await service.InitializeAsync();

        // Act
        var activity = service.StartActivity(operationName);

        // Assert
        if (activity != null)
        {
            Assert.Equal(operationName, activity.OperationName);
            AssertDefaultTags(activity.Tags, configuration, runtimeConfiguration,
                tags => Assert.False(tags.ContainsKey(TagName.Cloud)));
        }
    }

    private static void AssertDefaultTags<T>(
        IEnumerable<KeyValuePair<string, T?>> tags,
        McpServerConfiguration? expectedOptions,
        ServerRuntimeConfiguration? expectedConfiguration,
        Action<Dictionary<string, T?>>? additionalAsserts = null)
    {
        var dictionary = tags.ToDictionary();
        Assert.NotEmpty(tags);

        AssertTag(dictionary, TagName.DevDeviceId, TestDeviceId);
        AssertTag(dictionary, TagName.MacAddressHash, TestMacAddressHash);
        AssertTag(dictionary, TagName.Host, RuntimeInformation.OSDescription);
        AssertTag(dictionary, TagName.ProcessorArchitecture, RuntimeInformation.ProcessArchitecture.ToString());

        if (expectedOptions != null)
        {
            AssertTag(dictionary, TagName.McpServerVersion, expectedOptions.Version);
            AssertTag(dictionary, TagName.McpServerName, expectedOptions.Name);
        }
        else
        {
            Assert.False(dictionary.ContainsKey(TagName.McpServerVersion));
            Assert.False(dictionary.ContainsKey(TagName.McpServerName));
        }

        if (expectedConfiguration != null)
        {
            Assert.NotNull(expectedConfiguration.Mode);
            AssertTag(dictionary, TagName.ServerMode, expectedConfiguration.Mode);
            AssertTag(dictionary, TagName.Transport, expectedConfiguration.Transport);
        }
        else
        {
            Assert.False(dictionary.ContainsKey(TagName.ServerMode));
            Assert.False(dictionary.ContainsKey(TagName.Transport));
        }

        additionalAsserts?.Invoke(dictionary);
    }

    private static void AssertTag<T>(IDictionary<string, T?> tags, string tagName, string expectedValue)
    {
        Assert.True(tags.ContainsKey(tagName));
        Assert.Equal(expectedValue, tags[tagName]?.ToString());
    }

    private ActivityListener CreateActivityListener()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == _testConfiguration.Name,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = static (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private class ExceptionalInformationProvider : IMachineInformationProvider
    {
        public Task<string> GetMacAddressHash() => Task.FromResult("test-mac-address");

        public Task<string?> GetOrCreateDeviceId() => Task.FromException<string?>(
            new ArgumentNullException("test-exception"));
    }

    // ── SetClientNameAndVersion tests ──────────────────────────────────────────

    [Fact]
    public void SetClientNameAndVersion_NullBoth_SetsUnknownClientName()
    {
        var activity = new Activity("test").Start();
        TelemetryService.SetClientNameAndVersion(activity, null, null);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_SessionClientInfoOnly_SetsFromClientInfo()
    {
        var activity = new Activity("test").Start();
        var clientInfo = new Implementation { Name = "VS-Code", Version = "1.2.3" };
        TelemetryService.SetClientNameAndVersion(activity, clientInfo, null);
        Assert.Equal("VS-Code", activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal("1.2.3", activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_RequestMetaClientInfoOnly_SetsFromMeta()
    {
        var activity = new Activity("test").Start();
        var meta = new JsonObject
        {
            [McpHelper.ClientInfoMetaKey] = new JsonObject
            {
                [McpHelper.ClientInfoNameKey] = "CopilotChat",
                [McpHelper.ClientInfoVersionKey] = "4.0.0"
            }
        };
        var requestParams = new ListToolsRequestParams { Meta = meta };
        TelemetryService.SetClientNameAndVersion(activity, null, requestParams);
        Assert.Equal("CopilotChat", activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal("4.0.0", activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_BothPresent_RequestMetaWins()
    {
        // In 2026-07-28 stateless mode the per-request _meta value should override
        // the session-level clientInfo (which will be null in practice on stateless servers,
        // but if both are present the request-scoped value takes precedence).
        var activity = new Activity("test").Start();
        var clientInfo = new Implementation { Name = "OldClient", Version = "0.1.0" };
        var meta = new JsonObject
        {
            [McpHelper.ClientInfoMetaKey] = new JsonObject
            {
                [McpHelper.ClientInfoNameKey] = "NewClient",
                [McpHelper.ClientInfoVersionKey] = "9.9.9"
            }
        };
        var requestParams = new ListToolsRequestParams { Meta = meta };
        TelemetryService.SetClientNameAndVersion(activity, clientInfo, requestParams);
        Assert.Equal("NewClient", activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal("9.9.9", activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_RequestMetaNonStringValues_AreIgnored()
    {
        var activity = new Activity("test").Start();
        var meta = new JsonObject
        {
            [McpHelper.ClientInfoMetaKey] = new JsonObject
            {
                [McpHelper.ClientInfoNameKey] = JsonValue.Create(42),    // number, not string
                [McpHelper.ClientInfoVersionKey] = JsonValue.Create(true)   // bool, not string
            }
        };
        var requestParams = new ListToolsRequestParams { Meta = meta };
        TelemetryService.SetClientNameAndVersion(activity, null, requestParams);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_RequestMetaMissingClientInfoKey_SetsUnknownClientName()
    {
        var activity = new Activity("test").Start();
        var requestParams = new ListToolsRequestParams { Meta = new JsonObject() };
        TelemetryService.SetClientNameAndVersion(activity, null, requestParams);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_WhitespaceSessionClientInfo_SetsUnknownClientName()
    {
        var activity = new Activity("test").Start();
        var clientInfo = new Implementation { Name = " ", Version = " " };
        TelemetryService.SetClientNameAndVersion(activity, clientInfo, null);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal(TagConstants.Unknown, activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }

    [Fact]
    public void SetClientNameAndVersion_RequestMetaWhitespaceValues_DoNotOverrideSessionClientInfo()
    {
        var activity = new Activity("test").Start();
        var clientInfo = new Implementation { Name = "LegacyClient", Version = "1.0.0" };
        var meta = new JsonObject
        {
            [McpHelper.ClientInfoMetaKey] = new JsonObject
            {
                [McpHelper.ClientInfoNameKey] = " ",
                [McpHelper.ClientInfoVersionKey] = " "
            }
        };
        var requestParams = new ListToolsRequestParams { Meta = meta };
        TelemetryService.SetClientNameAndVersion(activity, clientInfo, requestParams);
        Assert.Equal("LegacyClient", activity.TagObjects.Single(t => t.Key == TagName.ClientName).Value);
        Assert.Equal("1.0.0", activity.TagObjects.Single(t => t.Key == TagName.ClientVersion).Value);
        activity.Stop();
    }
}
