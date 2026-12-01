// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.ConfidentialLedger.Commands.Entries;
using Azure.Mcp.Tools.ConfidentialLedger.Models;
using Azure.Mcp.Tools.ConfidentialLedger.Services;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ConfidentialLedger.Tests;

public class LedgerEntryAppendCommandTests : CommandUnitTestsBase<LedgerEntryAppendCommand, IConfidentialLedgerService>
{
    [Fact]
    public async Task Execute_Success_ReturnsResult()
    {
        Service.AppendEntryAsync("ledger1", "data", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new AppendEntryResult(TransactionId: "tx1", State: "Committed"));

        var response = await ExecuteCommandAsync("--ledger", "ledger1", "--content", "data");

        var result = ValidateAndDeserializeResponse(response, ConfidentialLedgerJsonContext.Default.AppendEntryResult);
        Assert.Equal("tx1", result.TransactionId);

        var payload = JsonSerializer.SerializeToElement(response.Results);
        Assert.Equal(["transactionId", "state"], payload.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("tx1", payload.GetProperty("transactionId").GetString());
        Assert.Equal("Committed", payload.GetProperty("state").GetString());
    }

    [Fact]
    public void ResultTypeInfo_ExportsSchemaWithExplicitPropertyNames()
    {
        Assert.Same(ConfidentialLedgerJsonContext.Default.AppendEntryResult, Command.ResultTypeInfo);
        var schema = Command.ResultTypeInfo.GetJsonSchemaAsNode();
        var properties = Assert.IsType<JsonObject>(schema["properties"]);

        Assert.Equal(["transactionId", "state"], properties.Select(static property => property.Key));
        Assert.All(properties, static property => Assert.Equal("string", property.Value!["type"]!.GetValue<string>()));
    }
}
