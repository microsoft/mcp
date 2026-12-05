// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager.CloudHealth;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Uses SDK serialization to select writable fields. The build does not maintain property lists.</summary>
internal static class HealthModelWire
{
    private static readonly ModelReaderWriterOptions s_wire = new("W");

    /// <summary>
    /// Returns the object that the SDK sends, including only writable fields. The method uses null when a required field is absent.
    /// It throws when a field has a type that the API does not allow.
    /// </summary>
    internal static JsonObject Writable(HealthModelKind kind, JsonObject body) => kind switch
    {
        HealthModelKind.HealthModel => Writable<HealthModelData>(body),
        HealthModelKind.AuthenticationSettings => Writable<HealthModelAuthenticationSettingData>(body),
        HealthModelKind.SignalDefinitions => Writable<HealthModelSignalDefinitionData>(body),
        HealthModelKind.Entities => Writable<HealthModelEntityData>(body),
        HealthModelKind.DiscoveryRules => Writable<HealthModelDiscoveryRuleData>(body),
        HealthModelKind.Relationships => Writable<HealthModelRelationshipData>(body),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    internal static T Read<T>(JsonObject body) where T : class, IPersistableModel<T> =>
        ModelReaderWriter.Read<T>(BinaryData.FromString(body.ToJsonString()), ModelReaderWriterOptions.Json, AzureResourceManagerCloudHealthContext.Default)!;

    internal static JsonObject Json<T>(T data) where T : class, IPersistableModel<T> => Write(data, ModelReaderWriterOptions.Json);

    private static JsonObject Writable<T>(JsonObject body) where T : class, IPersistableModel<T> => Write(Read<T>(body), s_wire);

    private static JsonObject Write<T>(T data, ModelReaderWriterOptions options) where T : class, IPersistableModel<T> =>
        JsonNode.Parse(ModelReaderWriter.Write(data, options, AzureResourceManagerCloudHealthContext.Default).ToString())!.AsObject();
}
