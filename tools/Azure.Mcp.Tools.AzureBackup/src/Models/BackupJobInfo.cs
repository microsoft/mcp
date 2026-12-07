// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupJobInfo(
    string? Id,
    string Name,
    string VaultType,
    string? Operation,
    string? Status,
    DateTimeOffset? StartTime,
    DateTimeOffset? EndTime,
    string? DatasourceType,
    string? DatasourceName,
    // Failure diagnostics, populated only when a single job is requested and the job reports them.
    IReadOnlyList<BackupJobErrorInfo>? ErrorDetails = null,
    string? DynamicErrorMessage = null,
    IReadOnlyList<BackupJobTaskInfo>? FailedTasks = null);
