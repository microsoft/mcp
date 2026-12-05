// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Xunit;

namespace Azure.Mcp.Server.Tests.Infrastructure;

public sealed class ConsolidatedToolMetadataTests()
{
    [Fact]
    public async Task AdvisorBatchUpdate_UsesTheExistingDestructiveConsolidatedTool()
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using var services = serviceCollection.BuildServiceProvider();

        var command = services.GetRequiredService<ICommandFactory>().FindCommandByName("advisor_recommendation_update");
        Assert.NotNull(command);
        var definition = Assert.Single(
            services.GetRequiredService<IConsolidatedToolDefinitionProvider>().GetToolDefinitions(),
            tool => tool.MappedToolList.Contains("advisor_recommendation_update"));

        Assert.Equal("update_azure_advisor_recommendation_state", definition.Name);
        Assert.Single(definition.MappedToolList);
        Assert.True(command.Metadata.Destructive);
        Assert.False(command.Metadata.ReadOnly);
        Assert.True(MetadataMatches(command.Metadata, definition.ToolMetadata));
        Assert.Contains(command.GetCommand().Options, option => option.Name == "--recommendation-ids");
    }

    [Theory]
    [InlineData("advisor_recommendation_list")]
    [InlineData("advisor_recommendation_summary")]
    [InlineData("advisor_recommendation_prevalidate")]
    public async Task AdvisorReads_ShareOneExistingConsolidatedTool(string commandName)
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using var services = serviceCollection.BuildServiceProvider();

        var command = services.GetRequiredService<ICommandFactory>().FindCommandByName(commandName);
        Assert.NotNull(command);
        var definition = Assert.Single(
            services.GetRequiredService<IConsolidatedToolDefinitionProvider>().GetToolDefinitions(),
            tool => tool.MappedToolList.Contains(commandName));

        Assert.Equal("list_azure_advisor_recommendations", definition.Name);
        Assert.Single(definition.MappedToolList, name => name == commandName);
        Assert.True(command.Metadata.ReadOnly);
        Assert.False(command.Metadata.Destructive);
        Assert.True(MetadataMatches(command.Metadata, definition.ToolMetadata));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public async Task ConsolidatedTools_RoleNamespace_PreservesCommandsAndReadOnlyFiltering(bool readOnly, int expectedCount)
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using ServiceProvider services = serviceCollection.BuildServiceProvider();
        ICommandFactory commandFactory = services.GetRequiredService<ICommandFactory>();
        var strategy = new ConsolidatedToolDiscoveryStrategy(
            commandFactory,
            services,
            services.GetRequiredService<IConsolidatedToolDefinitionProvider>(),
            Options.Create(new ServerRuntimeConfiguration { Namespace = ["role"], ReadOnly = readOnly }),
            services.GetRequiredService<IOptions<McpServerConfiguration>>(),
            NullLogger<ConsolidatedToolDiscoveryStrategy>.Instance);

        ICommandFactory consolidatedFactory = strategy.CreateConsolidatedCommandFactory();

        Assert.Equal(expectedCount, consolidatedFactory.AllCommands.Count);
        foreach (string commandName in new[] { "role_assignment_list", "role_approval_list", "role_approval_approve" })
        {
            IBaseCommand command = commandFactory.AllCommands[commandName].Command;
            if (readOnly && !command.Metadata.ReadOnly)
            {
                Assert.DoesNotContain(consolidatedFactory.AllCommands.Values, registration => ReferenceEquals(registration.Command, command));
            }
            else
            {
                Assert.Contains(consolidatedFactory.AllCommands.Values, registration => ReferenceEquals(registration.Command, command));
            }
        }
    }

    [Theory]
    [InlineData("resiliency_goal_assignment_create", "create_azure_resilience_management_resources", true, true)]
    [InlineData("resiliency_goal_assignment_update", "create_azure_resilience_management_resources", true, true)]
    [InlineData("resiliency_goal_assignment_delete", "create_azure_resilience_management_resources", true, true)]
    [InlineData("resiliency_goal_assignment_update-resources", "create_azure_resilience_management_resources", true, true)]
    [InlineData("resiliency_goal_assignment_recommend-capacity", "assess_azure_resilience_goal_resources", false, false)]
    [InlineData("resiliency_goal_assignment_refresh-resources", "assess_azure_resilience_goal_resources", false, false)]
    public async Task GoalAssignmentMutations_AreRegisteredAndMappedExactlyOnce(
        string commandName, string consolidatedName, bool destructive, bool idempotent)
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using var services = serviceCollection.BuildServiceProvider();

        var commandFactory = services.GetRequiredService<ICommandFactory>();
        var definitionProvider = services.GetRequiredService<IConsolidatedToolDefinitionProvider>();
        var command = commandFactory.FindCommandByName(commandName);
        Assert.NotNull(command);

        var definition = Assert.Single(definitionProvider.GetToolDefinitions(),
            tool => tool.MappedToolList.Contains(commandName));
        Assert.Single(definition.MappedToolList, name => name == commandName);
        Assert.Equal(consolidatedName, definition.Name);
        Assert.Equal(destructive, command.Metadata.Destructive);
        Assert.Equal(idempotent, command.Metadata.Idempotent);
        Assert.False(command.Metadata.ReadOnly);
        Assert.True(MetadataMatches(command.Metadata, definition.ToolMetadata));
    }

    [Fact]
    public async Task ConsolidatedTools_MappedCommands_HaveMatchingMetadata()
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using var services = serviceCollection.BuildServiceProvider();

        var commandFactory = services.GetRequiredService<ICommandFactory>();
        var definitionProvider = services.GetRequiredService<IConsolidatedToolDefinitionProvider>();
        var mismatches = new List<string>();

        foreach (var consolidatedTool in definitionProvider.GetToolDefinitions())
        {
            foreach (var commandName in consolidatedTool.MappedToolList)
            {
                if (!commandFactory.AllCommands.TryGetValue(commandName, out var command))
                {
                    // Definitions can include commands that are not registered in this server build.
                    continue;
                }

                if (!MetadataMatches(command.Command.Metadata, consolidatedTool.ToolMetadata))
                {
                    mismatches.Add(
                        $"Command '{commandName}' mapped to consolidated tool '{consolidatedTool.Name}' has metadata " +
                        $"{FormatMetadata(command.Command.Metadata)}; expected {FormatMetadata(consolidatedTool.ToolMetadata)}.");
                }
            }
        }

        Assert.True(
            mismatches.Count == 0,
            $"Found {mismatches.Count} invalid consolidated tool mapping(s):{Environment.NewLine}" +
            string.Join(Environment.NewLine, mismatches));
    }

    [Fact]
    public async Task ResiliencyAgentConsolidatedTools_AreLocalAndNotReadOnly()
    {
        ServiceCollection serviceCollection = new();
        Program.ConfigureServices(serviceCollection);
        await using var services = serviceCollection.BuildServiceProvider();

        var definitionProvider = services.GetRequiredService<IConsolidatedToolDefinitionProvider>();
        var definitions = definitionProvider.GetToolDefinitions();

        foreach (string name in new[]
                 {
                     "prepare_azure_resiliency_file",
                     "use_azure_resiliency_agent",
                     "manage_azure_resiliency_goals",
                     "manage_azure_resiliency_usage_plans",
                     "manage_azure_service_groups",
                     "assess_azure_zonal_resiliency",
                     "generate_azure_zonal_resiliency_remediation",
                     "manage_azure_zonal_resiliency",
                     "inspect_azure_application_discovery",
                     "manage_azure_application_discovery",
                     "execute_azure_discovery_service_group_plan",
                     "assess_azure_data_resiliency",
                     "orchestrate_azure_backup_changes",
                     "generate_azure_backup_automation",
                     "analyze_stay_resilient_drill_outcomes",
                     "orchestrate_stay_resilient_drill_prerequisites",
                     "compare_stay_resilient_recovery_plans",
                     "orchestrate_stay_resilient_recovery_prerequisites",
                 })
        {
            var definition = Assert.Single(definitions, candidate => candidate.Name == name);
            Assert.True(definition.ToolMetadata.LocalRequired);
            Assert.False(definition.ToolMetadata.ReadOnly);
        }

        var scenarioTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "use_azure_resiliency_agent");
        Assert.Contains("resiliencyagent_goals_get", scenarioTool.MappedToolList);
        Assert.Contains("resiliencyagent_usageplan_get", scenarioTool.MappedToolList);
        Assert.Contains("resiliencyagent_servicegroup_get", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_usageplan_manage", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_servicegroup_manage", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_zonalresiliency_get", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_zonalresiliency_generate", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_zonalresiliency_manage", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_discovery_get", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_discovery_manage", scenarioTool.MappedToolList);
        Assert.DoesNotContain("resiliencyagent_discovery_execute", scenarioTool.MappedToolList);

        var goalManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "manage_azure_resiliency_goals");
        Assert.True(goalManagementTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_goals_manage"], goalManagementTool.MappedToolList);

        var usagePlanManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "manage_azure_resiliency_usage_plans");
        Assert.True(usagePlanManagementTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_usageplan_manage"], usagePlanManagementTool.MappedToolList);

        var serviceGroupManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "manage_azure_service_groups");
        Assert.True(serviceGroupManagementTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_servicegroup_manage"], serviceGroupManagementTool.MappedToolList);

        var zonalAssessmentTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "assess_azure_zonal_resiliency");
        Assert.False(zonalAssessmentTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_zonalresiliency_get"],
            zonalAssessmentTool.MappedToolList);

        var zonalGenerationTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "generate_azure_zonal_resiliency_remediation");
        Assert.False(zonalGenerationTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_zonalresiliency_generate"],
            zonalGenerationTool.MappedToolList);

        var zonalManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "manage_azure_zonal_resiliency");
        Assert.True(zonalManagementTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_zonalresiliency_manage"],
            zonalManagementTool.MappedToolList);
        Assert.Contains(
            "completed backend reply is authoritative and terminal",
            zonalAssessmentTool.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            "completed backend reply is authoritative and terminal",
            zonalGenerationTool.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            "completed, declined, or cancelled backend reply is authoritative and terminal",
            zonalManagementTool.Description,
            StringComparison.Ordinal);
        Assert.Contains("suggestedNextSteps", zonalAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("suggestedNextSteps", zonalGenerationTool.Description, StringComparison.Ordinal);
        Assert.Contains("suggestedNextSteps", zonalManagementTool.Description, StringComparison.Ordinal);

        var discoveryInspectionTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "inspect_azure_application_discovery");
        Assert.False(discoveryInspectionTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_discovery_get"],
            discoveryInspectionTool.MappedToolList);

        var discoveryManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "manage_azure_application_discovery");
        Assert.True(discoveryManagementTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_discovery_manage"],
            discoveryManagementTool.MappedToolList);

        var discoveryExecutionTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "execute_azure_discovery_service_group_plan");
        Assert.True(discoveryExecutionTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_discovery_execute"],
            discoveryExecutionTool.MappedToolList);

        var dataAssessmentTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "assess_azure_data_resiliency");
        Assert.False(dataAssessmentTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_dataresiliency_get"],
            dataAssessmentTool.MappedToolList);

        var dataManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "orchestrate_azure_backup_changes");
        Assert.True(dataManagementTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_dataresiliency_manage"],
            dataManagementTool.MappedToolList);

        var dataGenerationTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "generate_azure_backup_automation");
        Assert.False(dataGenerationTool.ToolMetadata.Destructive);
        Assert.Equal(
            ["resiliencyagent_dataresiliency_generate"],
            dataGenerationTool.MappedToolList);

        Assert.Contains(
            "eligibility for one or more resource IDs",
            dataAssessmentTool.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            "fully specified request remains eligible",
            dataManagementTool.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            "Azure CLI, native PowerShell, REST, ARM JSON, Bicep, and Terraform",
            dataGenerationTool.Description,
            StringComparison.Ordinal);
        Assert.Contains("reply verbatim according to presentationPolicy", dataAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("reply verbatim according to presentationPolicy", dataManagementTool.Description, StringComparison.Ordinal);
        Assert.Contains("reply verbatim according to presentationPolicy", dataGenerationTool.Description, StringComparison.Ordinal);

        var drillAssessmentTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "analyze_stay_resilient_drill_outcomes");
        Assert.False(drillAssessmentTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_drills_get"], drillAssessmentTool.MappedToolList);

        var drillManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "orchestrate_stay_resilient_drill_prerequisites");
        Assert.True(drillManagementTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_drills_manage"], drillManagementTool.MappedToolList);

        var recoveryAssessmentTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "compare_stay_resilient_recovery_plans");
        Assert.False(recoveryAssessmentTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_recoveryplans_get"], recoveryAssessmentTool.MappedToolList);

        var recoveryManagementTool = Assert.Single(
            definitions,
            candidate => candidate.Name == "orchestrate_stay_resilient_recovery_prerequisites");
        Assert.True(recoveryManagementTool.ToolMetadata.Destructive);
        Assert.Equal(["resiliencyagent_recoveryplans_manage"], recoveryManagementTool.MappedToolList);

        Assert.Contains("comparative analysis", drillAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("missing prerequisites", drillManagementTool.Description, StringComparison.Ordinal);
        Assert.Contains("cross-plan comparison", recoveryAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("missing prerequisites", recoveryManagementTool.Description, StringComparison.Ordinal);
        Assert.Contains("presented verbatim", drillAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("presented verbatim", drillManagementTool.Description, StringComparison.Ordinal);
        Assert.Contains("presented verbatim", recoveryAssessmentTool.Description, StringComparison.Ordinal);
        Assert.Contains("presented verbatim", recoveryManagementTool.Description, StringComparison.Ordinal);
    }

    private static bool MetadataMatches(ToolMetadata actual, ToolMetadata expected) =>
        actual.Destructive == expected.Destructive &&
        actual.Idempotent == expected.Idempotent &&
        actual.OpenWorld == expected.OpenWorld &&
        actual.ReadOnly == expected.ReadOnly &&
        actual.Secret == expected.Secret &&
        actual.LocalRequired == expected.LocalRequired;

    private static string FormatMetadata(ToolMetadata metadata) =>
        $"[Destructive={metadata.Destructive}, Idempotent={metadata.Idempotent}, " +
        $"OpenWorld={metadata.OpenWorld}, ReadOnly={metadata.ReadOnly}, " +
        $"Secret={metadata.Secret}, LocalRequired={metadata.LocalRequired}]";
}
