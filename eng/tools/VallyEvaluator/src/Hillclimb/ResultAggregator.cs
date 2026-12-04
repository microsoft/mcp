// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Combines repeated trials into one verdict per stimulus and model. A stimulus passes by majority vote;
/// the median score is reported; any must-pass grader that fails in most trials fails the stimulus.
/// </summary>
internal static class ResultAggregator
{
    public static RunSummary Aggregate(ParsedResults results, IReadOnlyCollection<string> mustPassGraders)
    {
        var mustPass = new HashSet<string>(mustPassGraders, StringComparer.OrdinalIgnoreCase);
        var stimuli = results.Trials
            .GroupBy(t => (t.StimulusKey, t.Model))
            .OrderBy(g => g.Key.StimulusKey, StringComparer.Ordinal)
            .ThenBy(g => g.Key.Model, StringComparer.Ordinal)
            .Select(g => Summarize(g.Key.StimulusKey, g.Key.Model, [.. g], mustPass))
            .ToList();

        var passRate = stimuli.Count == 0 ? 0 : (double)stimuli.Count(s => s.Passed) / stimuli.Count;

        return new RunSummary(
            results.Trials.Count,
            results.Trials.Count(t => t.Status == "error"),
            passRate,
            stimuli,
            results.Errors);
    }

    private static StimulusSummary Summarize(string key, string? model, List<TrialResult> trials, HashSet<string> mustPass)
    {
        var graded = trials.Where(t => t.Status != "skipped").ToList();
        var passedTrials = graded.Count(t => t.Passed);
        var errored = graded.Count(t => t.Status == "error");
        var majority = graded.Count > 0 && passedTrials * 2 > graded.Count;

        var failedGraders = FailingInMajority(graded);
        // Must-pass entries match either the grader's display name or its type, because Vally names
        // unnamed graders after their configuration (for example "max-repeat max 2").
        var types = graded
            .SelectMany(t => t.Graders)
            .Where(g => g.Type != null)
            .GroupBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Type!, StringComparer.OrdinalIgnoreCase);
        var failedMustPass = failedGraders
            .Where(name => mustPass.Contains(name) || (types.TryGetValue(name, out var type) && mustPass.Contains(type)))
            .ToList();

        var passed = majority && failedMustPass.Count == 0;
        var flaky = passedTrials > 0 && passedTrials < graded.Count;

        return new StimulusSummary(
            key,
            model,
            graded.Count,
            passedTrials,
            errored,
            passed,
            flaky,
            Median(graded.Where(t => t.Score.HasValue).Select(t => t.Score!.Value)),
            failedGraders,
            failedMustPass);
    }

    private static List<string> FailingInMajority(List<TrialResult> trials)
    {
        if (trials.Count == 0)
        {
            return [];
        }

        return trials
            .SelectMany(t => t.Graders.Select(g => (g.Name, g.Passed)))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count(x => !x.Passed) * 2 > g.Count())
            .Select(g => g.Key)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
    }

    internal static double? Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0)
        {
            return null;
        }

        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }
}
