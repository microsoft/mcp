// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.FileShares.Commands.Snapshot;
using Azure.Mcp.Tools.FileShares.Models;
using Azure.Mcp.Tools.FileShares.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.FileShares.Tests.Snapshot;

/// <summary>
/// Unit tests for SnapshotCreateCommand.
/// </summary>
public class SnapshotCreateCommandTests : SubscriptionCommandUnitTestsBase<SnapshotCreateCommand, IFileSharesService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("create", Command.Name);
        Assert.Equal("Create File Share Snapshot", Command.Title);
        Assert.Equal("create", CommandDefinition.Name);
    }

    [Fact]
    public async Task ExecuteAsync_PassesMetadataToServiceAndWritesNullResultProperties()
    {
        Service.CreateSnapshotAsync(
            "sub",
            "rg",
            "share1",
            "snap1",
            Arg.Is<Dictionary<string, string>?>(m => m != null && m.Count == 2 && m["env"] == "" && m["owner"] == "team"),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(new FileShareSnapshotInfo(Id: "snapshot-id", Name: "snap1"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--resource-group", "rg",
            "--file-share-name", "share1",
            "--snapshot-name", "snap1",
            "--metadata", """{"env":"","owner":"team"}""");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var json = JsonSerializer.Serialize(response.Results);
        var snapshot = JsonNode.Parse(json)!["snapshot"]!.AsObject();
        Assert.Equal(["id", "name", "type", "snapshotTime", "initiatorId", "resourceGroup"], snapshot.Select(p => p.Key));
        Assert.Null(snapshot["snapshotTime"]);
    }
}
