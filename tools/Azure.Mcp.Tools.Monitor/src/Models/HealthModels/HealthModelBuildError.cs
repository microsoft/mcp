// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildError(
    [property: Description("This value identifies the manifest section that contains the resource type.")]
    string Kind,
    [property: Description("This value contains the resource name.")]
    string Name,
    [property: Description("This value contains the CloudHealth API message when the API rejects the operation or the stage in the validation where the build command failed.")]
    string Message);
