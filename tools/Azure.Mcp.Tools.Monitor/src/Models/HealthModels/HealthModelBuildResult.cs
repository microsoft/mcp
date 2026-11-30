// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

public sealed record HealthModelBuildResult(
    [property: Description("The resources that were created, updated, deleted, or left unchanged.")]
    List<HealthModelBuildSuccess> Succeeded,
    [property: Description("The resources that the CloudHealth API refused or that the build did not try.")]
    List<HealthModelBuildError> Errors);
