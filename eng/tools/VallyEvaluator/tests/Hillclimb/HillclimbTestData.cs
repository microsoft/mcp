// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Tests.Hillclimb;

internal static class HillclimbTestData
{
    public static string Trial(
        string stimulus,
        bool passed,
        int trialIndex = 0,
        string? model = "gpt-test",
        string status = "success",
        string evalName = "dev",
        string prompt = "Generate a command",
        params (string Name, bool Passed, string Evidence)[] graders)
    {
        var details = new JsonArray();
        foreach (var g in graders)
        {
            details.Add(new JsonObject { ["name"] = g.Name, ["kind"] = "binary", ["passed"] = g.Passed, ["score"] = g.Passed ? 1 : 0, ["evidence"] = g.Evidence });
        }

        var record = new JsonObject
        {
            ["type"] = "trial-result",
            ["evalName"] = evalName,
            ["stimulus"] = stimulus,
            ["trialIndex"] = trialIndex,
            ["status"] = status,
            ["gradeResult"] = new JsonObject { ["passed"] = passed, ["score"] = passed ? 1 : 0, ["details"] = details },
            ["trajectory"] = new JsonObject
            {
                ["stimulus"] = new JsonObject { ["name"] = stimulus, ["prompt"] = prompt },
                ["events"] = new JsonArray
                {
                    new JsonObject { ["type"] = "tool_call", ["data"] = new JsonObject { ["toolName"] = "extension_cli_generate", ["arguments"] = new JsonObject { ["intent"] = "list" } } },
                    new JsonObject { ["type"] = "tool_result", ["data"] = new JsonObject { ["toolName"] = "extension_cli_generate", ["success"] = false, ["result"] = "Service unavailable. 401" } },
                    new JsonObject { ["type"] = "assistant_message", ["data"] = new JsonObject { ["content"] = "Try again later." } },
                },
            },
        };

        if (model != null)
        {
            record["model"] = model;
        }

        return record.ToJsonString();
    }

    public static RunSummary Summary(params (string Key, int Passed, int Trials)[] stimuli)
    {
        var lines = new List<string>();
        foreach (var (key, passed, trials) in stimuli)
        {
            for (var i = 0; i < trials; i++)
            {
                lines.Add(Trial(key, i < passed, i));
            }
        }

        return VallyEvaluator.Hillclimb.ResultAggregator.Aggregate(VallyEvaluator.Hillclimb.VallyResultsParser.Parse(lines), []);
    }

    public static ExperimentDefinition Experiment() => new()
    {
        Id = "http-auth-classification",
        Issue = "microsoft/mcp#4191",
        Environment = "fixture",
        EditablePaths = ["core/Microsoft.Mcp.Core/src/**", "tools/Azure.Mcp.Tools.Extension/src/**"],
        FrozenPaths = ["eng/tools/McpEvalFixture/**"],
        Bounds = new ExperimentBounds { MaxIterations = 3 },
    };
}
