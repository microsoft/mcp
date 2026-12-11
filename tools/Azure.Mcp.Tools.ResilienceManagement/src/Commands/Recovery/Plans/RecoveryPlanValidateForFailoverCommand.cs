// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Azure.Mcp.Tools.ResilienceManagement.Options.Recovery.Plans;
using Azure.Mcp.Tools.ResilienceManagement.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Plans;

[CommandMetadata(
    Id = "96622339-b89f-4764-b15f-793bd52d11bf",
    Name = "validateforfailover",
    Title = "Validate Resilience Recoveryplan for Failover",
    Description = "Validates a resilience recoveryplan for failover using customer-provided source locations, selected recovery-resource IDs, or both. If the customer provides neither selector, ask which source locations or recovery-resource IDs to validate; never infer them from prior context or resource metadata. Use this tool to check failover qualification or readiness, identify blocking reasons per recovery resource, or supply user consent. This validation-only operation does not execute failover or update recovery resources.",
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class RecoveryPlanValidateForFailoverCommand(
    ILogger<RecoveryPlanValidateForFailoverCommand> logger,
    IResilienceManagementService resilienceManagementService)
    : AuthenticatedCommand<RecoveryPlanValidateForFailoverOptions, RecoveryPlanValidateForFailoverResult>
{
    private readonly ILogger<RecoveryPlanValidateForFailoverCommand> _logger = logger;
    private readonly IResilienceManagementService _resilienceManagementService = resilienceManagementService;

    public override void ValidateOptions(RecoveryPlanValidateForFailoverOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        RecoveryPlanValidation.ValidateServiceGroup(options.ServiceGroup, validationResult);
        RecoveryPlanValidation.ValidateName(options.RecoveryPlan, validationResult);

        bool hasSourceLocations = options.SourceLocations is { Length: > 0 };
        bool hasSelectedResourceIds = options.SelectedResourceIds is { Length: > 0 };
        if (!hasSourceLocations && !hasSelectedResourceIds)
        {
            const string message = "Provide at least one --source-locations or --selected-resource-ids value.";
            validationResult.AddError(message, message);
        }

        if (hasSourceLocations && options.SourceLocations!.Any(string.IsNullOrWhiteSpace))
        {
            const string message = "Each --source-locations value must be a non-empty Azure location.";
            validationResult.AddError(message, message);
        }

        if (options.UserConsent is not null &&
            !string.Equals(options.UserConsent, "Unspecified", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(options.UserConsent, "Allowed", StringComparison.OrdinalIgnoreCase))
        {
            const string message = "--user-consent must be Unspecified or Allowed when specified.";
            validationResult.AddError(message, message);
        }

        RecoveryPlanValidation.ValidateSelectedResourceIds(
            options.SelectedResourceIds,
            options.ServiceGroup,
            options.RecoveryPlan,
            validationResult);
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, RecoveryPlanValidateForFailoverOptions options, CancellationToken cancellationToken)
    {
        try
        {
            RecoveryPlanValidateForFailoverResult result = await _resilienceManagementService.ValidateRecoveryPlanForFailoverAsync(
                options.ServiceGroup,
                options.RecoveryPlan,
                options.SourceLocations ?? [],
                options.SelectedResourceIds,
                options.UserConsent,
                options.Tenant,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(
                result,
                ResilienceManagementJsonContext.Default.RecoveryPlanValidateForFailoverResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error validating recoveryplan for failover. ServiceGroup: {ServiceGroup}, RecoveryPlan: {RecoveryPlan}.",
                options.ServiceGroup, options.RecoveryPlan);
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        TimeoutException =>
            "The recoveryplan failover validation timed out before it completed. Retry the operation.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            "Authorization failed validating the recoveryplan for failover. Verify you have access to the recoveryplan and service group.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            "Recoveryplan not found. Verify the recoveryplan and service group exist and you have access.",
        RequestFailedException =>
            "The failover validation request failed. Verify the recoveryplan, source locations, selected resources, and request parameters, then try again.",
        _ => base.GetErrorMessage(ex)
    };

    protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
    {
        TimeoutException => HttpStatusCode.GatewayTimeout,
        _ => base.GetStatusCode(ex)
    };
}
