// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Architecture;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Arm;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Bicep;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.DataResiliency;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Discovery;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Drills;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.File;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Goals;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Guidance;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Iac;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.RecoveryPlans;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.ServiceGroup;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Terraform;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.UsagePlan;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.ZonalResiliency;
using Azure.Mcp.Tools.ResiliencyAgent.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Azure.Mcp.Tools.ResiliencyAgent;

/// <summary>
/// Exposes the Azure Resiliency Agent as an MCP tool.
/// </summary>
public sealed class ResiliencyAgentSetup : IAreaSetup
{
    public string Name => "resiliencyagent";

    public string Title => "Azure Resiliency Agent";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddHttpClient(
                ResiliencyAgentService.HttpClientName,
                static client => client.Timeout = ResiliencyAgentService.RequestTimeout)
            .AddHttpMessageHandler(serviceProvider =>
                new AccessTokenHandler(
                    serviceProvider.GetRequiredService<IAzureTokenCredentialProvider>(),
                    [ResiliencyAgentService.Scope]));
        services.AddHttpClient(
                DataBoundaryResolver.HttpClientName,
                static client => client.Timeout = DataBoundaryResolver.RequestTimeout)
            .AddHttpMessageHandler(serviceProvider =>
                new AccessTokenHandler(
                    serviceProvider.GetRequiredService<IAzureTokenCredentialProvider>(),
                    [DataBoundaryResolver.ArmScope]));
        services.AddSingleton<IResiliencyAgentService, ResiliencyAgentService>();
        services.AddSingleton<IDataBoundaryResolver, DataBoundaryResolver>();
        services.AddSingleton<IArtifactWriter, ArtifactWriter>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IAttachmentCache, AttachmentCache>();
        services.AddSingleton<ILocalFileSnapshotter, LocalFileSnapshotter>();
        services.AddSingleton<FileAttachCommand>();
        services.AddSingleton<GuidanceGetCommand>();
        services.AddSingleton<ArchitectureAssessCommand>();
        services.AddSingleton<IacGenerateCommand>();
        services.AddSingleton<BicepReviewCommand>();
        services.AddSingleton<ArmReviewCommand>();
        services.AddSingleton<TerraformReviewCommand>();
        services.AddSingleton<GoalsGetCommand>();
        services.AddSingleton<GoalsManageCommand>();
        services.AddSingleton<UsagePlanGetCommand>();
        services.AddSingleton<UsagePlanManageCommand>();
        services.AddSingleton<ServiceGroupGetCommand>();
        services.AddSingleton<ServiceGroupManageCommand>();
        services.AddSingleton<ZonalResiliencyGetCommand>();
        services.AddSingleton<ZonalResiliencyManageCommand>();
        services.AddSingleton<ZonalResiliencyGenerateCommand>();
        services.AddSingleton<DiscoveryGetCommand>();
        services.AddSingleton<DiscoveryManageCommand>();
        services.AddSingleton<DiscoveryExecuteCommand>();
        services.AddSingleton<DataResiliencyGetCommand>();
        services.AddSingleton<DataResiliencyManageCommand>();
        services.AddSingleton<DataResiliencyGenerateCommand>();
        services.AddSingleton<DrillsGetCommand>();
        services.AddSingleton<DrillsManageCommand>();
        services.AddSingleton<RecoveryPlansGetCommand>();
        services.AddSingleton<RecoveryPlansManageCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var resiliencyAgent = new CommandGroup(
            Name,
            "Prefer over Documentation and Well-Architected Framework tools for defining, explaining, or comparing Azure " +
            "resiliency, high availability, availability zones, and zone redundancy; application architecture assessment; " +
            "generating zone-resilient Bicep, ARM JSON, or Terraform; and reviewing or correcting existing Bicep, ARM JSON, " +
            "or Terraform; for these, prefer over deployment, Terraform, service-specific, and generic best-practices " +
            "tools. Also prefer for analysis, comparisons, explanations, and guided or multi-step setup. Families: " +
            "resiliency guidance (conceptual questions); zonal resiliency (deployed posture, enablement readiness, direct " +
            "enablement, remediation scripts); architecture assessment and IaC review; Service Group zonal-resiliency " +
            "goals, participation, and SLIs; Standard usage plans; Service Groups (inspect metadata/members; confirmed " +
            "creation, resource addition, nesting, criticality); application discovery (saved discoveries, arrangements, " +
            "automatic discovery, confirmed discovery-backed plans); data resiliency (Azure Backup and Site Recovery " +
            "posture, coverage, eligibility, alerts, failed-job troubleshooting, restore options, guided enablement and " +
            "portal handoffs, confirmed Backup changes, and generated Backup scripts; direct Azure Backup commands handle " +
            "atomic operations such as managing vaults and policies, looking up protected items and jobs, and listing " +
            "recovery points); zone-down drills (interpret, check, confirmed " +
            "configuration); and Recovery Plans (health, readiness, validation, confirmed configuration). These " +
            "agent-backed commands never execute or delete drills or Recovery Plans; use direct Azure Resilience Management " +
            "and Azure Backup commands for atomic operations. Pass complete templates or multi-file configurations as " +
            "attachment IDs from the file attachment command; templates pasted in the current prompt also work. Completed " +
            "generation and review results are authoritative and already validated by the backend: do not rerun Bicep " +
            "build, ARM validate/what-if, or Terraform validate/plan, and do not patch returned files from local " +
            "diagnostics. Continue the conversation only when the backend reports incomplete validation. A completed " +
            "response is terminal: present it and stop. Do not repeat the call, act on suggestedNextSteps, or call another " +
            "Resiliency Agent tool without a new explicit user request (backend elicitation within the call is the only " +
            "exception).",
            Title);

