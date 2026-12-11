// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Commands;

public class ValidationResult
{
    private readonly List<string> _errors = [];
    private readonly List<string> _telemetrySafeErrors = [];
    private readonly IReadOnlyList<string> _errorsView;

    public ValidationResult()
    {
        _errorsView = new ReadOnlyListView<string>(_errors);
    }

    public bool IsValid => _errors.Count == 0;

    /// <summary>
    /// Gets the caller-facing validation error messages. Use <see cref="AddError"/> to add errors.
    /// </summary>
    public IReadOnlyList<string> Errors => _errorsView;

    /// <summary>
    /// Gets the telemetry-safe messages for all validation errors.
    /// </summary>
    public string TelemetrySafeMessage => string.Join('\n', _telemetrySafeErrors);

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
