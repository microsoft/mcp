// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Commands;

/// <summary>
/// Serializes SDK diagnostic datasets independently of <see cref="AppServiceJsonContext"/>'s naming and null policies.
/// SDK models cannot carry property-level attributes, so this keeps their PascalCase names and written nulls, and
/// reads them case-sensitively without populating the get-only Columns and Rows collections.
/// </summary>
internal sealed class DiagnosticDatasetJsonConverter : JsonConverter<DiagnosticDataset>
{
    public override DiagnosticDataset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var dataset = new DiagnosticDataset();
        ReadObject(ref reader, ref dataset, static (ref Utf8JsonReader reader, ref DiagnosticDataset dataset, string name) =>
        {
            switch (name)
            {
                case nameof(DiagnosticDataset.Table):
                    dataset.Table = ReadTable(ref reader);
                    return true;
                case nameof(DiagnosticDataset.RenderingProperties):
                    dataset.RenderingProperties = ReadRendering(ref reader);
                    return true;
                default:
                    return false;
            }
        });
        return dataset;
    }

    public override void Write(Utf8JsonWriter writer, DiagnosticDataset value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        writer.WritePropertyName(nameof(DiagnosticDataset.Table));
        WriteTable(writer, value.Table);

        writer.WritePropertyName(nameof(DiagnosticDataset.RenderingProperties));
        WriteRendering(writer, value.RenderingProperties);

        writer.WriteEndObject();
    }

    private delegate bool PropertyReader<T>(ref Utf8JsonReader reader, ref T target, string name);

    private static void ReadObject<T>(ref Utf8JsonReader reader, ref T target, PropertyReader<T> readProperty)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException($"Expected {JsonTokenType.StartObject} but found {reader.TokenType}.");
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString()!;
            reader.Read();
            if (!readProperty(ref reader, ref target, name))
            {
                reader.Skip();
            }
        }
    }

    private static DataTableResponseObject? ReadTable(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        var table = new DataTableResponseObject();
        ReadObject(ref reader, ref table, static (ref Utf8JsonReader reader, ref DataTableResponseObject table, string name) =>
        {
            if (name != nameof(DataTableResponseObject.TableName))
            {
                return false;
            }

            table.TableName = ReadString(ref reader);
            return true;
        });
        return table;
    }

    private static DiagnosticDataRendering? ReadRendering(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        var rendering = new DiagnosticDataRendering();
        ReadObject(ref reader, ref rendering, static (ref Utf8JsonReader reader, ref DiagnosticDataRendering rendering, string name) =>
        {
            switch (name)
            {
                case nameof(DiagnosticDataRendering.RenderingType):
                    rendering.RenderingType = reader.TokenType switch
                    {
                        JsonTokenType.Null => null,
                        JsonTokenType.Number => (DiagnosticDataRenderingType)reader.GetInt32(),
                        _ => throw new JsonException($"Expected a number for {nameof(DiagnosticDataRendering.RenderingType)} but found {reader.TokenType}.")
                    };
                    return true;
                case nameof(DiagnosticDataRendering.Title):
                    rendering.Title = ReadString(ref reader);
                    return true;
                case nameof(DiagnosticDataRendering.Description):
                    rendering.Description = ReadString(ref reader);
                    return true;
                default:
                    return false;
            }
        });
        return rendering;
    }

    private static string? ReadString(ref Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.Null ? null : reader.GetString();

    private static void WriteTable(Utf8JsonWriter writer, DataTableResponseObject? table)
    {
        if (table is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WriteString(nameof(DataTableResponseObject.TableName), table.TableName);

        writer.WritePropertyName(nameof(DataTableResponseObject.Columns));
        if (table.Columns is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStartArray();
            foreach (var column in table.Columns)
            {
                if (column is null)
                {
                    writer.WriteNullValue();
                    continue;
                }

                writer.WriteStartObject();
                writer.WriteString(nameof(DataTableResponseColumn.ColumnName), column.ColumnName);
                writer.WriteString(nameof(DataTableResponseColumn.DataType), column.DataType);
                writer.WriteString(nameof(DataTableResponseColumn.ColumnType), column.ColumnType);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }

        writer.WritePropertyName(nameof(DataTableResponseObject.Rows));
        if (table.Rows is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStartArray();
            foreach (var row in table.Rows)
            {
                if (row is null)
                {
                    writer.WriteNullValue();
                    continue;
                }

                writer.WriteStartArray();
                foreach (var cell in row)
                {
                    writer.WriteStringValue(cell);
                }
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteRendering(Utf8JsonWriter writer, DiagnosticDataRendering? rendering)
    {
        if (rendering is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WritePropertyName(nameof(DiagnosticDataRendering.RenderingType));
        if (rendering.RenderingType is { } renderingType)
        {
            writer.WriteNumberValue((int)renderingType);
        }
        else
        {
            writer.WriteNullValue();
        }

        writer.WriteString(nameof(DiagnosticDataRendering.Title), rendering.Title);
        writer.WriteString(nameof(DiagnosticDataRendering.Description), rendering.Description);
        writer.WriteEndObject();
    }
}
