// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.BicepSchema.Commands;

namespace Azure.Mcp.Tools.BicepSchema.Tests;

// Serializes with the production BicepSchemaJsonContext metadata and options, varying only indentation.
internal static class ProductionJsonSerializer
{
    private static readonly JsonSerializerOptions s_indentedOptions = new(BicepSchemaJsonContext.Default.Options) { WriteIndented = true };

    public static string Serialize<T>(T value, bool indented = true)
    {
        var options = indented ? s_indentedOptions : BicepSchemaJsonContext.Default.Options;
        return JsonSerializer.Serialize(value, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));
    }
}
