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
        Create, update, or delete the resources of an Azure Monitor health model from a CloudHealth manifest.
        The manifest uses the object shapes that 'inspect' returns. The command merges each named resource with the live resource.
        A null value removes a property. An array replaces the live array.
        Set the unhealthy threshold of a signal. Rename an entity with its display name. Move an entity with its canvas position.
        Add or remove entity tags. Change rollups or relationships. Delete resources.
        To create the health model, set --location. The command does not change or delete an existing health model.
        Before the command writes, it stops when a property name is unknown or when a required property has no value.
        Use 'inspect' to examine a model. Use 'get' to read the model resource.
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
            using var _ = HealthModelBuildManifest.Parse(options.Manifest);
        }
        catch (ArgumentException ex)
        {
            validationResult.AddError(ex.Message, "The --manifest value is invalid.");
        }
    }

    public override JsonTypeInfo<HealthModelBuildResult> ResultTypeInfo => MonitorJsonContext.Default.HealthModelBuildResult;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, HealthModelBuildOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _buildService.BuildHealthModel(options.Subscription!, options.ResourceGroup, options.HealthModel, options.Manifest, options.Location, options.Tenant, cancellationToken);
            SetResult(context, result);
            (context.Response.Status, context.Response.Message) = result switch
            {
                { Errors.Count: 0 } => (context.Response.Status, context.Response.Message),
                { Succeeded: var done } when done.Any(item => item.Action != HealthModelBuildAction.Unchanged) =>
                    (HttpStatusCode.MultiStatus, $"The command changes some resources, but not all. Each error gives the CloudHealth API message. The contract at {HealthModelApi.Contract} defines the accepted values. Correct the manifest, then run it again to finish the work."),
                _ => (HttpStatusCode.BadRequest, $"The command changes no resource. Each error gives the CloudHealth API message. The contract at {HealthModelApi.Contract} defines the accepted values."),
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
        RequestFailedException { Status: 403 } reqEx =>
            HealthModelAuthorization.Message("build the health model", reqEx),
        _ => base.GetErrorMessage(ex)
    };
}
