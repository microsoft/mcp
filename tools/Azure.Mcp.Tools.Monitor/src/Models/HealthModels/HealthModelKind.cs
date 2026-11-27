// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// The CloudHealth resource types a build reconciles. Each is named, in camelCase, like the manifest section that
/// carries it and like the kind of an item in the result. The order is the order objects are created in.
/// </summary>
internal enum HealthModelKind
{
    HealthModel,
    AuthenticationSettings,
    SignalDefinitions,
    Entities,
    DiscoveryRules,
    Relationships,
}
