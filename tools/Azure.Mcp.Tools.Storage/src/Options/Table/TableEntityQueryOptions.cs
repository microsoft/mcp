// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Storage.Options.Table;

public sealed class TableEntityQueryOptions : ICursorOption
{
    [Option(Description = "The Azure Storage account name (not a Cosmos DB account).")]
    public required string Account { get; set; }

    [Option(Description = "The case-sensitive Azure Storage table name.")]
    public required string Table { get; set; }

    [Option(Description = "An optional, unencoded OData $filter expression, for example PartitionKey eq 'customers' and Age gt 30. At most 15 comparisons are supported. Escape apostrophes in string literals by doubling them. Wildcards and custom ordering are not supported.")]
    public string? Filter { get; set; }

    [Option(Description = "Optional case-sensitive entity property names to return ($select), for example PartitionKey RowKey Age. Omit to return all properties.")]
    public string[]? Select { get; set; }

    [Option(Description = "Maximum entities per page ($top), from 1 to 1000; defaults to 100. Azure may return fewer entities, even an empty page, with a continuation token.")]
    public int? Top { get; set; }

    [Option(Description = ICursorOption.CursorDescription + " Keep account, table, filter, select, top, and tenant unchanged between pages.")]
    public string? Cursor { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
