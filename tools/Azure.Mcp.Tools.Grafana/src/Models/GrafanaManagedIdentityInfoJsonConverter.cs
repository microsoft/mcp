// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.Grafana.Models;

internal sealed class GrafanaManagedIdentityInfoJsonConverter : JsonConverter<ManagedIdentityInfo>
{
    public override ManagedIdentityInfo? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(ref reader, GrafanaIdentityJsonContext.Default.ManagedIdentityInfo);

    public override void Write(Utf8JsonWriter writer, ManagedIdentityInfo value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, GrafanaIdentityJsonContext.Default.ManagedIdentityInfo);
}
