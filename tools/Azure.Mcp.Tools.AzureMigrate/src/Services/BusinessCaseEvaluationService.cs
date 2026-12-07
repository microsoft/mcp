// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Microsoft.Extensions.Logging;
using Azure.Mcp.Tools.AzureMigrate.Models;

namespace Azure.Mcp.Tools.AzureMigrate.Services;

/// <summary>
/// Synchronous evaluations a business case runs after its assessment: the Business Case Service on-premises TCO and the HA evaluate.
/// Both take blob SAS links as input and answer with a SAS link to their result manifest. An identical request reuses the earlier
/// result, so repeating a call is safe.
/// </summary>
public interface IBusinessCaseEvaluationService
{
    /// <summary>POST /dataplane/onprem-tco on the Business Case Service.</summary>
    Task<EvaluationResult> GetOnPremTcoAsync(string token, string assessedMachinesUri, string inventoryUri, CancellationToken cancellationToken);

    /// <summary>POST /dataplane/ha/evaluate on the HA service, with the optional SQL assessment and the inventory.</summary>
    Task<EvaluationResult> EvaluateHaAsync(
        string token, HaEvaluateInputs inputs, BusinessCaseHaSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the HA evaluate result manifest (a read SAS URL, so no token is sent) and returns its business case per migration strategy.
    /// </summary>
    Task<HaSummaryResult> GetHaSummaryAsync(string haManifestUri, CancellationToken cancellationToken);

    /// <summary>POST /dataplane/onprem-tco with the machine assessment, the optional SQL assessment and the inventory.</summary>
    Task<EvaluationResult> GetAssessmentOnPremTcoAsync(
        string token, string assessedMachinesUri, string? sqlAssessmentsUri, string inventoryUri, CancellationToken cancellationToken);

    /// <summary>POST /dataplane/ha/evaluate with all four inputs and includeReports, so HA starts its report job.</summary>
    Task<EvaluationResult> EvaluateHaWithReportsAsync(
        string token, HaEvaluateInputs inputs, BusinessCaseHaSettings settings, CancellationToken cancellationToken);

    /// <summary>GET /dataplane/operations/{reportId} on the HA service. Each call returns fresh SAS links.</summary>
    Task<HaReportResult> GetHaReportAsync(string token, string reportId, CancellationToken cancellationToken);

    /// <summary>Downloads a small text file from a read SAS URL (no token is sent).</summary>
    Task<TextDownloadResult> DownloadTextAsync(string sasUri, CancellationToken cancellationToken);
}

/// <summary>
/// Input SAS links of an HA evaluate with reports. <see cref="SqlAssessmentsUri"/> is null when the SQL assessment was skipped.
/// </summary>
public sealed record HaEvaluateInputs(string AssessmentsUri, string? SqlAssessmentsUri, string OnPremTcoUri, string InventoryUri)
{
    /// <inheritdoc/>
    public override string ToString() => $"HaEvaluateInputs {{ Sql = {SqlAssessmentsUri is not null} }}";
}

/// <summary>
/// The HA report operation: { status, percentComplete, result.reports { reportUri, documentsUri, excelUri, businessCase } }.
/// <see cref="HttpStatus"/> is null on a network error or timeout. The links are read SAS URLs, so they are left out of
/// <see cref="ToString"/>.
/// </summary>
public sealed record HaReportResult(
    int? HttpStatus,
    string? Status,
    int? PercentComplete,
    string? ReportUri,
    string? DocumentsUri,
    string? ExcelUri,
    string? BusinessCaseStatus,
    string? BusinessCaseReason,
    string? ErrorCode,
    string? ErrorMessage)
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"HaReportResult {{ HttpStatus = {HttpStatus}, Status = {Status}, PercentComplete = {PercentComplete}, ErrorCode = {ErrorCode} }}";
}

/// <summary>A downloaded text file, or an error when it could not be read.</summary>
public sealed record TextDownloadResult(int? HttpStatus, string? Text, string? Error);

