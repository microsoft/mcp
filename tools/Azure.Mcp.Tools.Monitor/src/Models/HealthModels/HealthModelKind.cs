// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>Identifies resource kinds. The enum order defines the write order and the reverse delete order.</summary>
internal enum HealthModelKind
{
    HealthModel,
    AuthenticationSettings,
    SignalDefinitions,
    Entities,
    DiscoveryRules,
    Relationships,
}
