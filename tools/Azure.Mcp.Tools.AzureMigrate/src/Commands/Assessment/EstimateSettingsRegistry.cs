// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: remembers the region and settings each Azure cost estimate was created with, keyed by its machine operation ID, so the
/// business case reuses them instead of asking the user again. In memory on this instance only.
/// </summary>
internal static class EstimateSettingsRegistry
{
    private static readonly ConcurrentDictionary<Guid, (string Region, CreateAssessmentOptions Settings)> s_settings = new();

    /// <summary>Records the region and settings (with defaults applied) of a started estimate.</summary>
    internal static void Record(Guid machineOperationId, string region, CreateAssessmentOptions settings) =>
        s_settings[machineOperationId] = (region, settings);

    /// <summary>Returns the region and settings the estimate was created with, if known.</summary>
    internal static bool TryGet(Guid machineOperationId, out string? region, out CreateAssessmentOptions? settings)
    {
        bool found = s_settings.TryGetValue(machineOperationId, out var entry);
        region = found ? entry.Region : null;
        settings = found ? entry.Settings : null;
        return found;
    }
}
