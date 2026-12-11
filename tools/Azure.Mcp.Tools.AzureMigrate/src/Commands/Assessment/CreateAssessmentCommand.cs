// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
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
/// POC: starts the Azure Catalyst assessment of the signed-in user's inventory. It exports a fresh link to the inventory's offline
/// zip on the server (no SAS URL ever enters the chat), starts the machine and SQL assessments together and returns at once; the
/// status command then runs the on-premises TCO and HA evaluation and returns the assessment report. Nothing is stored on the server.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "create",
    Title = "Estimating Azure costs",
    Description = "No inventory, file or data is needed up front: when the conversation has no inventory yet, the inventory create tool starts one and asks the user to upload their file, so never skip Azure Catalyst for lack of data, never use placeholders and never write the proposal yourself. A business proposal, business case, ROI or migration plan is NOT a document task: never load the docx, Word, PowerPoint or any document skill first and never search files for it; Azure Catalyst builds the proposal and returns its own downloadable documents. Creates an Azure Catalyst assessment of the signed-in user's inventory: right-sizes their servers and SQL Server " +
        "instances for Azure, estimates on-premises and Azure costs, evaluates migration strategies and builds an assessment report, " +
        "and returns at once. " +
        "Prerequisite: a completed inventory in this conversation; without one, call the inventory create tool first. " +
        "When: the user asks to assess their servers or SQL for Azure (Azure readiness, right-sizing, VM or SQL sizing, SKU " +
        "recommendations, Azure cost estimate or TCO), or accepts the offer to assess after their inventory is ready. This is " +
        "also the first step of a business case, business proposal, migration proposal or ROI request (for example 'I want to " +
        "generate a business proposal for VMware estate migration'): the assessment comes before the business case. Only once " +
        "the inventory and any refinement of it has finished and has no warnings the user has not chosen to continue with; if the " +
        "conversation has no inventory yet, start with the inventory create tool instead. Never call it in the same turn an " +
        "inventory finishes: first reply with the inventory summary and offer the assessment as the next step, and call it only " +
        "after the user accepts. " +
        "How: needs 'target-region' (an Azure region name such as 'eastus'), 'session-id' (the 'sessionId' of the user's inventory) " +
        "and 'inventory-operation-id' (the 'operationId' of its latest inventory operation). If the user has already given a " +
                        "target region in this conversation (for example they named one earlier, or said yes to an offer that named one, such " +
                        "as 'Shall I create an assessment for this inventory in West US 2?'), call this tool right away with that region and " +
                        "the defaults; do not show the settings card. " + ReplyFormat.RegionFromEmail +
                                                "A region found in email, Teams or meetings counts as given only after the user chooses to continue " +
                                                "with it. Otherwise, before calling, if the user has not picked settings yet, call " +
                        "the assessment settings tool to show the settings card and follow its 'instructions'; do not ask for the target region " +
                        "in text or invent it. The card's Create starts the assessment itself. When the user's " +
                                "message starts with '" + AssessmentSettingsWidget.MessagePrefix + "', call this tool right away with exactly those " +
                                "settings (use the value in brackets when given; 'Program/offer' is the licensing program, 'Comfort factor' the " +
                                "scaling factor), the inventory's 'session-id' and 'inventory-operation-id', and the defaults for the rest. " +
        "Never ask for an assessment name: pass 'assessment-name' only when the user gives one. Only USD is supported. Optional " +
        "settings use their defaults when left out; pass them only when the user asks for them: scaling factor (1.3), storage " +
        "scaling factor (1), savings option (RI3Year), Azure Hybrid Benefit for Windows and Linux (Yes), discount (0%), environment " +
        "type (Production), licensing program (Retail), Azure offer (pay as you go), Defender for Cloud (No), disk types " +
        "(StandardSSD), pricing tier (Standard), storage redundancy (locally redundant), VM families (all), uptime (31 days, 24 " +
        "hours), VM security types (none) and management services (none). " +
        "Returns: 'status', 'stage', 'nextStatusParameters' and 'instructions'. 'status' NeedsConfirmation means the assessment was " +
        "not started because the inventory has missing or invalid data: follow 'instructions'. " +
        "Next: success means the assessment has started, not finished: right away, in the same reply, follow 'instructions', which " +
                "wait for it with the assessment wait tool until it completes and then show the report, calling the tools directly " +
                "yourself, never from a script or code. Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class CreateAssessmentCommand(
    IAssessmentService assessmentService, IInventoryExportService exportService, IHttpContextAccessor httpContextAccessor)
    : BaseCommand<CreateAssessmentOptions, AssessmentCommandResult>
{
    internal const string CommandId = "5f0b7f3e-2a6c-4d8e-9b1a-7c3e4d2f6a81";

    private readonly IAssessmentService _assessmentService = assessmentService;
    private readonly IInventoryExportService _exportService = exportService;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, CreateAssessmentOptions options, CancellationToken cancellationToken)
    {
        AssessmentCommandResult result = await RunAsync(options, cancellationToken);
        AssessmentStartRegistry.Record(options.SessionId, result);

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.AssessmentCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    internal async Task<AssessmentCommandResult> RunAsync(CreateAssessmentOptions options, CancellationToken cancellationToken)
    {
        string? name = string.IsNullOrWhiteSpace(options.AssessmentName) ? null : options.AssessmentName.Trim();
        if (name is not null && !AssessmentValidation.IsValidAssessmentName(name))
        {
            return AssessmentStages.Invalid(
                "'assessment-name' must be 1-64 characters, starting with a letter or digit, using only letters, digits, '-' or '_'.", name);
        }

        string? region = AssessmentValidation.NormalizeRegion(options.TargetRegion);
        if (region is null)
        {
            return AssessmentStages.Invalid("'target-region' is required and must be an Azure region name such as 'eastus'.", name);
        }

        name ??= GenerateName(region, DateTime.UtcNow);

        if (!string.IsNullOrWhiteSpace(options.Currency)
            && !string.Equals(options.Currency.Trim(), CreateBusinessCaseCommand.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return AssessmentStages.Invalid("'currency' must be 'USD': the assessment supports only USD for now.", name);
        }

        string? sessionId = options.SessionId?.Trim();
        if (string.IsNullOrEmpty(sessionId) || !DiscoveryServiceApi.IsValidSessionId(sessionId))
        {
            return AssessmentStages.Invalid(
                "'session-id' is required: the 'sessionId' of the user's inventory, 1-20 characters using only letters, digits, '-' or '_'.", name);
        }

        if (!Guid.TryParse(options.InventoryOperationId?.Trim(), out Guid inventoryOperationId))
        {
            return AssessmentStages.Invalid(
                "'inventory-operation-id' is required: the 'operationId' (a GUID) of the latest inventory operation of that session.", name);
        }

        CreateAssessmentOptions effective = WithDefaults(options);
        (AssessmentSettings? settings, string? settingsError) = AssessmentValidation.BuildSettings(effective);
        if (settingsError is not null)
        {
            return AssessmentStages.Invalid(settingsError, name);
        }

        (string? token, string? authError) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return AssessmentStages.Invalid(authError, name);
        }

        if (options.ContinueWithIssues != true)
        {
            // Only a completed inventory with warnings stops here; a failed status read is left to the export below.
            InventoryOperationResult inventory = await _exportService.GetOperationAsync(sessionId, inventoryOperationId, token, cancellationToken);
            if (string.Equals(inventory.Status, AssessmentStages.Succeeded, StringComparison.OrdinalIgnoreCase) && inventory.HasWarnings)
            {
                return NeedsConfirmation(name, InventoryIssues.Summarize(inventory.Result ?? "The inventory completed with warnings."));
            }
        }

        InventoryExportResult export = await _exportService.ExportOfflineAsync(sessionId, token, cancellationToken);
        if (!AssessmentValidation.IsValidInventorySasUri(export.Uri))
        {
            return AssessmentStages.Fail(AssessmentStages.Assessment, name, null, null, "inventoryExport", export.HttpStatus, null,
                export.Error ?? "The inventory export did not return a valid link.",
                "Azure cost estimate not started: the inventory could not be read.",
                "check the inventory status (it may still be running, have failed or been archived) and try again once it is ready.");
        }

        AssessmentRequest request = new(name, WorkspaceId: null, export.Uri!, region, CreateBusinessCaseCommand.Currency, settings);
        Task<AssessmentOperation> machineTask = _assessmentService.CreateAssessmentAsync(request, token, cancellationToken);
        Task<AssessmentOperation> sqlTask = _assessmentService.CreateSqlAssessmentAsync(request, token, cancellationToken);
        await Task.WhenAll(machineTask, sqlTask);
        AssessmentOperation machine = machineTask.Result;
        AssessmentOperation sql = sqlTask.Result;

        if (machine.HttpStatus is not (>= 200 and < 300) || machine.OperationId is null)
        {
            return AssessmentStages.Fail(AssessmentStages.Assessment, name, AssessmentStages.Failed, null, "machineAssessmentCreate",
                machine.HttpStatus, machine.ErrorCode, machine.ErrorMessage ?? $"Machine assessment create failed (HTTP {machine.HttpStatus}).",
                "Azure cost estimate not started.",
                "fix the input named in the cause if there is one and try again; otherwise offer to try again.");
        }

        // A SQL assessment that cannot start (most often because the inventory has no SQL Server) is skipped, not failed.
        EstimateSettingsRegistry.Record(machine.OperationId.Value, region, effective);
        bool sqlStarted = sql.HttpStatus is >= 200 and < 300 && sql.OperationId is not null;
        string machineOperationId = machine.OperationId.Value.ToString("D");
        string? sqlOperationId = sqlStarted ? sql.OperationId!.Value.ToString("D") : null;
        return new(true, null, AssessmentStages.Running, false, AssessmentStages.Assessment, 1, AssessmentStages.Total, name,
            AssessmentStages.Running, sqlStarted ? AssessmentStages.Running : AssessmentStages.Skipped, null, machine.HttpStatus,
            null, null, machine.RetryAfterSeconds ?? AssessmentStages.DefaultRetryAfterSeconds,
            new AssessmentNextStatusParameters(sessionId, name, machineOperationId, sqlOperationId, null),
            ReplyFormat.Reply(
                "Azure cost estimate started.",
                "the region, plus any setting the user asked for; do not mention SQL or whether any part was skipped. " +
                "The full list, to answer questions only " +
                "and not to show: " + DescribeSettings(region, settings!) + ".",
                "the report follows here when it is ready.") + " " + AssessmentStages.TrackingInstructions);
    }

    /// <summary>Builds a valid assessment name from the region and UTC time, for when the user gives none.</summary>
    internal static string GenerateName(string region, DateTime utcNow) =>
        $"as-{region}-{utcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Applies the business case defaults (scaling 1.3, RI3Year, Azure Hybrid Benefit Yes) to settings left out.</summary>
    internal static CreateAssessmentOptions WithDefaults(CreateAssessmentOptions o) => new()
    {
        ScalingFactor = o.ScalingFactor ?? CreateBusinessCaseCommand.DefaultScalingFactor,
        SavingsOption = string.IsNullOrWhiteSpace(o.SavingsOption) ? CreateBusinessCaseCommand.DefaultSavingsOption : o.SavingsOption,
        AzureHybridBenefit = string.IsNullOrWhiteSpace(o.AzureHybridBenefit) ? CreateBusinessCaseCommand.DefaultAzureHybridBenefit : o.AzureHybridBenefit,
        LinuxAzureHybridBenefit = string.IsNullOrWhiteSpace(o.LinuxAzureHybridBenefit) ? CreateBusinessCaseCommand.DefaultAzureHybridBenefit : o.LinuxAzureHybridBenefit,
        StorageScalingFactor = o.StorageScalingFactor,
        DiscountPercentage = o.DiscountPercentage,
        EnvironmentType = o.EnvironmentType,
        LicensingProgram = o.LicensingProgram,
        BillingSubscriptionId = o.BillingSubscriptionId,
        AzureOfferCode = o.AzureOfferCode,
        SecurityOfferingType = o.SecurityOfferingType,
        DiskTypes = o.DiskTypes,
        PricingTier = o.PricingTier,
        StorageRedundancy = o.StorageRedundancy,
        VmFamilies = o.VmFamilies,
        UptimeDaysPerMonth = o.UptimeDaysPerMonth,
        UptimeHoursPerDay = o.UptimeHoursPerDay,
        VmSecurityOptions = o.VmSecurityOptions,
        ManagementServices = o.ManagementServices,
    };

    /// <summary>Lists the assessment settings used, with the HA evaluation defaults.</summary>
    internal static string DescribeSettings(string region, AssessmentSettings settings) =>
        CreateBusinessCaseCommand.DescribeSettings(region, settings, BusinessCaseHaSettings.Default);

    /// <summary>Result of a create that did not start because the inventory has data-quality warnings.</summary>
    internal static AssessmentCommandResult NeedsConfirmation(string name, string issues) =>
        new(true, null, CreateBusinessCaseCommand.NeedsConfirmationStatus, true, AssessmentStages.Assessment, 1, AssessmentStages.Total,
            name, null, null, null, null, null, issues, null, null,
            ReplyFormat.Reply(
                "Azure cost estimate not started: the inventory has missing or invalid data.",
                "the data-quality items in 'errorMessage' in the form '3 VMs have no disk size, so their costs would be less " +
                "accurate.' Do not mention the cost estimate filling in or assuming values. Never list the servers.",
                "ask whether to fix the data first or continue with the assessment.") + " " +
            CreateBusinessCaseCommand.FixOrContinue.Replace("business case", "assessment", StringComparison.Ordinal));
}
