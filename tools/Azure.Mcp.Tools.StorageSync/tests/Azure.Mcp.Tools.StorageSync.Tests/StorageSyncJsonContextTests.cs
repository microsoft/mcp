// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.StorageSync.Commands.CloudEndpoint;
using Azure.Mcp.Tools.StorageSync.Commands.RegisteredServer;
using Azure.Mcp.Tools.StorageSync.Commands.ServerEndpoint;
using Azure.Mcp.Tools.StorageSync.Commands.StorageSyncService;
using Azure.Mcp.Tools.StorageSync.Commands.SyncGroup;
using Azure.Mcp.Tools.StorageSync.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.StorageSync.Tests;

public sealed class StorageSyncJsonContextTests
{
    [Fact]
    public void CloudEndpointResult_OmitsNullsAndPreservesZero()
    {
        AssertPayload(
            new CloudEndpointGetCommand.CloudEndpointGetCommandResult(
                [new(Name: "cloud", ChangeEnumerationIntervalDays: 0)]),
            StorageSyncJsonContext.Default.CloudEndpointGetCommandResult,
            """{"results":[{"name":"cloud","changeEnumerationIntervalDays":0}]}""");
    }

    [Fact]
    public void RegisteredServerResult_OmitsNullsAndPreservesExplicitNamesAndDefaults()
    {
        AssertPayload(
            new RegisteredServerGetCommand.RegisteredServerGetCommandResult(
                [new(ServerOSVersion: "Windows Server", ServerManagementErrorCode: 0, UseIdentity: false)]),
            StorageSyncJsonContext.Default.RegisteredServerGetCommandResult,
            """{"results":[{"serverOsVersion":"Windows Server","serverManagementErrorCode":0,"useIdentity":false}]}""");
    }

    [Fact]
    public void ServerEndpointResult_OmitsNestedNullsAndPreservesProgressDefaults()
    {
        AssertPayload(
            new ServerEndpointGetCommand.ServerEndpointGetCommandResult(
                [new(Name: "server", SyncStatus: new(
                    UploadActivity: new(AppliedItemCount: 0, IsRemainingFinal: false, RecentItemsPerSecond: 0)))]),
            StorageSyncJsonContext.Default.ServerEndpointGetCommandResult,
            """{"results":[{"name":"server","syncStatus":{"uploadActivity":{"appliedItemCount":0,"isRemainingFinal":false,"recentItemsPerSecond":0}}}]}""");
    }

    [Fact]
    public void ServiceResult_OmitsNestedNullsAndPreservesDefaultsAndTagKeys()
    {
        AssertPayload(
            new StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult(
                new(Name: "service", Tags: new() { ["PreserveTagCase"] = "value" },
                    Properties: new(StorageSyncServiceStatus: 0, UseIdentity: false))),
            StorageSyncJsonContext.Default.StorageSyncServiceCreateCommandResult,
            """{"result":{"name":"service","tags":{"PreserveTagCase":"value"},"properties":{"storageSyncServiceStatus":0,"useIdentity":false}}}""");
    }

    [Fact]
    public void SyncGroupResult_OmitsNullsAndUsesCamelCaseWrapper()
    {
        AssertPayload(
            new SyncGroupCreateCommand.SyncGroupCreateCommandResult(new(Name: "group")),
            StorageSyncJsonContext.Default.SyncGroupCreateCommandResult,
            """{"result":{"name":"group"}}""");
    }

    [Fact]
    public void EmptyListResult_PreservesEmptyCollection()
    {
        AssertPayload(
            new SyncGroupGetCommand.SyncGroupGetCommandResult([]),
            StorageSyncJsonContext.Default.SyncGroupGetCommandResult,
            """{"results":[]}""");
    }

    [Fact]
    public void DeleteResult_PreservesMessageAndUsesCamelCaseWrapper()
    {
        AssertPayload(
            new ServerEndpointDeleteCommand.ServerEndpointDeleteCommandResult("Server endpoint deleted successfully"),
            StorageSyncJsonContext.Default.ServerEndpointDeleteCommandResult,
            """{"message":"Server endpoint deleted successfully"}""");
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseAndExplicitPropertyNames()
    {
        var schema = StorageSyncJsonContext.Default.RegisteredServerGetCommandResult.GetJsonSchemaAsNode();
        var properties = schema["properties"]!.AsObject();
        Assert.Equal(["results"], properties.Select(static property => property.Key));

        var serverProperties = properties["results"]!["items"]!["properties"]!.AsObject();
        Assert.True(serverProperties.ContainsKey("serverOsVersion"));
        Assert.True(serverProperties.ContainsKey("useIdentity"));
        Assert.False(serverProperties.ContainsKey("ServerOSVersion"));
        Assert.False(serverProperties.ContainsKey("serverOSVersion"));
        Assert.False(serverProperties.ContainsKey("UseIdentity"));
    }

    [Fact]
    public void ResultSchema_PreservesNestedProgressFieldNamesAndTypes()
    {
        var schema = StorageSyncJsonContext.Default.ServerEndpointGetCommandResult.GetJsonSchemaAsNode();
        var endpointProperties = schema["properties"]!["results"]!["items"]!["properties"]!;
        var activityProperties = endpointProperties["syncStatus"]!["properties"]!["uploadActivity"]!["properties"]!;

        Assert.Equal("integer", activityProperties["appliedItemCount"]!["type"]![0]!.GetValue<string>());
        Assert.Equal("boolean", activityProperties["isRemainingFinal"]!["type"]![0]!.GetValue<string>());
        Assert.Equal("number", activityProperties["recentItemsPerSecond"]!["type"]![0]!.GetValue<string>());
    }

    private static void AssertPayload<T>(T result, JsonTypeInfo<T> typeInfo, string expectedJson)
    {
        var response = ResponseResult.Create(result, typeInfo);
        var actual = JsonSerializer.SerializeToElement(response);
        using var expected = JsonDocument.Parse(expectedJson);

        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual), actual.GetRawText());
    }
}
