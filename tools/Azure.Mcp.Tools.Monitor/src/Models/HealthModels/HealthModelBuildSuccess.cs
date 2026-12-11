// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildSuccess(
    HealthModelResourceType Kind,
    [property: Description("'Name' contains the resource name.")]
    string Name,
    HealthModelBuildAction Action);
