// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.ResilienceManagement.Commands;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Runs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Xunit;

namespace Azure.Mcp.Tools.ResilienceManagement.Tests;

public sealed class ResilienceManagementJsonContextTests
{
    [Fact]
    public void Serialize_OmitsNullAndDefaultValues()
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

        Assert.Equal(["operationId", "operationName"], validate.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["message"], deleteResult.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["groupUniqueId", "description"], group.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["operationId", "drillRun"], accepted.RootElement.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void Serialize_WritesNonDefaultValues()
    {
        using var validate = JsonDocument.Parse(JsonSerializer.Serialize(
            new RecoveryPlanValidateForOperationResult("op", "Failover", true, null, null),
            ResilienceManagementJsonContext.Default.RecoveryPlanValidateForOperationResult));
        using var group = JsonDocument.Parse(JsonSerializer.Serialize(
            new RecoveryPlanGroupInfo("group", 2, "description"),
            ResilienceManagementJsonContext.Default.RecoveryPlanGroupInfo));

        Assert.True(validate.RootElement.GetProperty("isValid").GetBoolean());
        Assert.Equal(2, group.RootElement.GetProperty("orderId").GetInt32());
    }

    [Fact]
    public void Serialize_PreservesIncompleteCompletionFlags()
    {
        using var operation = JsonDocument.Parse(JsonSerializer.Serialize(
            new GoalAssignmentOperationResult("sg", "goal", null, "Running", false),
            ResilienceManagementJsonContext.Default.GoalAssignmentOperationResult));
        using var drill = JsonDocument.Parse(JsonSerializer.Serialize(
            new DrillAddOrUpdateResourcesResult("op", false),
            ResilienceManagementJsonContext.Default.DrillAddOrUpdateResourcesResult));
        using var deleted = JsonDocument.Parse(JsonSerializer.Serialize(
            new UsagePlanDeleteCommand.UsagePlanDeleteCommandResult(false, "plan"),
            ResilienceManagementJsonContext.Default.UsagePlanDeleteCommandResult));

        Assert.Equal(["serviceGroup", "goalAssignment", "status", "hasCompleted"], operation.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.False(operation.RootElement.GetProperty("hasCompleted").GetBoolean());
        Assert.False(drill.RootElement.GetProperty("hasCompleted").GetBoolean());
        Assert.False(deleted.RootElement.GetProperty("deleted").GetBoolean());
    }

    [Fact]
    public void Serialize_OmitsUndefinedJsonElements()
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
