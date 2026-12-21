// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Resources;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Runs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Runs.Resources;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Goals.Assignments;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Goals.Resources;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs.Resources;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans.Resources;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans.Enrollments;
using Azure.Mcp.Tools.ResilienceManagement.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.ResilienceManagement;

public class ResilienceManagementSetup : IAreaSetup
{
    public string Name => "resiliency";

    public string Title => "Azure Resilience Management";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IResilienceManagementService, ResilienceManagementService>();

        services.AddSingleton<GoalAssignmentGetCommand>();
        services.AddSingleton<GoalAssignmentCreateCommand>();
        services.AddSingleton<GoalAssignmentUpdateCommand>();
        services.AddSingleton<GoalAssignmentDeleteCommand>();
        services.AddSingleton<GoalAssignmentRecommendCapacityCommand>();
        services.AddSingleton<GoalAssignmentRefreshResourcesCommand>();
        services.AddSingleton<GoalAssignmentUpdateResourcesCommand>();
        services.AddSingleton<GoalResourceGetCommand>();
        services.AddSingleton<UsagePlanGetCommand>();
        services.AddSingleton<UsagePlanCreateCommand>();
        services.AddSingleton<UsagePlanDeleteCommand>();
        services.AddSingleton<UsagePlanEnrollmentGetCommand>();
        services.AddSingleton<UsagePlanEnrollmentCreateCommand>();
        services.AddSingleton<UsagePlanEnrollmentDeleteCommand>();
        services.AddSingleton<RecoveryPlanGetCommand>();
        services.AddSingleton<RecoveryPlanCreateCommand>();
        services.AddSingleton<RecoveryPlanDeleteCommand>();
        services.AddSingleton<RecoveryPlanFailoverCommand>();
        services.AddSingleton<RecoveryPlanFinalizeCommand>();
        services.AddSingleton<RecoveryPlanReprotectCommand>();
        services.AddSingleton<RecoveryPlanValidateForFailoverCommand>();
        services.AddSingleton<RecoveryPlanValidateForReprotectCommand>();
        services.AddSingleton<RecoveryPlanValidateForOperationCommand>();
        services.AddSingleton<RecoveryPlanUpdateResourcesCommand>();
        services.AddSingleton<RecoveryPlanCheckReadinessCommand>();
        services.AddSingleton<RecoveryResourceGetCommand>();
        services.AddSingleton<RecoveryJobGetCommand>();
        services.AddSingleton<RecoveryJobRetryCommand>();
        services.AddSingleton<RecoveryJobResumeCommand>();
        services.AddSingleton<RecoveryJobResourceGetCommand>();
        services.AddSingleton<DrillCreateCommand>();
        services.AddSingleton<DrillGetCommand>();
        services.AddSingleton<DrillStartCommand>();
        services.AddSingleton<DrillEndCommand>();
        services.AddSingleton<DrillUpdateCommand>();
        services.AddSingleton<DrillDeleteCommand>();
        services.AddSingleton<DrillCheckResyncReadinessCommand>();
        services.AddSingleton<DrillValidateForExecutionCommand>();
        services.AddSingleton<DrillResourceGetCommand>();
        services.AddSingleton<DrillAddOrUpdateResourcesCommand>();
        services.AddSingleton<DrillRunGetCommand>();
        services.AddSingleton<DrillRunAddNotesCommand>();
        services.AddSingleton<DrillRunFailoverCommand>();
        services.AddSingleton<DrillRunResumeCommand>();
        services.AddSingleton<DrillRunMarkCompleteCommand>();
        services.AddSingleton<DrillRunReprotectCommand>();
        services.AddSingleton<DrillRunGenerateReportCommand>();
        services.AddSingleton<DrillRunGetReportDownloadUrlCommand>();
        services.AddSingleton<DrillRunResourceGetCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var resilienceManagement = new CommandGroup(Name,
            "Azure Resilience Management direct operations for service groups: manage resilience goal assignments, usage " +
            "plans and enrollments, recovery plans (including validation, failover, reprotect, finalize), recovery jobs, " +
            "and zone-down drills (create, run, start, end, delete). For analysis, comparisons, explanations, guided or " +
            "multi-step setup, Service Group membership, and Backup or Site Recovery assessment, use the Resiliency Agent " +
            "tools instead.",
            Title);

        // Create goal subgroup
        var goals = new CommandGroup("goal", "Resilience goal operations - Commands for working with resilience goal assignments and resources for Azure service groups.");
        resilienceManagement.AddSubGroup(goals);

        // Create assignment subgroup under goal
        var assignments = new CommandGroup("assignment", "Resilience goal assignments - Get, create, update, delete, recommend capacity, rediscover resources, and update resource participation for Azure service groups.");
        goals.AddSubGroup(assignments);

        // Create resource subgroup under goal
        var goalResources = new CommandGroup("resource", "Resilience goal resource operations - Commands for listing the resources (members) of a resilience goal assignment.");
        goals.AddSubGroup(goalResources);

        // Register commands
        assignments.AddCommand<GoalAssignmentGetCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentCreateCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentUpdateCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentDeleteCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentRecommendCapacityCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentRefreshResourcesCommand>(serviceProvider);
        assignments.AddCommand<GoalAssignmentUpdateResourcesCommand>(serviceProvider);
        goalResources.AddCommand<GoalResourceGetCommand>(serviceProvider);

