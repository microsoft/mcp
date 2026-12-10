// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Runs the stages one at a time. A stage contains the writes or the deletes of one resource type, and it runs them in parallel.
/// When a stage fails, the executor does not start the later stages.
/// </summary>
internal static class HealthModelBuildExecutor
{
    private const int MaxDetails = 3;

    internal static async Task<HealthModelBuildResult> RunAsync(IReadOnlyList<HealthModelBuildStep> steps, IHealthModelBuildClient client, int maxParallel, CancellationToken cancellationToken)
    {
        var failures = new string?[steps.Count];
        string? waitedFor = null;
        foreach (var (name, stage) in Stages(steps))
        {
            if (waitedFor is not null)
            {
                stage.ForEach(entry => failures[entry.Index] = $"The build does not try this resource, because the {waitedFor} fails.");
                continue;
            }

            await Parallel.ForEachAsync(
                stage,
                new ParallelOptions { MaxDegreeOfParallelism = maxParallel, CancellationToken = cancellationToken },
                async (entry, token) =>
                {
                    try
                    {
                        await (entry.Step.Action == HealthModelBuildAction.Deleted
                            ? client.DeleteAsync(entry.Step.Type, entry.Step.Name, token)
                            : client.PutAsync(entry.Step.Type, entry.Step.Name, entry.Step.Data!, token));
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                    {
                        // Other steps of the stage can finish before this step fails. Thus an authorization failure is also
                        // an error of one resource, and the result shows each resource that the build changes.
                        failures[entry.Index] = Reason(ex);
                    }
                });
            waitedFor = stage.Any(entry => failures[entry.Index] is not null) ? name : null;
        }

        return new(
            [.. steps.Where((_, index) => failures[index] is null).Select(step => new HealthModelBuildSuccess(HealthModelBuildManifest.Section(step.Type), step.Name, step.Action))],
            [.. steps.Select((step, index) => (step, index)).Where(entry => failures[entry.index] is not null).Select(entry => new HealthModelBuildError(HealthModelBuildManifest.Section(entry.step.Type), entry.step.Name, failures[entry.index]!))]);
    }

    private static IEnumerable<(string Name, List<(HealthModelBuildStep Step, int Index)> Steps)> Stages(IReadOnlyList<HealthModelBuildStep> steps)
    {
        var entries = steps.Select((step, index) => (Step: step, Index: index)).ToList();
        foreach (var type in entries.Where(entry => entry.Step.Action is HealthModelBuildAction.Created or HealthModelBuildAction.Updated).GroupBy(entry => entry.Step.Type).OrderBy(group => group.Key))
        {
            yield return ($"write of {HealthModelBuildManifest.Section(type.Key)}", [.. type]);
        }

        foreach (var type in entries.Where(entry => entry.Step.Action == HealthModelBuildAction.Deleted).GroupBy(entry => entry.Step.Type).OrderByDescending(group => group.Key))
        {
            yield return ($"delete of {HealthModelBuildManifest.Section(type.Key)}", [.. type]);
        }
    }

    // The first line of the SDK message is the API message. The other lines contain HTTP headers. The API puts field details in error.details.
    private static string Reason(Exception ex)
    {
        var sentence = ex.Message.Split('\n')[0].Trim();
        if (ex is not RequestFailedException failure)
        {
            return sentence;
        }

        try
        {
            var details = JsonNode.Parse((failure.GetRawResponse()?.Content ?? BinaryData.Empty).ToMemory().Span)?["error"]?["details"]?.AsArray()
                .Select(detail => detail?["message"]?.GetValue<string>()).OfType<string>().Take(MaxDetails);
            return $"HTTP {failure.Status} {failure.ErrorCode}: {sentence}{(details?.Any() == true ? $": {string.Join(' ', details)}" : string.Empty)}";
        }
        catch (Exception parse) when (parse is JsonException or InvalidOperationException)
        {
            return $"HTTP {failure.Status} {failure.ErrorCode}: {sentence}";
        }
    }
}
