// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.SignalR.Commands;

/// <summary>
/// Shared core identity models cannot carry SignalR-specific ignore overrides, so this converter
/// serializes them with <see cref="SignalRManagedIdentityJsonContext"/> to retain their null fields.
/// </summary>
internal sealed class ManagedIdentityInfoJsonConverter : JsonConverter<ManagedIdentityInfo>
{
    public override ManagedIdentityInfo? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(ref reader, SignalRManagedIdentityJsonContext.Default.ManagedIdentityInfo);

    public override void Write(Utf8JsonWriter writer, ManagedIdentityInfo value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, SignalRManagedIdentityJsonContext.Default.ManagedIdentityInfo);
}
