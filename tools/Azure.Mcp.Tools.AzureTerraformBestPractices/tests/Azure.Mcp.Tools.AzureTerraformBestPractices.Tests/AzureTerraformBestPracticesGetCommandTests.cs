// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.AzureTerraformBestPractices.Commands;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models;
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

        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse));
        var envelope = wire.RootElement;
        Assert.Equal(["status", "message", "results", "duration"], envelope.EnumerateObject().Select(property => property.Name));
        Assert.Equal(200, envelope.GetProperty("status").GetInt32());
        Assert.Equal(string.Empty, envelope.GetProperty("message").GetString());
        Assert.Equal(response.Duration, envelope.GetProperty("duration").GetInt64());
        var results = envelope.GetProperty("results");
        Assert.Equal(["bestPractices"], results.EnumerateObject().Select(property => property.Name));
        Assert.Equal(1, results.GetProperty("bestPractices").GetArrayLength());
        Assert.Equal(result.BestPractices[0], results.GetProperty("bestPractices")[0].GetString());
    }

    [Theory]
    [InlineData("""{"bestPractices":["guidance"]}""", """{"bestPractices":["guidance"]}""")]
    [InlineData("""{"bestPractices":[]}""", """{"bestPractices":[]}""")]
    [InlineData("""{"bestPractices":null}""", "{}")]
    [InlineData("""{"bestPractices":["",null]}""", """{"bestPractices":["",null]}""")]
    public void ResultSerialization_UsesCamelCaseAndOmitsNullProperties(string input, string expectedResult)
    {
        var typeInfo = AzureTerraformBestPracticesJsonContext.Default.AzureTerraformBestPracticesGetCommandResult;
        var result = JsonSerializer.Deserialize(input, typeInfo);
        Assert.NotNull(result);

        var response = new CommandResponse
        {
            Results = ResponseResult.Create(result, typeInfo)
        };

        var actual = JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse);
        Assert.Equal("{\"status\":200,\"message\":\"\",\"results\":" + expectedResult + ",\"duration\":0}", actual);
    }

    [Fact]
    public void ResultTypeInfo_DoesNotAdvertiseStructuredOutput()
    {
        Assert.Null(((IBaseCommand)Command).ResultTypeInfo);
    }
}
