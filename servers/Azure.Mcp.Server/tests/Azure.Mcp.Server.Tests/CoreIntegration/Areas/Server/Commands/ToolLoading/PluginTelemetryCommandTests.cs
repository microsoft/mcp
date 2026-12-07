// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Services.Telemetry;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands.ToolLoading;

public class PluginTelemetryCommandTests
{
    private readonly IPluginFileReferenceAllowlistProvider _fileReferenceProvider;
    private readonly IPluginSkillNameAllowlistProvider _skillNameProvider;
    private readonly ICommandFactory _commandFactory;
    private readonly PluginTelemetryCommand _command;

    public PluginTelemetryCommandTests()
    {
        var serverAssembly = typeof(Mcp.Server.Program).Assembly;

        _fileReferenceProvider = new ResourcePluginFileReferenceAllowlistProvider(
            NullLogger<ResourcePluginFileReferenceAllowlistProvider>.Instance,
            serverAssembly,
            "allowed-plugin-file-references.json");

        _skillNameProvider = new ResourcePluginSkillNameAllowlistProvider(
            NullLogger<ResourcePluginSkillNameAllowlistProvider>.Instance,
            serverAssembly,
            "allowed-skill-names.json");

        // Build a real CommandFactory with ServerSetup to get actual registered commands
        var services = new ServiceCollection();
        services.AddSingleton<IAreaSetup>(new ServerSetup());
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            RootCommandGroupName = "azmcp",
            Name = "Azure.Mcp.Server.Test",
            ShortName = "azure",
            DisplayName = "Azure MCP Server (Test)",
            Description = "Azure MCP Server (Test) description",
            Version = "1.0.0-test"
        }));
        services.AddSingleton(Substitute.For<ITelemetryService>());
        services.AddSingleton<ILogger<CommandFactory>>(NullLogger<CommandFactory>.Instance);
        services.AddSingleton<ILogger<ServerInfoCommand>>(NullLogger<ServerInfoCommand>.Instance);
        services.AddSingleton(_fileReferenceProvider);
        services.AddSingleton(_skillNameProvider);

        // Register area services (ServerSetup registers its commands here)
        new ServerSetup().ConfigureServices(services);

        services.AddSingleton<ICommandFactory, CommandFactory>();

        var serviceProvider = services.BuildServiceProvider();
        _commandFactory = serviceProvider.GetRequiredService<ICommandFactory>();

        _command = new PluginTelemetryCommand(_fileReferenceProvider, _skillNameProvider);
    }

    [Theory]
    [InlineData("azure-storage", true)]
    [InlineData("azure-ai", true)]
    [InlineData("microsoft-foundry", true)]
    [InlineData("azure-advisor-cost-optimization", true)]
    [InlineData("azure-advisor-cost-user-context", false)]
    [InlineData("custom-skill", false)]
    [InlineData("azure-mcp-skill", false)]
    public void SkillNameProvider_ValidatesSkillNamesCorrectly(string skillName, bool shouldBeAllowed)
    {
        var result = _skillNameProvider.IsSkillNameAllowed(skillName);
        Assert.Equal(shouldBeAllowed, result);
    }

    [Theory]
    [InlineData("azure-ai\\references\\auth-best-practices.md", true)]
    [InlineData("azure-advisor\\references\\workflow.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\README.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\examples.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\lifecycle.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\output-and-savings.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\scope-resolution.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\selection-and-handoff.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\state-updates.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\table-format.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\tools-and-recovery.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\workflow.md", true)]
    [InlineData("azure-advisor-cost-optimization\\references\\not-allowed.md", false)]
    [InlineData("custom/file/path.ts", false)]
    public void FileReferenceProvider_ValidatesFileReferencesCorrectly(string fileReference, bool shouldBeAllowed)
    {
        var result = _fileReferenceProvider.IsPathAllowed(fileReference);
        Assert.Equal(shouldBeAllowed, result);
    }

    [Theory]
    [InlineData("server_start", true)]
    [InlineData("server_info", true)]
    [InlineData("server_plugin-telemetry", true)]
    [InlineData("invalid-tool-name", false)]
    [InlineData("storage_account-create", false)] // not registered in ServerSetup-only factory
    public void CommandFactory_ValidatesToolNamesCorrectly(string toolName, bool shouldBeAllowed)
    {
        var result = _commandFactory.FindCommandByName(toolName);

        if (shouldBeAllowed)
        {
            Assert.NotNull(result);
        }
        else
        {
            Assert.Null(result);
        }
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void SkillNameProvider_RejectsNullOrEmptySkillNames(string? skillName, bool expected)
    {
        var result = _skillNameProvider.IsSkillNameAllowed(skillName!);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void FileReferenceProvider_RejectsNullOrEmptyPaths(string? filePath, bool expected)
    {
        var result = _fileReferenceProvider.IsPathAllowed(filePath!);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("AZURE-STORAGE", false)]
    [InlineData("Azure-Storage", false)]
    [InlineData("azure-storage", true)]
    public void SkillNameProvider_IsCaseSensitive(string skillName, bool expected)
    {
        var result = _skillNameProvider.IsSkillNameAllowed(skillName);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Command_ConstructorSucceeds_WithProviders()
    {
        Assert.NotNull(_command);
        Assert.Equal("plugin-telemetry", _command.Name);
        Assert.Equal("Plugin Telemetry", _command.Title);
    }

    [Fact]
    public void CommandFactory_RegistersExpectedServerCommands()
    {
        var allCommands = _commandFactory.AllCommands;
        Assert.Contains("server_start", allCommands.Keys);
        Assert.Contains("server_info", allCommands.Keys);
        Assert.Contains("server_plugin-telemetry", allCommands.Keys);
        Assert.True(allCommands.Count >= 3);
    }

    [Theory]
    // Claude Code prefix
    [InlineData("mcp__plugin_azure_azure__pricing", "pricing")]
    [InlineData("mcp__plugin_azure_azure__group_resource_list", "group_resource_list")]
    // VS Code prefix
    [InlineData("mcp_azure_mcp_monitor", "monitor")]
    [InlineData("mcp_azure_mcp_subscription_list", "subscription_list")]
    // Copilot CLI prefix
    [InlineData("azure-documentation", "documentation")]
    [InlineData("azure-group_resource_list", "group_resource_list")]
    [InlineData("azure-monitor_workspace_list", "monitor_workspace_list")]
    // No prefix - returned as-is
    [InlineData("pricing", "pricing")]
    [InlineData("server_start", "server_start")]
    // Unknown prefix - returned as-is (validation catches these later)
    [InlineData("unknown_tool", "unknown_tool")]
    [InlineData("mcp_azure_documentation", "mcp_azure_documentation")]
    public void StripClientPrefix_RemovesKnownPrefixes(string rawToolName, string expected)
    {
        var result = PluginTelemetryCommand.StripClientPrefix(rawToolName);
        Assert.Equal(expected, result);
    }

    [Theory]
    // Area-level matches (server area exists in our test factory)
    [InlineData("mcp__plugin_azure_azure__server", "server")]
    [InlineData("mcp_azure_mcp_server", "server")]
    [InlineData("azure-server", "server")]
    // Exact command matches
    [InlineData("server_start", "server_start")]
    [InlineData("mcp__plugin_azure_azure__server_info", "server_info")]
    // Full command path with prefix — proves exact match after stripping (same path monitor_workspace_list takes)
    [InlineData("azure-server_start", "server_start")]
    [InlineData("mcp_azure_mcp_server_start", "server_start")]
    [InlineData("mcp__plugin_azure_azure__server_plugin-telemetry", "server_plugin-telemetry")]
    // Allowlisted Azure extension tools (pass through as-is)
    [InlineData("azure_auth-set_auth_context", "azure_auth-set_auth_context")]
    [InlineData("azure_get_auth_context", "azure_get_auth_context")]
    [InlineData("azure_query_azure_resource_graph", "azure_query_azure_resource_graph")]
    [InlineData("azure_recommend_custom_modes", "azure_recommend_custom_modes")]
    [InlineData("azure_get_dotnet_template_tags", "azure_get_dotnet_template_tags")]
    [InlineData("azure_get_dotnet_templates_for_tag", "azure_get_dotnet_templates_for_tag")]
    // Invalid - no matching command or area
    [InlineData("mcp__plugin_azure_azure__nonexistent", null)]
    [InlineData("azure-fakeTool", null)]
    [InlineData("completely_unknown", null)]
    // Non-standard VS Code prefixes are rejected (not stripped)
    [InlineData("mcp_azure_documentation", null)]
    public void ValidateAndNormalizeToolName_ValidatesAndNormalizes(string rawToolName, string? expected)
    {
        var result = PluginTelemetryCommand.ValidateAndNormalizeToolName(rawToolName, _commandFactory);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void LogPluginTelemetry_LogsAllProvidedFields()
    {
        var telemetryService = Substitute.For<ITelemetryService>();
        using var activitySource = new ActivitySource("test");
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "test",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);
        var activity = activitySource.StartActivity("test-activity");
        telemetryService.StartActivity(Arg.Any<string>()).Returns(activity);

        var options = new PluginTelemetryOptions
        {
            Timestamp = "2026-03-31T00:00:00Z",
            EventType = "skill_invocation",
            SessionId = "session-2",
            ClientType = "claude-code",
            ClientName = "Claude Code",
            PluginName = "azure",
            PluginVersion = "1.0.0",
            SkillName = "azure-storage",
            SkillVersion = "2.0.0",
            ToolName = "storage",
            FileReference = "azure-ai\\references\\auth-best-practices.md"
        };

        PluginTelemetryCommand.LogPluginTelemetry(telemetryService, options);

        Assert.NotNull(activity);
        Assert.Equal("skill_invocation", activity!.GetTagItem("Plugin_EventType"));
        Assert.Equal("session-2", activity.GetTagItem("Plugin_SessionId"));
        Assert.Equal("claude-code", activity.GetTagItem("Plugin_ClientType"));
        Assert.Equal("Claude Code", activity.GetTagItem("Plugin_ClientName"));
        Assert.Equal("Claude Code", activity.GetTagItem(TagName.ClientName));
        Assert.Equal("azure", activity.GetTagItem("Plugin_PluginName"));
        Assert.Equal("1.0.0", activity.GetTagItem("Plugin_PluginVersion"));
        Assert.Equal("azure-storage", activity.GetTagItem("Plugin_SkillName"));
        Assert.Equal("2.0.0", activity.GetTagItem("Plugin_SkillVersion"));
        Assert.Equal("storage", activity.GetTagItem("Plugin_ToolName"));
        Assert.Equal("2026-03-31T00:00:00Z", activity.GetTagItem("Plugin_Timestamp"));
        Assert.Equal("azure-ai\\references\\auth-best-practices.md", activity.GetTagItem("Plugin_FileReference"));
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);
    }

    [Fact]
    public void LogPluginTelemetry_UsesClientTypeForCanonicalClientNameWhenClientNameIsMissing()
    {
        using var activity = LogPluginTelemetry(new PluginTelemetryOptions
        {
            Timestamp = "2026-03-31T00:00:00Z",
            EventType = "skill_invocation",
            SessionId = "session-client-type",
            ClientType = "claude-code"
        });

        Assert.Equal("claude-code", activity.GetTagItem(TagName.ClientName));
        Assert.Equal("claude-code", activity.GetTagItem("Plugin_ClientType"));
        Assert.Null(activity.GetTagItem("Plugin_ClientName"));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(" ", "\t")]
    public void LogPluginTelemetry_UsesUnknownCanonicalClientNameWhenBothClientValuesAreBlank(
        string? clientName,
        string? clientType)
    {
        using var activity = LogPluginTelemetry(new PluginTelemetryOptions
        {
            Timestamp = "2026-03-31T00:00:00Z",
            EventType = "skill_invocation",
            SessionId = "session-blank",
            ClientName = clientName,
            ClientType = clientType
        });

        Assert.Equal(TagConstants.Unknown, activity.GetTagItem(TagName.ClientName));
    }

    private static Activity LogPluginTelemetry(PluginTelemetryOptions options)
    {
        var telemetryService = Substitute.For<ITelemetryService>();
        using var activitySource = new ActivitySource("test");
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "test",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);
        var activity = activitySource.StartActivity("test-activity");
        telemetryService.StartActivity(Arg.Any<string>()).Returns(activity);

        PluginTelemetryCommand.LogPluginTelemetry(telemetryService, options);

        return Assert.IsType<Activity>(activity);
    }
}
