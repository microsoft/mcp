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
        Create, update, or delete Azure Monitor health model resources from a CloudHealth manifest. Set the unhealthy
        threshold for a signal on an entity. Create a model. Rename an entity by changing its display name. Move an entity by
        changing its canvas x or y position. Add or remove tags. Change rollups or relationships. Delete child resources.
        The manifest uses the object shapes that 'inspect' returns. It merges named resources. A null value removes a property.
        An array replaces the live array. Use 'inspect' to investigate a model. Use 'get' to read the model resource.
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
            // The caller message includes the manifest. The telemetry message does not include it.
            validationResult.AddError(ex.Message, "The --manifest value is invalid.");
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
                    (HttpStatusCode.MultiStatus, $"Some resource operations do not succeed. The errors contain the CloudHealth API messages. The contract at {HealthModelApi.Contract} defines the accepted values. Correct the manifest. Run it again to finish the remaining work."),
                _ => (HttpStatusCode.BadRequest, $"The command changes no resource. The errors contain the CloudHealth API messages. The contract at {HealthModelApi.Contract} defines the accepted values."),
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
            "The command cannot find the health model or resource group. Verify both names and your access permissions.",
        RequestFailedException { Status: 403 } reqEx =>
            HealthModelAuthorization.Message("build the health model", reqEx),
        _ => base.GetErrorMessage(ex)
    };
}
