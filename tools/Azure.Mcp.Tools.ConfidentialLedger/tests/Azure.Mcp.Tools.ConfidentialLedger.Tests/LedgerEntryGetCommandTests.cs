// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.ConfidentialLedger.Commands.Entries;
using Azure.Mcp.Tools.ConfidentialLedger.Models;
using Azure.Mcp.Tools.ConfidentialLedger.Services;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ConfidentialLedger.Tests;

public sealed class LedgerEntryGetCommandTests : CommandUnitTestsBase<LedgerEntryGetCommand, IConfidentialLedgerService>
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{\"isEnabled\":false,\"count\":0,\"explicit_name\":null}")]
    public async Task Execute_SerializesResult_OmitsOnlyNullContents(string? contents)
    {
        Service.GetLedgerEntryAsync("ledger1", "2.199", null, Arg.Any<CancellationToken>())
            .Returns(new LedgerEntryGetResult("ledger1", "2.199", contents));

        var response = await ExecuteCommandAsync("--ledger", "ledger1", "--transaction-id", "2.199");

        ValidateAndDeserializeResponse(response, ConfidentialLedgerJsonContext.Default.LedgerEntryGetResult);
        var payload = JsonSerializer.SerializeToElement(response.Results);
        Assert.Equal("ledger1", payload.GetProperty("ledgerName").GetString());
        Assert.Equal("2.199", payload.GetProperty("transactionId").GetString());
        if (contents is null)
        {
            Assert.Equal(["ledgerName", "transactionId"], payload.EnumerateObject().Select(static property => property.Name));
        }
        else
        {
            Assert.Equal(["ledgerName", "transactionId", "contents"], payload.EnumerateObject().Select(static property => property.Name));
            Assert.Equal(contents, payload.GetProperty("contents").GetString());
        }
    }

    [Fact]
    public void ResultTypeInfo_ExportsSchemaWithExplicitPropertyNames()
    {
        Assert.Same(ConfidentialLedgerJsonContext.Default.LedgerEntryGetResult, Command.ResultTypeInfo);
        var schema = Command.ResultTypeInfo.GetJsonSchemaAsNode();
        var properties = Assert.IsType<JsonObject>(schema["properties"]);

        Assert.Equal(["ledgerName", "transactionId", "contents"], properties.Select(static property => property.Key));
        Assert.Equal("string", properties["ledgerName"]!["type"]!.GetValue<string>());
        Assert.Equal("string", properties["transactionId"]!["type"]!.GetValue<string>());
        Assert.Equal(["string", "null"], properties["contents"]!["type"]!.AsArray().Select(static type => type!.GetValue<string>()));
    }

    [Fact]
    public async Task Execute_WithTransactionId_Success_ReturnsResult()
    {
        Service.GetLedgerEntryAsync("ledger1", "2.199", null, Arg.Any<CancellationToken>())
            .Returns(new LedgerEntryGetResult(
                LedgerName: "ledger1",
                TransactionId: "2.199",
                Contents: "{\"hello\":\"world\"}"));

        var response = await ExecuteCommandAsync("--ledger", "ledger1", "--transaction-id", "2.199");

        var result = ValidateAndDeserializeResponse(response, ConfidentialLedgerJsonContext.Default.LedgerEntryGetResult);
        Assert.Equal("2.199", result!.TransactionId);

        await Service.Received(1).GetLedgerEntryAsync("ledger1", "2.199", null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "transactionId")]
    [InlineData("", "transactionId")]
    [InlineData(" ", "transactionId")]
    [InlineData("ledgerName", null)]
    [InlineData("ledgerName", "")]
    [InlineData("ledgerName", " ")]
    public async Task GetLedgerEntryAsync_ThrowsArgumentNullException_WhenParametersInvalid(string? ledgerName, string? transactionId)
    {
        var service = new ConfidentialLedgerService(AzureServiceTestHelpers.CreateAzureService());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetLedgerEntryAsync(ledgerName!, transactionId!, null, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("attacker.com#")]
    [InlineData("evil.com/path#")]
    [InlineData("bad@host")]
    [InlineData("has space")]
    [InlineData("has.dot")]
    [InlineData("name#fragment")]
    [InlineData("name?query")]
    [InlineData("host:8080")]
    [InlineData("1startswithnumber")]
    [InlineData("-startswithhyphen")]
    public async Task GetLedgerEntryAsync_RejectsInvalidLedgerNames_PreventingSsrf(string ledgerName)
    {
        var service = new ConfidentialLedgerService(AzureServiceTestHelpers.CreateAzureService());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetLedgerEntryAsync(ledgerName, "1.0", null, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("attacker.com#")]
    [InlineData("evil.com/path#")]
    [InlineData("bad@host")]
    [InlineData("name#fragment")]
    public async Task AppendEntryAsync_RejectsInvalidLedgerNames_PreventingSsrf(string ledgerName)
    {
        var service = new ConfidentialLedgerService(AzureServiceTestHelpers.CreateAzureService());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.AppendEntryAsync(ledgerName, "data", null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Execute_WithTransactionId_WithCollectionId_Success_ReturnsResult()
    {
        Service.GetLedgerEntryAsync("ledger1", "2.199", "my-collection", Arg.Any<CancellationToken>())
            .Returns(new LedgerEntryGetResult(
                LedgerName: "ledger1",
                TransactionId: "2.199",
                Contents: "{\"hello\":\"world\"}"));

        var response = await ExecuteCommandAsync(
            "--ledger", "ledger1",
            "--transaction-id", "2.199",
            "--collection-id", "my-collection");

        var result = ValidateAndDeserializeResponse(response, ConfidentialLedgerJsonContext.Default.LedgerEntryGetResult);
        Assert.Equal("2.199", result!.TransactionId);

        await Service.Received(1).GetLedgerEntryAsync("ledger1", "2.199", "my-collection", Arg.Any<CancellationToken>());
    }
}
