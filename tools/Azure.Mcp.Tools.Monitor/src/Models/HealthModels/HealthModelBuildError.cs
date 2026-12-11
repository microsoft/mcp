// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildError(
    HealthModelResourceType Kind,
    [property: Description("This value contains the resource name.")]
    string Name,
    [property: Description("This value contains the CloudHealth API message when the API rejects the operation or the stage in the validation where the build command failed.")]
    string Message);
