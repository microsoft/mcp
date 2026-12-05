// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Sql.Models;

public record SqlDatabase(
    string Name,
    string Id,
    string Type,
    string? Location,
    DatabaseSku? Sku,
    string? Status,
    string? Collation,
    DateTimeOffset? CreationDate,
    long? MaxSizeBytes,
    string? ServiceLevelObjective,
    string? Edition,
    string? ElasticPoolName,
    DateTimeOffset? EarliestRestoreDate,
    string? ReadScale,
    bool? ZoneRedundant
);

public record DatabaseSku(
    string? Name,
    string? Tier,
    int? Capacity,
    string? Family,
    string? Size
);
