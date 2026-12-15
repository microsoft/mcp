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
/// it completes or the time is up. While it waits the agent writes only the one progress line each result gives. Called with only
/// a session-id, it instead waits for the user's upload in the panel and returns the operationId (the upload tool is not called
/// again, so no second panel renders). Once it completes, the
/// agent calls the status tool once to show the inventory summary card and replies once. A text-only change or question
/// ('text-only') is tracked the same way but returns its result directly, so the agent answers in plain chat with no card; a
/// panel import's final result carries the backend's session summary, which the agent summarises in 3-4 lines.
/// </summary>
[CommandMetadata(
    Id = "8c3e1f7a-4b2d-4e9a-a6c5-7d1f0b2e9a41",
    Name = "wait",
    Title = "Processing your inventory",
    Description = "Waits quietly, for up to a few minutes per call, for an Azure Catalyst inventory operation started by the " +
        "inventory upload or update tool. " + CreateInventoryCommand.ToolChain +
        "Prerequisite: a sessionId from an inventory create or upload result. " +
        "When: only when the 'instructions' of the latest inventory result say to call the inventory wait tool, including " +
        "right after the upload panel is shown: then pass only 'session-id' (no 'operation-id'); it waits for the user's " +
        "upload in the panel and returns the operationId. Never call the inventory upload tool again to wait for the file. " +
        "How: pass 'session-id' and, to track an operation, 'operation-id' from the latest upload, update or wait result, " +
        "unchanged, and " +
        "'text-only' true when they came from the inventory update tool or an upload panel hand-off. Call it directly yourself, " +
        "one call at a time; never write or run a script or code to call it. " +
        "Returns: the same fields as the inventory status tool: 'status', 'isCompleted', 'instructions' and, when finished, " +
        "'result', 'summary' or 'errorCode'/'errorMessage'. " +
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
            GetInventoryStatusCommand.GetInventoryStatusCommandResult missing = DiscoveryServiceApi.IsValidSessionId(options.SessionId?.Trim())
                ? await AwaitPanelUploadAsync(options.SessionId!.Trim(), cancellationToken)
                : new GetInventoryStatusCommand.GetInventoryStatusCommandResult(false, "'operation-id' is required.", null,
                    options.SessionId, null, null, false, null, null, null, null, MissingOperationInstructions, false);
            context.Response.Status = HttpStatusCode.OK;
            context.Response.Results = ResponseResult.Create(missing, AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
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
        using (CancellationTokenSource heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            // Progress goes out on a fixed heartbeat rather than per check, so a host that resets its tool timeout on progress
            // keeps one long wait call alive.
            Task heartbeat = SendProgressHeartbeatAsync(
                context,
                () => InventoryUploadRegistry.IsUploaded(options.OperationId) || options.TextOnly == true
                    ? GetInventoryStatusCommand.ProcessingLine
                    : CreateInventoryCommand.WaitingForFileLine,
                heartbeatStop.Token);
            try
            {
                do
                {
                    result = await _statusCommand.RunAsync(
                        DiscoveryServiceApi.BaseUrl,
                        new GetInventoryStatusOptions { SessionId = options.SessionId, OperationId = options.OperationId, NoWait = false },
                        cancellationToken);
                }
                while (result.Success && !result.IsCompleted
                    && (uploadedAtStart || !InventoryUploadRegistry.IsUploaded(options.OperationId))
                    && elapsed.Elapsed + TimeSpan.FromSeconds(GetInventoryStatusCommand.MaxWaitSeconds) <= WaitLimits.MaxWait);
            }
            finally
            {
                heartbeatStop.Cancel();
                await heartbeat;
            }
        }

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
            bool import = InventoryUploadRegistry.IsUploaded(options.OperationId);
            // Whether the run completed with warnings comes from the session's 'outputResult'; operation status has no such state.
            (string? summary, string? outputResult) = result.IsCompleted && string.Equals(result.Status, "Succeeded", StringComparison.OrdinalIgnoreCase)
                ? await _statusCommand.GetSessionSummaryAsync(DiscoveryServiceApi.BaseUrl, options.SessionId!.Trim(), cancellationToken)
                : (null, null);
            if (!import)
            {
                summary = null;
            }

            result = summary is not null
                // A panel import's final reply is the backend's session summary, shown exactly as the backend wrote it.
                ? result with
                {
                    Summary = summary,
                    Result = null,
                    HasWarnings = HasImportWarnings(outputResult, result.HasWarnings),
                    Instructions = SessionSummaryInstructions(outputResult, result.HasWarnings),
                }
                // A refine or question replies from the operation status 'result'; its warnings come from the session.
                : result with
                {
                    HasWarnings = HasImportWarnings(outputResult, result.HasWarnings),
                    Instructions = TextOnlyInstructions(
                        result.Status, result.IsCompleted, result.ErrorCode, HasImportWarnings(outputResult, result.HasWarnings), import: import,
                        processingWait: import && !result.IsCompleted ? InventoryUploadRegistry.NextProcessingWait(options.OperationId) : 0),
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

    /// <summary>
    /// Sends an MCP progress message at the start of the wait and then every <see cref="WaitLimits.ProgressInterval"/> until
    /// stopped; best effort.
    /// </summary>
    private static async Task SendProgressHeartbeatAsync(CommandContext context, Func<string> message, CancellationToken stop)
    {
        int progress = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                await NotifyProgressAsync(context, ++progress, message(), stop);
                await Task.Delay(WaitLimits.ProgressInterval, stop);
            }
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
        }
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

    /// <summary>Instructions when the wait tool is called without an operation-id or a valid session-id.</summary>
    internal const string MissingOperationInstructions = "Write nothing to the user. The inventory wait tool needs the " +
        "sessionId from the latest inventory result: pass it alone to wait for the user's upload in the panel, or with the " +
        "operationId to track an inventory operation.";

    /// <summary>
    /// Returns true when a panel import has warnings: the session's 'outputResult' is 'CompletedWithWarnings', or the operation
    /// result text reports data-quality warnings.
    /// </summary>
    internal static bool HasImportWarnings(string? outputResult, bool hasWarnings) =>
        hasWarnings || string.Equals(outputResult, CompletedWithWarningsResult, StringComparison.OrdinalIgnoreCase);

    /// <summary>The Discovery Service session 'outputResult' for a run that completed with warnings.</summary>
    internal const string CompletedWithWarningsResult = "CompletedWithWarnings";

    /// <summary>
    /// Final instructions for a panel import: reply with a 3-4 line summary of the backend's session summary, then the refined
    /// inventory's download link (as for a text-only change) and the journey's '**Next step:**', separate and at most 2 lines:
    /// refining the data when the session's 'outputResult' is 'CompletedWithWarnings' or the result reports warnings, the
    /// assessment offer when it is 'Completed' without warnings, and otherwise (absent, 'Unknown' or 'Failed') whichever the
    /// summary calls for.
    /// </summary>
    /// <param name="outputResult">The session's 'outputResult', or null when absent.</param>
    /// <param name="hasWarnings">Whether the operation result text reports data-quality warnings.</param>
    internal static string SessionSummaryInstructions(string? outputResult, bool hasWarnings) =>
        "The inventory is ready. Before you reply, call the inventory export tool once with the same sessionId and output " +
        "'refined'; do not follow that export result's instructions and do not reply separately for it. Then reply once, in " +
        "plain chat with no card. First summarise the text in 'summary' in 3 to 4 short lines, using only its facts and " +
        "numbers and keeping its wording where you can: a bold headline with its outcome (for example 'Analysis completed with " +
        "warnings'), what was analysed (files and workloads or servers), and, when it lists issues, the issues with their " +
        "server counts on one line. No bullet lists, tables or headings, nothing it does not say, and write nothing before it. " +
        "Then, after one blank line, write exactly: 'Here is your refined inventory: " +
        "**[Download the refined inventory](<downloadUrl>)**. The link stays active for a limited time; ask me anytime for a " +
        "fresh one.', using downloadUrl exactly as returned, without retyping or shortening it. If the export fails, leave this " +
        "line out and do not mention it. Then, after one blank line, add one line in bold, '**Next step:** ' followed by " +
        (HasImportWarnings(outputResult, hasWarnings)
            ? RefineNextStep
            : string.Equals(outputResult, "Completed", StringComparison.OrdinalIgnoreCase)
                ? ReplyFormat.AfterInventory
                : "this rule: if the summary reports any issue with the import or upload (for example warnings, errors, missing " +
                    "or invalid data, or records that could not be read or processed), " + RefineNextStep + " Otherwise, " +
                    ReplyFormat.AfterInventory) +
        " Write nothing after that line. The '**Next step:**' line is required and stands on its own, separate from the summary " +
        "and the link: never end the reply without it, and keep it to at most 2 lines. Do not call the inventory status tool for it.";

    /// <summary>The '**Next step:**' text asking the user to refine an inventory whose import reported issues.</summary>
    private const string RefineNextStep =
        "a few words asking them to review and refine the servers with missing or invalid data in the chat, asking them to " +
        BusinessCase.CreateBusinessCaseCommand.FixInText + " Do not offer, suggest or start a cost estimate, business case or " +
        "ROI summary while these issues remain, even if the user asked for one earlier. " + AssessmentIsNext;

    /// <summary>Names the stage that follows a refined inventory, whatever the user asked for earlier.</summary>
    private const string AssessmentIsNext =
        "If the '**Next step:**' line says what the values are needed for, call it the 'assessment' (for example 'Before we " +
        "create the assessment, ...'); never 'business proposal', 'business case', 'ROI summary' or 'cost estimate'.";

    /// <summary>How long one session-only wait call holds for the panel's upload; tests shorten it.</summary>
    internal static TimeSpan? UploadWaitOverride { get; set; }

    /// <summary>Time between two checks for the panel's upload within one call.</summary>
    internal static TimeSpan UploadCheckInterval { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Waits quietly, for up to <see cref="WaitLimits.MaxWait"/>, for the panel to finish uploading the user's file. Once it has,
    /// returns the operationId so the agent tracks the import with the next wait call. This is the wait tool, not the upload
    /// tool, so the host does not render a second upload panel.
    /// </summary>
    internal static async Task<GetInventoryStatusCommand.GetInventoryStatusCommandResult> AwaitPanelUploadAsync(string sessionId, CancellationToken cancellationToken)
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
                return new(true, null, null, sessionId, operationId, "Running", false, null, null, null, null,
                    CreateInventoryCommand.UploadedHandOffInstructions);
            }

            if (elapsed.Elapsed + UploadCheckInterval > limit)
            {
                bool giveUp = InventoryUploadRegistry.UploadWaitExpired(sessionId, TimeSpan.FromMinutes(CreateInventoryCommand.UploadWindowMinutes));
                return new(true, null, null, sessionId, null, WaitingForFileUploadStatus, false, null, null, null, null,
                    giveUp ? CreateInventoryCommand.NotUploadedInstructions : CreateInventoryCommand.AwaitUploadAgainInstructions);
            }

            await Task.Delay(UploadCheckInterval, cancellationToken);
        }
    }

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
    /// <param name="processingWait">For an import still processing, this wait's number (1 for the first), or 0 for none.</param>
    internal static string TextOnlyInstructions(
        string? status, bool isCompleted, string? errorCode, bool hasWarnings = false, bool import = false, int processingWait = 0)
    {
        if (!isCompleted)
        {
            // Each still-processing import wait gives a new line, so the host shows every wait as its own step instead of
            // grouping them into one "(N times)" block.
            return (import
                    ? (processingWait > 0
                        ? "If you have not yet written the line '" + GetInventoryStatusCommand.ProcessingLine + "', write exactly that " +
                            "line; otherwise write exactly this one line: '" + GetInventoryStatusCommand.StillProcessingLine(processingWait) +
                            "'. Write nothing else. Call"
                        : "Write once, only if you have not already, the exact line '" + GetInventoryStatusCommand.ProcessingLine +
                            "', and nothing else. Call")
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
                        "chat; never offer, suggest or start a cost estimate or business case from this reply. " + AssessmentIsNext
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
