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
    Description = $"""
        Create, update, or delete resources in one Azure Monitor health model from a manifest of CloudHealth API objects. The objects
        use the shapes returned by 'inspect'. The API version is {HealthModelApi.Version}, as defined in {HealthModelApi.Contract}.
        Each resource merges into the live resource with the same name. The build creates a resource when no live resource exists.
        Writes run in dependency order. Deletes run only after every write succeeds. Values go to the API as written, and the API
        returns its own error when it rejects a resource. The result lists the resources that succeeded and the resources that failed.
        Use 'inspect' to read a model and 'get' to read the model resource.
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
