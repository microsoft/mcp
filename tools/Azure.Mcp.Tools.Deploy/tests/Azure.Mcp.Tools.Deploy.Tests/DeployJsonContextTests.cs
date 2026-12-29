// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Deploy.Commands;
using Azure.Mcp.Tools.Deploy.Models;
using Xunit;

namespace Azure.Mcp.Tools.Deploy.Tests;

public class DeployJsonContextTests
{
    [Fact]
    public void AppTopology_PreservesNestedCamelCaseContract()
    {
        const string json = """
            {"workspaceFolder":"workspace","projectName":"app","services":[{"name":"web","path":"src","language":"dotnet","port":"8080","azureComputeHost":"containerapp","dependencies":[{"name":"db","serviceType":"sql","connectionType":"secret","environmentVariables":["CONNECTION_STRING"]}],"settings":["setting"],"dockerSettings":{"dockerFilePath":"Dockerfile","dockerContext":"."}}]}
            """;

        var topology = JsonSerializer.Deserialize(json, DeployJsonContext.Default.AppTopology);

        Assert.NotNull(topology);
        Assert.Equal("workspace", topology.WorkspaceFolder);
        Assert.Equal("app", topology.ProjectName);
        var service = Assert.Single(topology.Services);
        Assert.Equal("web", service.Name);
        Assert.Equal("src", service.Path);
        Assert.Equal("dotnet", service.Language);
        Assert.Equal("8080", service.Port);
        Assert.Equal("containerapp", service.AzureComputeHost);
        var dependency = Assert.Single(service.Dependencies);
        Assert.Equal("db", dependency.Name);
        Assert.Equal("sql", dependency.ServiceType);
        Assert.Equal("secret", dependency.ConnectionType);
        Assert.Equal("CONNECTION_STRING", Assert.Single(dependency.EnvironmentVariables));
        Assert.Equal("setting", Assert.Single(service.Settings));
        Assert.NotNull(service.DockerSettings);
        Assert.Equal("Dockerfile", service.DockerSettings.DockerFilePath);
        Assert.Equal(".", service.DockerSettings.DockerContext);
        using var expected = JsonDocument.Parse(json);
        Assert.True(JsonElement.DeepEquals(
            expected.RootElement,
            JsonSerializer.SerializeToElement(topology, DeployJsonContext.Default.AppTopology)));
    }

    [Fact]
    public void AppTopology_OmitsNullProperties()
    {
        var topology = new Options.AppTopology { Services = [new()] };

        using var expected = JsonDocument.Parse(
            """{"services":[{"name":"","path":"","language":"","port":"","azureComputeHost":"","dependencies":[],"settings":[]}]}""");
        Assert.True(JsonElement.DeepEquals(
            expected.RootElement,
            JsonSerializer.SerializeToElement(topology, DeployJsonContext.Default.AppTopology)));
    }

    [Fact]
    public void MermaidData_PreservesNestedCamelCaseContract()
    {
        const string json = """{"code":"graph TD","mermaid":{"theme":"dark"}}""";

        var data = JsonSerializer.Deserialize(json, DeployJsonContext.Default.MermaidData);

        Assert.NotNull(data);
        Assert.Equal("graph TD", data.Code);
        Assert.Equal("dark", data.Mermaid.Theme);
        using var expected = JsonDocument.Parse(json);
        Assert.True(JsonElement.DeepEquals(
            expected.RootElement,
            JsonSerializer.SerializeToElement(data, DeployJsonContext.Default.MermaidData)));
        using var expectedConfig = JsonDocument.Parse("""{"theme":"default"}""");
        Assert.True(JsonElement.DeepEquals(
            expectedConfig.RootElement,
            JsonSerializer.SerializeToElement(new MermaidConfig(), DeployJsonContext.Default.MermaidConfig)));
    }
}
