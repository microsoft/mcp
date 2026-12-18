// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Grafana.Commands.Workspace;
using Azure.Mcp.Tools.Grafana.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Grafana;

public class GrafanaSetup : IAreaSetup
{
    public string Name => "grafana";

    public string Title => "Azure Managed Grafana";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IGrafanaService, GrafanaService>();

        services.AddSingleton<WorkspaceListCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var grafana = new CommandGroup(Name,
            "List Azure Managed Grafana workspaces. If available, use the dashboards tool to query or update saved dashboards.",
            Title);

        grafana.AddCommand<WorkspaceListCommand>(serviceProvider);

        return grafana;
    }
}
