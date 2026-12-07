// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands;

// This is intentionally placed after the namespace declaration to avoid
// conflicts with Azure.Mcp.Core.Areas.Server.Options
using Options = Microsoft.Extensions.Options.Options;

[Collection("Telemetry environment")]
public sealed class ServiceCollectionExtensionsSerializedTests() : IDisposable
{
    private const string TelemetryEnvironmentVariable = "AZURE_MCP_COLLECT_TELEMETRY";
    private static readonly Assembly s_testAssembly = typeof(ServiceCollectionExtensionsSerializedTests).Assembly;
    private static readonly Assembly s_serverAssembly = Assembly.Load("azmcp");
    private readonly string? _originalTelemetryValue = ClearTelemetryEnvironmentVariable();

    private static string? ClearTelemetryEnvironmentVariable()
    {
        var originalValue = Environment.GetEnvironmentVariable(TelemetryEnvironmentVariable);
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, null);
        return originalValue;
    }

    public void Dispose() => Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, _originalTelemetryValue);

    private static IServiceCollection SetupBaseServices()
    {
        var services = CommandFactoryHelpers.SetupCommonServices();
        services.AddSingleton(sp => CommandFactoryHelpers.CreateCommandFactory(sp));

        return services;
    }

    [Theory]
    [InlineData("false")]
    [InlineData("true")]
    public void TelemetryEnvironment_IsClearedAndRestored(string originalValue)
    {
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, originalValue);

        using (var test = new ServiceCollectionExtensionsSerializedTests())
        {
            Assert.Null(Environment.GetEnvironmentVariable(TelemetryEnvironmentVariable));
            Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, "changed");
        }

        Assert.Equal(originalValue, Environment.GetEnvironmentVariable(TelemetryEnvironmentVariable));
    }

    [Fact]
    public void InitializeConfigurationAndOptions_Defaults()
    {
        // Assert
        var expectedVersion = AssemblyHelper.GetAssemblyVersion(s_testAssembly);
        var services = SetupBaseServices();

        // Act
        services.InitializeConfigurationAndOptions(s_serverAssembly);

        // Assert
        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();

        Assert.NotNull(options.Value);

        var actual = options.Value;
        Assert.Equal("Azure.Mcp.Server", actual.Name);
        Assert.Equal("Azure MCP Server", actual.DisplayName);
        Assert.Equal("azmcp", actual.RootCommandGroupName);
        Assert.Equal(expectedVersion, actual.Version);

        Assert.True(actual.IsTelemetryEnabled);
    }

    /// <summary>
    /// When <see cref="TransportTypes.Http"/> is used, telemetry is enabled by default.
    /// </summary>
    [Fact]
    public void InitializeConfigurationAndOptions_HttpTransport()
    {
        // Assert
        var serverStartOptions = new ServerStartOptions
        {
            Transport = TransportTypes.Http,
        };
        var services = SetupBaseServices().AddSingleton(Options.Create(serverStartOptions));

        // Act
        services.InitializeConfigurationAndOptions(s_serverAssembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();

        Assert.NotNull(options.Value);

        var actual = options.Value;
        Assert.Equal("Azure.Mcp.Server", actual.Name);
        Assert.Equal("Azure MCP Server", actual.DisplayName);
        Assert.Equal("azmcp", actual.RootCommandGroupName);
        Assert.True(actual.IsTelemetryEnabled);
    }

    [Fact]
    public void InitializeConfigurationAndOptions_Stdio()
    {
        // Assert
        var expectedVersion = AssemblyHelper.GetAssemblyVersion(s_testAssembly);
        var services = SetupBaseServices();

        // Act
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, "false");
        services.InitializeConfigurationAndOptions(s_serverAssembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();

        Assert.NotNull(options.Value);

        var actual = options.Value;
        Assert.Equal("Azure.Mcp.Server", actual.Name);
        Assert.Equal("Azure MCP Server", actual.DisplayName);
        Assert.Equal("azmcp", actual.RootCommandGroupName);
        Assert.Equal(expectedVersion, actual.Version);

        Assert.False(actual.IsTelemetryEnabled);
    }

    /// <summary>
    /// When SupportLoggingFolder is set, telemetry should be automatically disabled
    /// to prevent sensitive debug information from being sent to telemetry endpoints.
    /// </summary>
    [Fact]
    public void InitializeConfigurationAndOptions_WithSupportLoggingFolder_DisablesTelemetry()
    {
        // Arrange
        var serverStartOptions = new ServerStartOptions
        {
            DangerouslyWriteSupportLogsToDir = "/tmp/logs"
        };
        var services = SetupBaseServices().AddSingleton(Options.Create(serverStartOptions));

        // Act
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, null);
        services.InitializeConfigurationAndOptions(s_serverAssembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();
        Assert.False(options.Value.IsTelemetryEnabled, "Telemetry should be disabled when support logging folder is set");
    }

    /// <summary>
    /// SupportLoggingFolder takes precedence over AZURE_MCP_COLLECT_TELEMETRY=true.
    /// When support logging is enabled, telemetry must be disabled regardless of env var.
    /// </summary>
    [Fact]
    public void InitializeConfigurationAndOptions_WithSupportLoggingFolderAndEnvVarTrue_StillDisablesTelemetry()
    {
        // Arrange
        var serverStartOptions = new ServerStartOptions
        {
            DangerouslyWriteSupportLogsToDir = "/tmp/logs"
        };
        var services = SetupBaseServices().AddSingleton(Options.Create(serverStartOptions));

        // Act
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, "true");
        services.InitializeConfigurationAndOptions(s_serverAssembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();
        Assert.False(options.Value.IsTelemetryEnabled, "Telemetry should be disabled when support logging folder is set, regardless of environment variable");
    }

    /// <summary>
    /// Empty or whitespace SupportLoggingFolder should not disable telemetry.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void InitializeConfigurationAndOptions_WithEmptyOrWhitespaceSupportLoggingFolder_EnablesTelemetry(string? folderPath)
    {
        // Arrange
        var serverStartOptions = new ServerStartOptions
        {
            DangerouslyWriteSupportLogsToDir = folderPath
        };
        var services = SetupBaseServices().AddSingleton(Options.Create(serverStartOptions));

        // Act
        Environment.SetEnvironmentVariable(TelemetryEnvironmentVariable, null);
        services.InitializeConfigurationAndOptions(s_serverAssembly);
        var provider = services.BuildServiceProvider();

        // Assert
        var options = provider.GetRequiredService<IOptions<McpServerConfiguration>>();
        Assert.True(options.Value.IsTelemetryEnabled, $"Telemetry should be enabled when support logging folder is '{folderPath}'");
    }
}
