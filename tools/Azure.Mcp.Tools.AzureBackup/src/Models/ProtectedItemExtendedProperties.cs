// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

/// <summary>
/// Extended properties currently returned by RSV VM protected-item APIs.
/// </summary>
public sealed record ProtectedItemExtendedProperties(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ProtectedItemDiskExclusionProperties? DiskExclusionProperties,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string? LinuxVmApplicationName);
