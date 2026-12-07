// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Monitor.Commands;

namespace Azure.Mcp.Tools.Monitor.Models.WebTests;

internal sealed class LegacyWebTestJsonConverter<T>() : JsonConverter<T> where T : class
{
    // SDK-owned properties cannot carry the per-property null-handling overrides used by our result models.
    private static readonly JsonTypeInfo<T> LegacyTypeInfo =
        new MonitorJsonContext(new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        }).GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
        ?? throw new InvalidOperationException($"No Monitor JSON metadata for {typeof(T)}.");

    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(ref reader, GetTypeInfo(options));

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(
            writer,
            value,
            ReferenceEquals(options, MonitorJsonContext.Default.Options) ? LegacyTypeInfo : GetTypeInfo(options));

    private static JsonTypeInfo<T> GetTypeInfo(JsonSerializerOptions options) =>
        options.GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
        ?? throw new InvalidOperationException($"No JSON metadata for {typeof(T)}.");
}
