// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Carries out a plan: its waves in order, the steps of a wave side by side. A step whose dependency failed or was skipped is
/// skipped, and only those: the rest of the plan goes on, so a rerun of the same plan finishes what failed. What a step does to the
/// service is the caller's function, so this holds no I/O.
/// </summary>
internal static class HealthModelBuildExecutor
{
    private const int MaxDetails = 3;
    /// <summary>
    /// The item of every step of the plan after it ran. <paramref name="write"/> makes one step's change and returns the object the
    /// service holds then, or null for a delete. A step that throws has failed, whatever it throws, so that the result always
    /// lists what was written before. After a step that is refused for lack of authorization, no further step starts: the same
    /// would happen to each. Cancellation by the caller ends the run.
    /// </summary>
    internal static async Task<List<HealthModelBuildItem>> RunAsync(
        IReadOnlyList<HealthModelBuildStep> plan,
        Func<HealthModelBuildStep, CancellationToken, Task<JsonObject?>> write,
        int maxParallel,
        CancellationToken cancellationToken)
    {
        var items = new HealthModelBuildItem?[plan.Count];
        var causes = new string?[plan.Count];
        string? refused = null;
        for (var index = 0; index < plan.Count; index++)
        {
            items[index] = plan[index].Executes ? null : plan[index].ToItem(plan[index].Body);
        }

        var waves = plan
            .Select((step, index) => (Step: step, Index: index))
            .Where(entry => entry.Step.Executes)
            .GroupBy(entry => entry.Step.Wave)
            .OrderBy(wave => wave.Key);
        foreach (var wave in waves)
        {
            await Parallel.ForEachAsync(
                wave,
                new ParallelOptions { MaxDegreeOfParallelism = maxParallel, CancellationToken = cancellationToken },
                async (entry, token) =>
                {
                    var (step, index) = entry;
                    if (refused is not null)
                    {
                        causes[index] = refused;
                        items[index] = Ended(step, HealthModelBuildAction.Skipped, $"{refused} was refused for lack of authorization, so nothing after it was tried.");
                        return;
                    }

                    if ((step.DependsOn ?? []).FirstOrDefault(dependency => causes[dependency] is not null, -1) is var blocked and >= 0)
                    {
                        causes[index] = causes[blocked];
                        items[index] = Ended(step, HealthModelBuildAction.Skipped, $"{causes[blocked]} failed, and this depends on it.");
                        return;
                    }

                    try
                    {
                        items[index] = step.ToItem(await write(step, token));
                    }
                    catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                    {
                        // Whatever went wrong with this step, the steps before it were written, and the result must say so.
                        causes[index] = step.Label;
                        if (ex is RequestFailedException { Status: 401 or 403 } or Azure.Identity.AuthenticationFailedException)
                        {
                            refused = step.Label;
                        }

                        items[index] = Ended(step, HealthModelBuildAction.Failed, $"{step.Action} failed: {Reason(ex)}");
                    }
                });
        }
        return [.. items.Select(item => item!)];
    }

    private static HealthModelBuildItem Ended(HealthModelBuildStep step, HealthModelBuildAction action, string error) =>
        (step with { Action = action, Body = null, Error = error }).ToItem();

    // The service's sentence, then the sentences of its details, which say what to fix: the SDK message wraps them in headers.
    private static string Reason(Exception ex)
    {
        var line = ex.Message.Split('\n')[0].Trim();
        if (ex is not RequestFailedException failure)
        {
            return line;
        }

        var sentences = new List<string> { line };
        try
        {
            using var document = JsonDocument.Parse(failure.GetRawResponse()?.Content.ToMemory() ?? ReadOnlyMemory<byte>.Empty);
            if (document.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
            {
                sentences.AddRange(details.EnumerateArray()
                    .Select(detail => detail.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String ? message.GetString() : null)
                    .OfType<string>()
                    .Take(MaxDetails));
            }
        }
        catch (JsonException)
        {
            // A body that is not JSON has no details to add.
        }
        return $"HTTP {failure.Status} {failure.ErrorCode}: {line}{(sentences.Count > 1 ? $": {string.Join(' ', sentences.Skip(1))}" : string.Empty)}";
    }
}
