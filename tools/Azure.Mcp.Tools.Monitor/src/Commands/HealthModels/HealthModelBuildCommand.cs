// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Options.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Monitor.Commands.HealthModels;

[CommandMetadata(
    Id = "fa0f91ee-2a23-4cdf-9afe-78984cb29a7e",
    Name = "build",
    Title = "Build the Objects of an Azure Monitor Health Model",
    Description = $"""
        Build an Azure Monitor health model from CloudHealth API objects: create a whole model from scratch, change any property of
        existing objects, edit many named objects at once, or delete objects. The manifest holds the objects as 'inspect' returns them
        (api-version {HealthModelApi.Version}, defined in {HealthModelApi.Contract}). Unless mode is Apply the build is a preview: it
        returns the change set, with the live and new value at every path an update changes, and a planId, and writes nothing. An
        apply writes in dependency order (model, authentication settings, signal definitions, entities, relationships, then deletes)
        with independent objects side by side, and skips only the objects that depend on a failure, so repeating it finishes the
        rest. An apply with a change marked High risk (a delete of anything but a relationship, or a signal or part of one removed from an entity) needs the planId of a
        preview and writes nothing when the health model changed since. Entities without a canvasPosition are laid out by depth. The server's owner limits which
        operations on which kinds of object a build may make. Objects go to the API as written: what it accepts (names, lengths,
        values, references) is defined in {HealthModelApi.Contract}, and when it refuses an object its own error is returned for that
        item. Calls only the CloudHealth API. Use 'inspect' to read a model and 'get' for the model resource.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = true,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class HealthModelBuildCommand(IMonitorHealthModelBuildService buildService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<HealthModelBuildOptions, HealthModelBuildResult>(subscriptionResolver)
{
    private readonly IMonitorHealthModelBuildService _buildService = buildService;

    public override void ValidateOptions(HealthModelBuildOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        try
        {
            HealthModelBuildManifest.Parse(options.Manifest, options.HealthModel);
        }
        catch (ArgumentException ex)
        {
            // The message quotes the manifest, so telemetry gets a fixed one.
            validationResult.AddError(ex.Message, "The --manifest is not valid.");
        }
    }

    public override JsonTypeInfo<HealthModelBuildResult> ResultTypeInfo => MonitorJsonContext.Default.HealthModelBuildResult;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, HealthModelBuildOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _buildService.BuildHealthModel(
                options.Subscription!,
                options.ResourceGroup,
                options.HealthModel,
                new(options.Manifest, options.Mode ?? HealthModelBuildMode.Preview, options.ExpectedPlan, options.Output),
                options.Tenant,
                cancellationToken);
            SetResult(context, result);
            (context.Response.Status, context.Response.Message) = result.Outcome switch
            {
                HealthModelBuildOutcome.Blocked =>
                    (HttpStatusCode.Forbidden, "Nothing was written: the server's policy does not allow the items marked Blocked. Their errors say what is missing."),
                HealthModelBuildOutcome.PlanRequired =>
                    (HttpStatusCode.Conflict, $"Nothing was written: the plan holds changes that need a review. Check the items, then apply again with --expected-plan {result.PlanId}."),
                HealthModelBuildOutcome.PlanChanged =>
                    (HttpStatusCode.Conflict, $"Nothing was written: the health model or the manifest changed since that plan was previewed. Check the items, then apply again with --expected-plan {result.PlanId}."),
                HealthModelBuildOutcome.Failed =>
                    (HttpStatusCode.BadRequest, $"Nothing was written: the API refused every change it was asked to make. See the items marked Failed, which carry its own error (an authorization error means the caller may not write here), and Skipped. What the API accepts is defined in {HealthModelApi.Contract}."),
                HealthModelBuildOutcome.PartiallyApplied =>
                    (HttpStatusCode.MultiStatus, $"Some changes were not made: see the items marked Failed, which carry the API's own error, and Skipped. What the API accepts is defined in {HealthModelApi.Contract}. Applying a corrected manifest finishes the rest."),
                _ => (context.Response.Status, context.Response.Message),
            };
        }
        catch (Exception ex)
        {
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        RequestFailedException { Status: 404 } =>
            "Health model or resource group not found. Verify the names and that you have access",
        RequestFailedException { Status: 403 } reqEx =>
            $"Authorization failed building the health model. Details: {reqEx.Message.Split('\n')[0].Trim()}",
        _ => base.GetErrorMessage(ex)
    };
}
