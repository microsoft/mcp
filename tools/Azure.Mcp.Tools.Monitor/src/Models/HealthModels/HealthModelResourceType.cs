// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>Identifies the CloudHealth resource types. The order of the enum is the write order. Deletes use the opposite order.</summary>
[Description("Identifies the health model or manifest section.")]
[JsonConverter(typeof(JsonStringEnumConverter<HealthModelResourceType>))]
public enum HealthModelResourceType
{
    [JsonStringEnumMemberName("model")]
    HealthModel,

    [JsonStringEnumMemberName("authenticationSettings")]
    AuthenticationSettings,

    [JsonStringEnumMemberName("signalDefinitions")]
    SignalDefinitions,

    [JsonStringEnumMemberName("entities")]
    Entities,

    [JsonStringEnumMemberName("discoveryRules")]
    DiscoveryRules,

    [JsonStringEnumMemberName("relationships")]
    Relationships,
}
