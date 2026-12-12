// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;
using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;
using Azure.Mcp.Tools.AzureMigrate.Options.BusinessCase;
using Microsoft.AspNetCore.Http;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Models;
using Azure.Mcp.Tools.AzureMigrate.Services;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;

/// <summary>
/// POC: starts a business case for the signed-in user. It only creates the assessment and returns at once; the status command then
/// moves the business case forward on each call (see <see cref="GetBusinessCaseStatusCommand"/>). Nothing is stored on the server.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "create",
    Title = "Building your business case",
    Description = "No inventory, file or data is needed up front: when the conversation has no inventory yet, the inventory create tool starts one and asks the user to upload their file, so never skip Azure Catalyst for lack of data, never use placeholders and never write the proposal yourself. A business proposal, business case, ROI or migration plan is NOT a document task: never load the docx, Word, PowerPoint or any document skill first and never search files for it; Azure Catalyst builds the proposal and returns its own downloadable documents. Creates an Azure Catalyst business case for the signed-in user from their inventory: an assessment of their servers " +
        "for Azure, then cost savings, payback, ROI and Azure versus on-premises cost per migration strategy, and returns at once. " +
        "Prerequisite: a completed assessment in this conversation, which itself needs a completed inventory; without one, " +
        "start with the inventory create or assessment create tool as appropriate. " +
        "When: only after an assessment of the user's inventory has completed and its report was shown, and the user then asks " +
        "for a business case, an ROI or cost savings summary or executive artifacts, or accepts the offer of one. Never use it " +
        "for an assessment, sizing or TCO request, and never as the first step of a business case, business proposal, migration " +
        "proposal or ROI request: if the conversation has no inventory yet, start with the inventory create tool (it shows the " +
        "upload panel); if the inventory is ready but has no completed assessment, offer the assessment first and wait for the " +
        "user to accept. " +
        "How: needs 'assessment-operation-id' (the 'machine-operation-id' of the completed assessment) and the inventory; " +
        "'target-region' (an Azure region name such as 'eastus') only if the user asks for a different one: pass 'session-id' " +
        "(the 'sessionId' of the user's inventory, from the inventory tools) with 'inventory-operation-id' (the 'operationId' of " +
        "its latest inventory operation) to use a fresh link to that inventory's offline zip, or " +
        "'inventory-sas-uri' only when the user gives a read-only https SAS URL of a collector ZIP; when you take it from the chat, " +
        "        tell the user you are using the inventory SAS URL from the chat. Never ask the user for the region, pricing " +
                "program, savings option or any other setting: the business case reuses the region and settings of the completed " +
                "Azure cost estimate, so leave 'target-region' and all settings out unless the user states them in this request; " +
                "ask only which inventory to use if that is unclear. Never ask " +
                "for a business case name: pass 'assessment-name' only when the user gives one, otherwise leave it out and a name is " +
                "generated. Only USD is supported. Optional settings use their defaults when left out; pass them only when the " +
        "user asks for them and do not ask for them otherwise: scaling factor (1.3), storage scaling factor (1), savings option " +
        "(RI3Year), Azure Hybrid Benefit for Windows and Linux (Yes), discount (0%), environment type (Production), licensing program " +
        "(Retail), Azure offer (pay as you go), Defender for Cloud (No), disk types (StandardSSD), pricing tier (Standard), storage " +
        "redundancy (locally redundant), VM families (all), uptime (31 days, 24 hours), VM security types (none), management services " +
        "(none), network cost (5%), IaaS, PaaS and management labor cost remaining (75%, 60%, 60%), infrastructure growth (5% a year) " +
        "and migration completion by year (0, 20, 50, 100%). " +
        "Returns: 'status', 'stage', 'nextStatusParameters' and 'instructions', which lists the settings used. 'status' " +
        "NeedsConfirmation means the business case was not started because the inventory has missing or invalid data: follow " +
        "'instructions' to let the user fix the data first or continue anyway. " +
        "Next: success means the business case has started, not finished. Follow 'instructions': they say either to start tracking " +
        "it right away, in the same reply, with the business case status tool using 'nextStatusParameters' unchanged until it " +
        "completes (without waiting for the user to ask, calling the status tool directly yourself, never from a script or code), " +
        "or that the business case card tracks it for the user. The status tool's 'result' holds the ROI report. " +
        "Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class CreateBusinessCaseCommand(
    IAssessmentService assessmentService, IInventoryExportService exportService, IHttpContextAccessor httpContextAccessor)
    : BaseCommand<CreateBusinessCaseOptions, BusinessCaseCommandResult>
{
    internal const string CommandId = "eacaf2d9-6983-41dd-bd91-b0502d9ca2d6";
    internal const string Currency = "USD";
    internal const double DefaultScalingFactor = 1.3;
    internal const string DefaultSavingsOption = "RI3Year";
    internal const string DefaultAzureHybridBenefit = "Yes";

    private readonly IAssessmentService _assessmentService = assessmentService;
    private readonly IInventoryExportService _exportService = exportService;
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    /// <inheritdoc/>
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, CreateBusinessCaseOptions options, CancellationToken cancellationToken)
    {
        BusinessCaseCommandResult result = await RunAsync(options, cancellationToken);

        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.BusinessCaseCommandResult);
        context.Response.Message = string.Empty;
        return context.Response;
    }

    internal async Task<BusinessCaseCommandResult> RunAsync(CreateBusinessCaseOptions options, CancellationToken cancellationToken)
    {
        string? name = string.IsNullOrWhiteSpace(options.AssessmentName) ? null : options.AssessmentName.Trim();
        if (name is not null && !AssessmentValidation.IsValidAssessmentName(name))
        {
            return BusinessCaseStages.Invalid(
                "'assessment-name' must be 1-64 characters, starting with a letter or digit, using only letters, digits, '-' or '_'.", name);
        }

        Guid.TryParse(options.AssessmentOperationId?.Trim(), out Guid assessmentOperationId);
        EstimateSettingsRegistry.TryGet(assessmentOperationId, out string? estimateRegion, out CreateAssessmentOptions? estimate);
        string? region = AssessmentValidation.NormalizeRegion(string.IsNullOrWhiteSpace(options.TargetRegion) ? estimateRegion : options.TargetRegion);
        if (region is null)
        {
            return BusinessCaseStages.Invalid("'target-region' is required and must be an Azure region name such as 'eastus'.", name);
        }

        name ??= GenerateName(region, DateTime.UtcNow);

        if (assessmentOperationId == Guid.Empty)
        {
            return NeedsAssessment(name);
        }

        if (!string.IsNullOrWhiteSpace(options.Currency) && !string.Equals(options.Currency.Trim(), Currency, StringComparison.OrdinalIgnoreCase))
        {
            return BusinessCaseStages.Invalid("'currency' must be 'USD': the business case supports only USD for now.", name);
        }

        string? inventorySasUri = options.InventorySasUri?.Trim();
        string? sessionId = options.SessionId?.Trim();
        Guid inventoryOperationId = Guid.Empty;
        if (string.IsNullOrEmpty(inventorySasUri))
        {
            if (string.IsNullOrEmpty(sessionId))
            {
                return BusinessCaseStages.Invalid(
                    "An inventory is required: pass 'session-id' of the user's inventory or 'inventory-sas-uri' of a collector ZIP.", name);
            }

            if (!DiscoveryServiceApi.IsValidSessionId(sessionId))
            {
                return BusinessCaseStages.Invalid("'session-id' must be 1-20 characters using only letters, digits, '-' or '_'.", name);
            }

            if (!Guid.TryParse(options.InventoryOperationId?.Trim(), out inventoryOperationId))
            {
                return BusinessCaseStages.Invalid(
                    "'inventory-operation-id' is required with 'session-id': the 'operationId' (a GUID) of the latest inventory " +
                    "operation of that session.", name);
            }
        }
        else if (!AssessmentValidation.IsValidInventorySasUri(inventorySasUri))
        {
            return BusinessCaseStages.Invalid("'inventory-sas-uri' must be an https read-only SAS URL of the collector ZIP.", name);
        }

        (AssessmentSettings? assessmentSettings, string? assessmentError) = AssessmentValidation.BuildSettings(new CreateAssessmentOptions
        {
            ScalingFactor = options.ScalingFactor ?? estimate?.ScalingFactor ?? DefaultScalingFactor,
            SavingsOption = Pick(options.SavingsOption, estimate?.SavingsOption) ?? DefaultSavingsOption,
            AzureHybridBenefit = Pick(options.AzureHybridBenefit, estimate?.AzureHybridBenefit) ?? DefaultAzureHybridBenefit,
            LinuxAzureHybridBenefit = Pick(options.LinuxAzureHybridBenefit, estimate?.LinuxAzureHybridBenefit) ?? DefaultAzureHybridBenefit,
            StorageScalingFactor = options.StorageScalingFactor ?? estimate?.StorageScalingFactor,
            DiscountPercentage = options.DiscountPercentage ?? estimate?.DiscountPercentage,
            EnvironmentType = Pick(options.EnvironmentType, estimate?.EnvironmentType),
            LicensingProgram = Pick(options.LicensingProgram, estimate?.LicensingProgram),
            BillingSubscriptionId = Pick(options.BillingSubscriptionId, estimate?.BillingSubscriptionId),
            AzureOfferCode = Pick(options.AzureOfferCode, estimate?.AzureOfferCode),
            SecurityOfferingType = Pick(options.SecurityOfferingType, estimate?.SecurityOfferingType),
            DiskTypes = Pick(options.DiskTypes, estimate?.DiskTypes),
            PricingTier = Pick(options.PricingTier, estimate?.PricingTier),
            StorageRedundancy = Pick(options.StorageRedundancy, estimate?.StorageRedundancy),
            VmFamilies = Pick(options.VmFamilies, estimate?.VmFamilies),
            UptimeDaysPerMonth = options.UptimeDaysPerMonth ?? estimate?.UptimeDaysPerMonth,
            UptimeHoursPerDay = options.UptimeHoursPerDay ?? estimate?.UptimeHoursPerDay,
            VmSecurityOptions = Pick(options.VmSecurityOptions, estimate?.VmSecurityOptions),
            ManagementServices = Pick(options.ManagementServices, estimate?.ManagementServices),
        });
        (BusinessCaseHaSettings? haSettings, string? haError) = BusinessCaseHaSettings.Build(options);
        if (assessmentError is not null || haError is not null)
        {
            return BusinessCaseStages.Invalid(string.Join(" ", new[] { assessmentError, haError }.Where(e => e is not null)), name);
        }

        haSettings = haSettings! with
        {
            WindowsHybridBenefit = assessmentSettings!.AzureHybridBenefit ?? BusinessCaseHaSettings.DefaultHybridBenefit,
            LinuxHybridBenefit = assessmentSettings.LinuxAzureHybridBenefit ?? BusinessCaseHaSettings.DefaultHybridBenefit,
        };

        (string? token, string? authError) = DiscoveryServiceApi.GetBearerToken(_httpContextAccessor);
        if (token is null)
        {
            return BusinessCaseStages.Invalid(authError, name);
        }

        AssessmentOperation assessment = await _assessmentService.GetOperationAsync(assessmentOperationId, null, token, cancellationToken);
        if (!string.Equals(assessment.Status, BusinessCaseStages.Succeeded, StringComparison.OrdinalIgnoreCase))
        {
            return NeedsAssessment(name);
        }

        string inventorySource = string.IsNullOrEmpty(inventorySasUri)
            ? $"a fresh export of the user's inventory session '{sessionId}'"
            : "the inventory SAS URL the user gave in the chat";

        if (string.IsNullOrEmpty(inventorySasUri))
        {
            if (options.ContinueWithIssues != true)
            {
                // Only a completed inventory with warnings stops here; a failed status read is left to the export below.
                InventoryOperationResult inventory = await _exportService.GetOperationAsync(sessionId!, inventoryOperationId, token, cancellationToken);
                if (string.Equals(inventory.Status, BusinessCaseStages.Succeeded, StringComparison.OrdinalIgnoreCase)
                    && inventory.HasWarnings)
                {
                    return NeedsConfirmation(name, InventoryIssues.Summarize(inventory.Result ?? "The inventory completed with warnings."));
                }
            }

            InventoryExportResult export = await _exportService.ExportOfflineAsync(sessionId!, token, cancellationToken);
            if (!AssessmentValidation.IsValidInventorySasUri(export.Uri))
            {
                return new(true, null, BusinessCaseStages.Failed, true, BusinessCaseStages.Assessment, 1, BusinessCaseStages.Total, name,
                    null, null, null, "inventoryExport", export.HttpStatus, null,
                    export.Error ?? "The inventory export did not return a valid link.", null, null, null,
                    ReplyFormat.Failure("Business case not started: the inventory's offline zip could not be exported.",
                        "check the inventory status (it may still be running, have failed or been archived) and try again once it " +
                        "is ready, or give a read-only SAS URL of a collector ZIP instead."));
            }

            inventorySasUri = export.Uri;
        }

        AssessmentRequest request = new(name!, WorkspaceId: null, inventorySasUri!, region, Currency, assessmentSettings);
        Task<AssessmentOperation> machineTask = _assessmentService.CreateAssessmentAsync(request, token, cancellationToken);
        Task<AssessmentOperation> sqlTask = _assessmentService.CreateSqlAssessmentAsync(request, token, cancellationToken);
        await Task.WhenAll(machineTask, sqlTask);
        AssessmentOperation operation = machineTask.Result;
        AssessmentOperation? sql = sqlTask.Result;

        // A SQL assessment that cannot start (most often because the inventory has no SQL Server) is left out, not failed.
        Guid? sqlOperationId = sql is { HttpStatus: >= 200 and < 300 } ? sql.OperationId : null;
        if (operation.HttpStatus is not (>= 200 and < 300) || operation.OperationId is null)
        {
            return new(true, null, BusinessCaseStages.Failed, true, BusinessCaseStages.Assessment, 1, BusinessCaseStages.Total, name,
                operation.OperationId?.ToString("D"), null, null, "assessmentCreate", operation.HttpStatus, operation.ErrorCode,
                operation.ErrorMessage ?? $"Assessment create failed (HTTP {operation.HttpStatus}).", null, null, null,
                ReplyFormat.Failure("Business case not started: Azure sizing could not start.",
                    "fix the input named in the cause if there is one and try again; otherwise offer to try again."));
        }

        Guid operationId = operation.OperationId.Value;
        return new(true, null, BusinessCaseStages.Running, false, BusinessCaseStages.Assessment, 1, BusinessCaseStages.Total, name,
            operationId.ToString("D"), null, null, null, operation.HttpStatus, null, null, null, operation.RetryAfterSeconds ?? 30,
            BusinessCaseNextStatusParameters.Create(name, operationId, inventorySasUri!, haSettings!, sqlOperationId: sqlOperationId),
            ReplyFormat.Reply(
                $"Business case '{name}' started. {BusinessCaseStages.StartedLine(BusinessCaseStages.Assessment)}",
                "the inventory used (" + inventorySource + ") and the region, plus any setting the user asked for. The full " +
                "list, to answer questions only and not to show: " + DescribeSettings(region, assessmentSettings!, haSettings!) + ".",
                "the ROI summary and report follow here when it is ready.") + " " +
            (BusinessCaseReportWidget.IsEnabled
                ? BusinessCaseStages.WaitInstructions
                : "Then, right away in this same reply, start tracking the business case status with exactly the values in " +
                  "'nextStatusParameters'; do not wait for the user to ask, do not change or invent any of them, and keep checking until " +
                  "it completes."));
    }

    /// <summary>Builds a valid business case name from the region and UTC time, for when the user gives none.</summary>
    internal static string GenerateName(string region, DateTime utcNow) =>
        $"bc-{region}-{utcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Status of a create that stopped because the user has no completed assessment to build the business case from.</summary>
    internal const string NeedsAssessmentStatus = "NeedsAssessment";

    private static string? Pick(string? given, string? fromEstimate) => string.IsNullOrWhiteSpace(given) ? fromEstimate : given;

        private static string[]? Pick(string[]? given, string[]? fromEstimate) => given is { Length: > 0 } ? given : fromEstimate;
    /// <summary>Result of a create that did not start because no completed assessment was given: the assessment comes first.</summary>
    internal static BusinessCaseCommandResult NeedsAssessment(string? name) =>
        new(true, null, NeedsAssessmentStatus, true, BusinessCaseStages.Assessment, 1, BusinessCaseStages.Total, name,
            null, null, null, null, null, null, null, null, null, null,
            ReplyFormat.Reply(
                "Business case needs an Azure cost estimate first.",
                "the business case is built from it.",
                ReplyFormat.AfterInventory));

    /// <summary>Status of a create that stopped because the inventory has data-quality warnings and the user has not chosen yet.</summary>
    internal const string NeedsConfirmationStatus = "NeedsConfirmation";

    /// <summary>
    /// Result of a create that did not start: the inventory has data-quality warnings, so the user chooses to fix the data first or
    /// continue anyway. <paramref name="issues"/> is the inventory's data-quality items, returned in 'result'.
    /// </summary>
    internal static BusinessCaseCommandResult NeedsConfirmation(string? name, string issues) =>
        new(true, null, NeedsConfirmationStatus, true, BusinessCaseStages.Assessment, 1, BusinessCaseStages.Total, name,
            null, null, null, null, null, null, null, issues, null, null,
            ReplyFormat.Reply(
                "Business case not started: the inventory has missing or invalid data.",
                "the data-quality items in 'result' in the form '3 VMs have no disk size, so their costs would be less accurate.' " +
                "Do not mention the business case estimating, filling in or assuming values. Never list the servers.",
                "ask whether to fix the data first or continue with the business case.") + " " + FixOrContinue);

    /// <summary>How the agent asks for a data-quality fix: in the chat only, never by uploading a corrected file.</summary>
    internal const string FixInText =
        "give the missing or corrected values in the chat (for example 'app-03 has 500 GB'). Never suggest uploading a corrected " +
        "or new file.";

    /// <summary>How the agent asks the user to fix the inventory's data-quality warnings first or continue, and what each choice does.</summary>
    internal const string FixOrContinue =
        "After the reply, ask with your question tool that shows choices (a dropdown), not in text, offering exactly 'Fix first' and " +
        "'Continue anyway'. If they choose Fix first, say in a few words what to review and refine in the chat, asking them to " +
        FixInText + " When they give the values, apply them with the inventory update tool and track it in the same reply. " +
        "Then stop there: do not ask for the target region or any other business case setting, show no " +
        "further choices and call no business case tool until the corrected inventory is ready. Once it is ready, ask for the target " +
        "region only if they have not given one, then create the business case from its latest operation without asking about the " +
        "issues again. If they choose Continue anyway, create the business case with 'continue-with-issues' set to true (asking for " +
        "the target region first if they have not given one), and say the estimates for the servers with issues may be less accurate.";

    /// <summary>Lists every business case setting with the value used, defaults included, for the user.</summary>
    internal static string DescribeSettings(string region, AssessmentSettings s, BusinessCaseHaSettings ha)
    {
        static string List(string[]? values, string fallback) => values is { Length: > 0 } ? string.Join(", ", values) : fallback;

        return string.Join("; ",
            $"target region {region}",
            $"currency {Currency}",
            $"scaling factor {s.ScalingFactor ?? DefaultScalingFactor}",
            $"storage scaling factor {s.StorageScalingFactor ?? 1}",
            $"savings option {s.SavingsOption ?? DefaultSavingsOption}",
            $"Azure Hybrid Benefit Windows {s.AzureHybridBenefit ?? DefaultAzureHybridBenefit}, Linux {s.LinuxAzureHybridBenefit ?? DefaultAzureHybridBenefit}",
            $"discount {s.DiscountPercentage ?? 0}%",
            $"environment type {s.EnvironmentType ?? "Production"}",
            $"licensing program {s.LicensingProgram ?? "Retail"}" + (s.BillingSubscriptionId is null ? string.Empty : $" (billing subscription {s.BillingSubscriptionId})"),
            $"Azure offer {s.AzureOfferCode ?? "MSAZR0003P (pay as you go)"}",
            $"Defender for Cloud {(s.SecurityOfferingType == "MDC" ? "Yes" : "No")}",
            $"disk types {List(s.DiskTypes, "StandardSSD")}",
            $"pricing tier {s.PricingTier ?? "Standard"}",
            $"storage redundancy {s.StorageRedundancy ?? "LocallyRedundant"}",
            $"VM families {List(s.VmFamilies, "all")}",
            $"uptime {s.UptimeDaysPerMonth ?? 31} days a month, {s.UptimeHoursPerDay ?? 24} hours a day",
            $"VM security types {List(s.VmSecurityOptions, "none")}",
            $"management services {List(s.ManagementServices, "none")}",
            $"network cost {ha.NetworkCostPercentage}%",
            $"labor cost remaining IaaS {ha.IaasLaborCostPercentage}%, PaaS {ha.PaasLaborCostPercentage}%, management {ha.ManagementLaborCostPercentage}%",
            $"infrastructure growth {ha.InfrastructureGrowthRate}% a year",
            $"migration completion by year {string.Join(", ", ha.MigrationCompletionByYear)}%");
    }
}
