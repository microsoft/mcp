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

public sealed class StorageSyncJsonContextTests()
{
    private static readonly StorageSyncJsonContext LegacyContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    });

    [Fact]
    public void CloudEndpointResult_PreservesNullsAndZero()
    {
        var result = AssertLegacyPayload(
            new CloudEndpointGetCommand.CloudEndpointGetCommandResult(
                [new(Name: "cloud", ChangeEnumerationIntervalDays: 0), new()]),
            StorageSyncJsonContext.Default.CloudEndpointGetCommandResult);

        var endpoint = result.GetProperty("results")[0];
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("id").ValueKind);
        Assert.Equal("cloud", endpoint.GetProperty("name").GetString());
        Assert.Equal(0, endpoint.GetProperty("changeEnumerationIntervalDays").GetInt32());
    }

    [Fact]
    public void RegisteredServerResult_PreservesNullsExplicitNamesAndDefaults()
    {
        var result = AssertLegacyPayload(
            new RegisteredServerGetCommand.RegisteredServerGetCommandResult(
                [new(ServerOSVersion: "Windows Server", ServerManagementErrorCode: 0, UseIdentity: false), new()]),
            StorageSyncJsonContext.Default.RegisteredServerGetCommandResult);

        var server = result.GetProperty("results")[0];
        Assert.Equal(JsonValueKind.Null, server.GetProperty("serverName").ValueKind);
        Assert.Equal("Windows Server", server.GetProperty("serverOsVersion").GetString());
        Assert.False(server.TryGetProperty("serverOSVersion", out _));
        Assert.Equal(0, server.GetProperty("serverManagementErrorCode").GetInt32());
        Assert.False(server.GetProperty("useIdentity").GetBoolean());
    }

    [Fact]
    public void ServerEndpointResult_PreservesNestedNullsAndProgressDefaults()
    {
        var result = AssertLegacyPayload(
            new ServerEndpointGetCommand.ServerEndpointGetCommandResult(
                [new(Name: "server", SyncStatus: new(
                    UploadActivity: new(AppliedItemCount: 0, IsRemainingFinal: false, RecentItemsPerSecond: 0)),
                    CloudTiering: new(VolumeFreeSpacePercent: 0),
                    OfflineDataTransfer: new(ShareName: string.Empty),
                    SyncPolicies: new(),
                    RecallStatus: new(RecallErrors: [new(ErrorCode: 0, Count: 0)]))]),
            StorageSyncJsonContext.Default.ServerEndpointGetCommandResult);

        var endpoint = result.GetProperty("results")[0];
        var status = endpoint.GetProperty("syncStatus");
        var upload = status.GetProperty("uploadActivity");
        Assert.Equal(JsonValueKind.Null, status.GetProperty("downloadActivity").ValueKind);
        Assert.Equal(JsonValueKind.Null, upload.GetProperty("timestamp").ValueKind);
        Assert.Equal(0, upload.GetProperty("appliedItemCount").GetInt64());
        Assert.False(upload.GetProperty("isRemainingFinal").GetBoolean());
        Assert.Equal(0, upload.GetProperty("recentItemsPerSecond").GetDouble());
        Assert.Equal(0, endpoint.GetProperty("cloudTiering").GetProperty("volumeFreeSpacePercent").GetInt32());
        Assert.Equal(string.Empty, endpoint.GetProperty("offlineDataTransfer").GetProperty("shareName").GetString());
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("syncPolicies").GetProperty("localCacheMode").ValueKind);
        Assert.Equal(0, endpoint.GetProperty("recallStatus").GetProperty("recallErrors")[0].GetProperty("errorCode").GetInt64());
    }

    [Fact]
    public void ServerEndpointResult_PreservesNullNestedObjects()
    {
        var result = AssertLegacyPayload(
            new ServerEndpointGetCommand.ServerEndpointGetCommandResult([new(Name: "server")]),
            StorageSyncJsonContext.Default.ServerEndpointGetCommandResult);

        var endpoint = result.GetProperty("results")[0];
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("syncStatus").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("cloudTiering").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("offlineDataTransfer").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("syncPolicies").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoint.GetProperty("recallStatus").ValueKind);
    }

    [Fact]
    public void ServerEndpointResult_PreservesAllNullNestedProperties()
    {
        var result = AssertLegacyPayload(
            new ServerEndpointGetCommand.ServerEndpointGetCommandResult(
            [
                new(SyncStatus: new(UploadActivity: new(), DownloadActivity: new()),
                    CloudTiering: new(), OfflineDataTransfer: new(), SyncPolicies: new(),
                    RecallStatus: new(RecallErrors: [new()])),
                new(SyncStatus: new(), RecallStatus: new())
            ]),
            StorageSyncJsonContext.Default.ServerEndpointGetCommandResult);

        var endpoints = result.GetProperty("results");
        Assert.Equal(JsonValueKind.Null, endpoints[0].GetProperty("syncStatus")
            .GetProperty("uploadActivity").GetProperty("isRemainingFinal").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoints[0].GetProperty("recallStatus")
            .GetProperty("recallErrors")[0].GetProperty("errorCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoints[1].GetProperty("syncStatus").GetProperty("uploadActivity").ValueKind);
        Assert.Equal(JsonValueKind.Null, endpoints[1].GetProperty("recallStatus").GetProperty("recallErrors").ValueKind);
    }

    [Fact]
    public void ServiceResult_PreservesNestedNullsDefaultsAndTagKeys()
    {
        var result = AssertLegacyPayload(
            new StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult(
                new(Name: "service", Tags: new() { ["PreserveTagCase"] = "value", ["NullTag"] = null! },
                    Identity: new(),
                    Properties: new(StorageSyncServiceStatus: 0, UseIdentity: false))),
            StorageSyncJsonContext.Default.StorageSyncServiceCreateCommandResult);

        var service = result.GetProperty("result");
        Assert.Equal(JsonValueKind.Null, service.GetProperty("identity").GetProperty("principalId").ValueKind);
        Assert.Equal("value", service.GetProperty("tags").GetProperty("PreserveTagCase").GetString());
        Assert.Equal(JsonValueKind.Null, service.GetProperty("tags").GetProperty("NullTag").ValueKind);
        Assert.Equal(0, service.GetProperty("properties").GetProperty("storageSyncServiceStatus").GetInt32());
        Assert.False(service.GetProperty("properties").GetProperty("useIdentity").GetBoolean());
    }

    [Fact]
    public void ServiceResult_PreservesNullNestedObjects()
    {
        var result = AssertLegacyPayload(
            new StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult(new()),
            StorageSyncJsonContext.Default.StorageSyncServiceCreateCommandResult);

        var service = result.GetProperty("result");
        Assert.Equal(JsonValueKind.Null, service.GetProperty("tags").ValueKind);
        Assert.Equal(JsonValueKind.Null, service.GetProperty("identity").ValueKind);
        Assert.Equal(JsonValueKind.Null, service.GetProperty("properties").ValueKind);
    }

    [Fact]
    public void ServiceResult_PreservesAllNullNestedProperties()
    {
        var result = AssertLegacyPayload(
            new StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult(new(Identity: new(), Properties: new())),
            StorageSyncJsonContext.Default.StorageSyncServiceCreateCommandResult);

        var service = result.GetProperty("result");
        Assert.Equal(JsonValueKind.Null, service.GetProperty("identity").GetProperty("type").ValueKind);
        Assert.Equal(JsonValueKind.Null, service.GetProperty("properties").GetProperty("useIdentity").ValueKind);
    }

    [Fact]
    public void SyncGroupResult_PreservesNullsAndCamelCaseWrapper()
    {
        var result = AssertLegacyPayload(
            new SyncGroupCreateCommand.SyncGroupCreateCommandResult(new(Name: "group")),
            StorageSyncJsonContext.Default.SyncGroupCreateCommandResult);

        var group = result.GetProperty("result");
        Assert.Equal("group", group.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, group.GetProperty("uniqueId").ValueKind);

        var empty = AssertLegacyPayload(
            new SyncGroupCreateCommand.SyncGroupCreateCommandResult(new()),
            StorageSyncJsonContext.Default.SyncGroupCreateCommandResult);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("result").GetProperty("name").ValueKind);
    }

    [Fact]
    public void EmptyListResult_PreservesEmptyCollection()
    {
        var result = AssertLegacyPayload(
            new SyncGroupGetCommand.SyncGroupGetCommandResult([]),
            StorageSyncJsonContext.Default.SyncGroupGetCommandResult);

        Assert.Empty(result.GetProperty("results").EnumerateArray());
    }

    [Fact]
    public void DeleteResult_PreservesMessageAndUsesCamelCaseWrapper()
    {
        var result = AssertLegacyPayload(
            new ServerEndpointDeleteCommand.ServerEndpointDeleteCommandResult("Server endpoint deleted successfully"),
            StorageSyncJsonContext.Default.ServerEndpointDeleteCommandResult);

        Assert.Equal("Server endpoint deleted successfully", result.GetProperty("message").GetString());
    }

    [Fact]
    public void ResultWrappers_OmitNullNonNullableProperties()
    {
        AssertNullPropertyOmitted(new CloudEndpointCreateCommand.CloudEndpointCreateCommandResult(null!), StorageSyncJsonContext.Default.CloudEndpointCreateCommandResult, "result");
        AssertNullPropertyOmitted(new CloudEndpointDeleteCommand.CloudEndpointDeleteCommandResult(null!), StorageSyncJsonContext.Default.CloudEndpointDeleteCommandResult, "message");
        AssertNullPropertyOmitted(new CloudEndpointGetCommand.CloudEndpointGetCommandResult(null!), StorageSyncJsonContext.Default.CloudEndpointGetCommandResult, "results");
        AssertNullPropertyOmitted(new CloudEndpointTriggerChangeDetectionCommand.CloudEndpointTriggerChangeDetectionCommandResult(null!), StorageSyncJsonContext.Default.CloudEndpointTriggerChangeDetectionCommandResult, "message");
        AssertNullPropertyOmitted(new CloudEndpointUpdateCommand.CloudEndpointUpdateCommandResult(null!), StorageSyncJsonContext.Default.CloudEndpointUpdateCommandResult, "result");
        AssertNullPropertyOmitted(new RegisteredServerGetCommand.RegisteredServerGetCommandResult(null!), StorageSyncJsonContext.Default.RegisteredServerGetCommandResult, "results");
        AssertNullPropertyOmitted(new RegisteredServerUnregisterCommand.RegisteredServerUnregisterCommandResult(null!), StorageSyncJsonContext.Default.RegisteredServerUnregisterCommandResult, "message");
        AssertNullPropertyOmitted(new RegisteredServerUpdateCommand.RegisteredServerUpdateCommandResult(null!), StorageSyncJsonContext.Default.RegisteredServerUpdateCommandResult, "result");
        AssertNullPropertyOmitted(new ServerEndpointCreateCommand.ServerEndpointCreateCommandResult(null!), StorageSyncJsonContext.Default.ServerEndpointCreateCommandResult, "result");
        AssertNullPropertyOmitted(new ServerEndpointDeleteCommand.ServerEndpointDeleteCommandResult(null!), StorageSyncJsonContext.Default.ServerEndpointDeleteCommandResult, "message");
        AssertNullPropertyOmitted(new ServerEndpointGetCommand.ServerEndpointGetCommandResult(null!), StorageSyncJsonContext.Default.ServerEndpointGetCommandResult, "results");
        AssertNullPropertyOmitted(new ServerEndpointUpdateCommand.ServerEndpointUpdateCommandResult(null!), StorageSyncJsonContext.Default.ServerEndpointUpdateCommandResult, "result");
        AssertNullPropertyOmitted(new StorageSyncServiceCreateCommand.StorageSyncServiceCreateCommandResult(null!), StorageSyncJsonContext.Default.StorageSyncServiceCreateCommandResult, "result");
        AssertNullPropertyOmitted(new StorageSyncServiceDeleteCommand.StorageSyncServiceDeleteCommandResult(null!), StorageSyncJsonContext.Default.StorageSyncServiceDeleteCommandResult, "message");
        AssertNullPropertyOmitted(new StorageSyncServiceGetCommand.StorageSyncServiceGetCommandResult(null!), StorageSyncJsonContext.Default.StorageSyncServiceGetCommandResult, "results");
        AssertNullPropertyOmitted(new StorageSyncServiceUpdateCommand.StorageSyncServiceUpdateCommandResult(null!), StorageSyncJsonContext.Default.StorageSyncServiceUpdateCommandResult, "result");
        AssertNullPropertyOmitted(new SyncGroupCreateCommand.SyncGroupCreateCommandResult(null!), StorageSyncJsonContext.Default.SyncGroupCreateCommandResult, "result");
        AssertNullPropertyOmitted(new SyncGroupDeleteCommand.SyncGroupDeleteCommandResult(null!), StorageSyncJsonContext.Default.SyncGroupDeleteCommandResult, "message");
        AssertNullPropertyOmitted(new SyncGroupGetCommand.SyncGroupGetCommandResult(null!), StorageSyncJsonContext.Default.SyncGroupGetCommandResult, "results");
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

    private static void AssertNullProperty<T>(T result, JsonTypeInfo<T> typeInfo, string propertyName)
    {
        var payload = AssertLegacyPayload(result, typeInfo);
        Assert.Equal(JsonValueKind.Null, payload.GetProperty(propertyName).ValueKind);
    }

    private static void AssertNullPropertyOmitted<T>(T result, JsonTypeInfo<T> typeInfo, string propertyName)
    {
        var payload = JsonSerializer.Serialize(ResponseResult.Create(result, typeInfo));
        using var document = JsonDocument.Parse(payload);
        Assert.False(document.RootElement.TryGetProperty(propertyName, out _));
    }

    private static JsonElement AssertLegacyPayload<T>(T result, JsonTypeInfo<T> typeInfo)
    {
        var legacyTypeInfo = LegacyContext.GetTypeInfo(typeof(T));
        Assert.NotNull(legacyTypeInfo);
        var expected = JsonSerializer.Serialize(result, legacyTypeInfo);
        var actual = JsonSerializer.Serialize(ResponseResult.Create(result, typeInfo));

        Assert.Equal(expected, actual);
        using var document = JsonDocument.Parse(actual);
        return document.RootElement.Clone();
    }
}
