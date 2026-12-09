// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Monitor.Validation;

internal static class TraceValidator
{
    internal static bool IsFieldReference(string? value) =>
        value is { Length: > 0 and <= 1024 } &&
        Regex.IsMatch(value, @"\A[a-zA-Z_][a-zA-Z0-9_.]*\z", RegexOptions.NonBacktracking);

    internal static void ValidateWindow(DateTimeOffset start, DateTimeOffset end, ValidationResult result)
    {
        if (!IsValidWindow(start, end, TimeSpan.FromDays(1)))
        {
            result.AddError("The time range must be positive and no longer than one day.", "Invalid time range.");
        }
    }

    internal static void ValidatePortalResourceAndTime(string resourceId, string startTime, ValidationResult validation)
    {
        if (resourceId.IndexOfAny(['?', '#', '\\']) >= 0
            || !ResourceIdentifier.TryParse(resourceId, out var arm)
            || arm is null || arm.Parent is null
            || !arm.ResourceType.ToString().Equals(MonitorTracesService.MonitorAccountResourceType, StringComparison.OrdinalIgnoreCase)
            || !arm.Parent.ResourceType.ToString().Equals("Microsoft.Resources/resourceGroups", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(arm.SubscriptionId)
            || string.IsNullOrWhiteSpace(arm.ResourceGroupName)
            || string.IsNullOrWhiteSpace(arm.Name))
        {
            const string message = "--resource-id must be a full Azure Monitor Workspace ARM resource ID.";
            validation.AddError(message, message);
        }
        if (!TryParsePortalUtc(startTime, out _))
        {
            const string message = "--start-time must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidatePortalWindow(string startTime, string endTime, ValidationResult validation, bool milliseconds = false)
    {
        if (!TryParsePortalUtc(endTime, out var end))
        {
            const string message = "--end-time must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
        else if (TryParsePortalUtc(startTime, out var start)
            && (!IsValidWindow(start, end)
                || (milliseconds && start.ToUnixTimeMilliseconds() >= end.ToUnixTimeMilliseconds())))
        {
            var message = milliseconds
                ? "--end-time must be after --start-time at millisecond precision."
                : "--end-time must be after --start-time.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidateOptionalText(string? value, string option, ValidationResult validation)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            var message = $"{option} must be nonempty when supplied.";
            validation.AddError(message, message);
        }
    }

    internal static DateTimeOffset ParsePortalUtc(string value) =>
        TryParsePortalUtc(value, out var timestamp)
            ? timestamp
            : throw new CommandValidationException("An explicit UTC ISO 8601 timestamp is required.");

    private static bool IsValidWindow(DateTimeOffset start, DateTimeOffset end, TimeSpan? maxDuration = null) =>
        start < end && (maxDuration is null || end - start <= maxDuration.Value);

    private static bool TryParsePortalUtc(string value, out DateTimeOffset timestamp) =>
        DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp) // cspell:ignore FFFFFFFK
        && timestamp.Offset == TimeSpan.Zero
        && (value.EndsWith('Z') || value.EndsWith("+00:00", StringComparison.Ordinal))
        // The optional fractional format also parses a bare decimal point.
        && !value.EndsWith(".Z", StringComparison.Ordinal)
        && !value.EndsWith(".+00:00", StringComparison.Ordinal);
}