/// <summary>
/// The business case per migration strategy read from an HA evaluate manifest, as compact JSON in <see cref="Summary"/>.
/// <see cref="HttpStatus"/> is null on a network error or timeout; <see cref="Error"/> is set when there is no summary.
/// </summary>
public sealed record HaSummaryResult(int? HttpStatus, string? Summary, string? Error);

/// <summary>
/// Response of a synchronous evaluation: { id, status, result: { manifestUri } } or { error: { code, message } }.
/// <see cref="HttpStatus"/> is null on a network error or timeout. <see cref="ManifestUri"/> is a read SAS URL, so it is left out of
/// <see cref="ToString"/>.
/// </summary>
public sealed record EvaluationResult(
    int? HttpStatus,
    string? Status,
    string? ManifestUri,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds)
{
    /// <summary>The HA report job id from 'reports.id', set only when the evaluation was asked to include reports.</summary>
    public string? ReportId { get; init; }

    /// <summary>The HA report job status from 'reports.status'.</summary>
    public string? ReportStatus { get; init; }

    /// <summary>The error message from 'reports.error.message' when the report job could not start.</summary>
    public string? ReportError { get; init; }

    /// <inheritdoc/>
    public override string ToString() =>
        $"EvaluationResult {{ HttpStatus = {HttpStatus}, Status = {Status}, ErrorCode = {ErrorCode}, ErrorMessage = {ErrorMessage} }}";
}

/// <summary>
/// Calls the Business Case Service and HA service data planes with the caller's bearer token, forwarded unchanged. Neither the token
/// nor any SAS query string is logged.
/// </summary>
public sealed class BusinessCaseEvaluationService(ILogger<BusinessCaseEvaluationService> logger) : IBusinessCaseEvaluationService
{
    internal const string BcsBaseUrlSettingName = "AZUREMIGRATE_BCS_SERVICE_URL";
    internal const string HaBaseUrlSettingName = "AZUREMIGRATE_HA_SERVICE_URL";

    // Private stamps; override with the settings above.
    private const string DefaultBcsBaseUrl = "https://bcs-pvt-stamp04.ecy.prod.migration.windowsazure.com";
    private const string DefaultHaBaseUrl = "https://ha-pvt-aksstamp10.ecy.prod.migration.windowsazure.com";

    internal const string HaApiVersion = "2026-11-15-preview";

    // The report preview is returned inline in the tool result, so keep it small.
    internal const int MaxTextBytes = 800 * 1024;

    // Both evaluations run inside one status call, which must finish within the client's tool call limit.
    private static readonly HttpClient s_http = new() { Timeout = TimeSpan.FromSeconds(45) };

    private readonly ILogger<BusinessCaseEvaluationService> _logger = logger;

    internal static string BcsBaseUrl => ReadBaseUrl(BcsBaseUrlSettingName, DefaultBcsBaseUrl);

    internal static string HaBaseUrl => ReadBaseUrl(HaBaseUrlSettingName, DefaultHaBaseUrl);

    /// <inheritdoc/>
    public Task<EvaluationResult> GetOnPremTcoAsync(string token, string assessedMachinesUri, string inventoryUri, CancellationToken cancellationToken) =>
        SendAsync($"{BcsBaseUrl}/dataplane/onprem-tco", token, BuildOnPremTcoBody(assessedMachinesUri, inventoryUri), "BCS on-premises TCO",
            cancellationToken);

    /// <inheritdoc/>
    public Task<EvaluationResult> EvaluateHaAsync(
        string token, HaEvaluateInputs inputs, BusinessCaseHaSettings settings, CancellationToken cancellationToken) =>
        SendAsync($"{HaBaseUrl}/dataplane/ha/evaluate", token, BuildHaEvaluateBody(inputs, settings), "HA evaluate",
            cancellationToken);

