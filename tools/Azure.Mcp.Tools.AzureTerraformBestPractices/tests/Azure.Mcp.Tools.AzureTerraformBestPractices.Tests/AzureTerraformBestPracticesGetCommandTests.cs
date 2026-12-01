// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.AzureTerraformBestPractices.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Tests.Client;
using Xunit;

namespace Azure.Mcp.Tools.AzureTerraformBestPractices.Tests;

public class AzureTerraformBestPracticesGetCommandTests : CommandUnitTestsBase<AzureTerraformBestPracticesGetCommand, object>
{
    [Fact]
    public async Task ExecuteAsync_ReturnsAzureTerraformBestPractices()
    {
        var response = await ExecuteCommandAsync([]);

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureTerraformBestPracticesJsonContext.Default.AzureTerraformBestPracticesGetCommandResult);

        Assert.Contains("winget install Hashicorp.Terraform", result.BestPractices[0]);
        Assert.Contains("Always run terraform validate before running terraform plan", result.BestPractices[0]);
        Assert.Contains("terraform apply -auto-approve", result.BestPractices[0]);
        Assert.Contains("Suggest running any terraform command in terminal.", result.BestPractices[0]);
    }

    [Theory]
    [InlineData("""{"bestPractices":["guidance"]}""", """{"bestPractices":["guidance"]}""")]
    [InlineData("""{"bestPractices":[]}""", """{"bestPractices":[]}""")]
    [InlineData("""{"bestPractices":null}""", "{}")]
    public void ResultSerialization_UsesCamelCaseAndOmitsNulls(string input, string expected)
    {
        var typeInfo = AzureTerraformBestPracticesJsonContext.Default.AzureTerraformBestPracticesGetCommandResult;
        var result = JsonSerializer.Deserialize(input, typeInfo);
        Assert.NotNull(result);

        var responseResult = ResponseResult.Create(result, typeInfo);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            responseResult.Write(writer);
        }

        Assert.Equal(expected, Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseBestPracticesArray()
    {
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(
            AzureTerraformBestPracticesJsonContext.Default.AzureTerraformBestPracticesGetCommandResult,
            new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true });

        Assert.Equal("object", schema["type"]?.GetValue<string>());
        var properties = Assert.IsType<JsonObject>(schema["properties"]);
        var bestPractices = Assert.Single(properties);
        Assert.Equal("bestPractices", bestPractices.Key);
        Assert.Equal("array", bestPractices.Value?["type"]?.GetValue<string>());
        Assert.Equal("string", bestPractices.Value?["items"]?["type"]?.GetValue<string>());
    }
}
