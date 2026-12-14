// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.ResilienceManagement.Commands;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Drills.Runs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Goals.Assignments;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans;
using Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans.Enrollments;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.ResilienceManagement.Tests;

public sealed class ResilienceManagementJsonContextTests
{
    [Fact]
    public void Serialize_PreservesResourceContractsThroughResponseResult()
    {
        var context = ResilienceManagementJsonContext.Default;
        using var providerData = JsonDocument.Parse("""{"providerValue":false}""");
        var element = providerData.RootElement;
        var tags = new Dictionary<string, string> { ["key"] = "value" };
        (object Value, JsonTypeInfo TypeInfo, string Expected)[] cases =
        [
            (new DrillInfo("id", "drill", "kind", "location", tags, element, element, element), context.DrillInfo,
                """{"id":"id","name":"drill","type":"kind","location":"location","tags":{"key":"value"},"properties":{"providerValue":false},"systemData":{"providerValue":false},"identity":{"providerValue":false}}"""),
            (new DrillResourceInfo("id", "resource", "kind", "location", tags, element, element), context.DrillResourceInfo,
                """{"id":"id","name":"resource","type":"kind","location":"location","tags":{"key":"value"},"properties":{"providerValue":false},"systemData":{"providerValue":false}}"""),
            (new GoalAssignmentInfo("id", "goal",
                new("Succeeded", false, [new("sli")], element),
                new("created", "creator", "User", "modified", "modifier", "User")), context.GoalAssignmentInfo,
                """{"id":"id","name":"goal","properties":{"provisioningState":"Succeeded","requireZonalResiliency":false,"serviceLevelResources":[{"serviceLevelIndicatorResourceId":"sli"}],"errorDetails":{"providerValue":false}},"systemData":{"createdAt":"created","createdBy":"creator","createdByType":"User","lastModifiedAt":"modified","lastModifiedBy":"modifier","lastModifiedByType":"User"}}"""),
            (new GoalResourceInfo("id", "resource",
                new("Succeeded", "armId", new("Included", null, null, [])),
                new("created", "creator", "User", "modified", "modifier", "User")), context.GoalResourceInfo,
                """{"id":"id","name":"resource","properties":{"provisioningState":"Succeeded","resourceArmId":"armId","zonalResiliency":{"goalParticipation":"Included","userConfirmation":[]}},"systemData":{"createdAt":"created","createdBy":"creator","createdByType":"User","lastModifiedAt":"modified","lastModifiedBy":"modifier","lastModifiedByType":"User"}}"""),
            (new RecoveryPlanInfo("id", "plan", "kind", "description", "Succeeded", "Ready",
                new("UserAssigned", ["identity"]), new("group", 0, "group description"), []), context.RecoveryPlanInfo,
                """{"id":"id","name":"plan","planType":"kind","planDescription":"description","provisioningState":"Succeeded","planState":"Ready","identity":{"type":"UserAssigned","userAssignedIdentityResourceIds":["identity"]},"defaultGroup":{"groupUniqueId":"group","orderId":0,"description":"group description"},"additionalGroups":[]}"""),
            (new RecoveryPlanUpdateResourcesResult([new("resource", "unique", "armId", new("code", "message")), new("other", "otherUnique", null, null)]),
                context.RecoveryPlanUpdateResourcesResult,
                """{"failedResources":[{"recoveryResourceId":"resource","recoveryResourceUniqueId":"unique","azureResourceId":"armId","error":{"code":"code","message":"message"}},{"recoveryResourceId":"other","recoveryResourceUniqueId":"otherUnique"}]}"""),
            (new ResourceSummary("id", "resource"), context.ResourceSummary,
                """{"id":"id","name":"resource"}"""),
            (new UsagePlanEnrollmentInfo("id", "enrollment",
                new("group", "Succeeded", new("code", "message")),
                new("created", "creator", "User", "modified", "modifier", "User")), context.UsagePlanEnrollmentInfo,
                """{"id":"id","name":"enrollment","properties":{"serviceGroupId":"group","provisioningState":"Succeeded","errorDetails":{"code":"code","message":"message"}},"systemData":{"createdAt":"created","createdBy":"creator","createdByType":"User","lastModifiedAt":"modified","lastModifiedBy":"modifier","lastModifiedByType":"User"}}"""),
            (new UsagePlanInfo("id", "plan", "kind", "location", tags,
                new("kind", "Succeeded"), new("created", "creator", "modified", "modifier")), context.UsagePlanInfo,
                """{"id":"id","name":"plan","resourceType":"kind","location":"location","tags":{"key":"value"},"properties":{"planType":"kind","provisioningState":"Succeeded"},"systemData":{"createdAt":"created","createdBy":"creator","lastModifiedAt":"modified","lastModifiedBy":"modifier"}}""")
        ];

        foreach (var (value, typeInfo, expected) in cases)
        {
            using var expectedJson = JsonDocument.Parse(expected);
            using var actual = JsonDocument.Parse(JsonSerializer.Serialize(new ResponseResult(value, typeInfo)));
            Assert.True(JsonElement.DeepEquals(expectedJson.RootElement, actual.RootElement), actual.RootElement.GetRawText());

            var restored = JsonSerializer.Deserialize(expected, typeInfo);
            using var roundTrip = JsonDocument.Parse(JsonSerializer.Serialize(restored, typeInfo));
            Assert.True(JsonElement.DeepEquals(expectedJson.RootElement, roundTrip.RootElement), roundTrip.RootElement.GetRawText());
        }
    }

    [Fact]
    public void Serialize_ResponseResultPreservesFalseDespiteOuterDefaultOmission()
    {
        var context = ResilienceManagementJsonContext.Default;
        (object Value, JsonTypeInfo TypeInfo, string Property)[] cases =
        [
            (new DrillAddOrUpdateResourcesResult("op", false), context.DrillAddOrUpdateResourcesResult, "hasCompleted"),
            (new DrillResyncReadinessResult("op", false), context.DrillResyncReadinessResult, "hasCompleted"),
            (new DrillRunGenerateReportResult("op", false, null), context.DrillRunGenerateReportResult, "hasCompleted"),
            (new DrillRunMarkCompleteResult("op", false), context.DrillRunMarkCompleteResult, "hasCompleted"),
            (new DrillValidateForExecutionResult("op", false), context.DrillValidateForExecutionResult, "hasCompleted"),
            (new GoalAssignmentOperationResult("group", "goal", null, "Running", false), context.GoalAssignmentOperationResult, "hasCompleted"),
            (new GoalAssignmentDeleteCommand.GoalAssignmentDeleteCommandResult("group", "goal", false), context.GoalAssignmentDeleteCommandResult, "deleted"),
            (new RecoveryPlanDeleteCommand.RecoveryPlanDeleteCommandResult(false, "plan"), context.RecoveryPlanDeleteCommandResult, "deleted"),
            (new UsagePlanDeleteCommand.UsagePlanDeleteCommandResult(false, "plan"), context.UsagePlanDeleteCommandResult, "deleted"),
            (new UsagePlanEnrollmentDeleteCommand.UsagePlanEnrollmentDeleteCommandResult(false, "plan", "enrollment"), context.UsagePlanEnrollmentDeleteCommandResult, "deleted")
        ];
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

        foreach (var (value, typeInfo, property) in cases)
        {
            using var actual = JsonDocument.Parse(JsonSerializer.Serialize(new ResponseResult(value, typeInfo), options));
            Assert.False(actual.RootElement.GetProperty(property).GetBoolean());
        }
    }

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
