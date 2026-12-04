// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Reads Vally <c>results.jsonl</c> output. The parser does not interpret grader types, so new or LLM
/// graders need no changes here: each grader contributes its name, kind, verdict and score.
/// </summary>
internal static class VallyResultsParser
{
    private const int MaxContentLength = 4000;

    public static ParsedResults ParseFile(string path) => Parse(File.ReadLines(path));

    public static ParsedResults Parse(IEnumerable<string> lines)
    {
        var trials = new List<TrialResult>();
        var errors = new List<string>();
        var lineNumber = 0;

        foreach (var line in lines)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object || GetString(root, "type") != "trial-result")
                {
                    continue;
                }

                trials.Add(ParseTrial(root));
            }
            catch (JsonException ex)
            {
                errors.Add($"Line {lineNumber}: invalid JSON ({ex.Message})");
            }
            catch (InvalidDataException ex)
            {
                errors.Add($"Line {lineNumber}: {ex.Message}");
            }
        }

        return new ParsedResults(trials, errors);
    }

    private static TrialResult ParseTrial(JsonElement root)
    {
        var evalName = GetString(root, "evalName") ?? string.Empty;
        var stimulus = root.TryGetProperty("stimulus", out var stimulusElement) && stimulusElement.ValueKind == JsonValueKind.Object
            ? GetString(stimulusElement, "name")
            : GetString(root, "stimulus");

        if (string.IsNullOrEmpty(stimulus))
        {
            throw new InvalidDataException("trial-result has no stimulus name.");
        }

        var status = GetString(root, "status") ?? "error";
        var graders = new List<GraderOutcome>();
        var passed = false;
        double? score = null;

        if (root.TryGetProperty("gradeResult", out var grade) && grade.ValueKind == JsonValueKind.Object)
        {
            passed = grade.TryGetProperty("passed", out var p) && p.ValueKind == JsonValueKind.True;
            score = GetDouble(grade, "score");
            if (grade.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in details.EnumerateArray())
                {
                    graders.Add(ParseGrader(detail));
                }
            }

            if (GetString(grade, "status") == "error" || graders.Any(g => g.Kind == "error"))
            {
                status = "error";
            }
        }

        var prompt = string.Empty;
        var steps = new List<TrajectoryStep>();
        if (root.TryGetProperty("trajectory", out var trajectory) && trajectory.ValueKind == JsonValueKind.Object)
        {
            if (trajectory.TryGetProperty("stimulus", out var trajectoryStimulus) && trajectoryStimulus.ValueKind == JsonValueKind.Object)
            {
                prompt = GetString(trajectoryStimulus, "prompt") ?? string.Empty;
            }

            if (trajectory.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in events.EnumerateArray())
                {
                    var step = ParseStep(e);
                    if (step != null)
                    {
                        steps.Add(step);
                    }
                }
            }
        }

        var trialIndex = root.TryGetProperty("trialIndex", out var ti) && ti.ValueKind == JsonValueKind.Number ? ti.GetInt32() : 0;

        return new TrialResult(
            $"{evalName}/{stimulus}",
            prompt,
            GetString(root, "model"),
            trialIndex,
            status,
            status == "success" && passed,
            score,
            graders,
            steps,
            GetString(root, "error"));
    }

    private static GraderOutcome ParseGrader(JsonElement detail)
    {
        var name = GetString(detail, "configuredName") ?? GetString(detail, "name") ?? GetString(detail, "graderType") ?? "grader";
        var kind = GetString(detail, "status") == "error" ? "error" : GetString(detail, "kind");
        var passed = detail.TryGetProperty("passed", out var p) && p.ValueKind == JsonValueKind.True;
        return new GraderOutcome(name, kind, passed, GetDouble(detail, "score"), Truncate(GetString(detail, "evidence")), GetString(detail, "graderType"));
    }

    private static TrajectoryStep? ParseStep(JsonElement e)
    {
        var type = GetString(e, "type");
        if (!e.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return type switch
        {
            "tool_call" => new TrajectoryStep(type, GetString(data, "toolName"), Truncate(GetRaw(data, "arguments")), null),
            "tool_result" => new TrajectoryStep(
                type,
                GetString(data, "toolName"),
                Truncate(GetRaw(data, "result")),
                data.TryGetProperty("success", out var s) && s.ValueKind is JsonValueKind.True or JsonValueKind.False ? s.GetBoolean() : null),
            "assistant_message" => new TrajectoryStep(type, null, Truncate(GetString(data, "content")), null),
            "error" => new TrajectoryStep(type, null, Truncate(GetString(data, "message")), false),
            _ => null,
        };
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? GetDouble(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    private static string? GetRaw(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
    }

    internal static string? Truncate(string? value)
    {
        if (value == null || value.Length <= MaxContentLength)
        {
            return value;
        }

        return string.Concat(value.AsSpan(0, MaxContentLength), $"... [truncated {value.Length - MaxContentLength} chars; see results file]");
    }
}
