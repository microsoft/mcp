// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Kusto.Options;
using Azure.Mcp.Tools.Kusto.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Validation;

namespace Azure.Mcp.Tools.Kusto.Commands;

[CommandMetadata(
    Id = "d1e22074-53ce-4eef-8596-0ea134a9e317",
    Name = "query",
    Title = "Query Kusto Database",
    Description = "Executes a read-only query against an Azure Data Explorer/Kusto/KQL cluster to search for specific terms or retrieve records. Queries are limited to 10,000 characters; tautology patterns such as `or 1==1` and management commands such as `.drop` are rejected. Required: --cluster-uri (or --cluster and --subscription), --database, and --query.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class QueryCommand(
    ILogger<QueryCommand> logger,
    IKustoService kustoService,
    ISubscriptionResolver subscriptionResolver)
    : BaseClusterCommand<QueryOptions, QueryCommand.QueryCommandResult>(subscriptionResolver)
{
    public override void ValidateOptions(QueryOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        try
        {
            KqlQueryValidator.ValidateQuerySafety(options.Query);
        }
        catch (CommandValidationException ex)
        {
            validationResult.AddError(ex.Message, "Invalid Kusto query.");
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, QueryOptions options, CancellationToken cancellationToken)
    {
        try
        {
            List<JsonElement> results;

            if (UseClusterUri(options))
            {
                results = await kustoService.QueryItemsAsync(
                    options.ClusterUri!,
                    options.Database,
                    options.Query,
                    options.Tenant,
                    cancellationToken);
            }
            else
            {
                results = await kustoService.QueryItemsAsync(
                    options.Subscription!,
                    options.Cluster!,
                    options.Database,
                    options.Query,
                    options.Tenant,
                    cancellationToken);
            }

            context.Response.Results = ResponseResult.Create(new QueryCommandResult(results ?? []), KustoJsonContext.Default.QueryCommandResult);
        }
        catch (Exception ex)
        {
            logger.LogError(
                "An exception occurred querying Kusto. Cluster: {Cluster}, Database: {Database}, ExceptionType: {ExceptionType}",
                options.ClusterUri ?? options.Cluster,
                options.Database,
                ex.GetType().Name);
            HandleException(context, ex);
        }
        return context.Response;
    }

    public record QueryCommandResult(List<JsonElement> Items);
}
