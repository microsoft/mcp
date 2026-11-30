// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildSuccess(
    [property: Description("The resource's manifest section. Possible values are healthModel, authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules.")]
    string Kind,
    [property: Description("The name of the resource.")]
    string Name,
    HealthModelBuildAction Action);
