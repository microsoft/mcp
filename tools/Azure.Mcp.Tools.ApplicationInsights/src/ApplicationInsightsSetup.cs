// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.ApplicationInsights.Commands.Recommendation;
using Azure.Mcp.Tools.ApplicationInsights.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.ApplicationInsights;

public class ApplicationInsightsSetup : IAreaSetup
{
    public string Name => "applicationinsights";

    public string Title => "Azure Application Insights";

    public void ConfigureServices(IServiceCollection services)
    {

        // Service for accessing Profiler dataplane.
        services.AddSingleton<IProfilerDataService, ProfilerDataService>();

        services.AddSingleton<IApplicationInsightsService, ApplicationInsightsService>();

        services.AddSingleton<RecommendationListCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var group = new CommandGroup(Name,
        "Application Insights: list profiler-based Code Optimization recommendations. For metrics and logs, use Azure " +
        "Monitor query tools.",
         Title);

        var recommendation = new CommandGroup("recommendation", "Application Insights recommendation operations - list recommendation targets (components).");
        group.AddSubGroup(recommendation);

        recommendation.AddCommand<RecommendationListCommand>(serviceProvider);

        return group;
    }
}
