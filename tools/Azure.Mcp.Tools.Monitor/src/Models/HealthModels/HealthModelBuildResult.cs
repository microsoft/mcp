// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildResult(
    [property: Description("This list contains the resources that the build creates, updates, deletes, or leaves unchanged.")]
    List<HealthModelBuildSuccess> Succeeded,
    [property: Description("This list contains the resources that the CloudHealth API rejects or that the build does not try.")]
    List<HealthModelBuildError> Errors);
