// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureBackup.Models;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureBackup.Commands.ProtectedItem;

/// <summary>
/// Shared parsing and validation for the selective disk backup options
/// (<c>--disk-list-setting</c>, <c>--disks-list</c>, <c>--exclude-all-data-disks</c>)
/// used by <c>protecteditem protect</c> and <c>protecteditem update-protection</c>.
/// </summary>
internal static class DiskExclusionValidator
{
    private static readonly HashSet<string> AllowedSettings = new(StringComparer.OrdinalIgnoreCase)
    {
        DiskExclusionSpec.SettingInclude,
        DiskExclusionSpec.SettingExclude,
        DiskExclusionSpec.SettingReset,
    };

    /// <summary>
    /// Validates the combination of selective disk options at command-binding time
    /// (transport-agnostic, no Azure calls). Adds messages to <paramref name="validationResult"/>
    /// on failure.
    /// </summary>
    public static void ValidateDiskExclusionOptions(
        string? diskListSetting,
        string? disksList,
        bool excludeAllDataDisks,
        ValidationResult validationResult)
    {
        var hasSetting = !string.IsNullOrWhiteSpace(diskListSetting);
        var hasList = !string.IsNullOrWhiteSpace(disksList);

        if (hasSetting)
        {
            var normalized = diskListSetting!.Trim();
            if (!AllowedSettings.Contains(normalized))
            {
                validationResult.AddError(
                    $"Invalid --disk-list-setting value '{diskListSetting}'. " +
                    $"Allowed values: {string.Join(", ", AllowedSettings)}.",
                    "Invalid backup disk list setting.");
                return;
            }

            var isReset = string.Equals(normalized, DiskExclusionSpec.SettingReset, StringComparison.OrdinalIgnoreCase);
            if (isReset)
            {
                if (hasList || excludeAllDataDisks)
                {
                    const string message = "--disks-list and --exclude-all-data-disks cannot be combined with --disk-list-setting 'resetexclusionsettings'.";
                    validationResult.AddError(message, message);
                }
                return;
            }

            // include / exclude require either --disks-list or --exclude-all-data-disks.
            if (!hasList && !excludeAllDataDisks)
            {
                const string message = "When --disk-list-setting is 'include' or 'exclude', either --disks-list or --exclude-all-data-disks must be provided.";
                validationResult.AddError(message, message);
            }

            if (hasList && excludeAllDataDisks)
            {
                const string message = "--disks-list and --exclude-all-data-disks are mutually exclusive.";
                validationResult.AddError(message, message);
            }
        }
        else
        {
            // --disks-list without --disk-list-setting is ambiguous.
            if (hasList)
            {
                const string message = "--disks-list requires --disk-list-setting to be set to 'include' or 'exclude'.";
                validationResult.AddError(message, message);
            }

            // --exclude-all-data-disks by itself is a valid shortcut for
            // "back up only the OS disk" - no explicit setting required, so no
            // extra check is needed here.
        }

        if (hasList)
        {
            var tokens = disksList!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (tokens.Length == 0)
            {
                const string message = "--disks-list must contain at least one non-negative data disk LUN (e.g. '0,1,3').";
                validationResult.AddError(message, message);
            }
            else
            {
                foreach (var raw in tokens)
                {
                    if (!int.TryParse(raw, out var lun) || lun < 0)
                    {
                        validationResult.AddError(
                            $"Invalid disk LUN '{raw}' in --disks-list. LUNs must be non-negative integers (e.g. '0,1,3').",
                            "Invalid backup disk LUN.");
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Builds a <see cref="DiskExclusionSpec"/> from the raw option values, or returns
    /// <see langword="null"/> when none of the disk options were provided.
    /// </summary>
    public static DiskExclusionSpec? BuildDiskExclusionSpec(
        string? diskListSetting,
        string? disksList,
        bool excludeAllDataDisks)
    {
        var spec = new DiskExclusionSpec(diskListSetting, disksList, excludeAllDataDisks);
        return spec.HasAnyValue ? spec : null;
    }
}
