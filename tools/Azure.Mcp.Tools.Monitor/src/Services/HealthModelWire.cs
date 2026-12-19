// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager.CloudHealth;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Connects each CloudHealth resource type to its SDK data model and to the SDK serialization context.</summary>
internal static class HealthModelWire
{
    internal static ModelReaderWriterContext Context => AzureResourceManagerCloudHealthContext.Default;

    internal static object Read(HealthModelResourceType type, BinaryData body, ModelReaderWriterOptions? options = null) =>
        ModelReaderWriter.Read(body, DataType(type), options ?? SdkModelSchema.Wire, Context)!;

    internal static JsonDocument Write(object data, ModelReaderWriterOptions? options = null) =>
        SdkModelSchema.Write(data, options ?? SdkModelSchema.Wire, Context);

    internal static Type DataType(HealthModelResourceType type) => type switch
    {
        HealthModelResourceType.HealthModel => typeof(HealthModelData),
        HealthModelResourceType.AuthenticationSettings => typeof(HealthModelAuthenticationSettingData),
        HealthModelResourceType.SignalDefinitions => typeof(HealthModelSignalDefinitionData),
        HealthModelResourceType.Entities => typeof(HealthModelEntityData),
        HealthModelResourceType.DiscoveryRules => typeof(HealthModelDiscoveryRuleData),
        HealthModelResourceType.Relationships => typeof(HealthModelRelationshipData),
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
