// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.SignalR.Commands;

/// <summary>
/// Preserves SignalR's null identity fields without changing the shared identity models used by other toolsets.
/// </summary>
internal sealed class ManagedIdentityInfoJsonConverter : JsonConverter<ManagedIdentityInfo>
{
    private static readonly JsonTypeInfo<ManagedIdentityInfo> s_identityTypeInfo =
        new SignalRJsonContext(new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }).ManagedIdentityInfo;

    public override ManagedIdentityInfo? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(ref reader, s_identityTypeInfo);

    public override void Write(Utf8JsonWriter writer, ManagedIdentityInfo value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, s_identityTypeInfo);
}
