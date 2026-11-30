// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildError(
    [property: Description("The resource's manifest section.")]
    string Kind,
    [property: Description("The name of the resource.")]
    string Name,
    [property: Description("The CloudHealth API's message when it refused the resource. If the build did not try the resource, this message identifies the dependency that blocked it.")]
    string Message);
