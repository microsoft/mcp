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
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Id { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Kind { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public long? Version { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordAcl? Acl { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordLegal? Legal { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public RecordAncestry? Ancestry { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Dictionary<string, string>? Tags { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreateUser { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreateTime { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ModifyUser { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ModifyTime { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public JsonElement? Data { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public JsonElement? Meta { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
