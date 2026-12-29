// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.Deploy.Commands.Architecture;
using Azure.Mcp.Tools.Deploy.Options;
using Microsoft.Mcp.Tests.Client;
using Xunit;

namespace Azure.Mcp.Tools.Deploy.Tests.Commands.Architecture;


public class DiagramGenerateCommandTests : CommandUnitTestsBase<DiagramGenerateCommand, object>
{
    [Fact]
    public async Task GenerateArchitectureDiagram_ShouldReturnNoServiceDetected()
    {
        var response = await ExecuteCommandAsync(
            "--raw-mcp-tool-input", "{\"projectName\": \"test\",\"services\": []}");

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Contains("No service detected", response.Message);
    }

    [Fact]
    public async Task GenerateArchitectureDiagram_InvalidJsonInput()
    {
        var response = await ExecuteCommandAsync("--raw-mcp-tool-input", "test");

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("raw-mcp-tool-input must be valid JSON", response.Message);
    }

    [Fact]
    public async Task GenerateArchitectureDiagram_ShouldReturnEncryptedDiagramUrl()
    {
        var appTopology = new AppTopology()
        {
            WorkspaceFolder = "testWorkspace",
            ProjectName = "testProject",
            Services =
            [
                new()
                {
                    Name = "website",
                    AzureComputeHost = "appservice",
                    Language = "dotnet",
                    Port = "80",
                    Dependencies =
                    [
                        new() { Name = "store", ConnectionType = "system-identity", ServiceType = "azurestorageaccount" }
                    ],
                },
                new()
                {
                    Name = "frontend",
                    Path = "testWorkspace/web",
                    AzureComputeHost = "containerapp",
                    Language = "js",
                    Port = "8080",
                    Dependencies =
                    [
                        new() { Name = "backend", ConnectionType = "http", ServiceType = "containerapp" }
                    ]
                },
                new()
                {
                    Name = "backend",
                    Path = "testWorkspace/api",
                    AzureComputeHost = "containerapp",
                    Language = "python",
                    Port = "3000",
                    Dependencies =
                    [
                        new() { Name = "db", ConnectionType = "secret", ServiceType = "azurecosmosdb" },
                        new() { Name = "secretStore", ConnectionType = "system-identity", ServiceType = "azurekeyvault" }
                    ]
                },
                new()
                {
                    Name = "frontendservice",
                    Path = "testWorkspace/web",
                    AzureComputeHost = "aks",
                    Language = "ts",
                    Port = "3001",
                    Dependencies =
                    [
                        new() { Name = "backendservice", ConnectionType = "user-identity", ServiceType = "aks"}
                    ]
                },
                new()
                {
                    Name = "backendservice",
                    Path = "testWorkspace/api",
                    AzureComputeHost = "aks",
                    Language = "python",
                    Port = "3000",
                    Dependencies =
                    [
                        new() { Name = "database", ConnectionType = "user-identity", ServiceType = "azurecacheforredis" }
                    ]
                }
            ]
        };

        var response = await ExecuteCommandAsync("--raw-mcp-tool-input", JsonSerializer.Serialize(appTopology));

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        // Extract the URL from the response message
        var graphStartPattern = "```mermaid";
        var graphStartIndex = response.Message.IndexOf(graphStartPattern);
        Assert.True(graphStartIndex >= 0, "Graph data starting with '```mermaid' should be present in the response");

        // Extract the full graph (assuming it ends at whitespace or end of string)
        var graphStartPosition = graphStartIndex;
        var graphEndPosition = response.Message.IndexOf("```", graphStartIndex + 1);

        if (graphEndPosition == -1)
            graphEndPosition = response.Message.Length;

        var extractedGraph = response.Message.Substring(graphStartPosition, graphEndPosition - graphStartPosition);
        Assert.StartsWith(graphStartPattern, extractedGraph);
        Assert.NotEmpty(extractedGraph);
        Assert.Contains("website", extractedGraph);
        Assert.Contains("store", extractedGraph);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GenerateArchitectureDiagram_FunctionHostAndFunctionAppDependency_ShareOneNode(bool dependentServiceFirst)
    {
        // The topology schema uses "function" for azureComputeHost and "functionapp" for a dependency serviceType.
        // Both must point at the same node in the diagram.
        ServiceConfig web = new()
        {
            Name = "web",
            Path = "testWorkspace/web",
            AzureComputeHost = "appservice",
            Language = "ts",
            Port = "3000",
            Dependencies =
            [
                new() { Name = "orders", ConnectionType = "http", ServiceType = "functionapp" }
            ]
        };
        ServiceConfig orders = new()
        {
            Name = "orders",
            Path = "testWorkspace/orders",
            AzureComputeHost = "function",
            Language = "python",
            Port = "80",
        };
        var appTopology = new AppTopology()
        {
            WorkspaceFolder = "testWorkspace",
            ProjectName = "testProject",
            Services = dependentServiceFirst ? [web, orders] : [orders, web]
        };

        var response = await ExecuteCommandAsync("--raw-mcp-tool-input", JsonSerializer.Serialize(appTopology));

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        var graph = response.Message;
        Assert.Contains("svc-orders --> |\"hosted on\"| functionapp_orders", graph);
        Assert.Contains("appservice_web -.-> |\"http\"| functionapp_orders", graph);
        Assert.DoesNotContain("function_orders", graph);
        Assert.DoesNotContain("(function)", graph);
        Assert.Equal(1, CountOccurrences(graph, "functionapp_orders("));
    }

    [Fact]
    public async Task GenerateArchitectureDiagram_EmitsEachComputeResourceOnce()
    {
        var appTopology = new AppTopology()
        {
            WorkspaceFolder = "testWorkspace",
            ProjectName = "testProject",
            Services =
            [
                new() { Name = "web", AzureComputeHost = "containerapp", Language = "js", Port = "8080" },
                new() { Name = "api", AzureComputeHost = "appservice", Language = "python", Port = "80" }
            ]
        };

        var response = await ExecuteCommandAsync("--raw-mcp-tool-input", JsonSerializer.Serialize(appTopology));

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal(1, CountOccurrences(response.Message, "containerapp_web("));
        Assert.Equal(1, CountOccurrences(response.Message, "appservice_api("));
        Assert.Equal(1, CountOccurrences(response.Message, "subgraph acaenvironment"));
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }
        return count;
    }
}
