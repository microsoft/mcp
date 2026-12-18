// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.FunctionApp.Models;
using Azure.ResourceManager.AppService;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Services.Caching;

namespace Azure.Mcp.Tools.FunctionApp.Services;

public sealed class FunctionAppService(IAzureService azureService, ICacheService cacheService, ILogger<FunctionAppService> logger)
    : BaseAzureService(azureService), IFunctionAppService
{
    private const int MaxFunctionApps = 10_000;
    private readonly ICacheService _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    private readonly ILogger<FunctionAppService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    private const string CacheGroup = "functionapp";
    private const string NameLookupCacheGroup = "functionapp-by-name";
    private static readonly TimeSpan s_cacheDuration = CacheDurations.ServiceData;

    public async Task<List<FunctionAppInfo>?> GetFunctionApp(
        string subscription,
        string? functionAppName,
        string? resourceGroup,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
        var functionApps = new List<FunctionAppInfo>();
        if (string.IsNullOrEmpty(functionAppName))
        {
            var cacheKey = (string.IsNullOrEmpty(tenant), string.IsNullOrEmpty(resourceGroup)) switch
            {
                (true, true) => subscription,
                (false, true) => CacheKeyBuilder.Build(subscription, tenant),
                (true, false) => CacheKeyBuilder.Build(subscription, resourceGroup),
                (false, false) => CacheKeyBuilder.Build(subscription, tenant, resourceGroup)
            };

            var cachedResults = await _cacheService.GetAsync<List<FunctionAppInfo>>(CacheGroup, cacheKey, s_cacheDuration, cancellationToken);
            if (cachedResults != null)
            {
                return cachedResults;
            }

            if (string.IsNullOrEmpty(resourceGroup))
            {
                await RetrieveAndAddFunctionApp(subscriptionResource.GetWebSitesAsync(cancellationToken), functionApps, _logger, cancellationToken);
            }
            else
            {
                var resourceGroupResource = await subscriptionResource.GetResourceGroupAsync(resourceGroup, cancellationToken);
                if (!resourceGroupResource.HasValue)
                {
                    throw new KeyNotFoundException($"Resource group '{resourceGroup}' not found in subscription '{subscription}'");
                }

                await RetrieveAndAddFunctionApp(resourceGroupResource.Value.GetWebSites().GetAllAsync(cancellationToken: cancellationToken), functionApps, _logger, cancellationToken);
            }

            await _cacheService.SetAsync(CacheGroup, cacheKey, functionApps, s_cacheDuration, cancellationToken);
        }
        else if (string.IsNullOrEmpty(resourceGroup))
        {
            var cacheKey = string.IsNullOrEmpty(tenant)
                ? CacheKeyBuilder.Build(subscription, functionAppName)
                : CacheKeyBuilder.Build(subscription, tenant, functionAppName);

            var cachedResults = await _cacheService.GetAsync<List<FunctionAppInfo>>(NameLookupCacheGroup, cacheKey, s_cacheDuration, cancellationToken);
            if (cachedResults != null)
            {
                return cachedResults;
            }

            await foreach (var site in subscriptionResource.GetWebSitesAsync(cancellationToken).WithCancellation(cancellationToken))
            {
                if (string.Equals(site?.Data?.Name, functionAppName, StringComparison.OrdinalIgnoreCase))
                {
                    // The subscription listing omits site configuration, so fetch the full site to populate networking settings.
                    var fullSite = await site!.GetAsync(cancellationToken);
                    TryAddFunctionApp(fullSite.Value, functionApps);
                    break;
                }
            }

            if (functionApps.Count == 0)
            {
                throw new KeyNotFoundException(
                    $"Function App '{functionAppName}' not found in subscription '{subscription}'. Verify the name, or omit --function-app to list the Function Apps you can access.");
            }

            await _cacheService.SetAsync(NameLookupCacheGroup, cacheKey, functionApps, s_cacheDuration, cancellationToken);
        }
        else
        {
            ValidateRequiredParameters(
                (nameof(functionAppName), functionAppName),
                (nameof(resourceGroup), resourceGroup));

            var cacheKey = string.IsNullOrEmpty(tenant)
                ? CacheKeyBuilder.Build(subscription, resourceGroup, functionAppName)
                : CacheKeyBuilder.Build(subscription, tenant, resourceGroup, functionAppName);

            var cachedResults = await _cacheService.GetAsync<List<FunctionAppInfo>>(CacheGroup, cacheKey, s_cacheDuration, cancellationToken);
            if (cachedResults != null)
            {
                return cachedResults;
            }

            var resourceGroupResource = await subscriptionResource.GetResourceGroupAsync(resourceGroup, cancellationToken);
            if (!resourceGroupResource.HasValue)
            {
                throw new KeyNotFoundException($"Resource group '{resourceGroup}' not found in subscription '{subscription}'");
            }
            var site = await resourceGroupResource.Value.GetWebSites().GetAsync(functionAppName, cancellationToken);

            TryAddFunctionApp(site.Value, functionApps);
            await _cacheService.SetAsync(CacheGroup, cacheKey, functionApps, s_cacheDuration, cancellationToken);
        }

        return functionApps;
    }

    private static async Task RetrieveAndAddFunctionApp(
        AsyncPageable<WebSiteResource> sites,
        List<FunctionAppInfo> functionApps,
        ILogger<FunctionAppService> logger,
        CancellationToken cancellationToken)
    {
        await foreach (var site in sites.WithCancellation(cancellationToken))
        {
            TryAddFunctionApp(site, functionApps);
            if (functionApps.Count >= MaxFunctionApps)
            {
                logger.LogWarning("Warning: Reached maximum function app limit of {MaxFunctionApps}. Some function apps may not be included in the results.", MaxFunctionApps);
                break;
            }
        }
    }

    private static void TryAddFunctionApp(WebSiteResource site, List<FunctionAppInfo> functionApps)
    {
        if (site?.Data != null && site?.Data.Kind?.Contains("functionapp", StringComparison.OrdinalIgnoreCase) == true)
        {
            functionApps.Add(ToFunctionAppInfo(site.Data));
        }
    }

    internal static FunctionAppInfo ToFunctionAppInfo(WebSiteData data)
    {
        var flexConfig = data.FunctionAppConfig;
        FunctionAppFlexConsumptionInfo? flexConsumption = flexConfig is null
            ? null
            : new(
                flexConfig.DeploymentStorage?.StorageType?.ToString(),
                flexConfig.DeploymentStorage?.Value?.ToString(),
                flexConfig.DeploymentStorage?.Authentication?.AuthenticationType?.ToString(),
                flexConfig.Runtime?.Name?.ToString(),
                flexConfig.Runtime?.Version,
                (int?)flexConfig.ScaleAndConcurrency?.MaximumInstanceCount,
                (int?)flexConfig.ScaleAndConcurrency?.InstanceMemoryMB);

        // Flex Consumption always routes VNet-integrated outbound traffic through the VNet; the Route All setting does not apply.
        // applicationTraffic is the former vnetRouteAllEnabled setting; allTraffic=true enables every routing option.
        var routing = data.OutboundVnetRouting;
        bool? vnetRouteAllEnabled = flexConsumption is null
            ? routing?.IsAllTrafficEnabled == true
                ? true
                : routing?.IsApplicationTrafficEnabled ?? routing?.IsAllTrafficEnabled ?? data.SiteConfig?.IsVnetRouteAllEnabled
            : null;

        return new(data.Name, data.Id?.ResourceGroupName, data.Location.ToString(), data.AppServicePlanId?.Name,
            data.State, data.DefaultHostName, data.Tags,
            data.Kind,
            data.VirtualNetworkSubnetId?.ToString(),
            vnetRouteAllEnabled,
            flexConsumption);
    }
}
