// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupJobErrorInfo(
    string? ErrorCode,
    string? ErrorTitle,
    string? ErrorString,
    IReadOnlyList<string>? Recommendations);