    /// <inheritdoc/>
    public Task<EvaluationResult> GetAssessmentOnPremTcoAsync(
        string token, string assessedMachinesUri, string? sqlAssessmentsUri, string inventoryUri, CancellationToken cancellationToken) =>
        SendAsync($"{BcsBaseUrl}/dataplane/onprem-tco", token, BuildOnPremTcoBody(assessedMachinesUri, inventoryUri, sqlAssessmentsUri),
            "BCS on-premises TCO", cancellationToken);

    /// <inheritdoc/>
    public Task<EvaluationResult> EvaluateHaWithReportsAsync(
        string token, HaEvaluateInputs inputs, BusinessCaseHaSettings settings, CancellationToken cancellationToken) =>
        SendAsync($"{HaBaseUrl}/dataplane/ha/evaluate", token, BuildHaEvaluateWithReportsBody(inputs, settings), "HA evaluate with reports",
            cancellationToken);

    /// <inheritdoc/>
    public async Task<HaReportResult> GetHaReportAsync(string token, string reportId, CancellationToken cancellationToken)
    {
        string url = $"{HaBaseUrl}/dataplane/operations/{Uri.EscapeDataString(reportId)}?api-version={HaApiVersion}";
        string clientRequestId = Guid.NewGuid().ToString();
        try
        {
            using HttpRequestMessage req = new(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.Add("x-ms-client-request-id", clientRequestId);
            using HttpResponseMessage resp = await s_http.SendAsync(req, cancellationToken);
            int status = (int)resp.StatusCode;
            string text = await resp.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogInformation("AzureMigrate assessment: HA report {ReportId} returned {Status} (request {RequestId}).", reportId, status, clientRequestId);
            return ParseHaReport(status, text);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("AzureMigrate assessment: HA report {ReportId} failed: {Error} (request {RequestId}).", reportId, ex.Message, clientRequestId);
            return new(null, null, null, null, null, null, null, null, ex.GetType().Name, $"Reading the HA report failed: {ex.Message}");
        }
    }

    /// <inheritdoc/>
    public async Task<TextDownloadResult> DownloadTextAsync(string sasUri, CancellationToken cancellationToken)
    {
        string location = new Uri(sasUri).GetLeftPart(UriPartial.Path);
        try
        {
            using HttpResponseMessage resp = await s_http.GetAsync(sasUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            int status = (int)resp.StatusCode;
            _logger.LogInformation("AzureMigrate assessment: download {Location} returned {Status}.", location, status);
            if (!resp.IsSuccessStatusCode)
            {
                return new(status, null, $"Reading the report failed (HTTP {status}).");
            }

            if (resp.Content.Headers.ContentLength is > MaxTextBytes)
            {
                return new(status, null, "The report is too large to preview.");
            }

            byte[] bytes = await resp.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length > MaxTextBytes)
            {
                return new(status, null, "The report is too large to preview.");
            }

            if (bytes.Length >= 2 && bytes[0] == (byte)'P' && bytes[1] == (byte)'K')
            {
                return new(status, null, "The report is a ZIP file, not Markdown.");
            }

            return new(status, Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'), null);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("AzureMigrate assessment: download {Location} failed: {Error}.", location, ex.Message);
            return new(null, null, $"Reading the report failed: {ex.Message}");
        }
    }

    internal static HaReportResult ParseHaReport(int status, string? body)
    {
        string? errorCode = DiscoveryServiceApi.ReadValue(body, "error", "code");
        string? errorMessage = DiscoveryServiceApi.ReadValue(body, "error", "message");
        if (status is not (>= 200 and < 300) && errorCode is null && errorMessage is null && !string.IsNullOrWhiteSpace(body))
        {
            errorMessage = body.Length > 1000 ? body[..1000] : body;
        }

        int? percent = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(body))
            {
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("percentComplete", out JsonElement p) && p.ValueKind == JsonValueKind.Number)
                {
                    percent = (int)Math.Round(p.GetDouble());
                }
            }
        }
        catch (JsonException)
        {
        }

