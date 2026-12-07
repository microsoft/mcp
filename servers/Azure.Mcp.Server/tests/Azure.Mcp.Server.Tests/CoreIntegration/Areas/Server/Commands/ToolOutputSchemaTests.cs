// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.AppConfig.Commands.KeyValue;
using Azure.Mcp.Tools.AppConfig.Commands.KeyValue.Lock;
using Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands;

public class ToolOutputSchemaTests()
{
    [Fact]
    public void CreateOutputSchema_KeyValueSetWithoutLabel_MatchesSerializedPayload()
    {
        AssertOmittedLabelConforms(
            new KeyValueSetCommand.KeyValueSetCommandResult("mykey", "value", null),
            OutputSchemaTestJsonContext.Default.KeyValueSetCommandResult);
    }

    [Fact]
    public void CreateOutputSchema_KeyValueDeleteWithoutLabel_MatchesSerializedPayload()
    {
        AssertOmittedLabelConforms(
            new KeyValueDeleteCommand.KeyValueDeleteCommandResult("mykey", null, true, "Deleted."),
            OutputSchemaTestJsonContext.Default.KeyValueDeleteCommandResult);
    }

    [Fact]
    public void CreateOutputSchema_KeyValueLockSetWithoutLabel_MatchesSerializedPayload()
    {
        AssertOmittedLabelConforms(
            new KeyValueLockSetCommand.KeyValueLockSetCommandResult("mykey", null, true),
            OutputSchemaTestJsonContext.Default.KeyValueLockSetCommandResult);
    }

    [Fact]
    public void CreateOutputSchema_PerPropertyNever_OverridesDefaultIgnoreCondition()
    {
        var result = new RecoveryPlanDeleteCommand.RecoveryPlanDeleteCommandResult(false, "plan");
        var typeInfo = DefaultIgnoreJsonContext.Default.RecoveryPlanDeleteCommandResult;
        var schema = OptionSchemaGenerator.CreateOutputSchema(typeInfo);
        var payload = JsonSerializer.SerializeToElement(result, typeInfo);

        Assert.False(payload.GetProperty("deleted").GetBoolean());
        var required = Assert.IsType<JsonArray>(schema["required"]);
        Assert.Contains(required, property => (string?)property == "deleted");
        AssertRequiredPropertiesArePresent(schema, payload);
    }

    private static void AssertOmittedLabelConforms<T>(T result, JsonTypeInfo<T> typeInfo)
    {
        var schema = OptionSchemaGenerator.CreateOutputSchema(typeInfo);
        var payload = JsonSerializer.SerializeToElement(result, typeInfo);

        Assert.False(payload.TryGetProperty("label", out _));
        AssertRequiredPropertiesArePresent(schema, payload);
    }

    private static void AssertRequiredPropertiesArePresent(JsonObject schema, JsonElement payload)
    {
        if (schema["required"] is not JsonArray required)
        {
            return;
        }

        foreach (var requiredProperty in required)
        {
            var propertyName = Assert.IsAssignableFrom<JsonValue>(requiredProperty).GetValue<string>();
            Assert.True(
                payload.TryGetProperty(propertyName, out _),
                $"Serialized payload omitted required output property '{propertyName}'.");
        }
    }
}
