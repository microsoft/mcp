// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Azure.Mcp.Tools.AzureMigrate.Services;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: waits quietly for an inventory operation, keeping the agent's turn open until it completes. Each call checks the operation
/// like the status command, repeating for up to <see cref="WaitLimits.MaxWait"/>, and returns as soon as
/// it completes or the time is up. The agent writes nothing while it waits and replies once with the final result, so no progress
/// or "upload your file" text can reach the chat after the upload panel already shows the file arriving. Once it completes, the
/// agent calls the status tool once to show the inventory summary card and replies once. A text-only change or question
/// ('text-only') is tracked the same way but returns its result directly, so the agent answers in plain chat with no card.
/// </summary>
[CommandMetadata(
    Id = "8c3e1f7a-4b2d-4e9a-a6c5-7d1f0b2e9a41",
    Name = "wait",
    Title = "Wait For Azure Catalyst Inventory",
    Description = "Waits quietly, for up to a few minutes per call, for an Azure Catalyst inventory operation started by the " +
        "inventory create or update tool. " +
        "When: only when the 'instructions' of the latest inventory result say to call the inventory wait tool. " +
        "How: pass 'session-id' and 'operation-id' from the latest create or update result, unchanged, and 'text-only' true when " +
        "they came from the inventory update tool. Call it directly yourself, " +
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
        // One call covers the whole wait (up to WaitLimits.MaxWait), so the host shows a single wait step instead of "(N times)".
        Stopwatch elapsed = Stopwatch.StartNew();
        GetInventoryStatusCommand.GetInventoryStatusCommandResult result;
        do
        {
            result = await _statusCommand.RunAsync(
                DiscoveryServiceApi.BaseUrl,
                new GetInventoryStatusOptions { SessionId = options.SessionId, OperationId = options.OperationId, NoWait = false },
                cancellationToken);
        }
        while (result.Success && !result.IsCompleted && elapsed.Elapsed + TimeSpan.FromSeconds(GetInventoryStatusCommand.MaxWaitSeconds) <= WaitLimits.MaxWait);

        if (result.Success && options.TextOnly == true)
        {
            // A text change or question: keep 'result' so the agent answers in plain chat, and never hand off to the status card.
            result = result with { Instructions = TextOnlyInstructions(result.Status, result.IsCompleted, result.ErrorCode, result.HasWarnings) };
        }
        else if (result.Success && result.IsCompleted && InventorySummaryWidget.IsEnabled)
        {
            // The agent shows the summary card with one status call, which returns the summary again; leave it out here.
            result = result with { Result = null, Instructions = GetInventoryStatusCommand.ShowSummaryInstructions };
        }

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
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

    /// <summary>Returns the instructions for a text-only change or question: keep waiting quietly, or answer from its result.</summary>
    internal static string TextOnlyInstructions(string? status, bool isCompleted, string? errorCode, bool hasWarnings = false)
    {
        if (!isCompleted)
        {
            return "Write nothing to the user. Call the inventory wait tool again with the same sessionId, operationId and " +
                "text-only true until isCompleted is true. If you must stop before it completes, reply only: 'I'm still checking " +
                "your inventory. Ask me again in a minute.'";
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
                        "'**Next step:**' is exactly 'Want me to create an assessment to estimate Azure cost for this inventory?', and you " +
                        "wait for their reply.");
        }

        return ReplyFormat.Failure(
            string.Equals(errorCode, "NoFileUploadedForImport", StringComparison.OrdinalIgnoreCase)
                ? "Your inventory isn't ready for changes yet."
                : "I couldn't apply that to your inventory.",
            "offer to try again, or to start a new inventory from a file if this one is not ready.");
    }
}
