// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Sql.Models;

public record SqlElasticPool(
    string Name,
    string Id,
    string Type,
    string? Location,
    ElasticPoolSku? Sku,
    string? State,
    DateTimeOffset? CreationDate,
    long? MaxSizeBytes,
    ElasticPoolPerDatabaseSettings? PerDatabaseSettings,
    bool? ZoneRedundant,
    string? LicenseType,
    int? DatabaseDtuMin,
    int? DatabaseDtuMax,
    int? Dtu,
    [property: JsonPropertyName("storageMB")] int? StorageMB
);

public record ElasticPoolSku(
    string? Name,
    string? Tier,
    int? Capacity,
    string? Family,
    string? Size
);

public record ElasticPoolPerDatabaseSettings(
    double? MinCapacity,
    double? MaxCapacity
);
