// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager.CloudHealth;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class SdkModelSchemaTests
{
    [Theory]
    [InlineData(typeof(HealthModelEntityData), """{"properties":{"DisplayName":"X","healthState":"Healthy","canvasPosition":{}}}""", "properties.DisplayName", "properties.canvasPosition.x,properties.canvasPosition.y")]
    [InlineData(typeof(HealthModelEntityData), """{"name":"web","properties":{"displayName":"Web","icon":null,"purpose":null}}""", "properties.purpose", "")]
    [InlineData(typeof(HealthModelEntityData), """{"id":"/subscriptions/s/resourceGroups/rg/providers/Microsoft.CloudHealth/healthmodels/hm/entities/web","name":"web","type":"Microsoft.CloudHealth/healthmodels/entities","systemData":{"createdBy":"u","createdAt":"2026-10-27T22:26:24Z"},"properties":{"provisioningState":"Succeeded","displayName":"Web","healthState":"Unhealthy"}}""", "", "")]
    [InlineData(typeof(HealthModelRelationshipData), """{"properties":{"parentEntityName":"a"}}""", "", "properties.childEntityName")]
    [InlineData(typeof(HealthModelSignalDefinitionData), """{"properties":{"queryText":"up"}}""", "properties.queryText", "properties.evaluationRules,properties.signalKind")]
    [InlineData(typeof(HealthModelData), """{"tags":{"Env":"a"}}""", "", "location")]
    public void Read_FindsUnknownAndMissingPaths(Type type, string json, string unknown, string missing)
    {
        var foundUnknown = SdkModelSchema.UnknownPaths(type, BinaryData.FromString(json), HealthModelWire.Context);
        var (_, foundMissing) = SdkModelSchema.Read(type, BinaryData.FromString(json), HealthModelWire.Context);

        Assert.Equal((unknown, missing), (string.Join(',', foundUnknown), string.Join(',', foundMissing)));
    }
}
