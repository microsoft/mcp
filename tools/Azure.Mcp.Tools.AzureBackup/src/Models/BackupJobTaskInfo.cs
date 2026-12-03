// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupJobTaskInfo(
    string? Name,
    string? Status,
    DateTimeOffset? StartTime = null,
    DateTimeOffset? EndTime = null,
    string? ExecutionDetails = null);
