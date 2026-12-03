// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

// Deliberately excludes backend messages, which can contain credentials or resource metadata.
public sealed record BackupOperationError(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Message);
