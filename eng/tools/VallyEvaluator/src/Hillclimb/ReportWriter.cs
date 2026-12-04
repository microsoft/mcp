// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text;
using System.Text.Json;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Collects the decisions of a run (<c>iter-*/decision.json</c> and <c>heldout/decision.json</c>) into
/// <c>results.json</c> and <c>report.md</c>.
/// </summary>
internal static class ReportWriter
{
    public static RunReport Build(string runDirectory)
    {
        var decisions = new List<DecisionResult>();
        var candidates = Directory.Exists(runDirectory)
            ? Directory.GetDirectories(runDirectory, "iter-*").Append(Path.Combine(runDirectory, HillclimbSplit.HeldOut))
            : [];

        foreach (var dir in candidates)
        {
            var file = Path.Combine(dir, "decision.json");
            if (File.Exists(file))
            {
                var decision = JsonSerializer.Deserialize(File.ReadAllText(file), HillclimbJsonContext.Default.DecisionResult);
                if (decision != null)
                {
                    decisions.Add(decision);
                }
            }
        }

        var ordered = decisions
            .OrderBy(d => d.Split == HillclimbSplit.HeldOut ? 1 : 0)
            .ThenBy(d => d.Iteration)
            .ToList();

        var final = ordered.LastOrDefault()?.Decision ?? HillclimbDecision.Blocked;
        return new RunReport(ordered.FirstOrDefault()?.ExperimentId ?? string.Empty, runDirectory, final, ordered);
    }

    public static void Write(RunReport report, string runDirectory)
    {
        File.WriteAllText(Path.Combine(runDirectory, "results.json"), JsonSerializer.Serialize(report, HillclimbJsonContext.Default.RunReport));
        File.WriteAllText(Path.Combine(runDirectory, "report.md"), ToMarkdown(report));
    }

    public static string ToMarkdown(RunReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# Hillclimb report: {report.ExperimentId}");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"Final decision: **{report.FinalDecision}**");
        if (report.FinalDecision != HillclimbDecision.Validated)
        {
            sb.AppendLine();
            sb.AppendLine("The candidate has not been validated on the held-out split. Do not open a pull request from it.");
        }

        sb.AppendLine();
        sb.AppendLine("| Split | Iteration | Decision | Baseline pass rate | Candidate pass rate | Source |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var d in report.Iterations)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {d.Split} | {d.Iteration} | {d.Decision} | {d.BaselinePassRate:P0} | {d.CandidatePassRate:P0} | {d.Source?.Commit ?? "unknown"} {d.Source?.DiffHash ?? string.Empty} |");
        }

        foreach (var d in report.Iterations)
        {
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"## {d.Split} iteration {d.Iteration}: {d.Decision}");
            sb.AppendLine();
            foreach (var reason in d.Reasons)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"- {reason}");
            }

            if (d.Comparisons.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| Stimulus | Model | Baseline | Candidate | Change |");
                sb.AppendLine("|---|---|---|---|---|");
                foreach (var c in d.Comparisons)
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"| {c.StimulusKey} | {c.Model ?? "default"} | {Verdict(c.BaselinePassed, c.BaselineFlaky)} | {Verdict(c.CandidatePassed, c.CandidateFlaky)} | {c.Change} |");
                }
            }

            if (d.PathCheck is { ChangedFiles.Count: > 0 } pathCheck)
            {
                sb.AppendLine();
                sb.AppendLine(CultureInfo.InvariantCulture, $"Changed files ({pathCheck.Tier} regression tier): {string.Join(", ", pathCheck.ChangedFiles)}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Tool invocation alone is not proof of recovery or of a successful Azure operation. Fixture results are simulated.");
        return sb.ToString();
    }

    private static string Verdict(bool? passed, bool flaky) => passed switch
    {
        null => "n/a",
        true => flaky ? "pass (flaky)" : "pass",
        false => flaky ? "fail (flaky)" : "fail",
    };
}
