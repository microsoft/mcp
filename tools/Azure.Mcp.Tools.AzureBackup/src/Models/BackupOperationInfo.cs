// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record BackupOperationInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string OperationId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string ResourceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Scope,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string VaultType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? StartTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateTimeOffset? EndTime,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupOperationError? Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? JobId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<string> JobIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyDictionary<string, string> FailedJobsError);
