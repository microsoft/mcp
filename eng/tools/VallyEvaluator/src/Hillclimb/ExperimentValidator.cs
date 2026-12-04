// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Security.Cryptography;
using System.Text.RegularExpressions;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

/// <summary>
/// Validates an experiment and records hashes of the files that must stay frozen during a run.
/// Experiments with status <c>not-implemented</c> or <c>blocked</c> only need identifying metadata.
/// </summary>
internal static partial class ExperimentValidator
{
    private static readonly string[] s_environments = ["fixture", "live", "offline"];

    public static ExperimentSummary Validate(ExperimentDefinition experiment, string experimentDirectory, string experimentFile, string repositoryRoot)
    {
        var errors = new List<string>();
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);

        if (!IdRegex().IsMatch(experiment.Id))
        {
            errors.Add("'id' must be a lowercase slug (letters, digits and dashes).");
        }
        else if (!string.Equals(experiment.Id, Path.GetFileName(experimentDirectory), StringComparison.Ordinal))
        {
            errors.Add($"'id' ({experiment.Id}) must match the experiment directory name ({Path.GetFileName(experimentDirectory)}).");
        }

        if (string.IsNullOrWhiteSpace(experiment.Issue))
        {
            errors.Add("'issue' is required.");
        }

        if (!ExperimentStatus.All.Contains(experiment.Status))
        {
            errors.Add($"'status' must be one of: {string.Join(", ", ExperimentStatus.All)}.");
        }

        if (!s_environments.Contains(experiment.Environment))
        {
            errors.Add($"'environment' must be one of: {string.Join(", ", s_environments)}.");
        }

        AddHash(hashes, repositoryRoot, experimentFile);

        string? devSpec = null;
        string? heldOutSpec = null;
        string? instructions = null;

        if (experiment.Status == ExperimentStatus.Ready)
        {
            devSpec = RequireFile(experiment.Splits.Dev, "splits.dev", experimentDirectory, errors);
            if (!string.IsNullOrEmpty(experiment.Splits.HeldOut))
            {
                heldOutSpec = RequireFile(experiment.Splits.HeldOut, "splits.heldOut", experimentDirectory, errors);
            }

            if (!string.IsNullOrEmpty(experiment.Instructions))
            {
                instructions = RequireFile(experiment.Instructions, "instructions", experimentDirectory, errors);
            }

            foreach (var file in new[] { devSpec, heldOutSpec, instructions })
            {
                if (file != null)
                {
                    AddHash(hashes, repositoryRoot, file);
                }
            }

            ValidateReady(experiment, errors);
            ValidateFrozen(experiment, repositoryRoot, [experimentFile, devSpec, heldOutSpec], errors);
        }

        return new ExperimentSummary(
            experiment.Id,
            experiment.Issue,
            experiment.Status,
            experiment.Environment,
            experimentDirectory,
            devSpec,
            heldOutSpec,
            instructions,
            experiment.AgentEnvironments,
            experiment.Models,
            experiment.Runs,
            experiment.Bounds.MaxIterations,
            experiment.Bounds.MaxPaidTrials,
            experiment.Bounds.TimeoutMinutes,
            experiment.JudgeModel,
            experiment.EditablePaths,
            experiment.FrozenPaths,
            experiment.UnitTests,
            experiment.ImprovementAgent.Enabled,
            experiment.ImprovementAgent.Model,
            experiment.Output.DraftPullRequest,
            hashes,
            errors);
    }

    private static void ValidateReady(ExperimentDefinition experiment, List<string> errors)
    {
        if (experiment.AgentEnvironments.Count == 0)
        {
            errors.Add("'agentEnvironments' must list at least one environment from .vally.yaml.");
        }

        if (experiment.Runs < 1)
        {
            errors.Add("'runs' must be at least 1.");
        }

        if (experiment.Gates.MinPassRate is < 0 or > 1)
        {
            errors.Add("'gates.minPassRate' must be between 0 and 1.");
        }

        if (experiment.Gates.MaxRegressions < 0)
        {
            errors.Add("'gates.maxRegressions' must not be negative.");
        }

        if (experiment.Bounds.MaxIterations < 1)
        {
            errors.Add("'bounds.maxIterations' must be at least 1.");
        }

        if (experiment.Bounds.MaxPaidTrials < 0)
        {
            errors.Add("'bounds.maxPaidTrials' must not be negative.");
        }

        if (experiment.Bounds.TimeoutMinutes < 1)
        {
            errors.Add("'bounds.timeoutMinutes' must be at least 1.");
        }

        if (experiment.EditablePaths.Count == 0)
        {
            errors.Add("'editablePaths' must list the source the agent may change.");
        }

        if (experiment.Output.DraftPullRequest is not (ExperimentOutputSettings.Never or ExperimentOutputSettings.AcceptedCandidateOnly))
        {
            errors.Add($"'output.draftPullRequest' must be '{ExperimentOutputSettings.Never}' or '{ExperimentOutputSettings.AcceptedCandidateOnly}'.");
        }
    }

    private static void ValidateFrozen(ExperimentDefinition experiment, string repositoryRoot, IEnumerable<string?> files, List<string> errors)
    {
        var frozen = experiment.FrozenPaths.Select(PathPolicy.ToRegex).ToList();
        var editable = experiment.EditablePaths.Select(PathPolicy.ToRegex).ToList();
        foreach (var file in files.OfType<string>())
        {
            var relative = PathPolicy.Normalize(Path.GetRelativePath(repositoryRoot, file));
            if (!frozen.Any(r => r.IsMatch(relative)))
            {
                errors.Add($"'frozenPaths' must cover '{relative}' so the agent cannot change its own evaluation.");
            }

            if (editable.Any(r => r.IsMatch(relative)))
            {
                errors.Add($"'editablePaths' must not include '{relative}'.");
            }
        }
    }

    private static string? RequireFile(string? relative, string field, string experimentDirectory, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(relative))
        {
            errors.Add($"'{field}' is required.");
            return null;
        }

        var full = Path.GetFullPath(Path.Combine(experimentDirectory, relative));
        if (!File.Exists(full))
        {
            errors.Add($"'{field}' file not found: {full}");
            return null;
        }

        return full;
    }

    private static void AddHash(SortedDictionary<string, string> hashes, string repositoryRoot, string file)
    {
        using var stream = File.OpenRead(file);
        hashes[PathPolicy.Normalize(Path.GetRelativePath(repositoryRoot, file))] = Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex IdRegex();
}
