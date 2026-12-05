// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildError(
    [property: Description("This value identifies the manifest section that contains the resource type.")]
    string Kind,
    [property: Description("This value contains the resource name.")]
    string Name,
    [property: Description("This value contains the CloudHealth API message when the API rejects the resource. If the build does not try the resource, this value identifies the dependency that blocks it.")]
    string Message);
