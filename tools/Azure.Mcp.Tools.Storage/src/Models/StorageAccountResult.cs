// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Storage.Models;

public sealed record StorageAccountResult(
    bool HasData,
    string? Id,
    string? Name,
    string? Type,
    string? Location,
    string? Kind,
    string? SkuName,
    string? SkuTier,
    IDictionary<string, object>? Properties);
