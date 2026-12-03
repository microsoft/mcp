// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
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

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    public async Task Execute_SerializesNullAndEmptyResultFields(string? transactionId, string? state)
    {
        Service.AppendEntryAsync("ledger1", "data", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new AppendEntryResult(transactionId!, state!));

        var response = await ExecuteCommandAsync("--ledger", "ledger1", "--content", "data");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        var payload = JsonSerializer.SerializeToElement(response.Results);
        Assert.Equal(["transactionId", "state"], payload.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(transactionId, payload.GetProperty("transactionId").GetString());
        Assert.Equal(state, payload.GetProperty("state").GetString());
    }
}
