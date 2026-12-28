// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using Azure.Mcp.Tools.Pricing.Services;
using Azure.Mcp.Tools.Pricing.Tests.TestSupport;
using Azure.ResourceManager;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Pricing.Tests;

public sealed class PricingServiceMappingTests
{
    [Fact]
    public async Task GetPricesAsync_MapsTierMinimumUnitsForVolumeTieredMeters()
    {
        const string responseBody = """
            {
              "BillingCurrency": "USD",
              "CustomerEntityId": "Default",
              "CustomerEntityType": "Retail",
              "Items": [
                {
                  "currencyCode": "USD",
                  "tierMinimumUnits": 0.0,
                  "retailPrice": 0.5,
                  "unitPrice": 0.5,
                  "armRegionName": "Zone 1",
                  "location": "Zone 1",
                  "effectiveStartDate": "2023-01-01T00:00:00Z",
                  "meterId": "0b608a26-f611-4232-8192-ce81b6b5194",
                  "meterName": "Private Zone",
                  "productId": "DZH318Z0BPS6",
                  "skuId": "DZH318Z0BPS6/0001",
                  "productName": "Azure DNS",
                  "skuName": "Private",
                  "serviceName": "Azure DNS",
                  "serviceId": "DZH313X1H6K7",
                  "serviceFamily": "Networking",
                  "unitOfMeasure": "1",
                  "type": "Consumption",
                  "isPrimaryMeterRegion": true,
                  "armSkuName": ""
                },
                {
                  "currencyCode": "USD",
                  "tierMinimumUnits": 25.0,
                  "retailPrice": 0.1,
                  "unitPrice": 0.1,
                  "armRegionName": "Zone 1",
                  "location": "Zone 1",
                  "effectiveStartDate": "2023-01-01T00:00:00Z",
                  "meterId": "0b608a26-f611-4232-8192-ce81b6b5194",
                  "meterName": "Private Zone",
                  "productId": "DZH318Z0BPS6",
                  "skuId": "DZH318Z0BPS6/0001",
                  "productName": "Azure DNS",
                  "skuName": "Private",
                  "serviceName": "Azure DNS",
                  "serviceId": "DZH313X1H6K7",
                  "serviceFamily": "Networking",
                  "unitOfMeasure": "1",
                  "type": "Consumption",
                  "isPrimaryMeterRegion": true,
                  "armSkuName": ""
                },
                {
                  "currencyCode": "USD",
                  "tierMinimumUnits": 1000000.0,
                  "retailPrice": 0.006,
                  "unitPrice": 0.006,
                  "armRegionName": "eastus",
                  "location": "US East",
                  "effectiveStartDate": "2023-01-01T00:00:00Z",
                  "meterId": "00000000-0000-0000-0000-000000000001",
                  "meterName": "Standard Data Processed - Ingress",
                  "productId": "DZH318Z0BPV1",
                  "skuId": "DZH318Z0BPV1/0001",
                  "productName": "Virtual Network Private Link",
                  "skuName": "Standard",
                  "serviceName": "Virtual Network",
                  "serviceId": "DZH313X1H6K8",
                  "serviceFamily": "Networking",
                  "unitOfMeasure": "1 GB",
                  "type": "Consumption",
                  "isPrimaryMeterRegion": true,
                  "armSkuName": ""
                }
              ],
              "NextPageLink": null,
              "Count": 3
            }
            """;

        var handler = new RecordingHttpMessageHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });

        var service = CreateService(handler);

        var prices = await service.GetPricesAsync(
            filter: "serviceName eq 'Azure DNS'",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(3, prices.Count);
        Assert.Equal(0.0, prices[0].TierMinimumUnits);
        Assert.Equal(0.5, prices[0].RetailPrice);
        Assert.Equal(25.0, prices[1].TierMinimumUnits);
        Assert.Equal(0.1, prices[1].RetailPrice);
        Assert.Equal(1000000.0, prices[2].TierMinimumUnits);
        Assert.Equal(0.006, prices[2].RetailPrice);
    }

    private static PricingService CreateService(HttpMessageHandler handler)
    {
        IAzureCloudConfiguration cloudConfiguration = Substitute.For<IAzureCloudConfiguration>();
        cloudConfiguration.ArmEnvironment.Returns(ArmEnvironment.AzurePublicCloud);

        HttpClientPipelineTransport transport = new(new HttpClient(handler, disposeHandler: false));

        return new PricingService(
            cloudConfiguration,
            transport,
            new EndpointValidator(
                new SsrfProtectionPolicy(null),
                NullLogger<EndpointValidator>.Instance,
                new CommandContextAccessor()));
    }
}
