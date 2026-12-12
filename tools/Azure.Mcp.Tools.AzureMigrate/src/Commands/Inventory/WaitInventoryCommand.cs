// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Azure.Mcp.Tools.AzureMigrate.Services;
using ModelContextProtocol;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: waits quietly for an inventory operation, keeping the agent's turn open until it completes. Each call checks the operation
/// like the status command, repeating for up to <see cref="WaitLimits.MaxWait"/>, and returns as soon as
/// it completes or the time is up. While it waits the agent writes only the one progress line each result gives; waiting for the
/// user's panel upload belongs to the upload tool ('await-upload'), which hands the operationId over here. Once it completes, the
/// agent calls the status tool once to show the inventory summary card and replies once. A text-only change or question
/// ('text-only') is tracked the same way but returns its result directly, so the agent answers in plain chat with no card.
/// </summary>
[CommandMetadata(
    Id = "8c3e1f7a-4b2d-4e9a-a6c5-7d1f0b2e9a41",
    Name = "wait",
    Title = "Processing your inventory",
    Description = "Waits quietly, for up to a few minutes per call, for an Azure Catalyst inventory operation started by the " +
        "inventory upload or update tool. " + CreateInventoryCommand.ToolChain +
        "Prerequisite: an operationId from an inventory upload or update result. " +
        "When: only when the 'instructions' of the latest inventory result say to call the inventory wait tool, including " +
        "the hand-off once the inventory upload tool ('await-upload') returns the operationId of the user's panel upload. " +
        "Never call it to wait for the user's file; the inventory upload tool does that. " +
        "How: pass 'session-id' and 'operation-id' (required) from the latest upload or update result, unchanged, and " +
        "'text-only' true when they came from the inventory update tool or an upload panel hand-off. Call it directly yourself, " +
        "one call at a time; never write or run a script or code to call it. " +
        "Returns: the same fields as the inventory status tool: 'status', 'isCompleted', 'instructions' and, when finished, either " +
        "'result' or 'errorCode'/'errorMessage'. " +
        "Next: follow 'instructions': call this tool again while 'isCompleted' is false, writing to the user only the one-line " +
        "status they give; once it is " +
        "true, do what they say. Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class WaitInventoryCommand(GetInventoryStatusCommand statusCommand)
    : BaseCommand<WaitInventoryOptions, GetInventoryStatusCommand.GetInventoryStatusCommandResult>
{
    private readonly GetInventoryStatusCommand _statusCommand = statusCommand;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, WaitInventoryOptions options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.OperationId))
        {
            // The wait tool only tracks an operation; receiving the panel's file belongs to the upload tool ('await-upload').
            context.Response.Status = HttpStatusCode.OK;
            context.Response.Results = ResponseResult.Create(
                new GetInventoryStatusCommand.GetInventoryStatusCommandResult(false, "'operation-id' is required.", null,
                    options.SessionId, null, null, false, null, null, null, null, MissingOperationInstructions, false),
                AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
            context.Response.Message = string.Empty;
            return context.Response;
        }

        if (options.Uploaded == true)
        {
            // The upload panel reports its finished upload, so the agent's next wait result says the file is being processed.
            InventoryUploadRegistry.MarkUploaded(options.OperationId);
            context.Response.Status = HttpStatusCode.OK;
            context.Response.Results = ResponseResult.Create(
                new GetInventoryStatusCommand.GetInventoryStatusCommandResult(true, null, null, options.SessionId, options.OperationId,
                    "Running", false, null, null, null, null, "Nothing to do; the agent is already tracking this inventory.", false),
                AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
            context.Response.Message = string.Empty;
            return context.Response;
        }

        // One call covers the whole wait (up to WaitLimits.MaxWait), so the host shows a single wait step instead of "(N times)".
        // It also returns early once the upload panel reports the file, so the agent can say it is now being processed.
        bool uploadedAtStart = InventoryUploadRegistry.IsUploaded(options.OperationId);
        Stopwatch elapsed = Stopwatch.StartNew();
        GetInventoryStatusCommand.GetInventoryStatusCommandResult result;
        bool waitingForFile = false;
        int checks = 0;
        do
        {
            await NotifyProgressAsync(
                context,
                ++checks,
                InventoryUploadRegistry.IsUploaded(options.OperationId) || options.TextOnly == true
                    ? GetInventoryStatusCommand.ProcessingLine
                    : CreateInventoryCommand.WaitingForFileLine,
                cancellationToken);
            result = await _statusCommand.RunAsync(
                DiscoveryServiceApi.BaseUrl,
                new GetInventoryStatusOptions { SessionId = options.SessionId, OperationId = options.OperationId, NoWait = false },
                cancellationToken);
        }
        while (result.Success && !result.IsCompleted
            && (uploadedAtStart || !InventoryUploadRegistry.IsUploaded(options.OperationId))
            && elapsed.Elapsed + TimeSpan.FromSeconds(GetInventoryStatusCommand.MaxWaitSeconds) <= WaitLimits.MaxWait);

        if (result.Success && !result.IsCompleted && options.TextOnly != true && InventoryUploadWidget.IsEnabled)
        {
            // The first wait to see the upload writes the processing line; each later still-processing wait writes its own line.
            bool uploaded = InventoryUploadRegistry.IsUploaded(options.OperationId);
            int processingWait = uploaded && uploadedAtStart ? InventoryUploadRegistry.NextProcessingWait(options.OperationId) : 0;
            result = result with
            {
                // The Discovery Service reports Running while it waits for the file too; say plainly that the file is not in yet.
                Status = uploaded ? result.Status : WaitingForFileUploadStatus,
                Instructions = GetInventoryStatusCommand.RunningInstructions(uploaded, processingWait),
            };
            waitingForFile = !uploaded;
        }

        if (result.Success && options.TextOnly == true)
        {
            // Text-only tracking (a refine change or question, or an import uploaded in the panel): keep 'result' so the agent
            // answers in plain chat, and never hand off to the status card.
            result = result with
            {
                Instructions = TextOnlyInstructions(
                    result.Status, result.IsCompleted, result.ErrorCode, result.HasWarnings,
                    import: InventoryUploadRegistry.IsUploaded(options.OperationId)),
            };
        }
        else if (result.Success && result.IsCompleted && InventorySummaryWidget.IsEnabled)
        {
            // The agent shows the summary card with one status call, which returns the summary again; leave it out here.
            result = result with { Result = null, Instructions = GetInventoryStatusCommand.ShowSummaryInstructions };
        }

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
        context.Response.Message = waitingForFile ? CreateInventoryCommand.WaitingForFileLine : string.Empty;
        return context.Response;
    }

    /// <summary>Sends an MCP progress message so the host can show what the wait is doing; best effort.</summary>
    private static async Task NotifyProgressAsync(CommandContext context, int progress, string message, CancellationToken cancellationToken)
    {
        if (context.McpServer is null || context.ProgressToken is null)
        {
            return;
        }

        try
        {
            await context.McpServer.NotifyProgressAsync(
                context.ProgressToken.Value,
                new ProgressNotificationValue { Progress = progress, Message = message },
                cancellationToken: cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A client that drops progress must not fail the wait.
        }
    }

    /// <summary>Status the wait returns while the inventory still waits for the user's file.</summary>
    internal const string WaitingForFileUploadStatus = "WaitingForFileUpload";

    /// <summary>Instructions when the wait tool is called without an operation-id.</summary>
    internal const string MissingOperationInstructions = "Write nothing to the user. The inventory wait tool needs the " +
        "operationId. If the upload panel is shown and the file is not in yet, call the inventory upload tool with the same " +
        "sessionId and 'await-upload' true instead; it returns the operationId once the user's upload is done.";

    /// <summary>
    /// For a text-only change (not a question): the agent exports the refined inventory before replying and links it in the
    /// details line, so the user can download the updated file.
    /// </summary>
    internal const string ChangeLinkInstructions =
        "If the user changed or corrected inventory data (not if they only asked a question), before you reply call the inventory " +
        "export tool once with the same sessionId and output 'refined'; do not follow that export result's instructions and do " +
        "not reply separately for it. End the key-facts sentence with exactly: 'Here is your updated refined inventory: " +
        "**[Download the refined inventory](<downloadUrl>)**. The link stays active for a limited time; ask me anytime for a fresh " +
        "one.', using downloadUrl exactly as returned, without retyping or shortening it (this does not count toward the line " +
        "limit). If the export fails, leave the link out and do not mention it. For a question, do not call the export tool and " +
        "do not add a link.";

    /// <summary>Returns the instructions for text-only tracking: keep waiting quietly, or answer from its result.</summary>
    /// <param name="status">The operation status.</param>
    /// <param name="isCompleted">Whether the operation has completed.</param>
    /// <param name="errorCode">The operation error code, if any.</param>
    /// <param name="hasWarnings">Whether the inventory has data warnings.</param>
    /// <param name="import">True for a new import uploaded in the panel: the final reply is the text inventory summary.</param>
    internal static string TextOnlyInstructions(string? status, bool isCompleted, string? errorCode, bool hasWarnings = false, bool import = false)
    {
        if (!isCompleted)
        {
            return (import
                    ? "Write once, only if you have not already, the exact line '" + GetInventoryStatusCommand.ProcessingLine +
                        "', and nothing else. Call"
                    : "Write nothing to the user. Call") + " the inventory wait tool again with the same sessionId, operationId and " +
                "text-only true until isCompleted is true. If you must stop before it completes, reply only: 'I'm still checking " +
                "your inventory. Ask me again in a minute.'";
        }

        if (import)
        {
            return "Reply once, in plain chat with no card; do not call the inventory status tool for it. " +
                GetInventoryStatusCommand.GetInstructions(status ?? string.Empty, true, errorCode, hasWarnings: hasWarnings, summaryCard: false);
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            return "Reply once, in plain chat with no card, answering the user's question or confirming their change from 'result'. " +
                "Use at most 3 short lines: a bold headline with the answer, one short sentence of key facts (when the answer is a " +
                "few servers, name up to 5 of them inline and give the count of the rest), and a '**Next step:**' line in bold on its " +
                "own new line, each separated by a blank line. No tables, headings or pasted 'result'. Do not call the inventory " +
                "status tool for it, and do not say which tool you used. " + ChangeLinkInstructions +
                (hasWarnings
                    ? " The inventory still has warnings, so the '**Next step:**' is to give the missing or invalid values in the " +
                        "chat; never offer, suggest or start a cost estimate or business case from this reply."
                    : " Do not start a cost estimate, business case or ROI summary, or ask for its region or any other input, in " +
                        "this turn, even if the user asked for one earlier: reply first. If the user changed or corrected data, the " +
                        "'**Next step:**' is " + ReplyFormat.AfterInventory);
        }

        return ReplyFormat.Failure(
            string.Equals(errorCode, "NoFileUploadedForImport", StringComparison.OrdinalIgnoreCase)
                ? "Your inventory isn't ready for changes yet."
                : "I couldn't apply that to your inventory.",
            "offer to try again, or to start a new inventory from a file if this one is not ready.");
    }
}
