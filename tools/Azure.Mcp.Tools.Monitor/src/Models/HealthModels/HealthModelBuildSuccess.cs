// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildSuccess(
    [property: Description("'Kind' identifies the manifest section that contains the resource type. The possible values are authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules.")]
    string Kind,
    [property: Description("'Name' contains the resource name.")]
    string Name,
    HealthModelBuildAction Action);
