// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>Runs one dependency stage at a time. The executor skips later stages after a stage fails.</summary>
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
                stage.ForEach(entry => failures[entry.Index] = $"The build skips this resource because the {waitedFor} fails.");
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
                            ? client.DeleteAsync(entry.Step.Kind, entry.Step.Name, token)
                            : client.PutAsync(entry.Step.Kind, entry.Step.Name, entry.Step.Body!, token));
                    }
                    catch (RequestFailedException ex) when (ex.Status is 401 or 403)
                    {
                        throw;
                    }
                    catch (Azure.Identity.AuthenticationFailedException)
                    {
                        throw;
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                    {
                        // A parallel stage can finish some writes before another resource fails.
                        failures[entry.Index] = Reason(ex);
                    }
                });
            waitedFor = stage.Any(entry => failures[entry.Index] is not null) ? name : null;
        }

        return new(
            [.. steps.Where((_, index) => failures[index] is null).Select(step => new HealthModelBuildSuccess(HealthModelBuildManifest.Section(step.Kind), step.Name, step.Action))],
            [.. steps.Select((step, index) => (step, index)).Where(entry => failures[entry.index] is not null).Select(entry => new HealthModelBuildError(HealthModelBuildManifest.Section(entry.step.Kind), entry.step.Name, failures[entry.index]!))]);
    }

    private static IEnumerable<(string Name, List<(HealthModelBuildStep Step, int Index)> Steps)> Stages(IReadOnlyList<HealthModelBuildStep> steps)
    {
        var entries = steps.Select((step, index) => (Step: step, Index: index)).ToList();
        foreach (var kind in entries.Where(entry => entry.Step.Action is HealthModelBuildAction.Created or HealthModelBuildAction.Updated).GroupBy(entry => entry.Step.Kind).OrderBy(group => group.Key))
        {
            yield return ($"write of {HealthModelBuildManifest.Section(kind.Key)}", [.. kind]);
        }

        foreach (var kind in entries.Where(entry => entry.Step.Action == HealthModelBuildAction.Deleted).GroupBy(entry => entry.Step.Kind).OrderByDescending(group => group.Key))
        {
            yield return ($"delete of {HealthModelBuildManifest.Section(kind.Key)}", [.. kind]);
        }
    }

    // Preserve API field details because the SDK message also contains transport headers.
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
