// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure;
using Azure.Data.Tables;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Storage.Tests.Services;

public class StorageServiceTableEntityQueryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueryPage_ReturnsOnlyFirstPageIncludingEmptyPage(bool empty)
    {
        var client = Substitute.For<TableClient>();
        var entity = new TableEntity("partition", "row") { ["Age"] = 42 };
        var first = Page<TableEntity>.FromValues(empty ? [] : [entity], "next", Substitute.For<Response>());
        var second = Page<TableEntity>.FromValues([new TableEntity("partition", "other")], null, Substitute.For<Response>());
        var filter = "PartitionKey eq 'partition'";
        string[] select = ["PartitionKey", "RowKey", "Age"];
        using var cancellation = new CancellationTokenSource();
        client.QueryAsync<TableEntity>(filter, 10, select, cancellation.Token)
            .Returns(AsyncPageable<TableEntity>.FromPages([first, second]));

        var result = await StorageService.QueryTableEntitiesPageAsync(client, filter, select, 10, null, cancellation.Token);

        Assert.Equal(empty ? 0 : 1, result.Entities.Count);
        Assert.Equal("next", result.ContinuationToken);
        _ = client.Received(1).QueryAsync<TableEntity>(filter, 10, select, cancellation.Token);
    }

    [Fact]
    public async Task QueryPage_ForwardsContinuationTokenAndDoesNotDrainPages()
    {
        var client = Substitute.For<TableClient>();
        var pageable = Substitute.For<AsyncPageable<TableEntity>>();
        var page = Page<TableEntity>.FromValues([], "next", Substitute.For<Response>());
        pageable.AsPages("previous", 10).Returns(FirstPageOnly(page));
        client.QueryAsync<TableEntity>((string?)null, 10, null, Arg.Any<CancellationToken>()).Returns(pageable);

        var result = await StorageService.QueryTableEntitiesPageAsync(client, null, null, 10, "previous", TestContext.Current.CancellationToken);

        Assert.Empty(result.Entities);
        Assert.Equal("next", result.ContinuationToken);
        _ = pageable.Received(1).AsPages("previous", 10);
    }

    private static async IAsyncEnumerable<Page<TableEntity>> FirstPageOnly(Page<TableEntity> page)
    {
        await Task.CompletedTask;
        yield return page;
        throw new InvalidOperationException("The tool must not request another page.");
    }

    [Fact]
    public void ConvertEntity_PreservesPropertyNamesAndAllEdmTypes()
    {
        var timestamp = DateTimeOffset.Parse("2026-12-10T00:00:00Z");
        var guid = Guid.NewGuid();
        var entity = new TableEntity("partition", "row")
        {
            ["CustomerName"] = "O'Brien",
            ["Age"] = 42,
            ["Count"] = long.MaxValue,
            ["Amount"] = 12.5,
            ["Active"] = true,
            ["Created"] = timestamp,
            ["Id"] = guid,
            ["Data"] = new byte[] { 1, 2, 3 },
            ["Nullable"] = null
        };
        var result = StorageService.ConvertTableEntity(entity);
        Assert.Equal("partition", result.GetProperty("PartitionKey").GetString());
        Assert.Equal("row", result.GetProperty("RowKey").GetString());
        Assert.Equal("O'Brien", result.GetProperty("CustomerName").GetString());
        Assert.Equal(42, result.GetProperty("Age").GetInt32());
        Assert.Equal(long.MaxValue, result.GetProperty("Count").GetInt64());
        Assert.Equal(12.5, result.GetProperty("Amount").GetDouble());
        Assert.True(result.GetProperty("Active").GetBoolean());
        Assert.Equal(timestamp, result.GetProperty("Created").GetDateTimeOffset());
        Assert.Equal(guid, result.GetProperty("Id").GetGuid());
        Assert.Equal("AQID", result.GetProperty("Data").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, result.GetProperty("Nullable").ValueKind);
        var serialized = System.Text.Json.JsonSerializer.Serialize(new Azure.Mcp.Tools.Storage.Models.TableEntityQueryResult([result], "next"), StorageJsonContext.Default.TableEntityQueryResult);
        Assert.Contains("\"CustomerName\"", serialized);
        Assert.Contains("\"continuationToken\":\"next\"", serialized);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("1Customers")]
    [InlineData("Customers/other")]
    [InlineData("Customers?x=1")]
    [InlineData("tables")]
    public void Validate_RejectsInvalidTableNames(string table)
    {
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery(table, null, null, 100, null));
    }

    [Fact]
    public void Validate_EnforcesInputLimitsAndAllowsValidODataLiterals()
    {
        StorageService.ValidateTableEntityQuery("Customers", "CustomerName eq 'O''Brien' and Age gt 30", ["PartitionKey", "Age"], 1000, "opaque-token");
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery("Customers", new string('x', 8193), null, 100, null));
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery("Customers", "Age gt 30\n", null, 100, null));
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery("Customers", null, ["Age&$filter=true"], 100, null));
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery("Customers", null, null, 100, new string('x', 16385)));
        Assert.Throws<ArgumentException>(() => StorageService.ValidateTableEntityQuery("Customers", null, null, 0, null));
    }
}
