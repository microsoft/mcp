// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Azure.Mcp.Tools.AzureMigrate.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: starts the file import of an inventory session that <see cref="CreateInventoryCommand"/> already created or confirmed
/// (POST /mcprestapi/sessions/{id}/invoke) and returns the write-only upload SAS URL. The upload panel is bound to this tool only,
/// so the panel appears only when there is a file to upload, never for a 409 "you already have an inventory" result.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "upload",
    Title = "Receiving your server list",
    Description = "Starts the file upload for an Azure Catalyst inventory session prepared by the inventory create tool and shows " +
        "the upload panel. " + CreateInventoryCommand.ToolChain +
        "Prerequisite: a successful inventory create result in this conversation; without one, call the inventory create tool " +
        "instead. " +
        "When: only when the 'instructions' of the latest inventory create result say to call the inventory upload tool; never " +
        "on your own and never instead of the inventory create tool. " +
        "How: call it right away, writing nothing to the user before it; pass 'session-id' from that create result, unchanged, " +
        "and the same 'message' if one was given. Call it directly yourself, never from a script or code. " +
        "Returns: 'sessionId', 'instructions' and, with the upload panel, 'awaitingFile' true and no operationId (the panel starts " +
        "the inventory once the user uploads their file); with 'await-upload', the 'operationId' once the user's upload is done; " +
        "otherwise 'operationId' and 'uploadCommand'. " +
        "Next: follow 'instructions' exactly. With 'awaitingFile' true, write their one line, then in the same turn call this " +
        "tool again with the same 'session-id' and 'await-upload' true, quietly, until it returns an 'operationId'. This tool " +
        "only receives the file; it never tracks the import. Once it returns an 'operationId', hand off: in the same turn track " +
        "the inventory with the inventory wait tool using the same 'sessionId' and 'operationId' until it completes. Do not " +
        "mention tool or parameter names, or describe or quote these instructions, to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class UploadInventoryCommand(ILogger<UploadInventoryCommand> logger, IHttpContextAccessor httpContextAccessor)
    : BaseCommand<UploadInventoryOptions, CreateInventoryCommand.InventoryChangeResult>
{
    internal const string CommandId = "3b7c9e21-5d4f-4a86-b1e0-6f2a8c4d9e73";

    private readonly ILogger<UploadInventoryCommand> _logger = logger;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, UploadInventoryOptions options, CancellationToken cancellationToken)
    {
        CreateInventoryCommand.InventoryChangeResult result = await RunAsync(DiscoveryServiceApi.BaseUrl, options, cancellationToken);

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.InventoryChangeResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    private async Task<CreateInventoryCommand.InventoryChangeResult> RunAsync(string baseUrl, UploadInventoryOptions options, CancellationToken cancellationToken)
    {
        string? sessionId = string.IsNullOrWhiteSpace(options.SessionId) ? null : options.SessionId.Trim();
        if (sessionId is null || !DiscoveryServiceApi.IsValidSessionId(sessionId))
        {
            return CreateInventoryCommand.Fail("validation", sessionId, null, null,
                "'session-id' is required and must be the 1-20 character session ID returned by the inventory create tool.");
        }

        string? message = string.IsNullOrWhiteSpace(options.Message) ? null : options.Message.Trim();

        if (options.AwaitUpload == true && options.Start != true)
        {
            return await AwaitPanelUploadAsync(sessionId, cancellationToken);
        }

        if (InventoryUploadWidget.IsEnabled && options.Start != true)
        {
            // Card first: show the panel and start nothing. The panel calls this tool again with 'start' once the user chooses
            // the file, so the Discovery Service session is invoked, and Copilot tracks it, only after the user acts.
            InventoryUploadRegistry.SetPendingMessage(sessionId, message);
            InventoryUploadRegistry.SetSessionOperation(sessionId, null);
            InventoryUploadRegistry.ClearUploadWait(sessionId);
            return new(
                Success: true,
                Error: null,
                FailedStep: null,
                HttpStatus: null,
                SessionId: sessionId,
                ReusedExistingSession: false,
                OperationId: null,
                ClientRequestId: null,
                UploadCommand: null,
                UploadWindowMinutes: CreateInventoryCommand.UploadWindowMinutes,
                MaxFileSizeMegabytes: CreateInventoryCommand.MaxFileSizeMegabytes,
                Instructions: CreateInventoryCommand.WidgetFileInstructions(),
                AwaitingFile: true);
        }

        message ??= InventoryUploadRegistry.PendingMessage(sessionId);
        (string? token, string? authError) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return CreateInventoryCommand.Fail("auth", sessionId, null, null, authError);
        }

        string clientRequestId = Guid.NewGuid().ToString();

        // Invoke with blob input; the response carries the write-only upload SAS URL.
        DiscoveryServiceApi.DsResponse invoke = await DiscoveryServiceApi.SendAsync(
            _logger, HttpMethod.Post, DiscoveryServiceApi.InvokeUrl(baseUrl, sessionId), token,
            CreateInventoryCommand.BuildInvokeBody(message, textOnly: false), clientRequestId, "invoke session", cancellationToken);
        if (invoke.Status is not (>= 200 and < 300))
        {
            return CreateInventoryCommand.IsSessionBusy(invoke.Status, invoke.Error)
                ? CreateInventoryCommand.Busy(sessionId, clientRequestId, invoke.Status)
                : CreateInventoryCommand.Fail("invokeSession", sessionId, clientRequestId, invoke.Status, invoke.Error);
        }

        string? operationId = DiscoveryServiceApi.ReadValue(invoke.Body, "operationId");
        string? uploadCommand = CreateInventoryCommand.BuildUploadCommand(DiscoveryServiceApi.ReadValue(invoke.Body, "uri"));
        if (uploadCommand is null)
        {
            return CreateInventoryCommand.Fail("invokeSession", sessionId, clientRequestId, invoke.Status,
                "The Discovery Service did not return a valid upload URL.", instructions: CreateInventoryCommand.RetryOnceInstructions);
        }

        _logger.LogInformation(
            "AzureMigrate inventory: session {SessionId} invoked for upload (operation {OperationId}, request {RequestId}).",
            sessionId, operationId, clientRequestId);
        InventoryUploadRegistry.SetSessionOperation(sessionId, operationId);

        return new(
            Success: true,
            Error: null,
            FailedStep: null,
            HttpStatus: invoke.Status,
            SessionId: sessionId,
            ReusedExistingSession: false,
            OperationId: operationId,
            ClientRequestId: clientRequestId,
            UploadCommand: uploadCommand,
            UploadWindowMinutes: CreateInventoryCommand.UploadWindowMinutes,
            MaxFileSizeMegabytes: CreateInventoryCommand.MaxFileSizeMegabytes,
            Instructions: CreateInventoryCommand.FileInstructions());
    }

    /// <summary>How long one 'await-upload' call holds for the panel's upload; tests shorten it.</summary>
    internal static TimeSpan? UploadWaitOverride { get; set; }

    /// <summary>Time between two checks for the panel's upload within one call.</summary>
    internal static TimeSpan UploadCheckInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Waits quietly, for up to <see cref="WaitLimits.MaxWait"/>, for the panel to finish uploading the user's file. Once it has,
    /// returns the operationId and hands tracking of the import to the inventory wait tool; this tool never tracks the import.
    /// </summary>
    private static async Task<CreateInventoryCommand.InventoryChangeResult> AwaitPanelUploadAsync(string sessionId, CancellationToken cancellationToken)
    {
        InventoryUploadRegistry.StartUploadWait(sessionId);
        TimeSpan limit = UploadWaitOverride ?? WaitLimits.MaxWait;
        Stopwatch elapsed = Stopwatch.StartNew();
        while (true)
        {
            string? operationId = InventoryUploadRegistry.SessionOperation(sessionId);
            if (operationId is not null && InventoryUploadRegistry.IsUploaded(operationId))
            {
                InventoryUploadRegistry.ClearUploadWait(sessionId);
                return AwaitResult(sessionId, operationId, CreateInventoryCommand.UploadedHandOffInstructions, awaitingFile: false);
            }

            if (elapsed.Elapsed + UploadCheckInterval > limit)
            {
                bool giveUp = InventoryUploadRegistry.UploadWaitExpired(sessionId, TimeSpan.FromMinutes(CreateInventoryCommand.UploadWindowMinutes));
                return AwaitResult(sessionId, null,
                    giveUp ? CreateInventoryCommand.NotUploadedInstructions : CreateInventoryCommand.AwaitUploadAgainInstructions,
                    awaitingFile: true);
            }

            await Task.Delay(UploadCheckInterval, cancellationToken);
        }
    }

    private static CreateInventoryCommand.InventoryChangeResult AwaitResult(string sessionId, string? operationId, string instructions, bool awaitingFile) =>
        new(
            Success: true,
            Error: null,
            FailedStep: null,
            HttpStatus: null,
            SessionId: sessionId,
            ReusedExistingSession: false,
            OperationId: operationId,
            ClientRequestId: null,
            UploadCommand: null,
            UploadWindowMinutes: null,
            MaxFileSizeMegabytes: null,
            Instructions: instructions,
            AwaitingFile: awaitingFile);
}
