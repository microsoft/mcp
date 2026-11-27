// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.ResourceManager.CloudHealth;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Builds a health model: reads the live objects, has <see cref="HealthModelBuildPlanner"/> plan, and for an apply that
/// <see cref="HealthModelBuildReview"/> and the policy let through, has <see cref="HealthModelBuildExecutor"/> carry the plan out.
/// </summary>
internal sealed class MonitorHealthModelBuildService(IAzureService azureService, HealthModelBuildPolicy policy)
    : BaseAzureService(azureService), IMonitorHealthModelBuildService
{
    private readonly HealthModelBuildPolicy _policy = policy;

    public async Task<HealthModelBuildResult> BuildHealthModel(
        string subscription,
        string resourceGroup,
        string healthModel,
        HealthModelBuildRequest request,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters(
            (nameof(subscription), subscription),
            (nameof(resourceGroup), resourceGroup),
            (nameof(healthModel), healthModel),
            (nameof(request.Manifest), request.Manifest));
        var manifest = HealthModelBuildManifest.Parse(request.Manifest, healthModel);
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Id.SubscriptionId!;
        var armClient = await CreateArmClientAsync(tenant, HealthModelApi.ClientOptions(), cancellationToken);
        var client = new HealthModelBuildClient(AzureService, armClient, HealthModelResource.CreateResourceIdentifier(subscriptionId, resourceGroup, healthModel));
        return await RunAsync(client, manifest, healthModel, request, _policy, cancellationToken);
    }

    /// <summary>
    /// A build against one health model, with Azure behind <paramref name="client"/>. Nothing is written in a preview, when the
    /// policy blocks a change, or when the plan is not the one the apply expects.
    /// </summary>
    internal static async Task<HealthModelBuildResult> RunAsync(
        IHealthModelBuildClient client,
        HealthModelBuildManifest manifest,
        string healthModel,
        HealthModelBuildRequest request,
        HealthModelBuildPolicy policy,
        CancellationToken cancellationToken)
    {
        var live = await client.ReadAsync(HealthModelBuildPlanner.Needs(manifest), cancellationToken);
        var plan = HealthModelBuildPlanner.Plan(manifest, healthModel, client.ModelId, live, policy);
        HealthModelBuildOutcome? stopped =
            request.Mode != HealthModelBuildMode.Apply ? HealthModelBuildOutcome.Previewed
            : plan.Steps.Any(step => step.Action == HealthModelBuildAction.Blocked) ? HealthModelBuildOutcome.Blocked
            : HealthModelBuildReview.Stops(plan, request.ExpectedPlan);
        if (stopped is { } outcome)
        {
            return HealthModelBuildResults.Shape(client.ModelId, request.Mode, outcome, plan.PlanId, [.. plan.Steps.Select(step => step.ToItem(step.Body))], request.Output);
        }

        var items = await HealthModelBuildExecutor.RunAsync(plan.Steps, client.WriteAsync, MonitorHealthModelService.MaxConcurrentRequests, cancellationToken);
        var complete = items.All(item => item.Action is not (HealthModelBuildAction.Failed or HealthModelBuildAction.Skipped));
        var wrote = items.Any(item => item.Action is HealthModelBuildAction.Create or HealthModelBuildAction.Update or HealthModelBuildAction.Delete);
        return HealthModelBuildResults.Shape(
            client.ModelId,
            request.Mode,
            complete ? HealthModelBuildOutcome.Applied : wrote ? HealthModelBuildOutcome.PartiallyApplied : HealthModelBuildOutcome.Failed,
            plan.PlanId,
            items,
            request.Output);
    }
}
