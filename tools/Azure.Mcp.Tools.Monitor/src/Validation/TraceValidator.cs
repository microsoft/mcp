// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Validation;

internal static class TraceValidator
{
    private const int MaxTraceIds = 1000;
    private static readonly Regex s_fieldReference = new(@"\A[a-zA-Z_][a-zA-Z0-9_.]*\z", RegexOptions.NonBacktracking);

    // Matches Limn: 32 hex characters (a subset of Guid "N") or any GUID format.
    internal static bool IsValidTraceId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Guid.TryParse(value.Trim(), out _);

    internal static string NormalizeTraceId(string value) => Guid.Parse(value.Trim()).ToString("N");

    internal static void ValidateTraceIds(string[]? traceIds, ValidationResult validation)
    {
        if (traceIds is null or [])
        {
            const string message = "At least 1 trace ID is required.";
            validation.AddError(message, message);
        }
        else if (traceIds.Length > MaxTraceIds)
        {
            validation.AddError($"Too many trace IDs ({traceIds.Length}); maximum is {MaxTraceIds}.", "Too many trace IDs.");
        }
        else if (Array.FindIndex(traceIds, static id => !IsValidTraceId(id)) is var invalid and >= 0)
        {
            validation.AddError($"Invalid trace ID '{traceIds[invalid]}'. Expected 32 hex characters or a valid GUID.", "Invalid trace ID.");
        }
    }

    internal static bool IsFieldReference(string? value) =>
        value is { Length: > 0 and <= 1024 } &&
        s_fieldReference.IsMatch(value);

    internal static void ValidateWindow(DateTimeOffset start, DateTimeOffset end, ValidationResult result)
    {
        if (!IsValidWindow(start, end, TimeSpan.FromDays(1)))
        {
            const string message = "The time range must be positive and no longer than one day.";
            result.AddError(message, message);
        }
    }

    internal static void ValidatePortalResourceAndTime(string resourceId, string startTime, ValidationResult validation,
        [CallerArgumentExpression(nameof(resourceId))] string resourceIdName = "", [CallerArgumentExpression(nameof(startTime))] string startTimeName = "")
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
            var message = $"{Flag(resourceIdName)} must be a full Azure Monitor Workspace ARM resource ID.";
            validation.AddError(message, message);
        }
        if (!TryParsePortalUtc(startTime, out _))
        {
            var message = $"{Flag(startTimeName)} must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidatePortalWindow(string startTime, string endTime, ValidationResult validation, bool milliseconds = false,
        [CallerArgumentExpression(nameof(startTime))] string startTimeName = "", [CallerArgumentExpression(nameof(endTime))] string endTimeName = "")
    {
        if (!TryParsePortalUtc(endTime, out var end))
        {
            var message = $"{Flag(endTimeName)} must be an explicit UTC ISO 8601 timestamp.";
            validation.AddError(message, message);
        }
        else if (TryParsePortalUtc(startTime, out var start)
            && (!IsValidWindow(start, end)
                || (milliseconds && start.ToUnixTimeMilliseconds() >= end.ToUnixTimeMilliseconds())))
        {
            var message = milliseconds
                ? $"{Flag(endTimeName)} must be after {Flag(startTimeName)} at millisecond precision."
                : $"{Flag(endTimeName)} must be after {Flag(startTimeName)}.";
            validation.AddError(message, message);
        }
    }

    internal static void ValidateOptionalText(string? value, ValidationResult validation, [CallerArgumentExpression(nameof(value))] string property = "")
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            var message = $"{Flag(property)} must be nonempty when supplied.";
            validation.AddError(message, message);
        }
    }

    // Maps a caller expression such as "options.StartTime" to its generated flag "--start-time".
    internal static string Flag(string expression) => OptionNameConvention.ToOptionFlag(expression[(expression.LastIndexOf('.') + 1)..]);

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
