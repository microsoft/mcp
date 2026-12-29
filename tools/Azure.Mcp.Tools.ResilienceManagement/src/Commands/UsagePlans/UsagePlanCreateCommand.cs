// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.ResilienceManagement.Commands;
using Azure.Mcp.Tools.ResilienceManagement.Models;
using Azure.Mcp.Tools.ResilienceManagement.Options.UsagePlans;
using Azure.Mcp.Tools.ResilienceManagement.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.ResilienceManagement.Commands.UsagePlans;

[CommandMetadata(
    Id = "c4f1a8d2-6e93-4b07-95a8-1f2c7d0b3e64",
    Name = "create",
    Title = "Create or Update Resilience Usage Plan",
    Description = """
        Creates or updates a resilience usage plan in the specified resource group with the given plan type,
        waits up to 10 minutes for provisioning to complete, and returns the completed usage plan information
        including id, name, resource type, location, tags, plan type, and provisioning state.
        If the usage plan already exists, its properties are updated.
        This tool can also be used to set up a new usage plan.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = true,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class UsagePlanCreateCommand(ILogger<UsagePlanCreateCommand> logger, IResilienceManagementService resilienceManagementService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<UsagePlanCreateOptions, UsagePlanCreateCommand.UsagePlanCreateCommandResult>(subscriptionResolver)
{
    private readonly ILogger<UsagePlanCreateCommand> _logger = logger;
    private readonly IResilienceManagementService _resilienceManagementService = resilienceManagementService;

    public override void ValidateOptions(UsagePlanCreateOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        UsagePlanResourceNameValidator.Validate(options.UsagePlan, "usage plan", validationResult);

        try
        {
            _ = ParseTags(options.Tags);
        }
        catch (ArgumentException ex)
        {
            validationResult.AddError(ex.Message, "Invalid usage plan options.");
        }
    }

    internal static IReadOnlyDictionary<string, string>? ParseTags(string? tags)
    {
        if (tags is null)
        {
            return null;
        }
        try
        {
            using JsonDocument document = JsonDocument.Parse(tags);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("--tags must be a JSON object of string values.");
            }
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty tag in document.RootElement.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(tag.Name) || tag.Value.ValueKind != JsonValueKind.String || !result.TryAdd(tag.Name, tag.Value.GetString()!))
                {
                    throw new ArgumentException("--tags must be a JSON object with unique, non-empty names and string values.");
                }
            }
            return result;
        }
        catch (JsonException)
        {
            throw new ArgumentException("--tags must be valid JSON.");
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, UsagePlanCreateOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var usagePlan = await _resilienceManagementService.CreateUsagePlanAsync(
                options.ResourceGroup,
                options.UsagePlan,
                options.PlanType,
                options.Subscription!,
                ParseTags(options.Tags),
                options.Tenant,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(
                new UsagePlanCreateCommandResult(usagePlan),
                ResilienceManagementJsonContext.Default.UsagePlanCreateCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error creating or updating usage plan. ResourceGroup: {ResourceGroup}, UsagePlan: {UsagePlan}, PlanType: {PlanType}, Subscription: {Subscription}.",
                options.ResourceGroup, options.UsagePlan, options.PlanType, options.Subscription);
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        TimeoutException => "The usage plan create or update request timed out. Check the usage plan state before trying again.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Conflict =>
            "The usage plan could not be created or updated because it conflicts with the current resource state.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            "Authorization failed creating or updating the usage plan. Verify you have the required permissions.",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            "Resource group not found. Verify the resource group exists and you have access.",
        RequestFailedException =>
            "The usage plan request failed. Verify the request parameters and try again.",
        _ => base.GetErrorMessage(ex)
    };

    protected override HttpStatusCode GetStatusCode(Exception ex) => ex is TimeoutException
        ? HttpStatusCode.GatewayTimeout
        : base.GetStatusCode(ex);

    public record UsagePlanCreateCommandResult(UsagePlanInfo UsagePlan);
}
