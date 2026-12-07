// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.ResilienceManagement.Commands;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Runs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Goals.Assignments;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans.Enrollments;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Xunit;

namespace Azure.Mcp.Tools.ResilienceManagement.Tests;

public sealed class ResilienceManagementJsonContextTests
{
    [Fact]
    public void Serialize_WritesFalseAndZeroValues()
    {
        using var validate = JsonDocument.Parse(JsonSerializer.Serialize(
            new RecoveryPlanValidateForOperationResult("op", "Failover", false, null, null),
            ResilienceManagementJsonContext.Default.RecoveryPlanValidateForOperationResult));
        using var deleteResult = JsonDocument.Parse(JsonSerializer.Serialize(
            new DrillDeleteCommand.DrillDeleteCommandResult("message", false),
            ResilienceManagementJsonContext.Default.DrillDeleteCommandResult));
        using var group = JsonDocument.Parse(JsonSerializer.Serialize(
            new RecoveryPlanGroupInfo("group", 0, "description"),
            ResilienceManagementJsonContext.Default.RecoveryPlanGroupInfo));
        using var accepted = JsonDocument.Parse(JsonSerializer.Serialize(
            new DrillRunFailoverCommand.DrillRunFailoverCommandResult("op", "run", false),
            ResilienceManagementJsonContext.Default.DrillRunFailoverCommandResult));

        Assert.Equal(["operationId", "operationName", "isValid"], validate.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.False(validate.RootElement.GetProperty("isValid").GetBoolean());
        Assert.False(deleteResult.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(0, group.RootElement.GetProperty("orderId").GetInt32());
        Assert.False(accepted.RootElement.GetProperty("accepted").GetBoolean());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Serialize_PreservesCompletionAndDeletionFlags(bool value)
    {
        var completionResults = new[]
        {
            JsonSerializer.SerializeToElement(new GoalAssignmentOperationResult("sg", "goal", null, "Running", value),
                ResilienceManagementJsonContext.Default.GoalAssignmentOperationResult),
            JsonSerializer.SerializeToElement(new DrillAddOrUpdateResourcesResult("op", value),
                ResilienceManagementJsonContext.Default.DrillAddOrUpdateResourcesResult),
            JsonSerializer.SerializeToElement(new DrillResyncReadinessResult("op", value),
                ResilienceManagementJsonContext.Default.DrillResyncReadinessResult),
            JsonSerializer.SerializeToElement(new DrillRunGenerateReportResult("op", value, null),
                ResilienceManagementJsonContext.Default.DrillRunGenerateReportResult),
            JsonSerializer.SerializeToElement(new DrillRunMarkCompleteResult("op", value),
                ResilienceManagementJsonContext.Default.DrillRunMarkCompleteResult),
            JsonSerializer.SerializeToElement(new DrillValidateForExecutionResult("op", value),
                ResilienceManagementJsonContext.Default.DrillValidateForExecutionResult)
        };
        var deleteResults = new[]
        {
            JsonSerializer.SerializeToElement(new GoalAssignmentDeleteCommand.GoalAssignmentDeleteCommandResult("sg", "goal", value),
                ResilienceManagementJsonContext.Default.GoalAssignmentDeleteCommandResult),
            JsonSerializer.SerializeToElement(new RecoveryPlanDeleteCommand.RecoveryPlanDeleteCommandResult(value, "plan"),
                ResilienceManagementJsonContext.Default.RecoveryPlanDeleteCommandResult),
            JsonSerializer.SerializeToElement(new UsagePlanDeleteCommand.UsagePlanDeleteCommandResult(value, "plan"),
                ResilienceManagementJsonContext.Default.UsagePlanDeleteCommandResult),
            JsonSerializer.SerializeToElement(new UsagePlanEnrollmentDeleteCommand.UsagePlanEnrollmentDeleteCommandResult(value, "plan", "enrollment"),
                ResilienceManagementJsonContext.Default.UsagePlanEnrollmentDeleteCommandResult)
        };

        Assert.Equal(["serviceGroup", "goalAssignment", "status", "hasCompleted"], completionResults[0].EnumerateObject().Select(p => p.Name));
        Assert.All(completionResults, result => Assert.Equal(value, result.GetProperty("hasCompleted").GetBoolean()));
        Assert.All(deleteResults, result => Assert.Equal(value, result.GetProperty("deleted").GetBoolean()));
    }

    [Fact]
    public void Serialize_OmitsMissingJsonElements()
    {
        using var drill = JsonDocument.Parse(JsonSerializer.Serialize(
            new DrillInfo("id", "drill"),
            ResilienceManagementJsonContext.Default.DrillInfo));
        using var list = JsonDocument.Parse(JsonSerializer.Serialize(
            new RecoveryJobGetCommand.RecoveryJobGetCommandResult([]),
            ResilienceManagementJsonContext.Default.RecoveryJobGetCommandResult));

        Assert.Equal(["id", "name"], drill.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["recoveryJobs"], list.RootElement.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseProperties()
    {
        var properties = ResilienceManagementJsonContext.Default.RecoveryPlanValidateForOperationResult
            .GetJsonSchemaAsNode()["properties"]!.AsObject();

        Assert.Equal(
            ["operationId", "operationName", "isValid", "errorCode", "errorMessage"],
            properties.Select(p => p.Key));
        Assert.Equal("boolean", properties["isValid"]!["type"]!.GetValue<string>());
    }
}
