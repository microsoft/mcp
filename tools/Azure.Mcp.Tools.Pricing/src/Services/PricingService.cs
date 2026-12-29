// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using Azure.Mcp.Tools.Pricing.Models;
using Azure.ResourceManager;
using AzureRetailPrices;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Azure.Mcp.Tools.Pricing.Services;

/// <summary>
/// Service implementation for Azure Retail Pricing operations.
/// </summary>
public class PricingService(
    IAzureCloudConfiguration cloudConfiguration,
    IEndpointValidator endpointValidator) : IPricingService
{
    private const int MaxResults = 5000;
    private readonly PipelineTransport? _transportForTestInjection;

    /// <summary>
    /// Initializes a test-only instance with an injectable pipeline transport.
    /// </summary>
    /// <param name="cloudConfiguration">The Azure cloud configuration.</param>
    /// <param name="endpointValidator">The host's endpoint validator.</param>
    /// <param name="transportForTestInjection">
    /// The pipeline transport used by endpoint-validation tests to observe requests and supply controlled responses.
    /// </param>
    /// <remarks>
    /// Production dependency injection uses the public primary constructor and preserves the generated client's
    /// default transport. This overload must only be used by tests.
    /// </remarks>
    internal PricingService(
        IAzureCloudConfiguration cloudConfiguration,
        PipelineTransport transportForTestInjection,
        IEndpointValidator endpointValidator) : this(cloudConfiguration, endpointValidator)
    {
        ArgumentNullException.ThrowIfNull(transportForTestInjection);
        _transportForTestInjection = transportForTestInjection;
    }

    /// <inheritdoc/>
    public async Task<List<PriceItem>> GetPricesAsync(
        string? sku = null,
        string? service = null,
        string? region = null,
        string? serviceFamily = null,
        string? priceType = null,
        string? currency = null,
        bool includeSavingsPlan = false,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        // Build OData filter from parameters
        var oDataFilter = BuildODataFilter(sku, service, region, serviceFamily, priceType, filter);

        // Validate at least one filter is provided
        if (string.IsNullOrEmpty(oDataFilter))
        {
            throw new ArgumentException(
                "At least one filter is required. Specify --sku, --service, --region, --service-family, --price-type, or --filter.");
        }

        // Create client - use preview API version for savings plan, otherwise default
        // The Azure Retail Prices API works best without specifying api-version for regular queries
        // Savings plan pricing data requires the 2023-01-01-preview API version
        var serviceVersion = includeSavingsPlan
            ? AzureRetailPricesClientOptions.ServiceVersion.V2023_01_01_Preview
            : AzureRetailPricesClientOptions.ServiceVersion.Default;

        ArmEnvironment armEnvironment = cloudConfiguration.ArmEnvironment;
        var clientOptions = new AzureRetailPricesClientOptions(serviceVersion);
        if (_transportForTestInjection is not null)
        {
            // Only tests using the internal constructor replace the transport; production retains the generated
            // client's default transport and its associated behavior, including its User-Agent handling.
            clientOptions.Transport = _transportForTestInjection;
        }

        clientOptions.AddPolicy(
            new RetailPricingEndpointValidationPolicy(armEnvironment, endpointValidator),
            PipelinePosition.BeforeTransport);

        Uri pricingEndpoint = GetPricingEndpoint(armEnvironment);
        var client = new AzureRetailPricesClient(pricingEndpoint, clientOptions);
        var retailPrices = client.GetRetailPricesClient();

        // Get prices with auto-pagination up to MaxResults
        var results = new List<PriceItem>();
        var currencyCode = currency ?? "USD";

        await foreach (var item in retailPrices.GetPricesAsync(
            currencyCode: currencyCode,
            filter: oDataFilter,
            meterRegion: null,
            skip: null,
            cancellationToken: cancellationToken))
        {
            results.Add(MapToPriceItem(item));

            if (results.Count >= MaxResults)
            {
                break;
            }
        }

        return results;
    }

    private static string? BuildODataFilter(
        string? sku,
        string? service,
        string? region,
        string? serviceFamily,
        string? priceType,
        string? rawFilter)
    {
        var filters = new List<string>();

        if (!string.IsNullOrEmpty(sku))
        {
            // Some meters (for example App Service plans) have a blank armSkuName and carry the
            // SKU in skuName instead, so match either field. Parenthesize the "or" so it stays
            // grouped when the other filters are joined with "and".
            var escapedSku = EscapeODataValue(sku);
            filters.Add($"(armSkuName eq '{escapedSku}' or skuName eq '{escapedSku}')");
        }

        if (!string.IsNullOrEmpty(service))
        {
            filters.Add($"serviceName eq '{EscapeODataValue(service)}'");
        }

        if (!string.IsNullOrEmpty(region))
        {
            filters.Add($"armRegionName eq '{EscapeODataValue(region)}'");
        }

        if (!string.IsNullOrEmpty(serviceFamily))
        {
            filters.Add($"serviceFamily eq '{EscapeODataValue(serviceFamily)}'");
        }

        if (!string.IsNullOrEmpty(priceType))
        {
            filters.Add($"priceType eq '{EscapeODataValue(priceType)}'");
        }

        // Append raw filter if provided. OData binds "and" tighter than "or", so a raw filter
        // containing "or" must be parenthesized or it escapes the filters built above.
        if (!string.IsNullOrEmpty(rawFilter))
        {
            filters.Add(filters.Count > 0 ? $"({rawFilter})" : rawFilter);
        }

        return filters.Count > 0 ? string.Join(" and ", filters) : null;
    }

    private static string EscapeODataValue(string value)
    {
        // Escape single quotes in OData filter values
        return value.Replace("'", "''");
    }

    /// <summary>
    /// Gets the Azure Retail Prices endpoint for the configured Azure cloud.
    /// </summary>
    /// <param name="armEnvironment">The configured Azure cloud.</param>
    /// <returns>The cloud-specific Azure Retail Prices endpoint.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the configured Azure cloud is not supported by the Azure Retail Prices API.
    /// </exception>
    private static Uri GetPricingEndpoint(ArmEnvironment armEnvironment)
    {
        // EndpointValidator.AllowLists.cs contains the same exact hosts so the request policy can authorize
        // the final initial or paginated URI. Keep both copies and their tests synchronized.
        return ArmEnvironment.AzurePublicCloud.Equals(armEnvironment) ? new Uri("https://prices.azure.com") :
            ArmEnvironment.AzureChina.Equals(armEnvironment) ? new Uri("https://prices.azure.cn") :
            ArmEnvironment.AzureGovernment.Equals(armEnvironment) ? new Uri("https://prices.azure.us") :
            throw new ArgumentException(
                "The configured Azure cloud is not supported by the Azure Retail Prices API.",
                nameof(armEnvironment));
    }

    private static PriceItem MapToPriceItem(RetailPriceItem item)
    {
        var priceItem = new PriceItem
        {
            ArmSkuName = item.ArmSkuName,
            SkuName = item.SkuName,
            ProductName = item.ProductName,
            ServiceName = item.ServiceName,
            ServiceFamily = item.ServiceFamily.ToString(),
            Region = item.ArmRegionName,
            Location = item.Location,
            RetailPrice = item.RetailPrice,
            UnitPrice = item.UnitPrice,
            CurrencyCode = item.CurrencyCode,
            UnitOfMeasure = item.UnitOfMeasure,
            PriceType = item.Type.ToString(),
            ReservationTerm = item.ReservationTerm?.ToString(),
            EffectiveStartDate = item.EffectiveStartDate,
            MeterName = item.MeterName,
            MeterId = item.MeterId,
            IsPrimaryMeterRegion = item.IsPrimaryMeterRegion
        };

        // Map savings plan if available
        if (item.SavingsPlan?.Count > 0)
        {
            priceItem.SavingsPlan = item.SavingsPlan
                .Select(sp => new SavingsPlanPrice
                {
                    Term = sp.Term,
                    UnitPrice = sp.UnitPrice,
                    RetailPrice = sp.RetailPrice
                })
                .ToList();
        }

        return priceItem;
    }
}
