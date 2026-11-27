// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// One object of a plan. <see cref="Body"/> is what the SDK sends for a Create or Update, and <see cref="Before"/> what the
/// SDK would send for the live object, which an Update replaces and a Delete removes. <see cref="DependsOn"/> holds the
/// positions in the plan of the steps that must succeed first, and <see cref="Wave"/> the round the step runs in: steps of one
/// wave depend on none of each other, and every wave runs after the waves its steps depend on.
/// </summary>
internal sealed record HealthModelBuildStep(
    HealthModelKind Kind,
    string Name,
    HealthModelBuildAction Action,
    JsonObject? Body = null,
    JsonObject? Before = null,
    IReadOnlyList<HealthModelBuildChange>? Changes = null,
    HealthModelBuildRisk Risk = HealthModelBuildRisk.Low,
    IReadOnlyList<int>? DependsOn = null,
    int Wave = 0,
    string? Error = null)
{
    /// <summary>Whether the step calls the service when the plan is applied.</summary>
    internal bool Executes => Action is HealthModelBuildAction.Create or HealthModelBuildAction.Update or HealthModelBuildAction.Delete;

    internal string Label => $"{HealthModelBuildManifest.Section(Kind)}/{Name}";

    /// <summary>The step as an item of the result, with <paramref name="resource"/> as its object, when there is one.</summary>
    internal HealthModelBuildItem ToItem(JsonObject? resource = null) =>
        new(
            HealthModelBuildManifest.Section(Kind),
            Action,
            [Name],
            Changes is { Count: > 0 } ? [.. Changes] : null,
            Risk > HealthModelBuildRisk.Low ? Risk : null,
            Error,
            HealthModelJson.ToElement(resource));
}
