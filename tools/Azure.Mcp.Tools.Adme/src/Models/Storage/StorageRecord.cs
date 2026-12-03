// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Adme.Models.Storage;

/// <summary>
/// Represents an OSDU record envelope returned by the ADME storage service.
/// </summary>
public sealed record StorageRecord
{
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; init; }

    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; init; }

    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Version { get; init; }

    [JsonPropertyName("acl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordAcl? Acl { get; init; }

    [JsonPropertyName("legal")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordLegal? Legal { get; init; }

    [JsonPropertyName("ancestry")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordAncestry? Ancestry { get; init; }

    [JsonPropertyName("tags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Dictionary<string, string>? Tags { get; init; }

    [JsonPropertyName("createUser")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreateUser { get; init; }

    [JsonPropertyName("createTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreateTime { get; init; }

    [JsonPropertyName("modifyUser")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ModifyUser { get; init; }

    [JsonPropertyName("modifyTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ModifyTime { get; init; }

    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public JsonElement? Data { get; init; }

    [JsonPropertyName("meta")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public JsonElement? Meta { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
