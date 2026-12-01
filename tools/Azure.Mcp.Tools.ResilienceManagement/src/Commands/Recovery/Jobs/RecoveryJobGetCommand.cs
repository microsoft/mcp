// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Azure.Mcp.Tools.ResilienceManagement.Options.Recovery.Jobs;
using Azure.Mcp.Tools.ResilienceManagement.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.ResilienceManagement.Commands.Recovery.Jobs;

[CommandMetadata(
    Id = "c7e1b4a9-2d63-4f08-8b95-1a6c3f0d7e42",
    Name = "get",
    Title = "Get or List Resilience Recovery Jobs",
    Description = """
        Gets the recovery jobs of a resilience recoveryplan. Provide a recovery job name to get the full
        details of that job. Omit the name to list all recovery jobs of the recoveryplan, returning only their
        id and name.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class RecoveryJobGetCommand(ILogger<RecoveryJobGetCommand> logger, IResilienceManagementService resilienceManagementService)
    : AuthenticatedCommand<RecoveryJobGetOptions, RecoveryJobGetCommand.RecoveryJobGetCommandResult>
{
    private readonly ILogger<RecoveryJobGetCommand> _logger = logger;
    private readonly IResilienceManagementService _resilienceManagementService = resilienceManagementService;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, RecoveryJobGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            RecoveryJobGetCommandResult result;
            if (string.IsNullOrEmpty(options.Name))
            {
                var recoveryJobs = await _resilienceManagementService.ListRecoveryJobsAsync(
                    options.ServiceGroup,
                    options.RecoveryPlan,
                    options.Tenant,
                    cancellationToken);
                result = new RecoveryJobGetCommandResult(RecoveryJobs: recoveryJobs.ToList());
            }
            else
            {
                var recoveryJob = await _resilienceManagementService.GetRecoveryJobAsync(
                    options.ServiceGroup,
                    options.RecoveryPlan,
                    options.Name,
                    options.Tenant,
                    cancellationToken);
                result = new RecoveryJobGetCommandResult(RecoveryJob: recoveryJob);
            }

            context.Response.Results = ResponseResult.Create(
                result,
                ResilienceManagementJsonContext.Default.RecoveryJobGetCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error getting recovery job(s). ServiceGroup: {ServiceGroup}, RecoveryPlan: {RecoveryPlan}, Name: {Name}.",
                options.ServiceGroup, options.RecoveryPlan, options.Name);
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        KeyNotFoundException => "Recovery job not found. Verify the recovery job name, recoveryplan, service group, and that you have access.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            $"Authorization failed getting the recovery job. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            "Recovery job not found. Verify the recovery job, recoveryplan, and service group exist and you have access.",
        RequestFailedException reqEx => reqEx.Message,
        _ => base.GetErrorMessage(ex)
    };

    public sealed record RecoveryJobGetCommandResult(List<ResourceSummary>? RecoveryJobs = null, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement RecoveryJob = default);
}
