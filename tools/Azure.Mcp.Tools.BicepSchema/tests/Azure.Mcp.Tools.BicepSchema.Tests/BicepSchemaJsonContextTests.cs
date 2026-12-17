// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.BicepSchema.Commands;
using Azure.Mcp.Tools.BicepSchema.Services.ResourceProperties.Entities;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.BicepSchema.Tests;

public class BicepSchemaJsonContextTests
{
    [Fact]
    public void ResponseResult_PreservesPreMigrationSerialization()
    {
        var properties = new List<PropertyInfo> { new("key", "string", null, null, null) };
        var result = new BicepSchemaGetCommand.BicepSchemaGetCommandResult(
        [
            new ResourceTypeEntity
            {
                Name = "Microsoft.Storage/storageAccounts@2024-01-01",
                BodyType = new ObjectTypeEntity { Name = "Body", Properties = properties },
                ReadableScopes = null
            },
            new ResourceFunctionTypeEntity
            {
                Name = "listKeys",
                ResourceType = "Microsoft.Storage/storageAccounts",
                ApiVersion = "2024-01-01",
                InputType = null,
                OutputType = "Keys"
            },
            new ObjectTypeEntity { Name = "Keys", Sensitive = false, Properties = [] },
            new DiscriminatedObjectTypeEntity { Name = "Union", Discriminator = "kind" }
        ]);

        var responseResult = ResponseResult.Create(result, BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            responseResult.Write(writer);
        }

        var actual = JsonNode.Parse(stream.ToArray());
        var expected = JsonNode.Parse("""
            {
              "BicepSchemaResult": [
                {
                  "$type": "Resource",
                  "name": "Microsoft.Storage/storageAccounts@2024-01-01",
                  "bodyType": {
                    "$type": "Object",
                    "name": "Body",
                    "properties": [ { "name": "key", "type": "string" } ]
                  },
                  "writableScopes": "Unknown"
                },
                {
                  "$type": "ResourceInstanceFunction",
                  "name": "listKeys",
                  "resourceType": "Microsoft.Storage/storageAccounts",
                  "apiVersion": "2024-01-01",
                  "inputType": null,
                  "outputType": "Keys"
                },
                { "$type": "Object", "name": "Keys", "properties": [], "sensitive": false },
                { "$type": "DiscriminatedObject", "name": "Union", "baseProperties": [], "elements": [], "discriminator": "kind" }
              ]
            }
            """);
        Assert.True(JsonNode.DeepEquals(expected, actual), actual?.ToJsonString());
    }

    [Fact]
    public void ResponseResult_WritesCamelCaseNamesForPopulatedOptionalProperties()
    {
        var result = new BicepSchemaGetCommand.BicepSchemaGetCommandResult(
        [
            new ResourceTypeEntity
            {
                Name = "Microsoft.Storage/storageAccounts@2024-01-01",
                BodyType = new ObjectTypeEntity
                {
                    Name = "Body",
                    Properties = [new("key", "string", "Key name.", "Required", "minLength: 1")],
                    AdditionalPropertiesType = "string",
                    Sensitive = true
                },
                WritableScopes = "ResourceGroup",
                ReadableScopes = "ResourceGroup"
            },
            new ResourceFunctionTypeEntity
            {
                Name = "listKeys",
                ResourceType = "Microsoft.Storage/storageAccounts",
                ApiVersion = "2024-01-01",
                InputType = "ListKeysInput",
                OutputType = "Keys"
            },
            new DiscriminatedObjectTypeEntity
            {
                Name = "Union",
                Discriminator = "kind",
                BaseProperties = [new("kind", "string", null, null, null)],
                Elements = [new ObjectTypeEntity { Name = "Variant" }]
            }
        ]);

        var responseResult = ResponseResult.Create(result, BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            responseResult.Write(writer);
        }

        var actual = JsonNode.Parse(stream.ToArray());
        var expected = JsonNode.Parse("""
            {
              "BicepSchemaResult": [
                {
                  "$type": "Resource",
                  "name": "Microsoft.Storage/storageAccounts@2024-01-01",
                  "bodyType": {
                    "$type": "Object",
                    "name": "Body",
                    "properties": [
                      { "name": "key", "type": "string", "description": "Key name.", "flags": "Required", "modifiers": "minLength: 1" }
                    ],
                    "additionalPropertiesType": "string",
                    "sensitive": true
                  },
                  "writableScopes": "ResourceGroup",
                  "readableScopes": "ResourceGroup"
                },
                {
                  "$type": "ResourceInstanceFunction",
                  "name": "listKeys",
                  "resourceType": "Microsoft.Storage/storageAccounts",
                  "apiVersion": "2024-01-01",
                  "inputType": "ListKeysInput",
                  "outputType": "Keys"
                },
                {
                  "$type": "DiscriminatedObject",
                  "name": "Union",
                  "baseProperties": [ { "name": "kind", "type": "string" } ],
                  "elements": [ { "$type": "Object", "name": "Variant", "properties": [] } ],
                  "discriminator": "kind"
                }
              ]
            }
            """);
        Assert.True(JsonNode.DeepEquals(expected, actual), actual?.ToJsonString());
    }

    [Fact]
    public void OutputSchema_PreservesPreMigrationResultPropertyName()
    {
        var schema = BicepSchemaJsonContext.Default.BicepSchemaGetCommandResult.GetJsonSchemaAsNode();
        var properties = schema["properties"]!.AsObject();
        Assert.Equal(["BicepSchemaResult"], properties.Select(static property => property.Key));

        var variants = properties["BicepSchemaResult"]!["items"]!["anyOf"]!.AsArray();
        var function = Assert.Single(variants, variant =>
            variant!["properties"]!["$type"]!["const"]!.GetValue<string>() == "ResourceInstanceFunction");
        Assert.True(function!["properties"]!.AsObject().ContainsKey("inputType"));
    }
}
