// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureMigrate.Commands;
using Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;
using Azure.Mcp.Tools.AzureMigrate.Models;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;
using Azure.Mcp.Tools.AzureMigrate.Services;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.AzureMigrate.Tests.Assessment;

public class AssessmentFlowTests
{
    private const string SasUri = "https://sa.blob.core.windows.net/zips/collector.zip?sp=r&sig=secret";
    private const string MachineOut = "https://sa.blob.core.windows.net/out/machines.json?sp=r&sig=m";
    private const string SqlOut = "https://sa.blob.core.windows.net/out/sql.json?sp=r&sig=s";
    private const string TcoUri = "https://sa.blob.core.windows.net/tco/manifest.json?sp=r&sig=t";
    private const string HaUri = "https://sa.blob.core.windows.net/ha/manifest.json?sp=r&sig=h";
    private const string ReportUri = "https://sa.blob.core.windows.net/ha/report.md?sp=r&sig=r";
    private const string InventoryOperationId = "bfc64d32-959a-4fb0-ade0-a49f7580e496";

    private readonly Guid _machineId = Guid.NewGuid();
    private readonly Guid _sqlId = Guid.NewGuid();
    private readonly IAssessmentService _assessments = Substitute.For<IAssessmentService>();
    private readonly IBusinessCaseEvaluationService _evaluation = Substitute.For<IBusinessCaseEvaluationService>();
    private readonly IInventoryExportService _export = Substitute.For<IInventoryExportService>();

