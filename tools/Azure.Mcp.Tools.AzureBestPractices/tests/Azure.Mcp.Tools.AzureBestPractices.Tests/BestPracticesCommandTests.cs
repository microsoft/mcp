// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.AzureBestPractices.Commands;
using Microsoft.Mcp.Tests.Client;
using Xunit;

namespace Azure.Mcp.Tools.AzureBestPractices.Tests;

public class BestPracticesCommandTests : CommandUnitTestsBase<BestPracticesCommand, object>
{
    [Fact]
    public async Task ExecuteAsync_GeneralCodeGeneration_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "general", "--action", "code-generation");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("Implement retry logic with exponential backoff for transient failures", result.BestPractices[0]);
        Assert.Contains("Managed Identity (Azure-hosted)", result.BestPractices[0]);

        var output = JsonSerializer.SerializeToElement(response.Results);
        var property = Assert.Single(output.EnumerateObject());
        Assert.Equal("bestPractices", property.Name);
        Assert.Equal(result.BestPractices[0], Assert.Single(property.Value.EnumerateArray()).GetString());
    }

    [Fact]
    public async Task ExecuteAsync_GeneralDeployment_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "general", "--action", "deployment");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("Your IaC files must include:", result.BestPractices[0]);
        Assert.Contains("Quality requirements for IaC files:", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_AzureFunctionsCodeGeneration_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "azurefunctions", "--action", "code-generation");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("Use the latest programming models (v4 for TypeScript/JavaScript, v2 for Python)", result.BestPractices[0]);
        Assert.Contains("Azure Functions Core Tools for creating Function Apps", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_AzureFunctionsDeployment_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "azurefunctions", "--action", "deployment");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("Flex Consumption plan (FC1)", result.BestPractices[0]);
        Assert.Contains("Always use Linux OS for Python", result.BestPractices[0]);
        Assert.Contains("Function authentication", result.BestPractices[0]);
        Assert.Contains("Application Insights", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_StaticWebAppAll_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "static-web-app", "--action", "all");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("Deployment Path Selection", result.BestPractices[0]);
        Assert.Contains("**PREFERRED PATH: Azure Developer CLI (azd)**", result.BestPractices[0]);
        Assert.Contains("**ALTERNATIVE PATH: SWA CLI**", result.BestPractices[0]);
        Assert.Contains("npx swa deploy --env production", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_CodingAgentAll_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "coding-agent", "--action", "all");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        Assert.Contains("azd coding-agent config", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidResource_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--resource", "invalid", "--action", "code-generation");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Invalid resource", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_StaticWebAppWithInvalidAction_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--resource", "static-web-app", "--action", "code-generation");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("The 'static-web-app' resource only supports 'all' action", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_CodingAgentWithInvalidAction_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--resource", "coding-agent", "--action", "code-generation");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("The 'coding-agent' resource only supports 'all' action", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidAction_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--resource", "general", "--action", "invalid");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Invalid action", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_GeneralWithAllAction_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "general", "--action", "all");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        // Should contain content from both code-generation and deployment files
        Assert.Contains("Implement retry logic with exponential backoff for transient failures", result.BestPractices[0]);
        Assert.Contains("Managed Identity (Azure-hosted)", result.BestPractices[0]);
        Assert.Contains("Your IaC files must include:", result.BestPractices[0]);
        Assert.Contains("Quality requirements for IaC files:", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_AzureFunctionsWithAllAction_ReturnsAzureBestPractices()
    {
        var response = await ExecuteCommandAsync("--resource", "azurefunctions", "--action", "all");

        // Assert
        var result = ValidateAndDeserializeResponse(response, AzureBestPracticesJsonContext.Default.BestPracticesCommandResult);

        // Should contain content from both code-generation and deployment files
        Assert.Contains("Use the latest programming models (v4 for TypeScript/JavaScript, v2 for Python)", result.BestPractices[0]);
        Assert.Contains("Azure Functions Core Tools for creating Function Apps", result.BestPractices[0]);
        Assert.Contains("Flex Consumption plan (FC1)", result.BestPractices[0]);
        Assert.Contains("Always use Linux OS for Python", result.BestPractices[0]);
        Assert.Contains("Function authentication", result.BestPractices[0]);
        Assert.Contains("Application Insights", result.BestPractices[0]);
    }

    [Fact]
    public async Task ExecuteAsync_MissingResource_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--action", "code-generation");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Missing Required options: --resource", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_MissingAction_ReturnsBadRequest()
    {
        var response = await ExecuteCommandAsync("--resource", "general");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Missing Required options: --action", response.Message);
    }
}
