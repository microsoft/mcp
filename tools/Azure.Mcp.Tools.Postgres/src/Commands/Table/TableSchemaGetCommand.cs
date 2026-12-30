// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Postgres.Options.Table;
using Azure.Mcp.Tools.Postgres.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Postgres.Commands.Table;

[CommandMetadata(
    Id = "643a3497-44e1-4727-b3d6-c2e5dba6cab2",
    Name = "get",
    Title = "Get PostgreSQL Table Schema",
    Description = "Retrieves the schema of a specified table in a PostgreSQL database.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class TableSchemaGetCommand(IPostgresService postgresService, ILogger<TableSchemaGetCommand> logger)
    : AuthenticatedCommand<TableSchemaGetOptions, TableSchemaGetCommand.TableSchemaGetCommandResult>
{
    private readonly IPostgresService _postgresService = postgresService;
    private readonly ILogger<TableSchemaGetCommand> _logger = logger;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, TableSchemaGetOptions options, CancellationToken cancellationToken)
    {
        try
        {

            List<string> schema = await _postgresService.GetTableSchemaAsync(
                options.AuthType,
                options.User,
                options.Password,
                options.Server,
                options.Database,
                options.Table,
                cancellationToken);
            context.Response.Results = ResponseResult.Create(new(schema ?? []), PostgresJsonContext.Default.TableSchemaGetCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An exception occurred retrieving the schema for table");
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record TableSchemaGetCommandResult([property: JsonPropertyName("Schema")] List<string> Schema);
}
