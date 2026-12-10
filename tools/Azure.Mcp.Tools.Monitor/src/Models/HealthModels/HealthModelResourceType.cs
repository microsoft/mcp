// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>Identifies the CloudHealth resource types. The order of the enum is the write order. Deletes use the opposite order.</summary>
internal enum HealthModelResourceType
{
    HealthModel,
    AuthenticationSettings,
    SignalDefinitions,
    Entities,
    DiscoveryRules,
    Relationships,
}
