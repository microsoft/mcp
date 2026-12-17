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

public sealed class PricingServiceFilterTests
{
    [Fact]
    public async Task GetPricesAsync_WithOtherFilters_ParenthesizesRawFilter()
    {
        var handler = new RecordingHttpMessageHandler((_, _) => CreateEmptyPricingResponse());
        PricingService service = CreateService(handler);

        await service.GetPricesAsync(
            region: "westeurope",
            filter: "armSkuName eq 'Standard_D2s_v5' or armSkuName eq 'Standard_D4s_v5'",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            "armRegionName eq 'westeurope' and (armSkuName eq 'Standard_D2s_v5' or armSkuName eq 'Standard_D4s_v5')",
            GetFilter(Assert.Single(handler.RequestUris)));
    }

    [Fact]
    public async Task GetPricesAsync_WithOnlyRawFilter_SendsItUnchanged()
    {
        var handler = new RecordingHttpMessageHandler((_, _) => CreateEmptyPricingResponse());
        PricingService service = CreateService(handler);

        await service.GetPricesAsync(
            filter: "armSkuName eq 'Standard_D2s_v5' or armSkuName eq 'Standard_D4s_v5'",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            "armSkuName eq 'Standard_D2s_v5' or armSkuName eq 'Standard_D4s_v5'",
            GetFilter(Assert.Single(handler.RequestUris)));
    }

    private static string? GetFilter(Uri requestUri) =>
        requestUri.Query.TrimStart('?')
            .Split('&')
            .Select(Uri.UnescapeDataString)
            .Where(parameter => parameter.StartsWith("$filter=", StringComparison.Ordinal))
            .Select(parameter => parameter["$filter=".Length..])
            .SingleOrDefault();

    private static PricingService CreateService(HttpMessageHandler handler)
    {
        IAzureCloudConfiguration cloudConfiguration = Substitute.For<IAzureCloudConfiguration>();
        cloudConfiguration.ArmEnvironment.Returns(ArmEnvironment.AzurePublicCloud);

        HttpClientPipelineTransport transport = new(new HttpClient(handler, disposeHandler: false));

        return new PricingService(cloudConfiguration, transport, new EndpointValidator(new SsrfProtectionPolicy(null), NullLogger<EndpointValidator>.Instance, new CommandContextAccessor()));
    }

    private static HttpResponseMessage CreateEmptyPricingResponse() =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"BillingCurrency":"USD","CustomerEntityId":"Default","CustomerEntityType":"Retail","Items":[],"NextPageLink":null,"Count":0}""",
                Encoding.UTF8,
                "application/json")
        };
}