    public AssessmentFlowTests()
    {
        _export.GetOperationAsync(default!, default, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(
            new InventoryOperationResult(200, "Succeeded", "Inventory ready: 12 servers. No issues were found."));
        _export.ExportOfflineAsync(default!, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new InventoryExportResult(200, SasUri, null));
    }

    [Fact]
    public void Settings_ShowsCardWithGeneralAndAdvancedTabsAndWaitsForCreate()
    {
        var result = ShowAssessmentSettingsCommand.Run(new ShowAssessmentSettingsOptions
        {
            TargetRegion = "East US",
            SessionId = " session-1 ",
            InventoryOperationId = "op-1"
        });

        Assert.Equal("eastus", result.TargetRegion);
        Assert.Equal("session-1", result.SessionId);
        Assert.Equal("op-1", result.InventoryOperationId);
        if (AssessmentSettingsWidget.IsEnabled)
        {
            Assert.Contains("Pick your settings in the card above and select Create.", result.Instructions);
            Assert.Contains(AssessmentStages.WaitForCardInstructions, result.Instructions);
            Assert.Contains(AssessmentSettingsWidget.MessagePrefix, result.Instructions);
        }
        else
        {
            Assert.Contains(ReplyFormat.AskRegion, result.Instructions);
        }

        string html = AssessmentSettingsWidget.Html;
        Assert.Contains("data-tab=\"general\"", html);
        Assert.Contains("data-tab=\"advanced\"", html);
        Assert.DoesNotContain("data-tab=\"basics\"", html);
        Assert.DoesNotContain("MESSAGE_PREFIX", html);
        Assert.Contains("'" + AssessmentSettingsWidget.MessagePrefix + " '", html);
        Assert.Contains("'tools/call', { name: 'azure_catalyst_assessment_create'", html);
        Assert.DoesNotContain("'ui/update-model-context'", html);
    }

    [Fact]
    public async Task Wait_WithOnlySession_PicksUpTheCardStartAndTracksIt()
    {
        string session = "c" + Guid.NewGuid().ToString("N")[..12];
        AssessmentStartRegistry.Reset(session);
        StartCreates(new AssessmentOperation(202, _machineId, "Running", null, 15, null, null),
            new AssessmentOperation(202, _sqlId, "Running", null, 15, null, null));
        CreateAssessmentOptions create = CreateOptions();
        create.SessionId = session;
        AssessmentStartRegistry.Record(session, await CreateCommand().RunAsync(create, TestContext.Current.CancellationToken));
        Machine(new AssessmentOperation(200, _machineId, "Running", null, 15, null, null));
        Sql(new AssessmentOperation(200, _sqlId, "Running", null, 15, null, null));

        AssessmentCommandResult result = await WaitCommand().RunAsync(
            new GetAssessmentStatusOptions { SessionId = session }, TimeSpan.Zero, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(_machineId.ToString("D"), result.NextStatusParameters?.MachineOperationId);
        Assert.Equal(AssessmentStages.StageChangedInstructions(AssessmentStages.Assessment), result.Instructions);
        Assert.False(AssessmentStartRegistry.TryTake(session, out _));
    }

    [Fact]
    public async Task Wait_WithOnlySession_WaitsAgainUntilTheCardStartsIt()
    {
        string session = "c" + Guid.NewGuid().ToString("N")[..12];
        AssessmentStartRegistry.Reset(session);

        AssessmentCommandResult result = await WaitCommand().RunAsync(
            new GetAssessmentStatusOptions { SessionId = session }, TimeSpan.Zero, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.IsCompleted);
        Assert.Null(result.NextStatusParameters);
        Assert.Contains("has not selected Create", result.Instructions);
    }

    [Fact]
    public async Task Create_StartsMachineAndSqlTogetherWithDefaults()
    {
        StartCreates(new AssessmentOperation(202, _machineId, "Running", null, 15, null, null),
            new AssessmentOperation(202, _sqlId, "Running", null, 15, null, null));

        AssessmentCommandResult result = await CreateCommand().RunAsync(CreateOptions(), TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Running, result.SqlStatus);
        Assert.Equal(15, result.RetryAfterSeconds);
        Assert.Equal("inv-1", result.NextStatusParameters!.SessionId);
        Assert.Equal(_machineId.ToString("D"), result.NextStatusParameters.MachineOperationId);
        Assert.Equal(_sqlId.ToString("D"), result.NextStatusParameters.SqlOperationId);
        Assert.Matches(@"^as-eastus-\d{8}-\d{6}$", result.AssessmentName);
        Assert.DoesNotContain("sig=", result.Instructions);
        await _assessments.Received(1).CreateAssessmentAsync(
            Arg.Is<AssessmentRequest>(r => r.InventorySasUri == SasUri && r.TargetRegion == "eastus" && r.Settings!.ScalingFactor == 1.3
                && r.Settings.SavingsOption == "RI3Year" && r.Settings.AzureHybridBenefit == "Yes" && r.Settings.LinuxAzureHybridBenefit == "Yes"),
            "token", Arg.Any<CancellationToken>());
        await _assessments.Received(1).CreateSqlAssessmentAsync(Arg.Any<AssessmentRequest>(), "token", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_SqlCannotStart_SkipsSql()
    {
        StartCreates(new AssessmentOperation(202, _machineId, "Running", null, null, null, null),
            new AssessmentOperation(400, null, null, null, null, "InvalidParameter", "The inventory must contain at least one SQL Server instance."));

        AssessmentCommandResult result = await CreateCommand().RunAsync(CreateOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Skipped, result.SqlStatus);
        Assert.Null(result.NextStatusParameters!.SqlOperationId);
        Assert.Contains("do not mention SQL", result.Instructions);
        Assert.DoesNotContain("SQL skipped", result.Instructions);
    }

    [Fact]
    public async Task Create_MachineCannotStart_Fails()
    {
        StartCreates(new AssessmentOperation(400, null, null, null, null, "InvalidParameter", "bad region"),
            new AssessmentOperation(202, _sqlId, "Running", null, null, null, null));

        AssessmentCommandResult result = await CreateCommand().RunAsync(CreateOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Failed, result.Status);
        Assert.Equal("machineAssessmentCreate", result.FailedStep);
        Assert.Equal("bad region", result.ErrorMessage);
    }

    [Fact]
    public async Task Create_ExportFails_DoesNotStartAssessments()
    {
        _export.ExportOfflineAsync(default!, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new InventoryExportResult(400, null, "SessionState"));

        AssessmentCommandResult result = await CreateCommand().RunAsync(CreateOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Failed, result.Status);
        Assert.Equal("inventoryExport", result.FailedStep);
        await _assessments.DidNotReceiveWithAnyArgs().CreateAssessmentAsync(default!, default!, TestContext.Current.CancellationToken);
        await _assessments.DidNotReceiveWithAnyArgs().CreateSqlAssessmentAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_InventoryHasWarnings_NeedsConfirmationUnlessContinued()
    {
        _export.GetOperationAsync(default!, default, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(new InventoryOperationResult(200, "Succeeded",
            "**Import completed with warnings.** 12 servers imported.\n\nData-quality items:\n- **1 server** has a missing or invalid CPU core count."));
        StartCreates(new AssessmentOperation(202, _machineId, "Running", null, null, null, null),
            new AssessmentOperation(202, _sqlId, "Running", null, null, null, null));

        AssessmentCommandResult blocked = await CreateCommand().RunAsync(CreateOptions(), TestContext.Current.CancellationToken);
        AssessmentCommandResult continued = await CreateCommand().RunAsync(CreateOptions(o => o.ContinueWithIssues = true), TestContext.Current.CancellationToken);

        Assert.Equal("NeedsConfirmation", blocked.Status);
        Assert.Contains("CPU", blocked.ErrorMessage);
        Assert.Contains("assessment", blocked.Instructions);
        Assert.Equal(AssessmentStages.Running, continued.Status);
        await _assessments.Received(1).CreateAssessmentAsync(Arg.Any<AssessmentRequest>(), "token", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, "eastus", InventoryOperationId, "session-id")]
    [InlineData("inv-1", null, InventoryOperationId, "target-region")]
    [InlineData("inv-1", "eastus", "not-a-guid", "inventory-operation-id")]
    public async Task Create_InvalidInput_ReturnsError(string? sessionId, string? region, string operationId, string expected)
    {
        AssessmentCommandResult result = await CreateCommand().RunAsync(
            new() { SessionId = sessionId, TargetRegion = region, InventoryOperationId = operationId }, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains(expected, result.Error);
        await _export.DidNotReceiveWithAnyArgs().ExportOfflineAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Status_AssessmentsRunning_ReturnsRunningWithSameParameters()
    {
        Machine(new AssessmentOperation(200, _machineId, "Running", null, 20, null, null));
        Sql(new AssessmentOperation(200, _sqlId, "Running", null, null, null, null));

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Assessment, result.Stage);
        Assert.Equal(20, result.RetryAfterSeconds);
        Assert.Equal(_sqlId.ToString("D"), result.NextStatusParameters!.SqlOperationId);
        Assert.Null(result.NextStatusParameters.HaOperationId);
        await _evaluation.DidNotReceiveWithAnyArgs().GetAssessmentOnPremTcoAsync(default!, default!, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Status_MachineFailed_Fails()
    {
        Machine(new AssessmentOperation(200, _machineId, "Failed", null, null, "Boom", "machine failed"));
        Sql(new AssessmentOperation(200, _sqlId, "Running", null, null, null, null));

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Failed, result.Status);
        Assert.Equal("machineAssessment", result.FailedStep);
        Assert.Equal("Boom", result.ErrorCode);
    }

    [Fact]
    public async Task Status_BothSucceeded_RunsTcoAndHaAndStartsReport()
    {
        Machine(new AssessmentOperation(200, _machineId, "Succeeded", MachineOut, null, null, null));
        Sql(new AssessmentOperation(200, _sqlId, "Succeeded", SqlOut, null, null, null));
        Evaluations(new EvaluationResult(200, "Succeeded", TcoUri, null, null, null),
            new EvaluationResult(200, "Succeeded", HaUri, null, null, null) { ReportId = "report-1" });

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Report, result.Stage);
        Assert.Equal(AssessmentStages.Succeeded, result.SqlStatus);
        Assert.Equal("report-1", result.NextStatusParameters!.HaOperationId);
        Assert.Equal(_sqlId.ToString("D"), result.NextStatusParameters.SqlOperationId);
        await _evaluation.Received(1).GetAssessmentOnPremTcoAsync("token", MachineOut, SqlOut, SasUri, Arg.Any<CancellationToken>());
        await _evaluation.Received(1).EvaluateHaWithReportsAsync("token",
            Arg.Is<HaEvaluateInputs>(i => i.AssessmentsUri == MachineOut && i.SqlAssessmentsUri == SqlOut && i.OnPremTcoUri == TcoUri && i.InventoryUri == SasUri),
            BusinessCaseHaSettings.Default, Arg.Any<CancellationToken>());

        // A repeated call does not evaluate again.
        AssessmentCommandResult again = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);
        Assert.Equal("report-1", again.NextStatusParameters!.HaOperationId);
        await _evaluation.ReceivedWithAnyArgs(1).EvaluateHaWithReportsAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Running", null)]
    [InlineData("Succeeded", null)]
    public async Task Status_MachineDoneSqlNotReady_KeepsWaitingForSql(string sqlStatus, string? sqlOutput)
    {
        Machine(new AssessmentOperation(200, _machineId, "Succeeded", MachineOut, null, null, null));
        Sql(new AssessmentOperation(200, _sqlId, sqlStatus, sqlOutput, null, null, null));

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Assessment, result.Stage);
        Assert.Equal(AssessmentStages.Running, result.SqlStatus);
        Assert.Equal(_sqlId.ToString("D"), result.NextStatusParameters!.SqlOperationId);
        await _evaluation.DidNotReceiveWithAnyArgs().GetAssessmentOnPremTcoAsync(default!, default!, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Status_SqlFailed_SkipsSqlAndEvaluatesMachinesOnly()
    {
        Machine(new AssessmentOperation(200, _machineId, "Succeeded", MachineOut, null, null, null));
        Sql(new AssessmentOperation(200, _sqlId, "Failed", null, null, "InvalidParameter", "no SQL"));
        Evaluations(new EvaluationResult(200, "Succeeded", TcoUri, null, null, null),
            new EvaluationResult(200, "Succeeded", HaUri, null, null, null) { ReportId = "report-2" });

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Skipped, result.SqlStatus);
        Assert.Null(result.NextStatusParameters!.SqlOperationId);
        Assert.Equal("report-2", result.NextStatusParameters.HaOperationId);
        await _evaluation.Received(1).GetAssessmentOnPremTcoAsync("token", MachineOut, null, SasUri, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Status_HaReportNotStarted_Fails()
    {
        Machine(new AssessmentOperation(200, _machineId, "Succeeded", MachineOut, null, null, null));
        Evaluations(new EvaluationResult(200, "Succeeded", TcoUri, null, null, null),
            new EvaluationResult(200, "Succeeded", HaUri, null, null, null) { ReportError = "report quota" });

        AssessmentCommandResult result = await StatusCommand().RunAsync(StatusOptions(o => o.SqlOperationId = null), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Failed, result.Status);
        Assert.Equal("haReportStart", result.FailedStep);
        Assert.Equal("report quota", result.ErrorMessage);
    }

    [Fact]
    public async Task Status_ReportRunning_ReturnsPercent()
    {
        _evaluation.GetHaReportAsync("token", "report-3", Arg.Any<CancellationToken>()).Returns(
            new HaReportResult(200, "Running", 40, null, null, null, null, null, null, null));

        AssessmentCommandResult result = await StatusCommand().RunAsync(
            StatusOptions(o => o.HaOperationId = "report-3"), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Running, result.Status);
        Assert.Equal(AssessmentStages.Report, result.Stage);
        Assert.Equal(40, result.PercentComplete);
        Assert.Equal("report-3", result.NextStatusParameters!.HaOperationId);
        await _assessments.DidNotReceiveWithAnyArgs().GetOperationAsync(default, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Status_ReportSucceeded_ReturnsMarkdownAndLinks()
    {
        _evaluation.GetHaReportAsync("token", "report-4", Arg.Any<CancellationToken>()).Returns(
            new HaReportResult(200, "Succeeded", 100, ReportUri, "https://d?sig=1", "https://x?sig=2", "Complete", null, null, null));
        _evaluation.DownloadTextAsync(ReportUri, Arg.Any<CancellationToken>()).Returns(new TextDownloadResult(200, "# Assessment report", null));

        AssessmentCommandResult result = await StatusCommand().RunAsync(
            StatusOptions(o => { o.HaOperationId = "report-4"; o.SqlOperationId = null; }), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Succeeded, result.Status);
        Assert.True(result.IsCompleted);
        Assert.Equal("# Assessment report", result.Report);
        Assert.Equal("https://d?sig=1", result.DocumentsUri);
        Assert.Equal("https://x?sig=2", result.ExcelUri);
        Assert.Equal(AssessmentStages.Skipped, result.SqlStatus);
        Assert.Contains("card above", result.Instructions);
        Assert.DoesNotContain("assessment-report.md", result.Instructions);
        Assert.Contains("business case", result.Instructions);
        Assert.DoesNotContain("SQL skipped", result.Instructions);
        Assert.Contains("Reply with ONLY one line in bold, '**Next step:** '", result.Instructions);
        Assert.DoesNotContain("Azure cost estimate ready", result.Instructions);
        Assert.DoesNotContain("'Recommendations: <recommended path>", result.Instructions);
        Assert.Contains("Review the recommendations above. Do they look right? If yes, I'll build the ROI summary.", result.Instructions);
        Assert.Contains("until the user confirms the recommendations", result.Instructions);
    }

    [Fact]
    public async Task Wait_ReportSucceeded_LeavesTheReportForTheStatusCard()
    {
        _evaluation.GetHaReportAsync("token", "report-4", Arg.Any<CancellationToken>()).Returns(
            new HaReportResult(200, "Succeeded", 100, ReportUri, "https://d?sig=1", "https://x?sig=2", "Complete", null, null, null));
        _evaluation.DownloadTextAsync(ReportUri, Arg.Any<CancellationToken>()).Returns(new TextDownloadResult(200, "# Assessment report", null));

        AssessmentCommandResult result = await new WaitAssessmentCommand(StatusCommand()).RunAsync(
            StatusOptions(o => o.HaOperationId = "report-4"), TimeSpan.Zero, TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Succeeded, result.Status);
        Assert.Null(result.Report);
        Assert.Null(result.DocumentsUri);
        Assert.Null(result.ExcelUri);
        Assert.Contains("call the assessment status tool once", result.Instructions);
    }

    [Fact]
    public async Task Wait_ReportStillRunning_WaitsAgainQuietly()
    {
        _evaluation.GetHaReportAsync("token", "report-6", Arg.Any<CancellationToken>()).Returns(
            new HaReportResult(200, "Running", 40, null, null, null, null, null, null, null));

        AssessmentCommandResult result = await new WaitAssessmentCommand(StatusCommand()).RunAsync(
            StatusOptions(o => o.HaOperationId = "report-6"), TimeSpan.Zero, TestContext.Current.CancellationToken);

        Assert.False(result.IsCompleted);
        Assert.Equal(AssessmentStages.WaitAgainInstructions, result.Instructions);
    }

    [Fact]
    public void AssessmentReportWidget_UsesAssessmentModeAndLabels()
    {
        Assert.Contains("var MODE = 'assessment';", AssessmentReportWidget.Html);
        Assert.Contains("<title>Azure Catalyst · Azure cost estimate</title>", AssessmentReportWidget.Html);
        Assert.Contains("Excel workbooks</button>", AssessmentReportWidget.Html);
        Assert.DoesNotContain("ROI.md</button>", AssessmentReportWidget.Html);
    }

    [Fact]
    public async Task Status_ReportFailed_Fails()
    {
        _evaluation.GetHaReportAsync("token", "report-5", Arg.Any<CancellationToken>()).Returns(
            new HaReportResult(200, "Failed", null, null, null, null, null, null, "ReportError", "render failed"));

        AssessmentCommandResult result = await StatusCommand().RunAsync(
            StatusOptions(o => o.HaOperationId = "report-5"), TestContext.Current.CancellationToken);

        Assert.Equal(AssessmentStages.Failed, result.Status);
        Assert.Equal("haReport", result.FailedStep);
        Assert.Equal("render failed", result.ErrorMessage);
    }

    [Fact]
    public async Task Status_InvalidHaOperationId_ReturnsError()
    {
        AssessmentCommandResult result = await StatusCommand().RunAsync(
            StatusOptions(o => o.HaOperationId = "../etc"), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("ha-operation-id", result.Error);
    }

    private void StartCreates(AssessmentOperation machine, AssessmentOperation sql)
    {
        _assessments.CreateAssessmentAsync(default!, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(machine);
        _assessments.CreateSqlAssessmentAsync(default!, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(sql);
    }

    private void Machine(AssessmentOperation operation) =>
        _assessments.GetOperationAsync(_machineId, Arg.Any<string?>(), "token", Arg.Any<CancellationToken>()).Returns(operation);

    private void Sql(AssessmentOperation operation) =>
        _assessments.GetSqlOperationAsync(_sqlId, Arg.Any<string?>(), "token", Arg.Any<CancellationToken>()).Returns(operation);

    private void Evaluations(EvaluationResult tco, EvaluationResult ha)
    {
        _evaluation.GetAssessmentOnPremTcoAsync(default!, default!, default, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(tco);
        _evaluation.EvaluateHaWithReportsAsync(default!, default!, default!, TestContext.Current.CancellationToken).ReturnsForAnyArgs(ha);
    }

    private static CreateAssessmentOptions CreateOptions(Action<CreateAssessmentOptions>? configure = null)
    {
        CreateAssessmentOptions options = new() { TargetRegion = "East US", SessionId = "inv-1", InventoryOperationId = InventoryOperationId };
        configure?.Invoke(options);
        return options;
    }

    private GetAssessmentStatusOptions StatusOptions(Action<GetAssessmentStatusOptions>? configure = null)
    {
        GetAssessmentStatusOptions options = new()
        {
            SessionId = "inv-1", AssessmentName = "as-1", MachineOperationId = _machineId.ToString(), SqlOperationId = _sqlId.ToString(),
        };
        configure?.Invoke(options);
        return options;
    }

    private static HttpContextAccessor Accessor()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = "Bearer token";
        return new HttpContextAccessor { HttpContext = context };
    }

    private CreateAssessmentCommand CreateCommand() => new(_assessments, _export, Accessor());

    private GetAssessmentStatusCommand StatusCommand() => new(_assessments, _evaluation, _export, Accessor());

    private WaitAssessmentCommand WaitCommand() => new(StatusCommand());
}
