// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Options;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Options;

namespace Fabric.Mcp.Tools.OneLake.Commands.File;

[CommandMetadata(
    Id = "f6b3249d-6481-4e80-9d34-0d6867718dd7",
    Name = "upload-file",
    Title = "Upload OneLake File",
    Description = "Uploads a file to OneLake storage from inline content or local file path. Local file paths are only supported with the stdio transport; use inline content over HTTP. Use this when the user needs to store data in OneLake. Supports overwrite control and content type specification.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = true,
    Idempotent = false,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false)]
public sealed class BlobPutCommand(
    ILogger<BlobPutCommand> logger,
    IOneLakeService oneLakeService,
    OneLakeLocalFileInputPolicy localFileInputPolicy)
    : AuthenticatedCommand<BlobPutOptions, BlobPutCommand.BlobPutCommandResult>
{
    private readonly ILogger<BlobPutCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));
    private readonly OneLakeLocalFileInputPolicy _localFileInputPolicy = localFileInputPolicy ?? throw new ArgumentNullException(nameof(localFileInputPolicy));

    public override void ValidateOptions(BlobPutOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        try
        {
            _localFileInputPolicy.Validate(options.LocalFilePath, options.Content);
        }
        catch (ArgumentException ex)
        {
            validationResult.AddError(ex.Message, ex.Message);
            return;
        }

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

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, BlobPutOptions options, CancellationToken cancellationToken)
    {
        try
        {
            _localFileInputPolicy.Validate(options.LocalFilePath, options.Content);

            var workspaceIdentifier = !string.IsNullOrWhiteSpace(options.WorkspaceId)
                ? options.WorkspaceId
                : options.Workspace!;

            var itemIdentifier = !string.IsNullOrWhiteSpace(options.ItemId)
                ? options.ItemId
                : options.Item!;

            using var contentStream = ResolveContentStream(options, out var contentLength);

            var result = await _oneLakeService.PutBlobAsync(
                workspaceIdentifier,
                itemIdentifier,
                options.FilePath,
                contentStream,
                contentLength,
                options.ContentType,
                options.Overwrite,
                cancellationToken);

            var commandResult = new BlobPutCommandResult(
                result.WorkspaceId,
                result.ItemId,
                result.Path,
                result.ContentLength,
                result.ContentType,
                result.ETag,
                result.LastModified,
                result.RequestId,
                result.Version,
                result.RequestServerEncrypted,
                result.ContentMd5,
                result.ContentCrc64,
                result.EncryptionScope,
                result.EncryptionKeySha256,
                result.VersionId,
                result.ClientRequestId,
                result.RootActivityId,
                options.Overwrite ? "File uploaded successfully (overwritten)." : "File uploaded successfully.");

            context.Response.Status = HttpStatusCode.Created;
            context.Response.Results = ResponseResult.Create(commandResult, OneLakeJsonContext.Default.BlobPutCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading blob {BlobPath} in workspace {WorkspaceId}, item {ItemId}.",
                options.FilePath, options.WorkspaceId, options.ItemId);
            HandleException(context, ex);
        }

        return context.Response;
    }

    private static Stream ResolveContentStream(BlobPutOptions options, out long contentLength)
    {
        if (!string.IsNullOrEmpty(options.LocalFilePath))
        {
            if (!System.IO.File.Exists(options.LocalFilePath))
            {
                throw new FileNotFoundException($"Local file not found: {options.LocalFilePath}");
            }

            var fileStream = System.IO.File.OpenRead(options.LocalFilePath);
            contentLength = fileStream.Length;
            return fileStream;
        }

        if (!string.IsNullOrEmpty(options.Content))
        {
            var bytes = Encoding.UTF8.GetBytes(options.Content);
            contentLength = bytes.LongLength;
            return new MemoryStream(bytes);
        }

        throw new ArgumentException("Either --content or --local-file-path must be specified when uploading a blob.");
    }

    public sealed record BlobPutCommandResult(
        string WorkspaceId,
        string ItemId,
        string BlobPath,
        long ContentLength,
        string ContentType,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ETag,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? LastModified,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RequestId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Version,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool? RequestServerEncrypted,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentMd5,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ContentCrc64,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionScope,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? EncryptionKeySha256,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VersionId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ClientRequestId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? RootActivityId,
        string Message);
}

public sealed class BlobPutOptions
{
    [Option(Description = OneLakeOptionDescriptions.WorkspaceId)]
    public string? WorkspaceId { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Workspace)]
    public string? Workspace { get; set; }

    [Option(Description = OneLakeOptionDescriptions.ItemId)]
    public string? ItemId { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Item)]
    public string? Item { get; set; }

    [Option(Description = OneLakeOptionDescriptions.FilePath)]
    public required string FilePath { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Content)]
    public string? Content { get; set; }

    [Option(Description = OneLakeOptionDescriptions.LocalFilePath)]
    public string? LocalFilePath { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Overwrite)]
    public bool Overwrite { get; set; }

    [Option(Description = "MIME content type to set on the uploaded file (e.g., 'application/json'). Defaults to 'application/octet-stream'.")]
    public string? ContentType { get; set; }
}
