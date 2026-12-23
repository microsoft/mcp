// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Carries RSV read diagnostics through the existing list-returning service interfaces.
/// Format failures count exceptions, not missing recovery points.
/// </summary>
internal sealed class RecoveryPointList<T> : List<T>
{
    public int FormatFailureCount { get; set; }
    public bool StoppedEarly { get; set; }
}
