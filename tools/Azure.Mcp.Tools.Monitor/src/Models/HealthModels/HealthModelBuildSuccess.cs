// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildSuccess(
    [property: Description("This value identifies the manifest section that contains the resource type. The possible values are model, authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules.")]
    string Kind,
    [property: Description("This value contains the resource name.")]
    string Name,
    HealthModelBuildAction Action);
