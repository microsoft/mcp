// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Core.Areas.Subscription.Commands;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Commands;
using Azure.ResourceManager.Models;
using Azure.ResourceManager.Resources;
using Azure.ResourceManager.Resources.Models;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

public class SubscriptionListCommandTests : SubscriptionCommandUnitTestsBase<SubscriptionListCommand, IAzureService>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_SubscriptionMetadata_MatchesSerializedOutputSchema(bool includeMetadata)
    {
        var tenantId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Service.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([ResourceManagerModelFactory.SubscriptionData(
                subscriptionId: "sub1",
                displayName: "Subscription 1",
                state: includeMetadata ? SubscriptionState.Enabled : null,
                tenantId: includeMetadata ? tenantId : null)]);
        Service.GetDefaultSubscriptionId().Returns((string?)null);

        var result = await ExecuteCommandAsync();

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.NotNull(result.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Results.Write(writer);
        }
        using var document = JsonDocument.Parse(stream.ToArray());
        var payload = document.RootElement;
        var subscription = Assert.Single(payload.GetProperty("subscriptions").EnumerateArray());
        Assert.Equal("sub1", subscription.GetProperty("subscriptionId").GetString());
        Assert.Equal("Subscription 1", subscription.GetProperty("displayName").GetString());
        Assert.False(subscription.GetProperty("isDefault").GetBoolean());
        Assert.Equal(includeMetadata, subscription.TryGetProperty("state", out var state));
        Assert.Equal(includeMetadata, subscription.TryGetProperty("tenantId", out var tenant));
        if (includeMetadata)
        {
            Assert.Equal("Enabled", state.GetString());
            Assert.Equal(tenantId.ToString(), tenant.GetString());
        }
        Assert.Equal(includeMetadata ? 5 : 3, subscription.EnumerateObject().Count());

        var schema = OptionSchemaGenerator.CreateOutputSchema(
            SubscriptionJsonContext.Default.SubscriptionListCommandResult);
        var properties = Assert.IsType<JsonObject>(schema["properties"]);
        var subscriptionsSchema = Assert.IsType<JsonObject>(properties["subscriptions"]);
        var itemSchema = Assert.IsType<JsonObject>(subscriptionsSchema["items"]);
        var itemProperties = Assert.IsType<JsonObject>(itemSchema["properties"]);
        Assert.Equal(
            ["displayName", "isDefault", "state", "subscriptionId", "tenantId"],
            itemProperties.Select(property => property.Key).Order().ToArray());
        var required = Assert.IsType<JsonArray>(itemSchema["required"])
            .Select(property => property!.GetValue<string>()).ToArray();
        Assert.DoesNotContain("state", required);
        Assert.DoesNotContain("tenantId", required);
        Assert.Contains("isDefault", required);
        Assert.All(required, property => Assert.True(subscription.TryGetProperty(property, out _)));
    }

    [Fact]
    public async Task ExecuteAsync_NoParameters_ReturnsSubscriptions()
    {
        // Arrange
        var expectedSubscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2")
        };

        Service.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);
        Service.GetDefaultSubscriptionId().Returns((string?)null);

        // Act
        var result = await ExecuteCommandAsync();

        // Assert
        var subscriptions = ValidateAndDeserializeResponse(result, SubscriptionJsonContext.Default.SubscriptionListCommandResult);
        Assert.Equal(2, subscriptions.Subscriptions.Count);

        var first = subscriptions.Subscriptions[0];
        var second = subscriptions.Subscriptions[1];

        Assert.Equal("sub1", first.SubscriptionId);
        Assert.Equal("Subscription 1", first.DisplayName);
        Assert.False(first.IsDefault);
        Assert.Equal("sub2", second.SubscriptionId);
        Assert.Equal("Subscription 2", second.DisplayName);
        Assert.False(second.IsDefault);

        await Service.Received(1).GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WithTenantId_PassesTenantToService()
    {
        // Arrange
        var tenantId = "test-tenant-id";

        Service.GetSubscriptions(Arg.Is(tenantId), Arg.Any<CancellationToken>())
            .Returns([SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Sub1")]);
        Service.GetDefaultSubscriptionId().Returns((string?)null);

        // Act
        var result = await ExecuteCommandAsync("--tenant", tenantId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        await Service.Received(1).GetSubscriptions(
            Arg.Is(tenantId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptySubscriptionList_ReturnsNotNullResults()
    {
        // Arrange
        Service.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);
        Service.GetDefaultSubscriptionId().Returns((string?)null);

        // Act
        var result = await ExecuteCommandAsync();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.NotNull(result.Results);
        var payload = JsonSerializer.SerializeToElement(result.Results);
        Assert.Empty(payload.GetProperty("subscriptions").EnumerateArray());
    }

    [Fact]
    public async Task ExecuteAsync_ServiceThrowsException_ReturnsErrorInResponse()
    {
        // Arrange
        var expectedError = "Test error message";
        Service.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception(expectedError));

        // Act
        var result = await ExecuteCommandAsync();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.InternalServerError, result.Status);
        Assert.Contains(expectedError, result.Message);
    }

    [Fact]
    public async Task ExecuteAsync_WithDefaultSubscription_MarksDefaultSubscription()
    {
        // Arrange
        var expectedSubscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2")
        };

        Service
            .GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);
        Service.GetDefaultSubscriptionId().Returns("sub2");

        // Act
        var result = await ExecuteCommandAsync("");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.NotNull(result.Results);

        var jsonDoc = JsonDocument.Parse(JsonSerializer.Serialize(result.Results));
        var subscriptionsArray = jsonDoc.RootElement.GetProperty("subscriptions");

        Assert.Equal(2, subscriptionsArray.GetArrayLength());

        // Default subscription should be first
        var first = subscriptionsArray[0];
        Assert.Equal("sub2", first.GetProperty("subscriptionId").GetString());
        Assert.True(first.GetProperty("isDefault").GetBoolean());

        var second = subscriptionsArray[1];
        Assert.Equal("sub1", second.GetProperty("subscriptionId").GetString());
        Assert.False(second.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task ExecuteAsync_WithNoDefaultSubscription_AllSubscriptionsNotDefault()
    {
        // Arrange
        var expectedSubscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2")
        };

        Service.GetSubscriptions(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(expectedSubscriptions);
        Service.GetDefaultSubscriptionId().Returns((string?)null);

        // Act
        var result = await ExecuteCommandAsync();

        // Assert
        var subscriptions = ValidateAndDeserializeResponse(result, SubscriptionJsonContext.Default.SubscriptionListCommandResult);
        Assert.Equal(2, subscriptions.Subscriptions.Count);

        // No subscription should be marked as default
        Assert.All(subscriptions.Subscriptions, s => Assert.False(s.IsDefault));
    }

    [Fact]
    public void MapToSubscriptionInfos_WithDefaultSubscriptionId_DefaultIsFirst()
    {
        // Arrange
        var subscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub3", "Subscription 3")
        };

        // Act
        var result = SubscriptionListCommand.MapToSubscriptionInfos(subscriptions, "sub2");

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("sub2", result[0].SubscriptionId);
        Assert.True(result[0].IsDefault);
        Assert.False(result[1].IsDefault);
        Assert.False(result[2].IsDefault);
    }

    [Fact]
    public void MapToSubscriptionInfos_WithNoDefaultSubscriptionId_NoneMarkedDefault()
    {
        // Arrange
        var subscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2")
        };

        // Act
        var result = SubscriptionListCommand.MapToSubscriptionInfos(subscriptions, null);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, s => Assert.False(s.IsDefault));
    }

    [Fact]
    public void MapToSubscriptionInfos_WithNonMatchingDefaultId_NoneMarkedDefault()
    {
        // Arrange
        var subscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1"),
            SubscriptionTestHelpers.CreateSubscriptionData("sub2", "Subscription 2")
        };

        // Act
        var result = SubscriptionListCommand.MapToSubscriptionInfos(subscriptions, "non-existent");

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, s => Assert.False(s.IsDefault));
    }

    [Fact]
    public void MapToSubscriptionInfos_IncludesStateAndTenantId()
    {
        // Arrange
        var subscriptions = new List<SubscriptionData>
        {
            SubscriptionTestHelpers.CreateSubscriptionData("sub1", "Subscription 1")
        };

        // Act
        var result = SubscriptionListCommand.MapToSubscriptionInfos(subscriptions, null);

        // Assert
        Assert.Single(result);
        Assert.Equal("sub1", result[0].SubscriptionId);
        Assert.Equal("Subscription 1", result[0].DisplayName);
        Assert.NotNull(result[0].State);
        Assert.NotNull(result[0].TenantId);
    }
}
