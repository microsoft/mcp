// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Microsoft.Extensions.Logging;

namespace Azure.Mcp.Tools.AzureMigrate.Services;

/// <summary>
/// Runs machine and SQL assessments from a collector ZIP on the Assessment Service. Create is
/// PUT /businessCaseRestApi/{machineAssessmentsFromZip|sqlAssessmentsFromZip}/{assessmentName}, which returns 202 with the operation.
/// Status is GET /businessCaseRestApi/{resource}/operations/{operationId}?workspaceId=..., which returns the status and, once
/// succeeded, a fresh read-only SAS URL of the output JSON.
/// </summary>
public sealed class AssessmentService(ILogger<AssessmentService> logger) : IAssessmentService
{
    private readonly ILogger<AssessmentService> _logger = logger;

    /// <inheritdoc/>
    public Task<AssessmentOperation> GetOperationAsync(Guid operationId, string? workspaceId, string token, CancellationToken cancellationToken) =>
        GetAsync(AssessmentApi.MachineResource, operationId, workspaceId, token, cancellationToken);

    /// <inheritdoc/>
    public Task<AssessmentOperation> GetSqlOperationAsync(Guid operationId, string? workspaceId, string token, CancellationToken cancellationToken) =>
        GetAsync(AssessmentApi.SqlResource, operationId, workspaceId, token, cancellationToken);

    /// <inheritdoc/>
    public Task<AssessmentOperation> CreateAssessmentAsync(AssessmentRequest request, string token, CancellationToken cancellationToken) =>
        CreateAsync(AssessmentApi.MachineResource, request, token, cancellationToken);

    /// <inheritdoc/>
    public Task<AssessmentOperation> CreateSqlAssessmentAsync(AssessmentRequest request, string token, CancellationToken cancellationToken) =>
        CreateAsync(AssessmentApi.SqlResource, request, token, cancellationToken);

    private Task<AssessmentOperation> GetAsync(string resource, Guid operationId, string? workspaceId, string token, CancellationToken cancellationToken) =>
        AssessmentApi.SendAsync(
            _logger,
            HttpMethod.Get,
            AssessmentApi.OperationUrl(AssessmentApi.BaseUrl, operationId, AssessmentApi.ResolveWorkspaceId(workspaceId), resource),
            token,
            null,
            $"{resource} operation status",
            cancellationToken);

    private Task<AssessmentOperation> CreateAsync(string resource, AssessmentRequest request, string token, CancellationToken cancellationToken)
    {
        string body = DiscoveryServiceApi.WriteJson(w =>
        {
            w.WriteString("workspaceId", AssessmentApi.ResolveWorkspaceId(request.WorkspaceId));
            w.WriteString("inventorySasUri", request.InventorySasUri);
            w.WriteStartObject("settings");
            w.WriteString("azureLocation", request.TargetRegion);
            w.WriteString("currency", request.Currency);
            if (request.Settings is { } s)
            {
                WriteSettings(w, s, forSql: resource == AssessmentApi.SqlResource);
            }

            w.WriteEndObject();
        });

        return AssessmentApi.SendAsync(
            _logger, HttpMethod.Put, AssessmentApi.CreateUrl(AssessmentApi.BaseUrl, request.AssessmentName, resource), token, body,
            $"{resource} create", cancellationToken);
    }

    /// <summary>
    /// Writes only the optional settings the user supplied; anything left out uses the assessment's default.
    /// For SQL, VM-only settings are left out because the SQL API rejects them as unknown fields (400 MalformedRequestBody).
    /// </summary>
    internal static void WriteSettings(System.Text.Json.Utf8JsonWriter w, AssessmentSettings s, bool forSql = false)
    {
        void Num(string name, double? v) { if (v is not null) { w.WriteNumber(name, v.Value); } }
        void Str(string name, string? v) { if (v is not null) { w.WriteString(name, v); } }
        void Arr(string name, string[]? v)
        {
            if (v is null) { return; }
            w.WriteStartArray(name);
            foreach (string item in v) { w.WriteStringValue(item); }
            w.WriteEndArray();
        }

        Num("scalingFactor", s.ScalingFactor);
        Num("discountPercentage", s.DiscountPercentage);
        Str("environmentType", s.EnvironmentType);
        if (s.LicensingProgram is not null || s.BillingSubscriptionId is not null)
        {
            w.WriteStartObject("billingSettings");
            Str("licensingProgram", s.LicensingProgram);
            Str("subscriptionId", s.BillingSubscriptionId);
            w.WriteEndObject();
        }

        if (s.SavingsOption is not null || s.AzureOfferCode is not null)
        {
            w.WriteStartObject("savingsSettings");
            Str("savingsOptions", s.SavingsOption);
            Str("azureOfferCode", s.AzureOfferCode);
            w.WriteEndObject();
        }

        Str("azureSecurityOfferingType", s.SecurityOfferingType);
        if (s.ManagementServices is not null)
        {
            w.WriteStartArray("azureManagementServices");
            foreach (string service in s.ManagementServices)
            {
                w.WriteStartObject();
                w.WriteString("serviceName", service);
                w.WriteEndObject();
            }

            w.WriteEndArray();
        }

        if (forSql)
        {
            // SQL Server licences follow the Windows Azure Hybrid Benefit.
            Str("sqlServerLicense", s.AzureHybridBenefit);
            return;
        }

        Num("storageScalingFactor", s.StorageScalingFactor);
        Arr("azureDiskTypes", s.DiskTypes);
        Str("azurePricingTier", s.PricingTier);
        Str("azureStorageRedundancy", s.StorageRedundancy);
        Str("azureHybridUseBenefit", s.AzureHybridBenefit);
        Str("linuxAzureHybridUseBenefit", s.LinuxAzureHybridBenefit);
        Arr("azureVmFamilies", s.VmFamilies);
        if (s.UptimeDaysPerMonth is not null || s.UptimeHoursPerDay is not null)
        {
            // The API requires both values when vmUptime is supplied; the missing one keeps its default.
            w.WriteStartObject("vmUptime");
            w.WriteNumber("daysPerMonth", s.UptimeDaysPerMonth ?? 31);
            w.WriteNumber("hoursPerDay", s.UptimeHoursPerDay ?? 24);
            w.WriteEndObject();
        }

        Arr("azureVmSecurityOptions", s.VmSecurityOptions);
    }
}
