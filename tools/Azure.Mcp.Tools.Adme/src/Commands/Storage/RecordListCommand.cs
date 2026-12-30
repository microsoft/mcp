// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Adme.Models;
using Azure.Mcp.Tools.Adme.Models.Storage;
using Azure.Mcp.Tools.Adme.Options.Storage;
using Azure.Mcp.Tools.Adme.Services;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Adme.Commands.Storage;

/// <summary>
/// Lists ADME/OSDU record ids for a kind.
/// </summary>
[CommandMetadata(
    Id = "b18a9dd5-252b-4bf0-85e1-4fdf63f996f2",
    Name = "list",
    Title = "List ADME/OSDU Records",
    Description = """
        List multiple ADME/OSDU record IDs for one kind.
        Returns IDs only, in pages.

        Pagination parameters: limit (1-100, default 10) and cursor (continuation token).
        Pass nextCursor unchanged as cursor with the same endpoint, data partition, kind, tenant, and auth app ID.
        You can change limit on a continuation request.
        Confirm how many records the user wants before paging through the whole set.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    LocalRequired = false,
    Secret = false)]
public sealed class RecordListCommand(IEndpointValidator endpointValidator, IStorageService storageService)
    : AuthenticatedCommand<RecordListOptions, AdmeResponse<RecordListResult>>
{
    private const int DefaultLimit = 10;
    private const int MaxLimit = 100;
    private readonly IStorageService _storageService = storageService;

    public override void ValidateOptions(RecordListOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        AdmeServiceValidator.ValidateTarget(endpointValidator, options.Endpoint, options.DataPartition, options.AuthAppId, validationResult);
        AdmeServiceValidator.ValidateKind(options.Kind, validationResult);

        if (options.Limit is < 1 or > MaxLimit)
        {
            var message = $"--limit must be between 1 and {MaxLimit}.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, RecordListOptions options, CancellationToken cancellationToken)
    {
        try
        {
            // The service applies the limit on each request. The cursor identifies where to resume
            // within the kind, so changing the page size does not invalidate it.
            var cursor = new PaginationCursor(Id, options.Endpoint, options.DataPartition, options.Kind,
                options.Tenant, AdmeServiceHelper.GetAuthScope(options.AuthAppId));
            var result = await _storageService.QueryRecordsByKindAsync(
                options.Endpoint, options.DataPartition, options.Kind, options.Limit ?? DefaultLimit,
                cursor.Decode(options.Cursor), options.Tenant, options.AuthAppId, cancellationToken);
            context.Response.Results = ResponseResult.Create(
                new(new(result.Result.Results), result.CorrelationId)
                {
                    NextCursor = cursor.Encode(result.Result.Cursor),
                },
                AdmeJsonContext.Default.AdmeResponseRecordListResult);
        }
        catch (Exception ex)
        {
            HandleException(context, ex);
        }

        return context.Response;
    }
}
