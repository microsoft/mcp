// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Details for a Recovery Services vault protection container.
/// </summary>
public sealed record BackupContainerInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? FriendlyName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? ContainerType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? BackupManagementType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? SourceResourceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? RegistrationStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? HealthStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int? ProtectedItemCount);
