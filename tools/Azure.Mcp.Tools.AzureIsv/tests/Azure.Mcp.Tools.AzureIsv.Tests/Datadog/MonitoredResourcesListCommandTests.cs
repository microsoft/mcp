// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AzureIsv.Commands.Datadog;
using Azure.Mcp.Tools.AzureIsv.Services;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureIsv.Tests.Datadog;

public class MonitoredResourcesListCommandTests : SubscriptionCommandUnitTestsBase<MonitoredResourcesListCommand, IDatadogService>
{
    [Fact]
    public async Task ExecuteAsync_ReturnsResources_WhenResourcesExist()
    {
        var expectedResources = new List<string>
        {
            "/subscriptions/1234/resourceGroups/rg-demo/providers/Microsoft.Datadog/monitors/app-demo-1",
            "/subscriptions/1234/resourceGroups/rg-demo/providers/Microsoft.Datadog/monitors/vm-demo-2"
        };
        Service.ListMonitoredResources(Arg.Is("rg1"), Arg.Is("sub123"), Arg.Is("datadog1"), Arg.Any<CancellationToken>())
            .Returns(expectedResources);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--datadog-resource", "datadog1");

        // Assert
        Assert.NotNull(response);
        Assert.NotNull(response.Results);
        using var result = SerializeResult(response.Results);
        var resources = Assert.Single(result.RootElement.EnumerateObject());
        Assert.Equal("resources", resources.Name);
        Assert.Equal(expectedResources, resources.Value.EnumerateArray().Select(resource => resource.GetString()));
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoResources()
    {
        // Arrange
        Service.ListMonitoredResources("rg1", "sub123", "datadog1", Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--datadog-resource", "datadog1");

        // Assert
        Assert.NotNull(response);
        Assert.NotNull(response.Results);
        using var result = SerializeResult(response.Results);
        Assert.Equal(
            "No monitored resources found for the specified Datadog resource.",
            Assert.Single(result.RootElement.GetProperty("resources").EnumerateArray()).GetString());
    }

    [Fact]
    public void SerializeResult_PreservesNullResources()
    {
        var response = ResponseResult.Create(
            new MonitoredResourcesListCommand.MonitoredResourcesListResult(null!),
            DatadogJsonContext.Default.MonitoredResourcesListResult);

        using var result = SerializeResult(response);

        Assert.Equal(JsonValueKind.Null, result.RootElement.GetProperty("resources").ValueKind);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesException()
    {
        // Arrange
        var expectedError = "Missing required arguments: datadog-resource";
        Service.ListMonitoredResources("rg1", "sub123", "datadog1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception(expectedError));

        // Act
        var response = await ExecuteCommandAsync(
            "--subscription", "sub123",
            "--resource-group", "rg1",
            "--datadog-resource", "datadog1");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.StartsWith(expectedError, response.Message);
    }

    private static JsonDocument SerializeResult(ResponseResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Write(writer);
        }

        return JsonDocument.Parse(stream.ToArray());
    }
}
