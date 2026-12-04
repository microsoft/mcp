// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Redis.Commands;
using Azure.Mcp.Tools.Redis.Models;
using Azure.Mcp.Tools.Redis.Models.ManagedRedis;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Redis.Tests;

public sealed class RedisJsonContextTests
{
    private static readonly RedisJsonContext s_legacyContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CommandResults_MatchLegacySerialization(bool list, bool enabled)
    {
        var resource = new Resource
        {
            Name = "",
            PublicNetworkAccess = false,
            ShardCount = 0,
            Identity = new()
            {
                SystemAssignedIdentity = new() { Enabled = enabled, PrincipalId = "" },
                UserAssignedIdentities = [new() { ClientId = "" }]
            },
            Databases = [new() { Port = 0, IsAofEnabled = false, Modules = [new() { Name = "RedisJSON" }], GeoReplicationLinkedDatabases = [] }],
            Zones = [],
            AccessPolicyAssignments = [],
            Tags = new Dictionary<string, string> { ["OwnerTeam"] = "" }
        };
        var (result, baseline) = CreateResults(resource, list);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Write(writer);
        }
        using var document = JsonDocument.Parse(stream.ToArray());
        Assert.Equal(baseline, System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        var root = document.RootElement;
        Assert.Equal(list ? "resources" : "resource", Assert.Single(root.EnumerateObject()).Name);
        var serialized = list ? root.GetProperty("resources")[0] : root.GetProperty("resource");
        Assert.Equal("", serialized.GetProperty("name").GetString());
        Assert.False(serialized.GetProperty("publicNetworkAccess").GetBoolean());
        Assert.Equal(0, serialized.GetProperty("shardCount").GetInt32());
        Assert.False(serialized.TryGetProperty("hostName", out _));
        Assert.False(serialized.TryGetProperty("Name", out _));
        Assert.Empty(serialized.GetProperty("zones").EnumerateArray());
        Assert.Empty(serialized.GetProperty("accessPolicyAssignments").EnumerateArray());

        var identity = serialized.GetProperty("identity");
        var systemIdentity = identity.GetProperty("systemAssignedIdentity");
        Assert.Equal(enabled, systemIdentity.TryGetProperty("enabled", out var enabledValue));
        if (enabled)
        {
            Assert.True(enabledValue.GetBoolean());
        }
        Assert.False(systemIdentity.TryGetProperty("tenantId", out _));
        Assert.Equal("", systemIdentity.GetProperty("principalId").GetString());
        var userIdentity = Assert.Single(identity.GetProperty("userAssignedIdentities").EnumerateArray());
        Assert.Equal("", userIdentity.GetProperty("clientId").GetString());
        Assert.False(userIdentity.TryGetProperty("principalId", out _));

        var database = Assert.Single(serialized.GetProperty("databases").EnumerateArray());
        Assert.Equal(0, database.GetProperty("port").GetInt32());
        Assert.False(database.GetProperty("isAofEnabled").GetBoolean());
        Assert.False(database.TryGetProperty("isRdbEnabled", out _));
        Assert.Empty(database.GetProperty("geoReplicationLinkedDatabases").EnumerateArray());
        var module = Assert.Single(database.GetProperty("modules").EnumerateArray());
        Assert.Equal("RedisJSON", module.GetProperty("name").GetString());
        Assert.False(module.TryGetProperty("args", out _));
        Assert.Equal("", serialized.GetProperty("tags").GetProperty("OwnerTeam").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandResults_OmitNullsButKeepEmptyCollections(bool list)
    {
        var (result, baseline) = CreateResults(new Resource { Tags = new Dictionary<string, string>(), Databases = [] }, list);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            result.Write(writer);
        }

        var json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Assert.Equal(baseline, json);
        using var document = JsonDocument.Parse(json);
        var resource = list ? document.RootElement.GetProperty("resources")[0] : document.RootElement.GetProperty("resource");
        Assert.False(resource.TryGetProperty("name", out _));
        Assert.False(resource.TryGetProperty("identity", out _));
        Assert.Empty(resource.GetProperty("tags").EnumerateObject());
        Assert.Empty(resource.GetProperty("databases").EnumerateArray());
    }

    [Fact]
    public void SharedIdentity_DefaultContextStillWritesFalse()
    {
        var identity = new Resource { Identity = new() { SystemAssignedIdentity = new() { Enabled = false } } };
        var result = new ResourceCreateCommand.ResourceCreateCommandResult(identity);
        var output = JsonSerializer.SerializeToElement(result, RedisJsonContext.Default.ResourceCreateCommandResult);

        Assert.False(output.GetProperty("resource").GetProperty("identity").GetProperty("systemAssignedIdentity").GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public void CommandResults_UseOnlySourceGeneratedMetadata()
    {
        var options = RedisResultJsonTypeInfo.CreateResult.Options;

        Assert.Throws<NotSupportedException>(() => options.GetTypeInfo(typeof(RedisJsonContextTests)));
    }

    [Fact]
    public void DeploymentParameters_MatchLegacySerialization()
    {
        var parameters = new RedisCreateParameters
        {
            ResourceName = new() { Value = "" },
            Location = new() { Value = null },
            SkuName = new() { Value = "Balanced_B0" },
            AccessKeyAuthenticationEnabled = new() { Value = "Disabled" },
            PublicNetworkAccess = new() { Value = "Enabled" },
            Modules = new() { Value = [new() { Name = "", Version = "" }] }
        };

        var actual = JsonSerializer.Serialize(parameters, RedisJsonContext.Default.RedisCreateParameters);
        var baseline = JsonSerializer.Serialize(parameters, s_legacyContext.RedisCreateParameters);

        Assert.Equal(baseline, actual);
        Assert.Equal("""{"resourceName":{"value":""},"location":{},"skuName":{"value":"Balanced_B0"},"accessKeyAuthenticationEnabled":{"value":"Disabled"},"publicNetworkAccess":{"value":"Enabled"},"modules":{"value":[{"name":"","version":""}]}}""", actual);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandResultSchemas_UseTheSerializedPropertyNames(bool list)
    {
        JsonTypeInfo typeInfo = list
            ? RedisResultJsonTypeInfo.ListResult
            : RedisResultJsonTypeInfo.CreateResult;
        JsonTypeInfo baseline = list
            ? s_legacyContext.ResourceListCommandResult
            : s_legacyContext.ResourceCreateCommandResult;
        Assert.Equal(JsonIgnoreCondition.WhenWritingNull, typeInfo.Options.DefaultIgnoreCondition);
        var schema = typeInfo.GetJsonSchemaAsNode();
        Assert.True(JsonNode.DeepEquals(baseline.GetJsonSchemaAsNode(), schema));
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

    private static (ResponseResult Result, string Baseline) CreateResults(Resource resource, bool list)
    {
        if (list)
        {
            var result = new ResourceListCommand.ResourceListCommandResult([resource]);
            return (ResponseResult.Create(result, RedisResultJsonTypeInfo.ListResult),
                JsonSerializer.Serialize(result, s_legacyContext.ResourceListCommandResult));
        }

        var createResult = new ResourceCreateCommand.ResourceCreateCommandResult(resource);
        return (ResponseResult.Create(createResult, RedisResultJsonTypeInfo.CreateResult),
            JsonSerializer.Serialize(createResult, s_legacyContext.ResourceCreateCommandResult));
    }
}
