// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Redis.Commands;
using Azure.Mcp.Tools.Redis.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Redis.Tests;

public sealed class RedisJsonContextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandResults_UseCamelCaseAndOmitOnlyNulls(bool list)
    {
        var resource = new Resource
        {
            Name = "cache",
            PublicNetworkAccess = false,
            ShardCount = 0,
            Identity = new() { SystemAssignedIdentity = new() { Enabled = false } },
            Databases = [new() { Port = 0, IsAofEnabled = false, Modules = [new() { Name = "RedisJSON" }] }],
            Tags = new Dictionary<string, string> { ["OwnerTeam"] = "redis" }
        };
        var result = list
            ? ResponseResult.Create(new ResourceListCommand.ResourceListCommandResult([resource]), RedisJsonContext.Default.ResourceListCommandResult)
            : ResponseResult.Create(new ResourceCreateCommand.ResourceCreateCommandResult(resource), RedisJsonContext.Default.ResourceCreateCommandResult);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Write(writer);
        }
        using var document = JsonDocument.Parse(stream.ToArray());
        var root = document.RootElement;
        Assert.Equal(list ? "resources" : "resource", Assert.Single(root.EnumerateObject()).Name);
        var serialized = list ? root.GetProperty("resources")[0] : root.GetProperty("resource");
        Assert.Equal("cache", serialized.GetProperty("name").GetString());
        Assert.False(serialized.GetProperty("publicNetworkAccess").GetBoolean());
        Assert.Equal(0, serialized.GetProperty("shardCount").GetInt32());
        Assert.False(serialized.TryGetProperty("hostName", out _));
        Assert.False(serialized.TryGetProperty("Name", out _));

        var identity = serialized.GetProperty("identity");
        var systemIdentity = identity.GetProperty("systemAssignedIdentity");
        Assert.False(systemIdentity.GetProperty("enabled").GetBoolean());
        Assert.False(systemIdentity.TryGetProperty("tenantId", out _));
        Assert.False(identity.TryGetProperty("userAssignedIdentities", out _));

        var database = Assert.Single(serialized.GetProperty("databases").EnumerateArray());
        Assert.Equal(0, database.GetProperty("port").GetInt32());
        Assert.False(database.GetProperty("isAofEnabled").GetBoolean());
        Assert.False(database.TryGetProperty("isRdbEnabled", out _));
        var module = Assert.Single(database.GetProperty("modules").EnumerateArray());
        Assert.Equal("RedisJSON", module.GetProperty("name").GetString());
        Assert.False(module.TryGetProperty("args", out _));
        Assert.Equal("redis", serialized.GetProperty("tags").GetProperty("OwnerTeam").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandResultSchemas_UseTheSerializedPropertyNames(bool list)
    {
        JsonTypeInfo typeInfo = list
            ? RedisJsonContext.Default.ResourceListCommandResult
            : RedisJsonContext.Default.ResourceCreateCommandResult;
        var schema = typeInfo.GetJsonSchemaAsNode();
        var resultProperties = schema["properties"]!.AsObject();
        Assert.Equal(list ? "resources" : "resource", Assert.Single(resultProperties).Key);
        var resourceSchema = list ? resultProperties["resources"]!["items"]! : resultProperties["resource"]!;
        var properties = resourceSchema["properties"]!.AsObject();
        Assert.Contains("publicNetworkAccess", properties);
        Assert.Contains("shardCount", properties);
        Assert.DoesNotContain("PublicNetworkAccess", properties);
        var identity = properties["identity"]!["properties"]!["systemAssignedIdentity"]!["properties"]!;
        Assert.Equal("boolean", identity["enabled"]!["type"]!.GetValue<string>());
        var database = properties["databases"]!["items"]!["properties"]!;
        Assert.NotNull(database["port"]);
        Assert.NotNull(database["isAofEnabled"]);
    }
}
