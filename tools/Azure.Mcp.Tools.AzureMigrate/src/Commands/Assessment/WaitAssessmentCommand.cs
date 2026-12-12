// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: waits quietly for an assessment, keeping the agent's turn open until it finishes. Each call checks the assessment like the
/// status command, repeating for up to <see cref="WaitLimits.MaxWait"/>, and returns when a stage finishes, the assessment finishes
/// or the time is up. It has no card, so the agent can call it repeatedly without adding cards to the conversation; once the
/// assessment succeeds, the agent calls the status tool once to show the report card and replies once.
/// </summary>
[CommandMetadata(
    Id = "7c4e1a9d-3b2f-4e6a-8d5c-1f0b9a2e3d47",
    Name = "wait",
    Title = "Calculating Azure costs",
    Description = "Waits quietly, for up to a few minutes per call, for an Azure Catalyst assessment started by the assessment " +
        "create tool, moving it to its next stage. " +
        "Prerequisite: an assessment create result in this conversation. " +
        "When: only when the 'instructions' of the latest assessment or settings result say to call the assessment wait tool. " +
        "How: pass exactly the values in 'nextStatusParameters' of the latest assessment result, unchanged and without inventing " +
        "any; right after the settings card is shown, pass only 'session-id', and it waits for the user to select Create in the " +
        "card and then tracks that assessment. Call it directly yourself, one call at a time; never write or run a script or code to call it. " +
        "Returns: the same fields as the assessment status tool, without the report. " +
        "Next: follow 'instructions'. Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class WaitAssessmentCommand(GetAssessmentStatusCommand statusCommand)
    : BaseCommand<GetAssessmentStatusOptions, AssessmentCommandResult>
{
    /// <summary>Time between two checks within one call.</summary>
    internal static TimeSpan CheckInterval { get; set; } = TimeSpan.FromSeconds(8);

    /// <summary>Time between two checks for the settings card's Create.</summary>
    internal static TimeSpan CardCheckInterval { get; set; } = TimeSpan.FromSeconds(2);

    private readonly GetAssessmentStatusCommand _statusCommand = statusCommand;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, GetAssessmentStatusOptions options, CancellationToken cancellationToken)
    {
        int checks = 0;
        AssessmentCommandResult result = await RunAsync(options, WaitLimits.MaxWait, cancellationToken, async (message, token) =>
        {
            if (context.McpServer is null || context.ProgressToken is null)
            {
                return;
            }

            try
            {
                await context.McpServer.NotifyProgressAsync(
                    context.ProgressToken.Value,
                    new ProgressNotificationValue { Progress = ++checks, Message = message },
                    cancellationToken: token);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                // Progress is best effort: a client that drops it must not fail the wait.
            }
        });

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.AssessmentCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    internal async Task<AssessmentCommandResult> RunAsync(
        GetAssessmentStatusOptions options,
        TimeSpan maxWait,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? notifyProgress = null)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        bool fromCard = false;
        if (string.IsNullOrWhiteSpace(options.MachineOperationId) && !string.IsNullOrWhiteSpace(options.SessionId))
        {
            AssessmentCommandResult? started = await WaitForCardAsync(options.SessionId, maxWait, elapsed, cancellationToken, notifyProgress);
            if (started is null)
            {
                return AssessmentStages.WaitingForCard(options.SessionId);
            }

            if (!started.Success || started.IsCompleted || started.NextStatusParameters is null)
            {
                return started;
            }

            fromCard = true;
            options.AssessmentName = started.NextStatusParameters.AssessmentName;
            options.MachineOperationId = started.NextStatusParameters.MachineOperationId;
            options.SqlOperationId = started.NextStatusParameters.SqlOperationId;
            options.HaOperationId = started.NextStatusParameters.HaOperationId;
        }

        string previousStage = string.IsNullOrWhiteSpace(options.HaOperationId) ? AssessmentStages.Assessment : AssessmentStages.Report;
        while (true)
        {
            if (notifyProgress is not null)
            {
                await notifyProgress(AssessmentStages.ProgressLine(previousStage), cancellationToken);
            }

            AssessmentCommandResult result = await _statusCommand.RunAsync(options, cancellationToken);
            if (result.Success && result.Status == AssessmentStages.Succeeded && AssessmentReportWidget.IsEnabled)
            {
                // The agent shows the report card with one status call, which returns the report and links again; leave them out here.
                return result with
                {
                    Report = null,
                    DocumentsUri = null,
                    ExcelUri = null,
                    NextStatusParameters = new AssessmentNextStatusParameters(
                        options.SessionId, options.AssessmentName, options.MachineOperationId!, options.SqlOperationId, options.HaOperationId),
                    Instructions = AssessmentStages.ShowReportInstructions,
                };
            }

            if (!result.Success || result.IsCompleted || result.NextStatusParameters is null)
            {
                return result;
            }

            // The evaluation is short and carries no ID of its own, so only the start of the report is posted as a stage change.
            if (result.Stage == AssessmentStages.Report && previousStage != AssessmentStages.Report)
            {
                return result with { Instructions = AssessmentStages.StageChangedInstructions(result.Stage) };
            }

            if (maxWait - elapsed.Elapsed <= CheckInterval)
            {
                // The user has seen nothing since selecting Create, so the first return of a card-started estimate shows its stage.
                return result with
                {
                    Instructions = fromCard ? AssessmentStages.StageChangedInstructions(result.Stage ?? previousStage) : AssessmentStages.WaitAgainInstructions,
                };
            }

            options.SqlOperationId = result.NextStatusParameters.SqlOperationId;
            options.HaOperationId = result.NextStatusParameters.HaOperationId;
            await Task.Delay(CheckInterval, cancellationToken);
        }
    }

    /// <summary>Waits for the settings card to start an assessment for the session; returns null when the time is up first.</summary>
    private static async Task<AssessmentCommandResult?> WaitForCardAsync(
        string sessionId, TimeSpan maxWait, Stopwatch elapsed, CancellationToken cancellationToken, Func<string, CancellationToken, Task>? notifyProgress)
    {
        while (true)
        {
            if (AssessmentStartRegistry.TryTake(sessionId, out AssessmentCommandResult? started))
            {
                return started;
            }

            if (maxWait - elapsed.Elapsed <= CardCheckInterval)
            {
                return null;
            }

            if (notifyProgress is not null)
            {
                await notifyProgress(AssessmentStages.WaitingForCardLine, cancellationToken);
            }

            await Task.Delay(CardCheckInterval, cancellationToken);
        }
    }
}
