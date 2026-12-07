// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.FileShares.Commands.FileShare;
using Azure.Mcp.Tools.FileShares.Commands.PrivateEndpointConnection;
using Azure.Mcp.Tools.FileShares.Models;
using Xunit;

namespace Azure.Mcp.Tools.FileShares.Tests;

public class FileSharesJsonContextTests
{
    [Fact]
    public void FileShareResult_WritesNullsAndPreservesCamelCaseNamesAndZero()
    {
        var share = new FileShareInfo(
            Id: "id1",
            Name: "share1",
            Location: null,
            ResourceGroup: "rg",
            Type: null,
            ProvisioningState: null,
            MountName: null,
            HostName: null,
            MediaTier: null,
            Redundancy: null,
            Protocol: null,
            ProvisionedStorageInGiB: 0,
            ProvisionedIOPerSec: null,
            ProvisionedThroughputMiBPerSec: null,
            PublicNetworkAccess: null);

        var json = JsonSerializer.SerializeToNode(
            new FileShareGetCommand.FileShareGetCommandResult([share]),
            FileSharesJsonContext.Default.FileShareGetCommandResult)!.AsObject();

        var item = json["fileShares"]!.AsArray()[0]!.AsObject();
        Assert.Equal(15, item.Count);
        Assert.True(item.ContainsKey("location"));
        Assert.Null(item["location"]);
        Assert.True(item.ContainsKey("provisionedIOPerSec"));
        Assert.Null(item["provisionedIOPerSec"]);
        Assert.Equal(0, item["provisionedStorageInGiB"]!.GetValue<int>());
    }

    [Fact]
    public void CheckNameAvailabilityResult_PreservesFalseAndWritesNulls()
    {
        var json = JsonSerializer.Serialize(
            new FileShareCheckNameAvailabilityCommand.FileShareCheckNameAvailabilityCommandResult(false, null, null),
            FileSharesJsonContext.Default.FileShareCheckNameAvailabilityCommandResult);

        Assert.Equal("""{"isAvailable":false,"reason":null,"message":null}""", json);
    }

    [Fact]
    public void FileShareDataSchema_WritesNestedNullsAndPreservesEmptyCollections()
    {
        var data = new FileShareDataSchema(
            Id: "id1",
            Tags: [],
            Properties: new FileSharePropertiesSchema(PrivateEndpointConnections: []));

        var json = JsonSerializer.SerializeToNode(data, FileSharesJsonContext.Default.FileShareDataSchema)!.AsObject();

        Assert.True(json.ContainsKey("systemData"));
        Assert.Null(json["systemData"]);
        Assert.Empty(json["tags"]!.AsObject());
        var properties = json["properties"]!.AsObject();
        Assert.Equal(18, properties.Count);
        Assert.Null(properties["mountName"]);
        Assert.Empty(properties["privateEndpointConnections"]!.AsArray());
    }

    [Fact]
    public void NonNullableIdentifiersAndNames_WriteNullWhenNull()
    {
        var connection = new PrivateEndpointConnectionInfo(null!, null!, null, null, null, null, null, null);

        var json = JsonSerializer.SerializeToNode(
            new PrivateEndpointConnectionGetCommand.PrivateEndpointConnectionGetCommandResult([connection]),
            FileSharesJsonContext.Default.PrivateEndpointConnectionGetCommandResult)!;

        var item = json["connections"]!.AsArray()[0]!.AsObject();
        Assert.Equal(8, item.Count);
        Assert.True(item.ContainsKey("id"));
        Assert.Null(item["id"]);
        Assert.True(item.ContainsKey("name"));
        Assert.Null(item["name"]);

        var share = JsonSerializer.SerializeToNode(new FileShareInfo { Id = null!, Name = null! }, FileSharesJsonContext.Default.FileShareInfo)!.AsObject();
        Assert.True(share.ContainsKey("id"));
        Assert.Null(share["id"]);
        Assert.True(share.ContainsKey("name"));
        Assert.Null(share["name"]);
    }

    [Fact]
    public void LimitsResult_PreservesZeroValuesWithCamelCaseNames()
    {
        var result = new FileShareLimitsResult(new FileShareLimits(), new FileShareProvisioningConstants(0, 0, 0, 0));

        var json = JsonSerializer.SerializeToNode(result, FileSharesJsonContext.Default.FileShareLimitsResult)!.AsObject();

        Assert.Equal(0, json["limits"]!["maxFileShares"]!.GetValue<int>());
        Assert.Equal(0, json["provisioningConstants"]!["baseIOPerSec"]!.GetValue<int>());
    }

    [Fact]
    public void FileShareResultSchema_UsesCamelCasePropertyNames()
    {
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(FileSharesJsonContext.Default.FileShareGetCommandResult);

        var itemProperties = schema["properties"]!["fileShares"]!["items"]!["properties"]!.AsObject();
        Assert.True(itemProperties.ContainsKey("provisionedStorageInGiB"));
        Assert.True(itemProperties.ContainsKey("provisionedIOPerSec"));
        Assert.True(itemProperties.ContainsKey("publicNetworkAccess"));
    }

    [Fact]
    public void DictionaryRequestInput_PreservesEmptyValues()
    {
        var metadata = JsonSerializer.Deserialize("""{"env":"","owner":"team"}""", FileSharesJsonContext.Default.DictionaryStringString);

        Assert.Equal(new Dictionary<string, string> { ["env"] = "", ["owner"] = "team" }, metadata);
    }
}
