// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Core.Areas.Group.Commands;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tests.Helpers;
using Microsoft.Mcp.Core.Models.ResourceGroup;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Group;

public class ResourceGroupListCommandTests : SubscriptionCommandUnitTestsBase<GroupListCommand, IAzureService>
{
    [Fact]
    public async Task ExecuteAsync_WritesNullPropertiesAndPreservesEmptyStrings()
    {
        Service.GetResourceGroups(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns([new ResourceGroupInfo("rg1", "group-id", null!), new ResourceGroupInfo("rg2", "other-id", "")]);

        var result = await ExecuteCommandAsync("--subscription", "test-subs-id");

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.NotNull(result.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Results.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var groups = document.RootElement.GetProperty("groups");
        Assert.Equal("rg1", groups[0].GetProperty("name").GetString());
        Assert.Equal("group-id", groups[0].GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, groups[0].GetProperty("location").ValueKind);
        Assert.Equal("", groups[1].GetProperty("location").GetString());
    }

    [Fact]
    public async Task ExecuteAsync_WithValidSubscription_ReturnsResourceGroups()
    {
        // Arrange
        var subscriptionId = "test-subs-id";
        var expectedGroups = new List<ResourceGroupInfo>
        {
            ResourceGroupTestHelpers.CreateResourceGroupInfo("rg1", subscriptionId, "East US"),
            ResourceGroupTestHelpers.CreateResourceGroupInfo("rg2", subscriptionId, "West US")
        };

        Service.GetResourceGroups(
            Arg.Is(subscriptionId),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedGroups);

        // Act
        var result = await ExecuteCommandAsync("--subscription", subscriptionId);

        // Assert
        var resultGroups = ValidateAndDeserializeResponse(result, GroupJsonContext.Default.Result);
        Assert.Equal(2, resultGroups.Groups.Count);

        var first = resultGroups.Groups[0];
        var second = resultGroups.Groups[1];

        Assert.Equal("rg1", first.Name);
        Assert.Equal("/subscriptions/test-subs-id/resourceGroups/rg1", first.Id);
        Assert.Equal("East US", first.Location);

        Assert.Equal("rg2", second.Name);
        Assert.Equal("/subscriptions/test-subs-id/resourceGroups/rg2", second.Id);
        Assert.Equal("West US", second.Location);

        await Service.Received(1).GetResourceGroups(
            Arg.Is(subscriptionId),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WithTenant_PassesTenantToService()
    {
        // Arrange
        var subscriptionId = "test-subs-id";
        var tenantId = "test-tenant-id";
        var expectedGroups = new List<ResourceGroupInfo>
        {
            ResourceGroupTestHelpers.CreateResourceGroupInfo("rg1", subscriptionId, "East US")
        };

        Service.GetResourceGroups(
            Arg.Is(subscriptionId),
            Arg.Is(tenantId),
            Arg.Any<CancellationToken>())
            .Returns(expectedGroups);

        // Act
        var result = await ExecuteCommandAsync("--subscription", subscriptionId, "--tenant", tenantId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        await Service.Received(1).GetResourceGroups(
            Arg.Is(subscriptionId),
            Arg.Is(tenantId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyResourceGroupList_ReturnsEmptyResults()
    {
        // Arrange
        var subscriptionId = "test-subs-id";
        Service.GetResourceGroups(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var result = await ExecuteCommandAsync("--subscription", subscriptionId);

        // Assert
        var resultGroups = ValidateAndDeserializeResponse(result, GroupJsonContext.Default.Result);
        Assert.Empty(resultGroups.Groups);
    }

    [Fact]
    public async Task ExecuteAsync_ServiceThrowsException_ReturnsErrorInResponse()
    {
        // Arrange
        var subscriptionId = "test-subs-id";
        var expectedError = "Test error message";
        Service.GetResourceGroups(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception(expectedError));

        // Act
        var result = await ExecuteCommandAsync("--subscription", subscriptionId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.InternalServerError, result.Status);
        Assert.Contains(expectedError, result.Message);
    }
}
