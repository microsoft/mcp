// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record RegisteredContainerInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? FriendlyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupManagementType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? RegistrationStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? HealthStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SourceResourceId);
