// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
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
using Azure.Mcp.Tools.ResilienceManagement.Models;

namespace Azure.Mcp.Tools.ResilienceManagement.Commands;

[JsonSerializable(typeof(DrillAddOrUpdateResourcesCommand.DrillAddOrUpdateResourcesCommandResult))]
[JsonSerializable(typeof(DrillAddOrUpdateResourcesResult))]
[JsonSerializable(typeof(DrillCheckResyncReadinessCommand.DrillCheckResyncReadinessCommandResult))]
[JsonSerializable(typeof(DrillCreateCommand.DrillCreateCommandResult))]
[JsonSerializable(typeof(DrillDeleteCommand.DrillDeleteCommandResult))]
[JsonSerializable(typeof(DrillEndCommand.DrillEndCommandResult))]
[JsonSerializable(typeof(DrillGetCommand.DrillGetCommandResult))]
[JsonSerializable(typeof(DrillInfo))]
[JsonSerializable(typeof(DrillResourceGetCommand.DrillResourceGetCommandResult))]
[JsonSerializable(typeof(DrillResourceInfo))]
[JsonSerializable(typeof(DrillResyncReadinessResult))]
[JsonSerializable(typeof(DrillRunAddNotesCommand.DrillRunAddNotesCommandResult))]
[JsonSerializable(typeof(DrillRunFailoverCommand.DrillRunFailoverCommandResult))]
[JsonSerializable(typeof(DrillRunGenerateReportCommand.DrillRunGenerateReportCommandResult))]
[JsonSerializable(typeof(DrillRunGenerateReportResult))]
[JsonSerializable(typeof(DrillRunGetCommand.DrillRunGetCommandResult))]
[JsonSerializable(typeof(DrillRunGetReportDownloadUrlCommand.DrillRunGetReportDownloadUrlCommandResult))]
[JsonSerializable(typeof(DrillRunMarkCompleteCommand.DrillRunMarkCompleteCommandResult))]
[JsonSerializable(typeof(DrillRunMarkCompleteResult))]
[JsonSerializable(typeof(DrillRunReportDownloadInfo))]
[JsonSerializable(typeof(DrillRunReportErrorInfo))]
[JsonSerializable(typeof(DrillRunReportInfo))]
[JsonSerializable(typeof(DrillRunReportStageInfo))]
[JsonSerializable(typeof(DrillRunReprotectCommand.DrillRunReprotectCommandResult))]
[JsonSerializable(typeof(DrillRunResourceGetCommand.DrillRunResourceGetCommandResult))]
[JsonSerializable(typeof(DrillRunResumeCommand.DrillRunResumeCommandResult))]
[JsonSerializable(typeof(DrillStartCommand.DrillStartCommandResult))]
[JsonSerializable(typeof(DrillUpdateCommand.DrillUpdateCommandResult))]
[JsonSerializable(typeof(DrillValidateForExecutionCommand.DrillValidateForExecutionCommandResult))]
[JsonSerializable(typeof(DrillValidateForExecutionResult))]
[JsonSerializable(typeof(GoalAssignmentCreateCommand.GoalAssignmentCreateCommandResult))]
[JsonSerializable(typeof(GoalAssignmentDeleteCommand.GoalAssignmentDeleteCommandResult))]
[JsonSerializable(typeof(GoalAssignmentGetCommand.GoalAssignmentGetCommandResult))]
[JsonSerializable(typeof(GoalAssignmentInfo))]
[JsonSerializable(typeof(GoalAssignmentInfoProperties))]
[JsonSerializable(typeof(GoalAssignmentInfoSystemData))]
[JsonSerializable(typeof(GoalAssignmentOperationResult))]
[JsonSerializable(typeof(GoalAssignmentRecommendCapacityCommand.GoalAssignmentRecommendCapacityCommandResult))]
[JsonSerializable(typeof(GoalAssignmentRefreshResourcesCommand.GoalAssignmentRefreshResourcesCommandResult))]
[JsonSerializable(typeof(GoalAssignmentUpdateCommand.GoalAssignmentUpdateCommandResult))]
[JsonSerializable(typeof(GoalAssignmentUpdateResourcesCommand.GoalAssignmentUpdateResourcesCommandResult))]
[JsonSerializable(typeof(GoalResourceConfirmationInfo))]
[JsonSerializable(typeof(GoalResourceGetCommand.GoalResourceGetCommandResult))]
[JsonSerializable(typeof(GoalResourceInfo))]
[JsonSerializable(typeof(GoalResourceInfoProperties))]
[JsonSerializable(typeof(GoalResourceInfoSystemData))]
[JsonSerializable(typeof(GoalResourceResiliencyInfo))]
[JsonSerializable(typeof(GoalServiceLevelTargetInfo))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(RecoveryJobGetCommand.RecoveryJobGetCommandResult))]
[JsonSerializable(typeof(RecoveryJobResourceGetCommand.RecoveryJobResourceGetCommandResult))]
[JsonSerializable(typeof(RecoveryJobResumeResult))]
[JsonSerializable(typeof(RecoveryJobRetryResult))]
[JsonSerializable(typeof(RecoveryPlanCreateCommand.RecoveryPlanCreateCommandResult))]
[JsonSerializable(typeof(RecoveryPlanDeleteCommand.RecoveryPlanDeleteCommandResult))]
[JsonSerializable(typeof(RecoveryPlanFailoverQualification))]
[JsonSerializable(typeof(RecoveryPlanFailoverResult))]
[JsonSerializable(typeof(RecoveryPlanFinalizeResult))]
[JsonSerializable(typeof(RecoveryPlanGetCommand.RecoveryPlanGetCommandResult))]
[JsonSerializable(typeof(RecoveryPlanGroupInfo))]
[JsonSerializable(typeof(RecoveryPlanIdentityInfo))]
[JsonSerializable(typeof(RecoveryPlanInfo))]
[JsonSerializable(typeof(RecoveryPlanReadinessError))]
[JsonSerializable(typeof(RecoveryPlanReadinessFailedResource))]
[JsonSerializable(typeof(RecoveryPlanReadinessFailedTask))]
[JsonSerializable(typeof(RecoveryPlanReadinessResult))]
[JsonSerializable(typeof(RecoveryPlanReprotectResult))]
[JsonSerializable(typeof(RecoveryPlanUpdateResourcesCommand.RecoveryPlanUpdateResourcesCommandResult))]
[JsonSerializable(typeof(RecoveryPlanUpdateResourcesError))]
[JsonSerializable(typeof(RecoveryPlanUpdateResourcesFailedResource))]
[JsonSerializable(typeof(RecoveryPlanUpdateResourcesResult))]
[JsonSerializable(typeof(RecoveryPlanValidateForFailoverResult))]
[JsonSerializable(typeof(RecoveryPlanValidateForOperationResult))]
[JsonSerializable(typeof(RecoveryPlanValidateForReprotectResult))]
[JsonSerializable(typeof(RecoveryResourceGetCommand.RecoveryResourceGetCommandResult))]
[JsonSerializable(typeof(ResourceSummary))]
[JsonSerializable(typeof(UsagePlanCreateCommand.UsagePlanCreateCommandResult))]
[JsonSerializable(typeof(UsagePlanDeleteCommand.UsagePlanDeleteCommandResult))]
[JsonSerializable(typeof(UsagePlanEnrollmentCreateCommand.UsagePlanEnrollmentCreateCommandResult))]
[JsonSerializable(typeof(UsagePlanEnrollmentDeleteCommand.UsagePlanEnrollmentDeleteCommandResult))]
[JsonSerializable(typeof(UsagePlanEnrollmentGetCommand.UsagePlanEnrollmentGetCommandResult))]
[JsonSerializable(typeof(UsagePlanEnrollmentInfo))]
[JsonSerializable(typeof(UsagePlanEnrollmentInfoErrorDetails))]
[JsonSerializable(typeof(UsagePlanEnrollmentInfoProperties))]
[JsonSerializable(typeof(UsagePlanEnrollmentInfoSystemData))]
[JsonSerializable(typeof(UsagePlanGetCommand.UsagePlanGetCommandResult))]
[JsonSerializable(typeof(UsagePlanInfo))]
[JsonSerializable(typeof(UsagePlanInfoProperties))]
[JsonSerializable(typeof(UsagePlanInfoSystemData))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class ResilienceManagementJsonContext : JsonSerializerContext
{
}
