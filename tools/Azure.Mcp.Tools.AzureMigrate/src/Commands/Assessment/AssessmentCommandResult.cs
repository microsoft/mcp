// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// Result of the assessment create and status commands. The flow has three stages: Assessment (the machine and SQL assessments),
/// Evaluation (the Business Case Service on-premises TCO and the HA evaluate, run by the status command once the assessments finish)
/// and Report (the HA report job). Nothing is stored on the server: <see cref="NextStatusParameters"/> carries every value the next
/// status call needs, holds no SAS URL, and is null once the assessment has finished. <see cref="Success"/> is false only for invalid
/// input or a missing token; a failed assessment has <see cref="Status"/> Failed.
/// </summary>
public sealed record AssessmentCommandResult(
    bool Success,
    string? Error,
    string? Status,
    bool IsCompleted,
    string? Stage,
    int? StageNumber,
    int TotalStages,
    string? AssessmentName,
    string? MachineStatus,
    string? SqlStatus,
    string? FailedStep,
    int? HttpStatus,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds,
    AssessmentNextStatusParameters? NextStatusParameters,
    string? Instructions)
{
    /// <summary>Gets the HA report job progress, 0 to 100, while the report runs.</summary>
    public int? PercentComplete { get; init; }

    /// <summary>Gets the assessment report (assessment-report.md) Markdown once the assessment succeeded, when it could be read.</summary>
    public string? Report { get; init; }

    /// <summary>Gets the short-lived read SAS URL of documents.zip (one page per strategy and workload) once the assessment succeeded.</summary>
    public string? DocumentsUri { get; init; }

    /// <summary>Gets the short-lived read SAS URL of excel.zip (one workbook per strategy) once the assessment succeeded.</summary>
    public string? ExcelUri { get; init; }

    /// <summary>Gets the HA business case status in the report, for example Withheld.</summary>
    public string? BusinessCaseStatus { get; init; }

    /// <summary>Gets the reason the HA business case was withheld, if any.</summary>
    public string? BusinessCaseReason { get; init; }

    /// <inheritdoc/>
    public override string ToString() =>
        $"AssessmentCommandResult {{ Status = {Status}, Stage = {Stage}, AssessmentName = {AssessmentName}, FailedStep = {FailedStep}, SAS URLs hidden }}";
}

/// <summary>
/// Parameters for the next assessment status call, named as the tool parameters so they can be passed back unchanged. Holds IDs
/// only: every status call fetches fresh SAS links.
/// </summary>
public sealed record AssessmentNextStatusParameters(
    [property: JsonPropertyName("session-id")] string? SessionId,
    [property: JsonPropertyName("assessment-name")] string? AssessmentName,
    [property: JsonPropertyName("machine-operation-id")] string MachineOperationId,
    [property: JsonPropertyName("sql-operation-id")] string? SqlOperationId,
    [property: JsonPropertyName("ha-operation-id")] string? HaOperationId);

/// <summary>Stage names and shared result builders of the assessment commands.</summary>
internal static class AssessmentStages
{
    internal const string Assessment = "Assessment";
    internal const string Evaluation = "Evaluation";
    internal const string Report = "Report";
    internal const int Total = 3;

    internal const string Running = "Running";
    internal const string Succeeded = "Succeeded";
    internal const string Failed = "Failed";
    internal const string Skipped = "Skipped";

    internal const int DefaultRetryAfterSeconds = 30;

    private static readonly string[] s_order = [Assessment, Evaluation, Report];

    private static readonly string[] s_lines =
    [
        "Assessing machines and SQL…",
        "Machine and SQL assessments completed. Estimating on-premises cost and evaluating migration strategies…",
        "Migration strategies evaluated. Building the assessment report…",
    ];

    internal const string CheckAgainInstructions =
        "Then, right away in this same reply and without waiting for the user, check the assessment status again with exactly the " +
        "values in 'nextStatusParameters', after about 'retryAfterSeconds' seconds, until 'isCompleted' is true. Do not change or " +
        "invent any of them. Call the status tool directly yourself, one call at a time; never write or run a script or code to " +
        "call it or to wait between calls.";

    /// <summary>Returns the 1-based number of a stage; unknown stages count as the first.</summary>
    internal static int StageNumber(string? stage) => Math.Max(Array.IndexOf(s_order, stage), 0) + 1;

    /// <summary>Returns the one-line progress message of a stage.</summary>
    internal static string ProgressLine(string stage) => s_lines[StageNumber(stage) - 1];

    /// <summary>Instructions while the assessment runs: post the stage's progress line once, then keep checking.</summary>
    internal static string RunningInstructions(string stage) =>
        $"If you have not already written it, write exactly this one line to the user: '{ProgressLine(stage)}', and nothing else. " +
        CheckAgainInstructions;

    internal static AssessmentCommandResult Invalid(string? error, string? assessmentName = null) =>
        new(false, error ?? "Unknown error.", null, false, null, null, Total, assessmentName, null, null, null, null, null, null, null,
            null, ReplyFormat.Failure("Assessment request not valid.", "ask for the correct value of that input; do not guess it."));

    internal static AssessmentCommandResult Fail(
        string stage, string? assessmentName, string? machineStatus, string? sqlStatus, string failedStep, int? httpStatus,
        string? errorCode, string? errorMessage, string headline, string nextStep) =>
        new(true, null, Failed, true, stage, StageNumber(stage), Total, assessmentName, machineStatus, sqlStatus, failedStep, httpStatus,
            errorCode, errorMessage, null, null, ReplyFormat.Failure(headline, nextStep));
}