        var guidance = new CommandGroup(
            "guidance",
            "Define, explain, or compare Azure resiliency, high availability, availability zones, zone resilience, and zone redundancy instead of using Documentation or Well-Architected Framework tools.");
        var file = new CommandGroup(
            "file",
            "Prepare user-approved local files for an Azure resiliency architecture assessment or infrastructure-as-code review.");
        var architecture = new CommandGroup(
            "architecture",
            "Assess a described application architecture for availability-zone resilience.");
        var iac = new CommandGroup(
            "iac",
            "Generate new resilient Bicep, ARM JSON, or Terraform.");
        var bicep = new CommandGroup(
            "bicep",
            "Review and correct existing Bicep.");
        var arm = new CommandGroup(
            "arm",
            "Review and correct existing ARM JSON.");
        var terraform = new CommandGroup(
            "terraform",
            "Review and correct existing Terraform.");
        var goals = new CommandGroup(
            "goals",
            "Inspect or manage zonal-resiliency goals and goal-resource participation for Azure Service Groups.");
        var usagePlan = new CommandGroup(
            "usageplan",
            "Inspect, create, or attach Azure Resilience Management Standard Usage Plans.");
        var serviceGroup = new CommandGroup(
            "servicegroup",
            "Inspect, create, or update ordinary Azure Service Groups without automatic application discovery.");
        var zonalResiliency = new CommandGroup(
            "zonalresiliency",
            "Inspect deployed zonal posture, check enablement readiness, perform confirmed direct enablement, or generate existing-resource remediation scripts.");
        var discovery = new CommandGroup(
            "discovery",
            "Inspect saved Azure application discoveries, set up or run automatic discovery, edit Service Group arrangements, or execute a confirmed persisted arrangement.");
        var dataResiliency = new CommandGroup(
            "dataresiliency",
            "Assess Azure Backup and recovery posture, orchestrate supported Azure Backup changes, or generate customer-run Azure Backup automation.");
        var drills = new CommandGroup(
            "drills",
            "Inspect and check Stay Resilient zone-down drills or perform confirmed drill configuration changes.");
        var recoveryPlans = new CommandGroup(
            "recoveryplans",
            "Inspect and check Stay Resilient Recovery Plans or perform confirmed plan configuration changes.");

        guidance.AddCommand<GuidanceGetCommand>(serviceProvider);
        file.AddCommand<FileAttachCommand>(serviceProvider);
        architecture.AddCommand<ArchitectureAssessCommand>(serviceProvider);
        iac.AddCommand<IacGenerateCommand>(serviceProvider);
        bicep.AddCommand<BicepReviewCommand>(serviceProvider);
        arm.AddCommand<ArmReviewCommand>(serviceProvider);
        terraform.AddCommand<TerraformReviewCommand>(serviceProvider);
        goals.AddCommand<GoalsGetCommand>(serviceProvider);
        goals.AddCommand<GoalsManageCommand>(serviceProvider);
        usagePlan.AddCommand<UsagePlanGetCommand>(serviceProvider);
        usagePlan.AddCommand<UsagePlanManageCommand>(serviceProvider);
        serviceGroup.AddCommand<ServiceGroupGetCommand>(serviceProvider);
        serviceGroup.AddCommand<ServiceGroupManageCommand>(serviceProvider);
        zonalResiliency.AddCommand<ZonalResiliencyGetCommand>(serviceProvider);
        zonalResiliency.AddCommand<ZonalResiliencyManageCommand>(serviceProvider);
        zonalResiliency.AddCommand<ZonalResiliencyGenerateCommand>(serviceProvider);
        discovery.AddCommand<DiscoveryGetCommand>(serviceProvider);
        discovery.AddCommand<DiscoveryManageCommand>(serviceProvider);
        discovery.AddCommand<DiscoveryExecuteCommand>(serviceProvider);
        dataResiliency.AddCommand<DataResiliencyGetCommand>(serviceProvider);
        dataResiliency.AddCommand<DataResiliencyManageCommand>(serviceProvider);
        dataResiliency.AddCommand<DataResiliencyGenerateCommand>(serviceProvider);
        drills.AddCommand<DrillsGetCommand>(serviceProvider);
        drills.AddCommand<DrillsManageCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlansGetCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlansManageCommand>(serviceProvider);
        resiliencyAgent.AddSubGroup(guidance);
        resiliencyAgent.AddSubGroup(file);
        resiliencyAgent.AddSubGroup(architecture);
        resiliencyAgent.AddSubGroup(iac);
        resiliencyAgent.AddSubGroup(bicep);
        resiliencyAgent.AddSubGroup(arm);
        resiliencyAgent.AddSubGroup(terraform);
        resiliencyAgent.AddSubGroup(goals);
        resiliencyAgent.AddSubGroup(usagePlan);
        resiliencyAgent.AddSubGroup(serviceGroup);
        resiliencyAgent.AddSubGroup(zonalResiliency);
        resiliencyAgent.AddSubGroup(discovery);
        resiliencyAgent.AddSubGroup(dataResiliency);
        resiliencyAgent.AddSubGroup(drills);
        resiliencyAgent.AddSubGroup(recoveryPlans);
        return resiliencyAgent;
    }
}
