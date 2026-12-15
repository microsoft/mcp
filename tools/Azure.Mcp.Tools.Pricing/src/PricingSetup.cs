// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Pricing.Commands;
using Azure.Mcp.Tools.Pricing.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;

namespace Azure.Mcp.Tools.Pricing;

/// <summary>
/// Setup class for the Pricing toolset.
/// </summary>
public class PricingSetup : IAreaSetup
{
    public string Name => "pricing";

    public string Title => "Azure Retail Pricing";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddEndpointValidation();
        services.AddSingleton<IPricingService, PricingService>();
        services.AddSingleton<PricingGetCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var pricing = new CommandGroup(
            Name,
            "Get Azure retail prices for SKUs, services, and regions and compare pricing options. To estimate Bicep/ARM " +
            "template costs, read the template, extract each resource SKU, and call pricing get per resource.",
            Title);

        pricing.AddCommand<PricingGetCommand>(serviceProvider);

        return pricing;
    }
}
