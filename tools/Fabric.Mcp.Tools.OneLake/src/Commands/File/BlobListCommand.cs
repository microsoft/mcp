// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Options;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;

namespace Fabric.Mcp.Tools.OneLake.Commands.File;

[HiddenCommand]
[CommandMetadata(
    Id = "3d7ce5ba-e365-4e5c-9542-c2550c0fd11a",
    Name = "list",
    Title = "List OneLake Blobs",
    Description = "List files and directories in OneLake storage as blobs. Browse the contents of a lakehouse or specific directory path with optional recursive listing in blob format. If no path is specified, intelligently discovers content by searching both Files and Tables folders automatically, providing comprehensive visibility across all top-level OneLake folders. Use --format=raw to get the unprocessed OneLake API response for debugging.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false)]
public sealed class BlobListCommand(ILogger<BlobListCommand> logger, IOneLakeService oneLakeService)
    : AuthenticatedCommand<BlobListOptions, BlobListCommand.BlobListCommandResult>
{
    private readonly ILogger<BlobListCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));

    public override void ValidateOptions(BlobListOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        if (string.IsNullOrWhiteSpace(options.WorkspaceId) && string.IsNullOrWhiteSpace(options.Workspace))
        {
            const string message = "Workspace identifier is required. Provide --workspace or --workspace-id.";
            validationResult.AddError(message, message);
        }

        if (string.IsNullOrWhiteSpace(options.ItemId) && string.IsNullOrWhiteSpace(options.Item))
        {
            const string message = "Item identifier is required. Provide --item or --item-id.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, BlobListOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var workspaceIdentifier = !string.IsNullOrWhiteSpace(options.WorkspaceId)
                ? options.WorkspaceId
                : options.Workspace!;

            var itemIdentifier = !string.IsNullOrWhiteSpace(options.ItemId)
                ? options.ItemId
                : options.Item!;

            // Check if raw format is requested
            if (options.Format?.ToLowerInvariant() == "raw")
            {
                var rawResponse = await _oneLakeService.ListBlobsRawAsync(
                    workspaceIdentifier,
                    itemIdentifier,
                    options.Path,
                    options.Recursive,
                    cancellationToken);

                var rawResult = new BlobListCommandResult(null, null, rawResponse);
                context.Response.Results = ResponseResult.Create(rawResult, OneLakeJsonContext.Default.BlobListCommandResult);
                return context.Response;
            }

            List<OneLakeFileInfo> files;

            // Use intelligent discovery if no path is specified
            if (string.IsNullOrWhiteSpace(options.Path))
            {
                files = (await _oneLakeService.ListBlobsIntelligentAsync(
                    workspaceIdentifier,
                    itemIdentifier,
                    options.Recursive,
                    cancellationToken)).ToList();
            }
            else
            {
                files = (await _oneLakeService.ListBlobsAsync(
                    workspaceIdentifier,
                    itemIdentifier,
                    options.Path,
                    options.Recursive,
                    cancellationToken)).ToList();
            }

            var result = new BlobListCommandResult(files, options.Path ?? "", null);
            context.Response.Results = ResponseResult.Create(result, OneLakeJsonContext.Default.BlobListCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing blobs in workspace {WorkspaceId}, item {ItemId}, path {Path}.",
                options.WorkspaceId, options.ItemId, options.Path);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record BlobListCommandResult(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<OneLakeFileInfo>? Files,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? BasePath,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RawResponse);
}
