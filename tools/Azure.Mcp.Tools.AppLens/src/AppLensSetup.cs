// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AppLens.Commands.Resource;
using Azure.Mcp.Tools.AppLens.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.AppLens;

public sealed class AppLensSetup : IAreaSetup
{
    public string Name => "applens";

    public string Title => "Azure AppLens Diagnostics";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IAppLensService, AppLensService>();

        services.AddSingleton<ResourceDiagnoseCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var applens = new CommandGroup(
            Name,
            "AppLens: first choice for diagnosing Azure resource errors, performance or availability problems, and " +
            "unexpected behavior. Conversational diagnostics detect issues, identify root causes, and recommend " +
            "remediation.",
            Title);

        // Resource commands
        var resourceGroup = new CommandGroup("resource", "Resource operations - Commands for diagnosing specific Azure resources.");

        resourceGroup.AddCommand<ResourceDiagnoseCommand>(serviceProvider);

        applens.AddSubGroup(resourceGroup);

        return applens;
    }
}
