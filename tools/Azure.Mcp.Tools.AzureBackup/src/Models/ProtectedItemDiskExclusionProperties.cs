// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ProtectedItemDiskExclusionProperties(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] IReadOnlyList<int>? DiskLunList,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool? IsInclusionList);
