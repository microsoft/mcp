// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupOperationInfo(
    string OperationId,
    string ResourceId,
    string Scope,
    string VaultType,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? StartTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? EndTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupOperationError? Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? JobId,
    IReadOnlyList<string> JobIds,
    IReadOnlyDictionary<string, string> FailedJobsError);
