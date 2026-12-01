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
    Title = "Build the Resources of an Azure Monitor Health Model",
    Description = """
        Create, update, or delete Azure Monitor health model content from a JSON manifest of CloudHealth API objects. Use this write
        tool to set the unhealthy threshold of a signal on an entity, create a model, rename an entity by changing its display name,
        move an entity by changing its canvas x/y position, add or remove tags, change rollups or relationships, or delete child
        resources. The manifest uses object shapes returned by 'inspect'. It merges named resources, removes properties with null,
        and replaces arrays. Use 'inspect' to read or investigate a model, and 'get' to read the model resource.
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
            var result = await _buildService.BuildHealthModel(options.Subscription!, options.ResourceGroup, options.HealthModel, options.Manifest, options.Tenant, cancellationToken);
            SetResult(context, result);
            (context.Response.Status, context.Response.Message) = result switch
            {
                { Errors.Count: 0 } => (context.Response.Status, context.Response.Message),
                { Succeeded: var done } when done.Any(item => item.Action != HealthModelBuildAction.Unchanged) =>
                    (HttpStatusCode.MultiStatus, $"Some resources were not written or deleted: see errors, which carry the API's own message. What the API accepts is defined in {HealthModelApi.Contract}. Running a corrected manifest finishes the rest."),
                _ => (HttpStatusCode.BadRequest, $"Nothing was written: see errors, which carry the API's own message. What the API accepts is defined in {HealthModelApi.Contract}."),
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
            HealthModelAuthorization.Message("building the health model", reqEx),
        _ => base.GetErrorMessage(ex)
    };
}
