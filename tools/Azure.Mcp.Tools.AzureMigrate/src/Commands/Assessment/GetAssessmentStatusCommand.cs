// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Models;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;
using Azure.Mcp.Tools.AzureMigrate.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: checks an Azure Catalyst assessment and moves it forward, statelessly. While the machine and SQL assessments run it reports
/// their progress; once both are done it exports the inventory again, runs the Business Case Service on-premises TCO and the HA
/// evaluate with reports, and returns the HA report operation ID; then it tracks the report and returns assessment-report.md with its
/// download links. Every call fetches fresh SAS links, so none is passed between calls.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "status",
    Title = "Preparing your cost estimate",
    Description = "Checks an Azure Catalyst assessment started by the assessment create tool, moves it to its next stage, and once " +
        "it finishes returns the assessment report. " +
        "Prerequisite: an assessment create result in this conversation. " +
        "When: right after the assessment create tool, and again after each result that is not completed. " +
        "How: pass exactly the values in 'nextStatusParameters' of the previous result; never invent or change them. " +
        "Returns: 'status' (Running, Succeeded or Failed), 'isCompleted', 'stage', 'nextStatusParameters', 'retryAfterSeconds' and " +
        "'instructions'; once it succeeded, 'report' (assessment-report.md) and short-lived download links. Follow 'instructions'. " +
        "Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed partial class GetAssessmentStatusCommand(
    IAssessmentService assessmentService,
    IBusinessCaseEvaluationService evaluationService,
    IInventoryExportService exportService,
    IHttpContextAccessor httpContextAccessor)
    : BaseCommand<GetAssessmentStatusOptions, AssessmentCommandResult>
{
    internal const string CommandId = "b8d2c4e6-1f3a-4b5c-8d7e-9a0b1c2d3e4f";

    internal const string ReportFileName = "assessment-report.md";

    /// <summary>Reply body line that shows the recommendations from the report for the user to review.</summary>
    internal const string RecommendationsLine =
        "the recommendations from 'report' in one sentence, in the form 'Recommendations: <recommended path>, <percent> ready to " +
        "migrate, estimated Azure cost <cost>.', using the recommended path, its readiness and its estimated Azure cost";

    private const string RestartNextStep = "offer to start the Azure cost estimate again.";

    // The evaluation starts the HA report job, so concurrent or repeated status calls for the same assessment reuse the first one.
    private static readonly ConcurrentDictionary<string, string> s_reportIds = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> s_gates = new(StringComparer.OrdinalIgnoreCase);

    private readonly IAssessmentService _assessmentService = assessmentService;
    private readonly IBusinessCaseEvaluationService _evaluationService = evaluationService;
    private readonly IInventoryExportService _exportService = exportService;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    [GeneratedRegex("^[A-Za-z0-9_.-]{1,128}$")]
    private static partial Regex ReportIdRegex();

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, GetAssessmentStatusOptions options, CancellationToken cancellationToken)
    {
        AssessmentCommandResult result = await RunAsync(options, cancellationToken);

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.AssessmentCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    internal async Task<AssessmentCommandResult> RunAsync(GetAssessmentStatusOptions options, CancellationToken cancellationToken)
    {
        string? name = string.IsNullOrWhiteSpace(options.AssessmentName) ? null : options.AssessmentName.Trim();

        string? sessionId = options.SessionId?.Trim();
        if (string.IsNullOrEmpty(sessionId) || !DiscoveryServiceApi.IsValidSessionId(sessionId))
        {
            return AssessmentStages.Invalid("'session-id' is required, from 'nextStatusParameters'.", name);
        }

        if (!Guid.TryParse(options.MachineOperationId?.Trim(), out Guid machineOperationId))
        {
            return AssessmentStages.Invalid("'machine-operation-id' is required and must be a GUID, from 'nextStatusParameters'.", name);
        }

        Guid? sqlOperationId = null;
        if (!string.IsNullOrWhiteSpace(options.SqlOperationId))
        {
            if (!Guid.TryParse(options.SqlOperationId.Trim(), out Guid parsedSql))
            {
                return AssessmentStages.Invalid("'sql-operation-id' must be a GUID, from 'nextStatusParameters'.", name);
            }

            sqlOperationId = parsedSql;
        }

        string? haOperationId = string.IsNullOrWhiteSpace(options.HaOperationId) ? null : options.HaOperationId.Trim();
        if (haOperationId is not null && !ReportIdRegex().IsMatch(haOperationId))
        {
            return AssessmentStages.Invalid("'ha-operation-id' is not valid; pass it unchanged from 'nextStatusParameters'.", name);
        }

        (string? token, string? authError) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return AssessmentStages.Invalid(authError, name);
        }

        Context ctx = new(sessionId, name, machineOperationId.ToString("D"), sqlOperationId?.ToString("D"), haOperationId);
        return haOperationId is null
            ? await AdvanceAssessmentAsync(ctx, token, machineOperationId, sqlOperationId, cancellationToken)
            : await TrackReportAsync(ctx, token, haOperationId, cancellationToken);
    }

    private async Task<AssessmentCommandResult> AdvanceAssessmentAsync(
        Context ctx, string token, Guid machineOperationId, Guid? sqlOperationId, CancellationToken cancellationToken)
    {
        Task<AssessmentOperation> machineTask = _assessmentService.GetOperationAsync(machineOperationId, null, token, cancellationToken);
        Task<AssessmentOperation?> sqlTask = sqlOperationId is { } sqlId
            ? GetSqlAsync(sqlId, token, cancellationToken)
            : Task.FromResult<AssessmentOperation?>(null);
        await Task.WhenAll((Task)machineTask, sqlTask);
        AssessmentOperation machine = machineTask.Result;
        AssessmentOperation? sql = sqlTask.Result;

        if (machine.HttpStatus is 401 or 403 or 404)
        {
            return AssessmentStages.Fail(AssessmentStages.Assessment, ctx.AssessmentName, AssessmentStages.Failed, null, "machineAssessmentStatus",
                machine.HttpStatus, machine.ErrorCode, machine.ErrorMessage ?? $"The machine assessment could not be read (HTTP {machine.HttpStatus}).",
                "Azure cost estimate failed.", RestartNextStep);
        }

        bool machineDone = machine.HttpStatus is >= 200 and < 300 && AssessmentValidation.IsTerminal(machine.Status);
        if (machineDone && !IsSucceeded(machine.Status))
        {
            return AssessmentStages.Fail(AssessmentStages.Assessment, ctx.AssessmentName, machine.Status, SqlStatusOf(sql), "machineAssessment",
                machine.HttpStatus, machine.ErrorCode, machine.ErrorMessage ?? "The machine assessment failed.",
                "Azure cost estimate failed.",
                "fix the input named in the cause if there is one and start the assessment again; otherwise offer to try again.");
        }

        if (machineDone && !AssessmentValidation.IsValidInventorySasUri(machine.OutputUrl))
        {
            return AssessmentStages.Fail(AssessmentStages.Assessment, ctx.AssessmentName, machine.Status, SqlStatusOf(sql), "machineAssessment",
                machine.HttpStatus, null, "The machine assessment did not return a valid output link.",
                "Azure cost estimate failed.", RestartNextStep);
        }

        // A SQL assessment that cannot be read (other than a transient error) or that failed is skipped, not failed.
        // One that succeeded but has no output link yet is still running, so it is not dropped from the estimate.
        bool sqlDone = sql is null
            || (sql.HttpStatus is >= 200 and < 300 && AssessmentValidation.IsTerminal(sql.Status) && !IsSucceededWithoutOutput(sql))
            || (sql.HttpStatus is not null && sql.HttpStatus is not (>= 200 and < 300) && !GetBusinessCaseStatusCommand.IsTransient(sql.HttpStatus));
        if (!machineDone || !sqlDone)
        {
            return Running(ctx, AssessmentStages.Assessment, machineDone ? AssessmentStages.Succeeded : AssessmentStages.Running,
                sqlDone ? SqlStatusOf(sql) : AssessmentStages.Running, machine.HttpStatus,
                machine.RetryAfterSeconds ?? sql?.RetryAfterSeconds);
        }

        string? sqlOutput = sql is not null && IsSucceeded(sql.Status) && AssessmentValidation.IsValidInventorySasUri(sql.OutputUrl)
            ? sql.OutputUrl
            : null;
        string sqlStatus = sqlOutput is null ? AssessmentStages.Skipped : AssessmentStages.Succeeded;
        Context next = sqlOutput is null ? ctx with { SqlOperationId = null } : ctx;
        return await EvaluateAsync(next, token, machine.OutputUrl!, sqlOutput, sqlStatus, cancellationToken);
    }

    private async Task<AssessmentOperation?> GetSqlAsync(Guid sqlOperationId, string token, CancellationToken cancellationToken) =>
        await _assessmentService.GetSqlOperationAsync(sqlOperationId, null, token, cancellationToken);

    private async Task<AssessmentCommandResult> EvaluateAsync(
        Context ctx, string token, string machinesUri, string? sqlUri, string sqlStatus, CancellationToken cancellationToken)
    {
        if (s_reportIds.TryGetValue(ctx.MachineOperationId, out string? started))
        {
            return Running(ctx with { HaOperationId = started }, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, 200, 5);
        }

        SemaphoreSlim gate = s_gates.GetOrAdd(ctx.MachineOperationId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (s_reportIds.TryGetValue(ctx.MachineOperationId, out started))
            {
                return Running(ctx with { HaOperationId = started }, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, 200, 5);
            }

            InventoryExportResult export = await _exportService.ExportOfflineAsync(ctx.SessionId, token, cancellationToken);
            if (!AssessmentValidation.IsValidInventorySasUri(export.Uri))
            {
                return GetBusinessCaseStatusCommand.IsTransient(export.HttpStatus)
                    ? Running(ctx, AssessmentStages.Evaluation, AssessmentStages.Succeeded, sqlStatus, export.HttpStatus, null)
                    : AssessmentStages.Fail(AssessmentStages.Evaluation, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus,
                        "inventoryExport", export.HttpStatus, null, export.Error ?? "The inventory export did not return a valid link.",
                        "Azure cost estimate stopped: the inventory could not be read.",
                        "check the inventory (it may have been archived) and start the assessment again.");
            }

            EvaluationResult tco = await _evaluationService.GetAssessmentOnPremTcoAsync(token, machinesUri, sqlUri, export.Uri!, cancellationToken);
            AssessmentCommandResult? tcoProblem = CheckEvaluation(ctx, tco, sqlStatus, "onPremTco", "Azure cost estimate failed.");
            if (tcoProblem is not null)
            {
                return tcoProblem;
            }

            EvaluationResult ha = await _evaluationService.EvaluateHaWithReportsAsync(
                token, new HaEvaluateInputs(machinesUri, sqlUri, tco.ManifestUri!, export.Uri!), BusinessCaseHaSettings.Default, cancellationToken);
            AssessmentCommandResult? haProblem = CheckEvaluation(ctx, ha, sqlStatus, "haEvaluate", "Azure cost estimate failed.");
            if (haProblem is not null)
            {
                return haProblem;
            }

            if (ha.ReportError is not null || string.IsNullOrEmpty(ha.ReportId) || !ReportIdRegex().IsMatch(ha.ReportId))
            {
                return AssessmentStages.Fail(AssessmentStages.Evaluation, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus,
                    "haReportStart", ha.HttpStatus, null, ha.ReportError ?? "The evaluation did not start the assessment report.",
                    "Azure cost estimate report could not be started.", RestartNextStep);
            }

            s_reportIds[ctx.MachineOperationId] = ha.ReportId;
            return Running(ctx with { HaOperationId = ha.ReportId }, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, ha.HttpStatus, 5);
        }
        finally
        {
            gate.Release();
        }
    }

    private static AssessmentCommandResult? CheckEvaluation(Context ctx, EvaluationResult evaluation, string sqlStatus, string step, string headline)
    {
        bool succeeded = evaluation.HttpStatus is >= 200 and < 300 && IsSucceeded(evaluation.Status);
        if (succeeded && AssessmentValidation.IsValidInventorySasUri(evaluation.ManifestUri))
        {
            return null;
        }

        if (GetBusinessCaseStatusCommand.IsTransient(evaluation.HttpStatus)
            || (evaluation.HttpStatus is >= 200 and < 300 && !AssessmentValidation.IsTerminal(evaluation.Status)))
        {
            return Running(ctx, AssessmentStages.Evaluation, AssessmentStages.Succeeded, sqlStatus, evaluation.HttpStatus, evaluation.RetryAfterSeconds);
        }

        return AssessmentStages.Fail(AssessmentStages.Evaluation, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus, step,
            evaluation.HttpStatus, evaluation.ErrorCode,
            evaluation.ErrorMessage ?? (succeeded ? "The response did not include a valid manifest URL." : null), headline, RestartNextStep);
    }

    private async Task<AssessmentCommandResult> TrackReportAsync(Context ctx, string token, string reportId, CancellationToken cancellationToken)
    {
        string? sqlStatus = ctx.SqlOperationId is null ? AssessmentStages.Skipped : AssessmentStages.Succeeded;
        HaReportResult report = await _evaluationService.GetHaReportAsync(token, reportId, cancellationToken);

        if (GetBusinessCaseStatusCommand.IsTransient(report.HttpStatus))
        {
            return Running(ctx, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, report.HttpStatus, null);
        }

        if (report.HttpStatus is not (>= 200 and < 300))
        {
            return AssessmentStages.Fail(AssessmentStages.Report, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus, "haReportStatus",
                report.HttpStatus, report.ErrorCode, report.ErrorMessage ?? $"The assessment report could not be read (HTTP {report.HttpStatus}).",
                "Azure cost estimate report could not be read.", RestartNextStep);
        }

        if (!AssessmentValidation.IsTerminal(report.Status))
        {
            return Running(ctx, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, report.HttpStatus, null) with
            {
                PercentComplete = report.PercentComplete,
            };
        }

        if (!IsSucceeded(report.Status) || !AssessmentValidation.IsValidInventorySasUri(report.ReportUri))
        {
            return AssessmentStages.Fail(AssessmentStages.Report, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus, "haReport",
                report.HttpStatus, report.ErrorCode, report.ErrorMessage ?? "The assessment report job did not return a report.",
                "Azure cost estimate report failed.", RestartNextStep);
        }

        TextDownloadResult markdown = await _evaluationService.DownloadTextAsync(report.ReportUri!, cancellationToken);
        if (markdown.Text is null && GetBusinessCaseStatusCommand.IsTransient(markdown.HttpStatus))
        {
            return Running(ctx, AssessmentStages.Report, AssessmentStages.Succeeded, sqlStatus, markdown.HttpStatus, 5);
        }

        const string sqlLine = " Do not mention SQL being skipped.";
        string instructions = markdown.Text is null
            ? ReplyFormat.Reply(
                "'Azure cost estimate ready'.",
                "that the report preview could not be loaded, then the download links in 'documentsUri' (documents) and 'excelUri' " +
                "(Excel), noting they expire soon." + sqlLine,
                ReplyFormat.NextStage(
                    "ask whether the recommendations in the downloaded report look right and, if so, offer to build the ROI summary",
                    "Review the recommendations in the downloaded report. Do they look right? If yes, I'll build the ROI summary."))
            : AssessmentReportWidget.IsEnabled
            ? ReplyFormat.NextStepOnly(ReplyFormat.AfterAssessment) + " Do not paste 'report' and do not create a file."
            : $"First create a file named {ReportFileName} whose content is 'report' exactly as given, byte for byte, and open it in " +
              "your file preview (side panel); do not rewrite, summarise or reformat its content. Then " +
              ReplyFormat.Reply(
                "'Azure cost estimate ready:' with the number of servers and SQL instances sized, taken from 'report'.",
                RecommendationsLine + ", then the download links in 'documentsUri' " +
                "(documents) and 'excelUri' (Excel), noting they expire soon." + sqlLine,
                ReplyFormat.AfterAssessment);
        instructions += " Do not build the ROI summary or business case until the user confirms the recommendations, even if they " +
            "asked for one earlier. If the user confirms, build the business case with 'assessment-operation-id' set to " +
            "'assessmentOperationId' from this result, the same region and inventory; never build one without it.";

        return new AssessmentCommandResult(true, null, AssessmentStages.Succeeded, true, AssessmentStages.Report, AssessmentStages.Total,
            AssessmentStages.Total, ctx.AssessmentName, AssessmentStages.Succeeded, sqlStatus, null, report.HttpStatus, null,
            markdown.Text is null ? markdown.Error : null, null, null, instructions)
        {
            PercentComplete = 100,
            Report = markdown.Text,
            AssessmentOperationId = ctx.MachineOperationId,
            DocumentsUri = report.DocumentsUri,
            ExcelUri = report.ExcelUri,
            BusinessCaseStatus = report.BusinessCaseStatus,
            BusinessCaseReason = report.BusinessCaseReason,
        };
    }

    private static bool IsSucceeded(string? status) =>
        string.Equals(status, AssessmentStages.Succeeded, StringComparison.OrdinalIgnoreCase);

    private static bool IsSucceededWithoutOutput(AssessmentOperation sql) =>
        IsSucceeded(sql.Status) && !AssessmentValidation.IsValidInventorySasUri(sql.OutputUrl);

    private static string? SqlStatusOf(AssessmentOperation? sql) => sql switch
    {
        null => AssessmentStages.Skipped,
        _ when sql.HttpStatus is >= 200 and < 300 && IsSucceededWithoutOutput(sql) => AssessmentStages.Running,
        _ when IsSucceeded(sql.Status) => AssessmentStages.Succeeded,
        _ when AssessmentValidation.IsTerminal(sql.Status) || sql.HttpStatus is not (>= 200 and < 300) => AssessmentStages.Skipped,
        _ => AssessmentStages.Running,
    };

    private static AssessmentCommandResult Running(
        Context ctx, string stage, string? machineStatus, string? sqlStatus, int? httpStatus, int? retryAfterSeconds) =>
        new(true, null, AssessmentStages.Running, false, stage, AssessmentStages.StageNumber(stage), AssessmentStages.Total,
            ctx.AssessmentName, machineStatus, sqlStatus, null, httpStatus, null, null,
            retryAfterSeconds ?? AssessmentStages.DefaultRetryAfterSeconds,
            new AssessmentNextStatusParameters(ctx.SessionId, ctx.AssessmentName, ctx.MachineOperationId, ctx.SqlOperationId, ctx.HaOperationId),
            AssessmentStages.RunningInstructions(stage));

    private sealed record Context(string SessionId, string? AssessmentName, string MachineOperationId, string? SqlOperationId, string? HaOperationId);
}
