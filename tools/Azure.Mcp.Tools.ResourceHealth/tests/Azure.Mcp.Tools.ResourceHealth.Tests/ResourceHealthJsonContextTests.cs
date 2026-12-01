// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.ResourceHealth.Commands.AvailabilityStatus;
using Azure.Mcp.Tools.ResourceHealth.Commands.ServiceHealthEvents;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.ResourceHealth.Tests;

public sealed class ResourceHealthJsonContextTests
{
    [Fact]
    public void AvailabilityStatusResult_OmitsNullsAndPreservesPopulatedValues()
    {
        var result = new AvailabilityStatusGetCommand.AvailabilityStatusGetCommandResult(
            [new() { ResourceId = "resource1", AvailabilityState = "Available", Summary = "" }]);

        var output = JsonSerializer.SerializeToElement(
            ResponseResult.Create(result, ResourceHealthJsonContext.Default.AvailabilityStatusGetCommandResult));

        Assert.Equal(["statuses"], output.EnumerateObject().Select(static property => property.Name));
        var status = Assert.Single(output.GetProperty("statuses").EnumerateArray());
        Assert.Equal(["resourceId", "availabilityState", "summary"],
            status.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("resource1", status.GetProperty("resourceId").GetString());
        Assert.Equal("Available", status.GetProperty("availabilityState").GetString());
        Assert.Equal("", status.GetProperty("summary").GetString());
    }

    [Fact]
    public void ServiceHealthEventsResult_OmitsNullsAndPreservesEmptyCollections()
    {
        var result = new ServiceHealthEventsListCommand.ServiceHealthEventsListCommandResult(
            [new() { Id = "event1", Status = "Active", AffectedServices = [] }]);

        var output = JsonSerializer.SerializeToElement(
            ResponseResult.Create(result, ResourceHealthJsonContext.Default.ServiceHealthEventsListCommandResult));

        Assert.Equal(["events"], output.EnumerateObject().Select(static property => property.Name));
        var healthEvent = Assert.Single(output.GetProperty("events").EnumerateArray());
        Assert.Equal(["id", "status", "affectedServices"],
            healthEvent.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("event1", healthEvent.GetProperty("id").GetString());
        Assert.Equal("Active", healthEvent.GetProperty("status").GetString());
        Assert.Empty(healthEvent.GetProperty("affectedServices").EnumerateArray());
    }

    [Theory]
    [InlineData(true, "statuses", "availabilityState", "occurredTime")]
    [InlineData(false, "events", "affectedServices", "endTime")]
    public void ResultSchema_PreservesCamelCaseMetadata(
        bool availabilityStatus, string collectionName, string populatedProperty, string nullableProperty)
    {
        var typeInfo = availabilityStatus
            ? ResourceHealthJsonContext.Default.GetTypeInfo(typeof(AvailabilityStatusGetCommand.AvailabilityStatusGetCommandResult))
            : ResourceHealthJsonContext.Default.GetTypeInfo(typeof(ServiceHealthEventsListCommand.ServiceHealthEventsListCommandResult));
        Assert.NotNull(typeInfo);

        var schema = typeInfo.GetJsonSchemaAsNode();

        var properties = schema["properties"]!.AsObject();
        Assert.Contains(collectionName, properties.Select(static property => property.Key));
        var itemProperties = properties[collectionName]!["items"]!["properties"]!.AsObject();
        Assert.Contains(populatedProperty, itemProperties.Select(static property => property.Key));
        Assert.Contains(nullableProperty, itemProperties.Select(static property => property.Key));
        Assert.All(itemProperties, static property => Assert.True(char.IsLower(property.Key[0])));
    }
}
