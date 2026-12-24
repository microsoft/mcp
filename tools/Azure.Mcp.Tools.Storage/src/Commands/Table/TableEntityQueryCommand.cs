// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Azure;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Options.Table;
using Azure.Mcp.Tools.Storage.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Azure.Mcp.Tools.Storage.Table.Commands;

[CommandMetadata(
    Id = "8c717929-9bb2-4f36-96ac-7c099b97e47d",
    Name = "query",
    Title = "Query Entities in Azure Storage Tables",
    Description = "Read one page of entities from an Azure Storage table. Required: account and table. Optional: OData filter, select properties, top (1-1000, default 100), cursor, and tenant. Filter by PartitionKey and RowKey for an efficient point query, or use property comparisons. Returns entities and an optional nextCursor; pass it unchanged as cursor, even after an empty page, keeping account, table, filter, select, top, and tenant unchanged. Results are ordered by PartitionKey then RowKey. Requires Storage Table Data Reader or Storage Table Data Contributor. Does not query Cosmos DB, SQL, or Kusto tables, modify entities, or support custom ordering or wildcard queries.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class TableEntityQueryCommand(ILogger<TableEntityQueryCommand> logger, IStorageService storageService)
    : AuthenticatedCommand<TableEntityQueryOptions, TableEntityQueryCommand.TableEntityQueryCommandResult>
{
    public override JsonTypeInfo<TableEntityQueryCommandResult> ResultTypeInfo =>
        StorageJsonContext.Default.TableEntityQueryCommandResult;

    public override void ValidateOptions(TableEntityQueryOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        try
        {
            StorageService.ValidateStorageAccountName(options.Account);
            if (options.Cursor?.Length > 32768)
            {
                const string message = "--cursor must not exceed 32768 characters.";
                validationResult.AddError(message, message);
                return;
            }
            var serviceToken = CreateCursor(options).Decode(options.Cursor);
            StorageService.ValidateTableEntityQuery(options.Table, options.Filter, options.Select, options.Top ?? 100, serviceToken);
        }
        catch (ArgumentException ex)
        {
            validationResult.AddError(ex.Message, "Invalid storage table entity query options.");
        }
        catch (CommandValidationException ex)
        {
            validationResult.AddError(ex.Message, "Invalid storage table entity query cursor.");
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, TableEntityQueryOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var cursor = CreateCursor(options);
            var result = await storageService.QueryTableEntities(options.Account, options.Table, options.Filter,
                options.Select, options.Top ?? 100, cursor.Decode(options.Cursor), options.Tenant, cancellationToken);
            SetResult(context, new(result.Entities, cursor.Encode(result.ContinuationToken)));
        }
        catch (CommandValidationException ex)
        {
            HandleException(context, ex);
        }
        catch (Exception ex)
        {
            logger.LogError("Error querying storage table entities. ErrorType: {ErrorType}.", ex.GetType().Name);
            HandleException(context, new RequestFailedException((int)GetStatusCode(ex), GetErrorMessage(ex)));
        }
        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        OnBehalfOfUserTokenRequiredException => "A user token is required to query table entities on behalf of the caller.",
        RequestFailedException { Status: 401 } => "Authentication failed. Sign in to the correct Azure tenant and retry the query.",
        RequestFailedException { Status: 400 } => "Invalid table query or continuation token. Check the OData filter (at most 15 comparisons), property names, and original pagination options.",
        RequestFailedException { Status: 403 } => "Access denied querying entities. Assign Storage Table Data Reader or Storage Table Data Contributor and check storage network/firewall restrictions. Owner/Contributor management roles alone do not grant table data access.",
        RequestFailedException { Status: 404 } => "Storage account or table not found, or the account does not support the Table service. Verify the account and case-sensitive table name.",
        OperationCanceledException => "Table entity query was canceled.",
        _ => "Unable to query table entities. Verify the query, credentials, and storage connectivity."
    };

    private PaginationCursor CreateCursor(TableEntityQueryOptions options) => new(
        Id,
        options.Account,
        options.Table,
        options.Filter,
        options.Select is null ? null : string.Join(",", options.Select),
        (options.Top ?? 100).ToString(CultureInfo.InvariantCulture),
        options.Tenant);

    public sealed record TableEntityQueryCommandResult(List<JsonElement> Entities, string? NextCursor);
}
