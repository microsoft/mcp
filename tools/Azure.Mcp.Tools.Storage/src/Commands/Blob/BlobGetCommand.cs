// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Options.Blob;
using Azure.Mcp.Tools.Storage.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Storage.Commands.Blob;

[CommandMetadata(
    Id = "d6bdc190-e68f-49af-82e7-9cf6ec9b8183",
    Name = "get",
    Title = "Get Storage Blob Details",
    Description = """
        List/get/show blobs in a blob container in Storage account. Use this tool to list the blobs in a container or
        get details for a specific blob. If no blob is specified, returns one page of up to 100 blobs and directory
        prefixes combined, optionally filtering on a prefix. Use --delimiter '/' to browse virtual directories one
        level at a time. The page size is fixed. Pass nextCursor unchanged as --cursor with the same account,
        container, prefix, delimiter, and tenant to retrieve another page, even if the current page is empty.
        The prefix is ignored if a blob is specified. Do not combine --cursor or --delimiter with --blob.

        Required: --account, --container
        Optional: --blob, --tenant, --prefix, --delimiter, --cursor, --select

        Returns: blob name, size, lastModified, contentType, contentHash, metadata, and blob properties.
        Hierarchical listings also return prefixes (virtual directory paths).
        Do not use this tool to list containers in the storage account.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class BlobGetCommand(ILogger<BlobGetCommand> logger, IStorageService storageService)
    : AuthenticatedCommand<BlobGetOptions, BlobGetCommand.BlobGetCommandResult>
{
    private readonly ILogger<BlobGetCommand> _logger = logger;
    private readonly IStorageService _storageService = storageService;

    public override JsonTypeInfo<BlobGetCommandResult>? ResultTypeInfo => StorageJsonContext.Default.BlobGetCommandResult;

    protected override string SelectableCollectionProperty => "blobs";

    public override void ValidateOptions(BlobGetOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        if (options.Cursor is not null && !string.IsNullOrEmpty(options.Blob))
        {
            const string message = "--cursor cannot be used with --blob.";
            validationResult.AddError(message, message);
        }

        if (options.Delimiter is { Length: 0 })
        {
            const string message = "--delimiter must not be empty.";
            validationResult.AddError(message, message);
        }

        if (!string.IsNullOrEmpty(options.Blob) && options.Delimiter is not null)
        {
            const string message = "--delimiter cannot be used with --blob.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, BlobGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            // Preserve existing flat-list cursors while binding hierarchy cursors to their delimiter.
            var cursor = options.Delimiter is null
                ? new PaginationCursor(Id, options.Account, options.Container, options.Prefix, options.Tenant)
                : new PaginationCursor(Id, options.Account, options.Container, options.Prefix, options.Tenant, options.Delimiter);
            var serviceCursor = cursor.Decode(options.Cursor);
            if (options.Delimiter is not null)
            {
                var page = await _storageService.ListBlobs(
                    options.Account,
                    options.Container,
                    options.Delimiter,
                    options.Prefix,
                    serviceCursor,
                    options.Tenant,
                    cancellationToken);

                SetResult(context, new BlobGetCommandResult(page.Blobs, cursor.Encode(page.NextCursor), page.Prefixes));
                return context.Response;
            }

            var details = await _storageService.GetBlobDetails(
                options.Account,
                options.Container,
                options.Blob,
                options.Prefix,
                serviceCursor,
                options.Tenant,
                cancellationToken
            );

            SetResult(context, new BlobGetCommandResult(details.Blobs ?? [], cursor.Encode(details.NextCursor)));
            return context.Response;
        }
        catch (Exception ex)
        {
            if (options.Blob is null)
            {
                _logger.LogError(ex, "Error listing blob details. Account: {Account}, Container: {Container}.", options.Account, options.Container);
            }
            else
            {
                _logger.LogError(ex, "Error getting blob details. Account: {Account}, Container: {Container}, Blob: {Blob}.", options.Account, options.Container, options.Blob);
            }
            HandleException(context, ex);
            return context.Response;
        }
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden && reqEx.ErrorCode is "AuthorizationPermissionMismatch" or "InsufficientAccountPermissions" =>
            $"Access denied reading blob details. This commonly happens when the caller has a management-plane role (e.g., Contributor/Owner) but lacks a data-plane role such as 'Storage Blob Data Reader' or 'Storage Blob Data Contributor' on this storage account. See https://learn.microsoft.com/rest/api/storageservices/blob-service-error-codes for error code details. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            $"Access denied reading blob details. This can result from a missing data-plane RBAC role, storage account network/firewall restrictions, or an invalid/expired credential. See https://learn.microsoft.com/rest/api/storageservices/blob-service-error-codes for error code details. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.ErrorCode == "BlobNotFound" =>
            $"Blob not found. Verify the blob name exists in the specified container. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.ErrorCode == "ContainerNotFound" =>
            $"Container not found. Verify the container exists in the specified storage account. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            $"Container or blob not found. Verify the account, container, and blob names. See https://learn.microsoft.com/rest/api/storageservices/blob-service-error-codes for error code details. Details: {reqEx.Message}",
        RequestFailedException reqEx => reqEx.Message,
        _ => base.GetErrorMessage(ex)
    };

    public record BlobGetCommandResult(
        List<BlobInfo> Blobs,
        string? NextCursor = null,
        List<string>? Prefixes = null);
}
