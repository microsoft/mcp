// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Commands;

public class ValidationResult
{
    private readonly List<string> _errors = [];
    private readonly List<string> _telemetrySafeErrors = [];

    public bool IsValid => _errors.Count == 0;

    /// <summary>
    /// Gets the telemetry-safe messages for all validation errors.
    /// </summary>
    public string TelemetrySafeMessage => string.Join('\n', _telemetrySafeErrors);

    /// <summary>
    /// Gets the caller-facing validation errors joined with <paramref name="separator"/>.
    /// </summary>
    public string GetErrorMessage(char separator) => string.Join(separator, _errors);

    /// <summary>
    /// Adds the client message and a separate static message suitable for telemetry.
    /// </summary>
    public void AddError(string message, string telemetrySafeMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(telemetrySafeMessage);

        _errors.Add(message);
        _telemetrySafeErrors.Add(telemetrySafeMessage);
    }
}
