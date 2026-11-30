// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// The CloudHealth resource types a build writes. Each is named, in camelCase, like the manifest section that carries it and like
/// the kind in the result. The order is the order resources are written in, and the reverse of the order they are deleted in.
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
