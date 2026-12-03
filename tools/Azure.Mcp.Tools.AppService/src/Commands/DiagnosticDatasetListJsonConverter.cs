// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Commands;

/// <summary>
/// Serializes SDK diagnostic datasets with <see cref="AppServiceSdkResultJsonContext"/> so they are not
/// affected by the result context's naming policy and null handling.
/// </summary>
internal sealed class DiagnosticDatasetListJsonConverter : JsonConverter<IList<DiagnosticDataset>>
{
    public override IList<DiagnosticDataset>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(ref reader, AppServiceSdkResultJsonContext.Default.IListDiagnosticDataset);

    public override void Write(Utf8JsonWriter writer, IList<DiagnosticDataset> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, AppServiceSdkResultJsonContext.Default.IListDiagnosticDataset);
}