        // Create usageplan subgroup
        var usagePlans = new CommandGroup("usageplan", "Resilience usage plan operations - Commands for listing resilience usage plans in an Azure resource group.");
        resilienceManagement.AddSubGroup(usagePlans);

        usagePlans.AddCommand<UsagePlanGetCommand>(serviceProvider);
        usagePlans.AddCommand<UsagePlanCreateCommand>(serviceProvider);
        usagePlans.AddCommand<UsagePlanDeleteCommand>(serviceProvider);

        // Create enrollment subgroup under usageplan
        var enrollments = new CommandGroup("enrollment", "Resilience usage plan enrollment operations - Commands for listing enrollments of a resilience usage plan.");
        usagePlans.AddSubGroup(enrollments);

        enrollments.AddCommand<UsagePlanEnrollmentGetCommand>(serviceProvider);
        enrollments.AddCommand<UsagePlanEnrollmentCreateCommand>(serviceProvider);
        enrollments.AddCommand<UsagePlanEnrollmentDeleteCommand>(serviceProvider);

        // Create recoveryplan subgroup
        var recoveryPlans = new CommandGroup("recoveryplan", "Resilience recoveryplan operations - Commands for listing and getting resilience recovery plans for an Azure service group.");
        resilienceManagement.AddSubGroup(recoveryPlans);

        recoveryPlans.AddCommand<RecoveryPlanGetCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanCreateCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanDeleteCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanFailoverCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanFinalizeCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanReprotectCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanValidateForFailoverCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanValidateForReprotectCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanValidateForOperationCommand>(serviceProvider);
        recoveryPlans.AddCommand<RecoveryPlanCheckReadinessCommand>(serviceProvider);

        // Create resource subgroup under recoveryplan
        var recoveryResources = new CommandGroup("resource", "Resilience recovery resource operations - Commands for listing, getting, and updating the resources (members) of a resilience recoveryplan.");
        recoveryPlans.AddSubGroup(recoveryResources);

        recoveryResources.AddCommand<RecoveryResourceGetCommand>(serviceProvider);
        recoveryResources.AddCommand<RecoveryPlanUpdateResourcesCommand>(serviceProvider);

        // Create recoveryjob subgroup
        var recoveryJobs = new CommandGroup("recoveryjob", "Resilience recovery job operations - Commands for listing and getting the recovery jobs of a resilience recoveryplan.");
        resilienceManagement.AddSubGroup(recoveryJobs);

        recoveryJobs.AddCommand<RecoveryJobGetCommand>(serviceProvider);
        recoveryJobs.AddCommand<RecoveryJobRetryCommand>(serviceProvider);
        recoveryJobs.AddCommand<RecoveryJobResumeCommand>(serviceProvider);

        // Create resource subgroup under recovery job
        var recoveryJobResources = new CommandGroup("resource", "Resilience recovery job resource operations - Commands for listing and getting the resources (targets) of a resilience recovery job.");
        recoveryJobs.AddSubGroup(recoveryJobResources);

        recoveryJobResources.AddCommand<RecoveryJobResourceGetCommand>(serviceProvider);

        // Create drill subgroup
        var drills = new CommandGroup("drill", "Resilience drill operations - Commands for creating, listing, getting, updating, starting, ending, deleting, validating, and checking resync readiness of resilience drills for an Azure service group.");
        resilienceManagement.AddSubGroup(drills);

        drills.AddCommand<DrillCreateCommand>(serviceProvider);
        drills.AddCommand<DrillGetCommand>(serviceProvider);
        drills.AddCommand<DrillStartCommand>(serviceProvider);
        drills.AddCommand<DrillEndCommand>(serviceProvider);
        drills.AddCommand<DrillUpdateCommand>(serviceProvider);
        drills.AddCommand<DrillDeleteCommand>(serviceProvider);
        drills.AddCommand<DrillCheckResyncReadinessCommand>(serviceProvider);
        drills.AddCommand<DrillValidateForExecutionCommand>(serviceProvider);

        // Create resource subgroup under drill
        var drillResources = new CommandGroup("resource", "Resilience drill resource operations - Commands for listing, getting, and adding or updating the resources (targets) of a resilience drill.");
        drills.AddSubGroup(drillResources);

        drillResources.AddCommand<DrillResourceGetCommand>(serviceProvider);
        drillResources.AddCommand<DrillAddOrUpdateResourcesCommand>(serviceProvider);

        // Create run subgroup under drill
        var drillRuns = new CommandGroup("run", "Resilience drill run operations - Commands for listing and getting the runs of a resilience drill, generating drill run reports, and getting report download URLs.");
        drills.AddSubGroup(drillRuns);

        drillRuns.AddCommand<DrillRunGetCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunAddNotesCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunFailoverCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunResumeCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunMarkCompleteCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunReprotectCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunGenerateReportCommand>(serviceProvider);
        drillRuns.AddCommand<DrillRunGetReportDownloadUrlCommand>(serviceProvider);

        // Create resource subgroup under drill run
        var drillRunResources = new CommandGroup("resource", "Resilience drill run resource operations - Commands for listing and getting the resources (targets) of a resilience drill run.");
        drillRuns.AddSubGroup(drillRunResources);

        drillRunResources.AddCommand<DrillRunResourceGetCommand>(serviceProvider);

        return resilienceManagement;
    }
}
