// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Common workload settings returned by RSV workload (SQL/SAP HANA) backup policies.
/// </summary>
public sealed record BackupPolicyWorkloadSettings(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? TimeZone,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsCompression,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsSqlCompression);
