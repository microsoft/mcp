// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Compares a candidate run with the baseline and decides what happens next. The runner, not the editing
/// agent, owns this decision.
/// </summary>
internal static class DecisionEngine
{
    public static DecisionResult Decide(DecisionInput input)
    {
        var comparisons = Compare(input.Baseline, input.Candidate);
        var reasons = new List<string>();
        var gates = input.Experiment.Gates;
        var heldOut = input.Split == HillclimbSplit.HeldOut;

        var decision = Evaluate();

        return new DecisionResult(
            input.Experiment.Id,
            input.Split,
            input.Iteration,
            decision,
            reasons,
            input.Baseline.PassRate,
            input.Candidate.PassRate,
            comparisons,
            input.PathCheck,
            input.Source);

        string Evaluate()
        {
            if (input.PathCheck is { HasViolations: true } pathCheck)
            {
                reasons.AddRange(pathCheck.FrozenViolations.Select(f => $"Edited frozen path: {f}"));
                reasons.AddRange(pathCheck.OutsideEditable.Select(f => $"Edited path outside editablePaths: {f}"));
                return HillclimbDecision.Reject;
            }

            if (input.BuildSucceeded == false)
            {
                reasons.Add("Build failed.");
                return HillclimbDecision.Reject;
            }

            if (input.TestsSucceeded == false)
            {
                reasons.Add("Unit tests failed.");
                return HillclimbDecision.Reject;
            }

            var incomplete = IncompleteEvidence(input.Baseline, "baseline").Concat(IncompleteEvidence(input.Candidate, "candidate")).ToList();
            var missing = comparisons.Where(c => c.Change == ComparisonChange.Missing).ToList();
            incomplete.AddRange(missing.Select(c => $"Stimulus '{c.StimulusKey}' ({c.Model ?? "default model"}) has no candidate result."));
            if (incomplete.Count > 0)
            {
                reasons.AddRange(incomplete);
                return HillclimbDecision.Blocked;
            }

            var regressions = comparisons.Where(c => c.Change == ComparisonChange.Regressed).ToList();
            if (regressions.Count > gates.MaxRegressions)
            {
                reasons.AddRange(regressions.Select(r => $"Regressed: '{r.StimulusKey}' ({r.Model ?? "default model"}) passed reliably at baseline and fails now."));
                return HillclimbDecision.Reject;
            }

            var improvements = comparisons.Count(c => c.Change == ComparisonChange.Improved);
            var gateMet = input.Candidate.PassRate >= gates.MinPassRate;

            if (gateMet)
            {
                reasons.Add(string.Format(CultureInfo.InvariantCulture, "Pass rate {0:P0} meets the gate of {1:P0}.", input.Candidate.PassRate, gates.MinPassRate));
                if (input.Iteration > 0 && improvements == 0 && input.Baseline.PassRate >= gates.MinPassRate)
                {
                    reasons.Add("Baseline already met the gate; there is nothing to improve.");
                }

                return heldOut ? HillclimbDecision.Validated : HillclimbDecision.AcceptDev;
            }

            reasons.Add(string.Format(CultureInfo.InvariantCulture, "Pass rate {0:P0} is below the gate of {1:P0}.", input.Candidate.PassRate, gates.MinPassRate));
            if (improvements == 0)
            {
                reasons.Add("No reliable improvement over baseline.");
            }

            var noisy = comparisons.Count(c => c.Change == ComparisonChange.Noisy);
            if (noisy > 0)
            {
                reasons.Add($"{noisy} stimulus result(s) are within the noise floor and were not counted.");
            }

            if (heldOut)
            {
                reasons.Add("The candidate does not generalize to the held-out split.");
                return HillclimbDecision.Reject;
            }

            if (input.Iteration >= input.Experiment.Bounds.MaxIterations)
            {
                reasons.Add($"Reached maxIterations ({input.Experiment.Bounds.MaxIterations}).");
                return HillclimbDecision.Blocked;
            }

            return HillclimbDecision.Refine;
        }
    }

    internal static List<StimulusComparison> Compare(RunSummary baseline, RunSummary candidate)
    {
        var baselineByKey = baseline.Stimuli.ToDictionary(s => (s.StimulusKey, s.Model));
        var candidateByKey = candidate.Stimuli.ToDictionary(s => (s.StimulusKey, s.Model));
        var keys = baselineByKey.Keys.Union(candidateByKey.Keys).OrderBy(k => k.StimulusKey, StringComparer.Ordinal).ThenBy(k => k.Model, StringComparer.Ordinal);

        var results = new List<StimulusComparison>();
        foreach (var key in keys)
        {
            baselineByKey.TryGetValue(key, out var b);
            candidateByKey.TryGetValue(key, out var c);
            results.Add(new StimulusComparison(key.StimulusKey, key.Model, b?.Passed, c?.Passed, b?.Flaky ?? false, c?.Flaky ?? false, Classify(b, c)));
        }

        return results;
    }

    private static string Classify(StimulusSummary? baseline, StimulusSummary? candidate)
    {
        if (candidate == null)
        {
            return ComparisonChange.Missing;
        }

        if (baseline == null)
        {
            return ComparisonChange.Added;
        }

        return (baseline.Passed, candidate.Passed) switch
        {
            (true, true) => ComparisonChange.StillPassing,
            (false, false) => ComparisonChange.StillFailing,
            // A change only counts when both sides were stable; otherwise it is within the noise floor.
            (false, true) => baseline.Flaky || candidate.Flaky ? ComparisonChange.Noisy : ComparisonChange.Improved,
            (true, false) => baseline.Flaky || candidate.Flaky ? ComparisonChange.Noisy : ComparisonChange.Regressed,
        };
    }

    private static IEnumerable<string> IncompleteEvidence(RunSummary summary, string label)
    {
        if (summary.ParseErrors.Count > 0)
        {
            yield return $"The {label} results contain {summary.ParseErrors.Count} malformed line(s).";
        }

        if (summary.TrialCount == 0)
        {
            yield return $"The {label} results contain no trials.";
        }

        foreach (var s in summary.Stimuli.Where(s => s.Trials > 0 && s.ErroredTrials * 2 > s.Trials))
        {
            yield return $"Most {label} trials of '{s.StimulusKey}' ({s.Model ?? "default model"}) errored; the result is not evidence.";
        }
    }
}
