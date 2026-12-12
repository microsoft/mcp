// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Services;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: tracks an inventory operation (upload and transformation) on the Discovery Service
/// (GET /mcprestapi/sessions/{id}/operationstatus/{operationId}), forwarding the caller's bearer token unchanged.
/// Each call waits up to about <see cref="MaxWaitSeconds"/> seconds for the operation to complete before returning,
/// so the agent can call it repeatedly with the same session and operation until it completes.
/// </summary>
/// <remarks>
/// The description's "When" and "Next" are what keep the agent tracking. The server cannot call tools itself, so the agent calls
/// this again after each result whose 'isCompleted' is false. Each call waits server-side (see <see cref="s_pollDelays"/>), which
/// spaces the checks without a client timer.
/// </remarks>
[CommandMetadata(
    Id = CommandId,
    Name = "status",
    Title = "Summarizing your inventory",
    Description = "Tracks an Azure Catalyst inventory operation (file upload and transformation, or a text-only update) started by " +
        "the inventory upload or update tool. " + CreateInventoryCommand.ToolChain +
        "Prerequisite: an operationId from an inventory upload or update result. " +
        "When: once a wait result says the inventory completed (to show the summary card), or when the user asks for the status. " +
        UpdateInventoryCommand.QuestionsRule +
        "How: pass 'session-id' and 'operation-id' from the latest upload or update result in the conversation; ask the user to " +
        "start an inventory if there is none. " +
        "Returns: 'status' (for example Running, Succeeded or Failed), 'isCompleted', 'instructions' and, when finished, either " +
        "'result' or 'errorCode'/'errorMessage'. Each call waits up to about 25 seconds for the operation to finish. " +
        "Next: while 'isCompleted' is false, call it again quietly with the same 'session-id' and 'operation-id'; the inventory " +
        "must be complete before it is exported or used for a business case. Call it directly yourself, one call at a time; never " +
        "write or run a script or code to call it. When it is done, reply in the format 'instructions' give. " +
        "Follow 'instructions'. Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class GetInventoryStatusCommand(ILogger<GetInventoryStatusCommand> logger, IHttpContextAccessor httpContextAccessor)
    : BaseCommand<GetInventoryStatusOptions, GetInventoryStatusCommand.GetInventoryStatusCommandResult>
{
    internal const string CommandId = "6e866a7d-d20d-4e98-9737-8240b7ad9957";

    /// <summary>
    /// Instructions the wait tool returns once the inventory completes: the agent calls the status tool once, which shows the
    /// inventory summary card, and replies once with that result's instructions.
    /// </summary>
    internal const string ShowSummaryInstructions =
        "The inventory has completed. Write nothing yet: call the inventory status tool once with the same sessionId and " +
        "operationId (this shows the inventory summary card), then reply once, following that result's instructions.";

    private static readonly string[] s_terminalStatuses = ["Succeeded", "Failed", "Canceled", "Cancelled"];

    // Re-checks within one call while the operation runs: 2, 4, 8 and 11 seconds apart (about 25 seconds in total).
    // Why a long poll: the agent has no timer and calls again only after a result, so a short call would cause many round trips
    // and chat noise. 25 seconds keeps each call under typical host tool-call timeouts (the Cowork widget proxy cuts off at about
    // 27 seconds). The short first gaps catch fast text-only updates; the call returns as soon as the operation completes. On
    // OneBox a five-check call took about 35 seconds, because each check itself takes a few seconds.
    internal static readonly TimeSpan[] s_pollDelays =
        [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(11)];

    internal const int MaxWaitSeconds = 25;

    private readonly ILogger<GetInventoryStatusCommand> _logger = logger;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, GetInventoryStatusOptions options, CancellationToken cancellationToken)
    {
        GetInventoryStatusCommandResult result = await RunAsync(DiscoveryServiceApi.BaseUrl, options, cancellationToken);

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.GetInventoryStatusCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    internal async Task<GetInventoryStatusCommandResult> RunAsync(string baseUrl, GetInventoryStatusOptions options, CancellationToken cancellationToken)
    {
        string? sessionId = options.SessionId?.Trim();
        string? operationIdText = options.OperationId?.Trim();
        if (!DiscoveryServiceApi.IsValidSessionId(sessionId))
        {
            return Fail(sessionId, operationIdText, null, "'session-id' is required: 1-20 characters using only letters, digits, '-' or '_'.");
        }

        if (!Guid.TryParse(operationIdText, out Guid operationId))
        {
            return Fail(sessionId, operationIdText, null, "'operation-id' is required and must be a GUID.");
        }

        (string? token, string? authError) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return Fail(sessionId, operationIdText, null, authError);
        }

        string url = DiscoveryServiceApi.OperationStatusUrl(baseUrl, sessionId!, operationId);
        if (options.NoWait == true)
        {
            // The upload panel calls this tool through the host, which cuts off widget tools/call after about 27 seconds, so the
            // panel asks for a single check (no wait). The panel only displays progress; the agent's waiting calls do the tracking.
            return Parse(sessionId!, operationId.ToString("D"),
                await DiscoveryServiceApi.SendAsync(_logger, HttpMethod.Get, url, token, null, Guid.NewGuid().ToString(), "get operation status", cancellationToken));
        }

        return await WaitForCompletionAsync(
            sessionId!,
            operationId.ToString("D"),
            ct => DiscoveryServiceApi.SendAsync(_logger, HttpMethod.Get, url, token, null, Guid.NewGuid().ToString(), "get operation status", ct),
            (delay, ct) => Task.Delay(delay, ct),
            cancellationToken);
    }

    /// <summary>
    /// Reads the session's 'outputSummary' and 'outputResult' from the Discovery Service session (GET session), as the backend
    /// wrote them for the latest operation. Summary is null when it cannot be read or is empty; OutputResult is null when absent
    /// (otherwise 'Completed', 'CompletedWithWarnings', 'Failed' or 'Unknown').
    /// </summary>
    internal async Task<(string? Summary, string? OutputResult)> GetSessionSummaryAsync(string baseUrl, string sessionId, CancellationToken cancellationToken)
    {
        (string? token, _) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return (null, null);
        }

        DiscoveryServiceApi.DsResponse response = await DiscoveryServiceApi.SendAsync(
            _logger, HttpMethod.Get, DiscoveryServiceApi.SessionUrl(baseUrl, sessionId), token, null, Guid.NewGuid().ToString(), "get session", cancellationToken);
        if (response.Error is not null)
        {
            return (null, null);
        }

        string? summary = DiscoveryServiceApi.ReadValue(response.Body, "properties", "outputSummary");
        string? outputResult = DiscoveryServiceApi.ReadValue(response.Body, "properties", "outputResult");
        return (string.IsNullOrWhiteSpace(summary) ? null : summary, string.IsNullOrWhiteSpace(outputResult) ? null : outputResult);
    }

    /// <summary>
    /// Checks the operation status and, while it is still running, checks again after each of <see cref="s_pollDelays"/>.
    /// A missing operation or a failure on the first check is returned straight away; later transient failures are retried.
    /// </summary>
    internal static async Task<GetInventoryStatusCommandResult> WaitForCompletionAsync(
        string sessionId,
        string operationId,
        Func<CancellationToken, Task<DiscoveryServiceApi.DsResponse>> getStatusAsync,
        Func<TimeSpan, CancellationToken, Task> delayAsync,
        CancellationToken cancellationToken)
    {
        GetInventoryStatusCommandResult result = Parse(sessionId, operationId, await getStatusAsync(cancellationToken));
        foreach (TimeSpan delay in s_pollDelays)
        {
            if (!result.Success || result.IsCompleted)
            {
                break;
            }

            await delayAsync(delay, cancellationToken);
            GetInventoryStatusCommandResult polled = Parse(sessionId, operationId, await getStatusAsync(cancellationToken));
            if (polled.Success || polled.HttpStatus == (int)HttpStatusCode.NotFound)
            {
                result = polled;
            }
        }

        return result;
    }

    /// <summary>
    /// Parses a Discovery Service operation status response. <paramref name="subject"/> names what the session runs (for example
    /// 'inventory' or 'HA assessment') in the error and instructions.
    /// </summary>
    internal static GetInventoryStatusCommandResult Parse(
        string sessionId, string operationId, DiscoveryServiceApi.DsResponse response, string subject = InventorySubject)
    {
        if (response.Status == (int)HttpStatusCode.NotFound)
        {
            return Fail(sessionId, operationId, response.Status,
                $"No {subject} operation was found for this session and operation ID for the signed-in user.",
                subject == InventorySubject
                    ? ReplyFormat.Failure("Inventory not found.", "offer to start a new inventory with their file.")
                    : null);
        }

        if (response.Status is not (>= 200 and < 300))
        {
            return Fail(sessionId, operationId, response.Status, response.Error,
                subject == InventorySubject
                    ? ReplyFormat.Failure("The inventory status could not be read.", "offer to check again; if it keeps failing, try later.")
                    : null);
        }

        string? status = DiscoveryServiceApi.ReadValue(response.Body, "status");
        if (string.IsNullOrWhiteSpace(status))
        {
            return Fail(sessionId, operationId, response.Status, "The Discovery Service response did not include a status.");
        }

        bool isCompleted = s_terminalStatuses.Contains(status, StringComparer.OrdinalIgnoreCase);
        string? errorCode = DiscoveryServiceApi.ReadValue(response.Body, "error", "code");
        string? result = DiscoveryServiceApi.ReadValue(response.Body, "properties", "result");
        bool hasWarnings = InventoryIssues.HasWarnings(result);
        return new(
            Success: true,
            Error: null,
            HttpStatus: response.Status,
            SessionId: sessionId,
            OperationId: operationId,
            Status: status,
            IsCompleted: isCompleted,
            Result: result,
            ErrorCode: errorCode,
            ErrorMessage: DiscoveryServiceApi.ReadValue(response.Body, "error", "message"),
            RetryAfterSeconds: isCompleted ? null : response.RetryAfterSeconds ?? 30,
            Instructions: GetInstructions(status, isCompleted, errorCode, subject, hasWarnings),
            HasWarnings: hasWarnings);
    }

    /// <summary>The one-line status the agent writes once while an inventory is processed.</summary>
    internal const string ProcessingLine = "Processing inventory…";

    /// <summary>The one progress line for a question about an existing inventory.</summary>
    internal const string CheckingLine = "Checking your inventory…";

    /// <summary>The one progress line for a text-only change or correction to an existing inventory.</summary>
    internal const string UpdatingLine = "Updating your inventory…";

    /// <summary>
    /// Returns the instructions for a running inventory tracked by the wait tool: before the upload panel reports the file, keep
    /// waiting silently; after it does, write the processing line once.
    /// </summary>
    internal static string RunningInstructions(bool uploaded) => RunningInstructions(uploaded, 0);

    /// <summary>
    /// The progress lines for the wait calls that return the inventory still processing after its upload, in order; the last one
    /// repeats. The Discovery Service reports no progress, so they follow the number of waits rather than actual stages.
    /// </summary>
    internal static readonly string[] StillProcessingLines =
    [
        "Still processing: checking your server details…",
        "Still processing: building your inventory summary…",
        "Almost done: finishing your inventory summary…",
    ];

    /// <summary>Returns the progress line for the given processing wait (1 for the first).</summary>
    internal static string StillProcessingLine(int processingWait) =>
        StillProcessingLines[Math.Clamp(processingWait, 1, StillProcessingLines.Length) - 1];

    /// <summary>
    /// Returns the instructions for a running inventory tracked by the wait tool. Before the upload panel reports the file, keep
    /// waiting silently; when it first does, write the processing line once; for each later wait that is still processing
    /// (<paramref name="processingWait"/> 1 or more), write its own progress line so the user sees each wait move forward.
    /// </summary>
    internal static string RunningInstructions(bool uploaded, int processingWait) =>
        !uploaded
            ? "The file is not uploaded yet. Write exactly the line '" + CreateInventoryCommand.WaitingForFileLine + "' only if you " +
                "have not already written it, otherwise write nothing, and call the inventory wait tool again with the same sessionId " +
                "and operationId until isCompleted is true. Call the wait tool directly yourself; never write or run a script or " +
                "code to call it."
            : (processingWait > 0
            ? "The inventory is still being processed. Write exactly this one line to the user: '" +
                StillProcessingLine(processingWait) + "', and nothing else. "
            : "The file was uploaded. If you have not already written it, write exactly this one line to the user: '" + ProcessingLine +
                "', and nothing else. ") +
        "Call the inventory wait tool again with the same sessionId and operationId, and keep calling it until isCompleted is " +
        "true before exporting the inventory or creating a business case; give your explanation only in the final reply. If you " +
        "must stop before it completes, reply only: 'Your inventory isn't ready yet. Ask me for its status in a minute.' Call the " +
        "wait tool directly yourself; never write or run a script or code to call it.";

    internal static string GetInstructions(
        string status, bool isCompleted, string? errorCode, string subject = InventorySubject, bool hasWarnings = false,
        bool summaryCard = true)
    {
        bool inventory = subject == InventorySubject;
        if (!isCompleted)
        {
            // Running covers both waiting for the upload and processing it, so the only progress text is the neutral one line
            // "Processing inventory…", which cannot contradict the upload panel; the agent replies only once it completes.
            return inventory
                ? "If you have not already written a progress line, write exactly this one line to the user: '" + ProcessingLine + "', and nothing " +
                    "else. Never tell them to upload their file or that you are waiting for it: this status cannot tell whether the " +
                    "file has arrived. Call the inventory wait tool again with the same " +
                    "sessionId and operationId, and keep calling it until isCompleted is true before exporting the inventory or creating " +
                    "a business case; give your explanation only in the final reply. If you must stop before it completes, reply only: " +
                    "'Your inventory isn't ready yet. Ask me for its status in a minute.' Call the wait tool directly yourself; never " +
                    "write or run a script or code to call it."
                : $"Tell the user the {subject} is still in progress. If they have not uploaded their file yet, remind them to run the " +
                    "upload command shared earlier within the upload window. Suggest checking again in about a minute.";
        }

        if (!inventory)
        {
            if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
            {
                return $"Tell the user the {subject} is ready and summarise 'result' in plain language without inventing details.";
            }

            return string.Equals(errorCode, "NoFileUploadedForImport", StringComparison.OrdinalIgnoreCase)
                ? $"Tell the user the {subject} did not complete because the file was not uploaded within the upload window, and offer to start again."
                : $"Tell the user the {subject} did not complete and quote 'errorMessage'.";
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase) && summaryCard && InventorySummaryWidget.IsEnabled)
        {
            return hasWarnings
                ? ReplyFormat.NextStepOnly(
                    "a few words asking them to review the servers with missing or invalid data in the card above and to " +
                    BusinessCase.CreateBusinessCaseCommand.FixInText + " Do not offer, suggest or start a cost estimate, business " +
                    "case or ROI summary while these warnings remain, even if the user asked for one earlier.") +
                    " Do not paste 'result' and do not call the export tool. " + CardQuestionsRule
                : ReplyFormat.NextStepOnly(ReplyFormat.AfterInventory) + " Do not paste 'result' and do not call the export tool. " +
                    CardQuestionsRule;
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            const string Headline =
                "'Inventory ready:' followed by the server count, with the OS split and the total storage when 'result' gives them, for " +
                "example 'Inventory ready: 312 servers (280 Windows, 32 Linux), 4.1 TB storage'. If this was a text change or a " +
                "question, the headline confirms the change or answers the question instead.";
            string reply = hasWarnings
                ? ReplyFormat.Reply(Headline,
                    "the count of servers with missing or invalid data from 'result' and what is missing, in the form '3 VMs have no " +
                    "disk size, so their costs would be less accurate.' Do not mention the cost estimate filling in or assuming " +
                    "values. Never list the servers or VMs.",
                    "the '**Next step:**' is to fix the data: review and refine it in the chat, asking them to " +
                    BusinessCase.CreateBusinessCaseCommand.FixInText + " Do not offer, suggest or start a cost estimate, business " +
                    "case or ROI summary while these warnings remain, even if the user asked for one earlier.")
                : ReplyFormat.Reply(Headline,
                    "the total storage only if the headline does not already give it, and the count of any issues found, such as " +
                    "missing or invalid data. When there are no issues, use exactly 'All <count> servers were validated successfully with no " +
                    "missing or invalid data.' with the server count; never say 'No data issues were found' or use internal " +
                    "terms. Never list the servers or VMs.",
                    "when there are issues the user can fix, say in a few words to review and refine them in the chat, asking them to " +
                    BusinessCase.CreateBusinessCaseCommand.FixInText + " Then " + ReplyFormat.AfterInventory);
            return ExportLinkInstructions + reply;
        }

        if (string.Equals(errorCode, "NoFileUploadedForImport", StringComparison.OrdinalIgnoreCase))
        {
            return ReplyFormat.Failure("The inventory did not complete: the file was not uploaded within the upload window.",
                "offer to start again and upload the file within the window.");
        }

        return ReplyFormat.Failure("The inventory did not complete.",
            "say how to fix the cause (for example correct the file and upload it again), then offer to start again.");
    }

    /// <summary>
    /// Tells the agent, after the summary card, how to handle later questions about the servers the card counts.
    /// </summary>
    internal const string CardQuestionsRule =
        "Later in the conversation, if the user asks which servers or VMs the card refers to, or anything else about the " +
        "inventory's data, call the inventory update tool with their question; never answer from the card, an export or files " +
        "found by searching.";

    /// <summary>
    /// Leads the reply instructions of a succeeded inventory: the agent exports the refined inventory file first, so that its
    /// reply links the file.
    /// </summary>
    internal const string ExportLinkInstructions =
        "Before you reply, call the inventory export tool once with the same sessionId and output 'refined'. Do not follow that " +
        "export result's instructions and do not reply separately for it. In your one reply, end the details line with its " +
        "downloadUrl as a clickable Markdown link, exactly as returned, without retyping or shortening it, as its own sentence " +
        "followed by the expiry note. When this operation created the inventory (a new import),         use exactly: '**[Download the " +
                "imported inventory](<downloadUrl>)**. The link stays active for a limited time; ask me anytime for a fresh one.'. When " +
        "it updated an existing inventory, use exactly: '**[Download the refined inventory](<downloadUrl>)**. The link stays " +
        "active for a limited time; ask me anytime for a fresh one.'. Do not add " +
        "other notes such as '(temporary link)' or 'read-only'. If the export fails, leave the link and the note out and do not " +
        "mention it. ";

    internal const string InventorySubject = "inventory";

    private static GetInventoryStatusCommandResult Fail(string? sessionId, string? operationId, int? status, string? error, string? instructions = null) =>
        new(false, error ?? "Unknown error.", status, sessionId, operationId, null, false, null, null, null, null, instructions);

    /// <summary>Result of the inventory status command.</summary>
    public sealed record GetInventoryStatusCommandResult(
        bool Success,
        string? Error,
        int? HttpStatus,
        string? SessionId,
        string? OperationId,
        string? Status,
        bool IsCompleted,
        string? Result,
        string? ErrorCode,
        string? ErrorMessage,
        int? RetryAfterSeconds,
        string? Instructions,
        bool HasWarnings = false,
        string? Summary = null);
}