        return new(
            status,
            DiscoveryServiceApi.ReadValue(body, "status"),
            percent,
            DiscoveryServiceApi.ReadValue(body, "result", "reports", "reportUri"),
            DiscoveryServiceApi.ReadValue(body, "result", "reports", "documentsUri"),
            DiscoveryServiceApi.ReadValue(body, "result", "reports", "excelUri"),
            DiscoveryServiceApi.ReadValue(body, "result", "reports", "businessCase", "status"),
            DiscoveryServiceApi.ReadValue(body, "result", "reports", "businessCase", "reason"),
            errorCode,
            errorMessage);
    }

    /// <inheritdoc/>
    public async Task<HaSummaryResult> GetHaSummaryAsync(string haManifestUri, CancellationToken cancellationToken)
    {
        string location = new Uri(haManifestUri).GetLeftPart(UriPartial.Path);
        try
        {
            using HttpResponseMessage resp = await s_http.GetAsync(haManifestUri, cancellationToken);
            int status = (int)resp.StatusCode;
            _logger.LogInformation("AzureMigrate business case: HA manifest {Location} returned {Status}.", location, status);
            if (!resp.IsSuccessStatusCode)
            {
                return new(status, null, $"Reading the HA evaluation result failed (HTTP {status}).");
            }

            string text = await resp.Content.ReadAsStringAsync(cancellationToken);
            string? summary = BuildHaSummary(text);
            return new(status, summary, summary is null ? "The HA evaluation result has no business case summary." : null);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("AzureMigrate business case: HA manifest {Location} failed: {Error}.", location, ex.Message);
            return new(null, null, $"Reading the HA evaluation result failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Returns a markdown ROI report for the strategy with the highest annual savings in an HA summary from
    /// <see cref="BuildHaSummary"/>, or null when no strategy has figures.
    /// </summary>
    internal static string? BuildHaReport(string summaryJson)
    {
        using JsonDocument doc = JsonDocument.Parse(summaryJson);
        JsonElement root = doc.RootElement;
        string currency = root.TryGetProperty("currency", out JsonElement c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "USD";
        JsonElement? best = null;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("strategies", out JsonElement strategies) || strategies.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement s in strategies.EnumerateArray().Where(s => s.ValueKind == JsonValueKind.Object))
        {
            if (Number(s, "annualSavings") is double v && (best is null || v > Number(best.Value, "annualSavings")))
            {
                best = s;
            }
        }

        if (best is not JsonElement b)
        {
            return null;
        }

        string Money(double? v) => v is null ? "n/a"
            : (v < 0 ? "-" : string.Empty) + (currency == "USD" ? "$" : currency + " ") + Math.Abs(v.Value).ToString("N0", CultureInfo.InvariantCulture);
        string name = Regex.Replace(b.GetProperty("strategy").GetString() ?? string.Empty, "(?<=[a-z])[A-Z]", m => " " + m.Value.ToLowerInvariant());
        double? payback = Number(b, "paybackMonths") ?? (Number(b, "paybackPeriodYears") is double y ? y * 12 : null);
        StringBuilder md = new();
        md.Append("# ROI business case: ").AppendLine(name).AppendLine();
        md.AppendLine("| Measure | Value |").AppendLine("|---|---|");
        md.Append("| Annual savings | **").Append(Money(Number(b, "annualSavings"))).AppendLine("** |");
        if (Number(b, "roiPercent") is double roi)
        {
            md.Append("| Return on investment | ").Append(roi.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine("% |");
        }

        if (Number(b, "npv") is double npv)
        {
            md.Append("| Net present value | ").Append(Money(npv)).AppendLine(" |");
        }

        md.Append("| Payback | ").Append(payback is double p ? $"{p.ToString("0", CultureInfo.InvariantCulture)} months" : "No payback").AppendLine(" |");
        md.Append("| Azure cost per year | ").Append(Money(Number(b, "azureAnnualCost") ?? Number(b, "azureTotalCost"))).AppendLine(" |");
        md.Append("| On-premises cost per year | ").Append(Money(Number(b, "onPremisesAnnualCost") ?? Number(b, "onPremisesTotalCost"))).AppendLine(" |");
        if (b.TryGetProperty("yearOnYear", out JsonElement years) && years.ValueKind == JsonValueKind.Array && years.GetArrayLength() > 0)
        {
            md.AppendLine().AppendLine("## Year on year").AppendLine();
            md.AppendLine("| Year | On-premises | With Azure | Savings |").AppendLine("|---|---|---|---|");
            foreach (JsonElement yr in years.EnumerateArray())
            {
                string label = yr.TryGetProperty("year", out JsonElement l) ? (l.ValueKind == JsonValueKind.Number ? $"Year {l.GetRawText()}" : l.GetString() ?? string.Empty) : string.Empty;
                md.Append("| ").Append(label).Append(" | ").Append(Money(Number(yr, "onPremisesCost")))
                    .Append(" | ").Append(Money(Number(yr, "futureCost") ?? Number(yr, "azureCost")))
                    .Append(" | ").Append(Money(Number(yr, "savings"))).AppendLine(" |");
            }
        }

        return md.ToString();

        static double? Number(JsonElement e, string name) =>
            e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    }

    /// <summary>
    /// Returns { currency, strategies: [ { strategy, status, annualSavings, roiPercent, npv, paybackMonths, azureAnnualCost,
    /// onPremisesAnnualCost, yearOnYear } from the full-cost estimate, else { strategy, status, annualSavings, paybackPeriodYears,
    /// azureTotalCost, onPremisesTotalCost, yearOnYear } from the business case, or { strategy, unavailableReason } ] } from 'summary'
    /// of an HA evaluate manifest, or null when it has none.
    /// </summary>
    internal static string? BuildHaSummary(string manifestJson)
    {
        JsonElement summary;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(manifestJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("summary", out JsonElement s)
                || !s.TryGetProperty("strategies", out JsonElement strategies)
                || strategies.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            summary = s.Clone();
        }
        catch (JsonException)
        {
            return null;
        }

        return DiscoveryServiceApi.WriteJson(w =>
        {
            if (summary.TryGetProperty("currency", out JsonElement currency) && currency.ValueKind == JsonValueKind.String)
            {
                w.WriteString("currency", currency.GetString());
            }

            w.WriteStartArray("strategies");
            foreach (JsonProperty strategy in summary.GetProperty("strategies").EnumerateObject())
            {
                w.WriteStartObject();
                w.WriteString("strategy", strategy.Name);
                if (strategy.Value.ValueKind == JsonValueKind.Object
                    && strategy.Value.TryGetProperty("fullCost", out JsonElement fc) && fc.ValueKind == JsonValueKind.Object
                    && fc.TryGetProperty("savingsAnnual", out JsonElement savings) && savings.ValueKind == JsonValueKind.Number)
                {
                    WriteString(w, "status", fc, "status");
                    WriteRounded(w, "annualSavings", fc, "savingsAnnual");
                    WriteRounded(w, "roiPercent", fc, "finance", "roi");
                    WriteRounded(w, "npv", fc, "finance", "npv");
                    WriteRounded(w, "paybackMonths", fc, "finance", "paybackMonths");
                    WriteRounded(w, "azureAnnualCost", fc, "azureAnnual");
                    WriteRounded(w, "onPremisesAnnualCost", fc, "currentOnPremAnnual");
                    if (fc.TryGetProperty("finance", out JsonElement finance) && finance.ValueKind == JsonValueKind.Object
                        && finance.TryGetProperty("yearly", out JsonElement yearly) && yearly.ValueKind == JsonValueKind.Array)
                    {
                        w.WriteStartArray("yearOnYear");
                        foreach (JsonElement year in yearly.EnumerateArray().Where(y => y.ValueKind == JsonValueKind.Object))
                        {
                            w.WriteStartObject();
                            WriteRounded(w, "year", year, "year");
                            WriteRounded(w, "onPremisesCost", year, "current");
                            WriteRounded(w, "futureCost", year, "future");
                            WriteRounded(w, "savings", year, "savings");
                            w.WriteEndObject();
                        }

                        w.WriteEndArray();
                    }
                }
                else if (strategy.Value.ValueKind == JsonValueKind.Object
                    && strategy.Value.TryGetProperty("businessCase", out JsonElement bc) && bc.ValueKind == JsonValueKind.Object)
                {
                    WriteString(w, "status", bc, "status");
                    WriteRounded(w, "annualSavings", bc, "annualSavings");
                    WriteRounded(w, "paybackPeriodYears", bc, "paybackPeriod");
                    WriteRounded(w, "azureTotalCost", bc, "totalAzureCost", "total");
                    WriteRounded(w, "onPremisesTotalCost", bc, "totalOnPremCost", "total");
                    if (bc.TryGetProperty("yearOnYear", out JsonElement years) && years.ValueKind == JsonValueKind.Array)
                    {
                        w.WriteStartArray("yearOnYear");
                        foreach (JsonElement year in years.EnumerateArray().Where(y => y.ValueKind == JsonValueKind.Object))
                        {
                            w.WriteStartObject();
                            WriteString(w, "year", year, "year");
                            WriteRounded(w, "onPremisesCost", year, "onPremisesCost");
                            WriteRounded(w, "azureCost", year, "azureCost");
                            WriteRounded(w, "savings", year, "savings");
                            w.WriteEndObject();
                        }

                        w.WriteEndArray();
                    }
                }
                else
                {
                    string? reason = strategy.Value.ValueKind == JsonValueKind.Object
                        && strategy.Value.TryGetProperty("businessCaseUnavailableReason", out JsonElement r) && r.ValueKind == JsonValueKind.String
                        ? r.GetString()
                        : null;
                    w.WriteString("unavailableReason", reason ?? "No business case was computed for this strategy.");
                }

                w.WriteEndObject();
            }

            w.WriteEndArray();
        });
    }

    private static void WriteString(Utf8JsonWriter w, string name, JsonElement source, string property)
    {
        if (source.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            w.WriteString(name, value.GetString());
        }
    }

    private static void WriteRounded(Utf8JsonWriter w, string name, JsonElement source, params string[] path)
    {
        JsonElement value = source;
        foreach (string property in path)
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(property, out value))
            {
                return;
            }
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            w.WriteNumber(name, Math.Round(value.GetDouble(), 2));
        }
    }

    internal static string BuildOnPremTcoBody(string assessedMachinesUri, string inventoryUri, string? sqlAssessmentsUri = null) =>
        DiscoveryServiceApi.WriteJson(w =>
        {
            w.WriteStartObject("inputs");
            w.WriteStartObject("assessedMachines");
            w.WriteString("uri", assessedMachinesUri);
            w.WriteEndObject();
            w.WriteStartObject("inventory");
            w.WriteString("uri", inventoryUri);
            w.WriteEndObject();
            if (sqlAssessmentsUri is not null)
            {
                w.WriteStartObject("sqlAssessments");
                w.WriteString("uri", sqlAssessmentsUri);
                w.WriteEndObject();
            }

            w.WriteEndObject();
        });

    internal static string BuildHaEvaluateWithReportsBody(HaEvaluateInputs inputs, BusinessCaseHaSettings settings) =>
        BuildHaEvaluateBody(inputs, settings, includeReports: true);

    private static void WriteUri(Utf8JsonWriter w, string name, string uri)
    {
        w.WriteStartObject(name);
        w.WriteString("uri", uri);
        w.WriteEndObject();
    }

    internal static string BuildHaEvaluateBody(HaEvaluateInputs inputs, BusinessCaseHaSettings settings, bool includeReports = false) =>
        DiscoveryServiceApi.WriteJson(w =>
        {
            w.WriteStartObject("inputs");
            WriteUri(w, "assessments", inputs.AssessmentsUri);
            if (inputs.SqlAssessmentsUri is not null)
            {
                WriteUri(w, "sqlAssessments", inputs.SqlAssessmentsUri);
            }

            WriteUri(w, "onPremTco", inputs.OnPremTcoUri);
            WriteUri(w, "inventory", inputs.InventoryUri);
            w.WriteEndObject();
            w.WriteString("currency", "USD");
            WriteHaSettings(w, settings);
            if (includeReports)
            {
                w.WriteStartObject("options");
                w.WriteBoolean("includeReports", true);
                w.WriteEndObject();
            }
        });

    private static void WriteHaSettings(Utf8JsonWriter w, BusinessCaseHaSettings settings)
    {
        w.WriteStartObject("settings");
        w.WriteNumber("networkCostPercentage", settings.NetworkCostPercentage);
        w.WriteNumber("iaasLaborCostPercentage", settings.IaasLaborCostPercentage);
        w.WriteNumber("paasLaborCostPercentage", settings.PaasLaborCostPercentage);
        w.WriteNumber("managementLaborCostPercentage", settings.ManagementLaborCostPercentage);
        w.WriteNumber("infrastructureGrowthRate", settings.InfrastructureGrowthRate);
        w.WriteStartObject("perYearMigrationCompletionPercentage");
        for (int year = 0; year < settings.MigrationCompletionByYear.Count; year++)
        {
            w.WriteNumber($"Year{year}", settings.MigrationCompletionByYear[year]);
        }

        w.WriteEndObject();
        w.WriteStartObject("azureHybridBenefit");
        w.WriteString("windows", settings.WindowsHybridBenefit);
        w.WriteString("linux", settings.LinuxHybridBenefit);
        w.WriteString("sql", settings.WindowsHybridBenefit);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    internal static EvaluationResult Parse(int status, string? body, int? retryAfter)
    {
        string? errorCode = DiscoveryServiceApi.ReadValue(body, "error", "code");
        string? errorMessage = DiscoveryServiceApi.ReadValue(body, "error", "message");
        if (status is not (>= 200 and < 300) && errorCode is null && errorMessage is null && !string.IsNullOrWhiteSpace(body))
        {
            errorMessage = body.Length > 1000 ? body[..1000] : body;
        }

        return new(
            status,
            DiscoveryServiceApi.ReadValue(body, "status"),
            DiscoveryServiceApi.ReadValue(body, "result", "manifestUri"),
            errorCode,
            errorMessage,
            retryAfter)
        {
            ReportId = DiscoveryServiceApi.ReadValue(body, "reports", "id"),
            ReportStatus = DiscoveryServiceApi.ReadValue(body, "reports", "status"),
            ReportError = DiscoveryServiceApi.ReadValue(body, "reports", "error", "message"),
        };
    }

    private static string ReadBaseUrl(string settingName, string defaultUrl) =>
        (Environment.GetEnvironmentVariable(settingName) is { Length: > 0 } s ? s.Trim() : defaultUrl).TrimEnd('/');

    private async Task<EvaluationResult> SendAsync(string url, string token, string body, string step, CancellationToken cancellationToken)
    {
        string clientRequestId = Guid.NewGuid().ToString();
        try
        {
            using HttpRequestMessage req = new(HttpMethod.Post, url) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.Add("x-ms-client-request-id", clientRequestId);

            using HttpResponseMessage resp = await s_http.SendAsync(req, cancellationToken);
            int status = (int)resp.StatusCode;
            string text = await resp.Content.ReadAsStringAsync(cancellationToken);
            int? retryAfter = resp.Headers.RetryAfter?.Delta is { } delta ? (int)delta.TotalSeconds : null;
            _logger.LogInformation("AzureMigrate business case: {Step} {Url} returned {Status} (request {RequestId}).", step, url, status, clientRequestId);
            return Parse(status, text, retryAfter);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning("AzureMigrate business case: {Step} {Url} failed: {Error} (request {RequestId}).", step, url, ex.Message, clientRequestId);
            return new(null, null, null, ex.GetType().Name, $"{step} failed: {ex.Message}", null);
        }
    }
}
