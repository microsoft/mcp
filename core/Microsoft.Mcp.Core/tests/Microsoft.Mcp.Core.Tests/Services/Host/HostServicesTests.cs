// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Services.Host;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Services.Host;

public sealed class HostServicesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LocalHostServices_StartProcessesAndCaptureOutput(bool registerRuntime)
    {
        var services = new ServiceCollection();
        services.InitializeConfigurationAndOptions(typeof(HostServicesTests).Assembly);
        if (registerRuntime)
        {
            services.AddAzureMcpServer(new() { Transport = TransportTypes.StdIo });
        }
        using var provider = services.BuildServiceProvider();
        var service = new ExternalProcessService(
            NullLogger<ExternalProcessService>.Instance,
            provider.GetRequiredService<IProcessService>());
        var executable = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.SystemDirectory, "cmd.exe")
            : "/bin/sh";
        var arguments = OperatingSystem.IsWindows()
            ? "/d /c \"echo process-output & echo process-error 1>&2 & exit /b 7\""
            : "-c \"printf process-output; printf process-error >&2; exit 7\"";

        var result = await service.ExecuteAsync(executable, arguments,
            operationTimeoutSeconds: 15, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(7, result.ExitCode);
        Assert.Equal("process-output", result.Output);
        Assert.Equal("process-error", result.Error);
    }

    [Fact]
    public void HttpProcessService_RejectsStartBeforeAccessingHost()
    {
        using var provider = CreateHttpProvider();
        var service = provider.GetRequiredService<IProcessService>();
        using var process = new Process { StartInfo = new ProcessStartInfo { FileName = "\0" } };

        Assert.Throws<HostAccessDeniedException>(service.ThrowIfAccessNotAllowed);
        var exception = Assert.Throws<HostAccessDeniedException>(() => service.Start(process));
        Assert.Contains("HTTP", exception.Message);
    }

    [Fact]
    public async Task HttpExternalProcessService_RejectsExecutionBeforeConfiguringProcess()
    {
        using var provider = CreateHttpProvider();
        var service = new ExternalProcessService(
            NullLogger<ExternalProcessService>.Instance,
            provider.GetRequiredService<IProcessService>());

        await Assert.ThrowsAsync<HostAccessDeniedException>(() =>
            service.ExecuteAsync("", "", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LocalHostServices_ReadFilesAndEnvironmentVariables(bool registerRuntime)
    {
        var services = new ServiceCollection();
        services.InitializeConfigurationAndOptions(typeof(HostServicesTests).Assembly);
        if (registerRuntime)
        {
            services.AddAzureMcpServer(new() { Transport = TransportTypes.StdIo });
        }
        using var provider = services.BuildServiceProvider();
        var fileSystem = provider.GetRequiredService<IFileSystem>();
        var environment = provider.GetRequiredService<IEnvironmentVariables>();
        Assert.True(fileSystem.IsAccessAllowed);
        Assert.True(environment.IsAccessAllowed);
        var directory = Path.Combine(fileSystem.GetTempPath(), $"mcp-host-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "input.txt");
        var variable = $"MCP_HOST_TEST_{Guid.NewGuid():N}";
        try
        {
            fileSystem.CreateDirectory(directory);
            var bytes = Encoding.UTF8.GetBytes("local content");
            await fileSystem.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
            Assert.True(fileSystem.FileExists(path));
            Assert.Equal("local content", fileSystem.ReadAllText(path));
            Assert.Equal(bytes, await fileSystem.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(bytes.Length, fileSystem.GetFileInfo(path).Length);

            Environment.SetEnvironmentVariable(variable, "local value");
            Assert.Equal("local value", environment.GetEnvironmentVariable(variable));
            Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                environment.GetSpecialEnvironmentPath(Environment.SpecialFolder.UserProfile));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            fileSystem.DeleteDirectory(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("ThrowIfAccessNotAllowed")]
    [InlineData("FileExists")]
    [InlineData("DirectoryExists")]
    [InlineData("ReadAllText")]
    [InlineData("OpenRead")]
    [InlineData("Open")]
    [InlineData("OpenHandle")]
    [InlineData("GetFileInfo")]
    [InlineData("GetDriveInfo")]
    [InlineData("GetAttributes")]
    [InlineData("GetLastWriteTimeUtc")]
    [InlineData("DeleteFile")]
    [InlineData("CreateDirectory")]
    [InlineData("DeleteDirectory")]
    [InlineData("MoveDirectory")]
    [InlineData("GetFiles")]
    [InlineData("EnumerateFiles")]
    [InlineData("GetCurrentDirectory")]
    [InlineData("GetTempPath")]
    public void HttpFileSystem_RejectsOperationsBeforeAccessingHost(string operation)
    {
        using var provider = CreateHttpProvider();
        var fileSystem = provider.GetRequiredService<IFileSystem>();
        Assert.False(fileSystem.IsAccessAllowed);
        const string path = "\0";
        Action action = operation switch
        {
            "ThrowIfAccessNotAllowed" => fileSystem.ThrowIfAccessNotAllowed,
            "FileExists" => () => fileSystem.FileExists(path),
            "DirectoryExists" => () => fileSystem.DirectoryExists(path),
            "ReadAllText" => () => fileSystem.ReadAllText(path),
            "OpenRead" => () => fileSystem.OpenRead(path).Dispose(),
            "Open" => () => fileSystem.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None).Dispose(),
            "OpenHandle" => () => fileSystem.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.None).Dispose(),
            "GetFileInfo" => () => fileSystem.GetFileInfo(path),
            "GetDriveInfo" => () => fileSystem.GetDriveInfo(path),
            "GetAttributes" => () => fileSystem.GetAttributes(path),
            "GetLastWriteTimeUtc" => () => fileSystem.GetLastWriteTimeUtc(path),
            "DeleteFile" => () => fileSystem.DeleteFile(path),
            "CreateDirectory" => () => fileSystem.CreateDirectory(path),
            "DeleteDirectory" => () => fileSystem.DeleteDirectory(path, recursive: true),
            "MoveDirectory" => () => fileSystem.MoveDirectory(path, path),
            "GetFiles" => () => fileSystem.GetFiles(path),
            "EnumerateFiles" => () => fileSystem.EnumerateFiles(path, "*", SearchOption.AllDirectories),
            "GetCurrentDirectory" => () => fileSystem.GetCurrentDirectory(),
            "GetTempPath" => () => fileSystem.GetTempPath(),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        var exception = Assert.Throws<HostAccessDeniedException>(action);
        Assert.Contains("HTTP", exception.Message);
    }

    [Fact]
    public async Task HttpFileSystem_RejectsAsyncReadsAndWrites()
    {
        using var provider = CreateHttpProvider();
        var fileSystem = provider.GetRequiredService<IFileSystem>();
        await Assert.ThrowsAsync<HostAccessDeniedException>(() => fileSystem.ReadAllBytesAsync("\0", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<HostAccessDeniedException>(() => fileSystem.WriteAllBytesAsync("\0", [], TestContext.Current.CancellationToken));
    }

    [Fact]
    public void HttpEnvironment_RejectsVariableReadsAndProfileLookup()
    {
        using var provider = CreateHttpProvider();
        var environment = provider.GetRequiredService<IEnvironmentVariables>();
        Assert.False(environment.IsAccessAllowed);
        Assert.Throws<HostAccessDeniedException>(() => environment.GetEnvironmentVariable("\0"));
        Assert.Throws<HostAccessDeniedException>(() => environment.GetSpecialEnvironmentPath(Environment.SpecialFolder.UserProfile));
    }

    private static ServiceProvider CreateHttpProvider()
    {
        var services = new ServiceCollection();
        services.InitializeConfigurationAndOptions(typeof(HostServicesTests).Assembly);
        services.AddAzureMcpServer(new() { Transport = TransportTypes.Http });
        return services.BuildServiceProvider();
    }
}
