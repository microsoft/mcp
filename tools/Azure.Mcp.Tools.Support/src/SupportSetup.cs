// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Support.Commands.Ticket;
using Azure.Mcp.Tools.Support.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Support;

public class SupportSetup : IAreaSetup
{
    public string Name => "support";
    public string Title => "Create Azure Support Tickets";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISupportService, SupportService>();

        services.AddSingleton<TicketCreateCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var support = new CommandGroup(Name,
            "Azure support operations - Create Azure support tickets (support requests) with Microsoft when a user asks " +
            "to escalate a problem to Microsoft support. Before creating a ticket, run available diagnostics (resource " +
            "health, AppLens, Azure Monitor, storage disk diagnose) because they often resolve the problem without a " +
            "ticket. To list or read existing tickets, or to look up support services and problem classifications, use " +
            "Azure Resource Graph (the 'supportresources' table) or the Azure Resource Manager tools. Not for Azure " +
            "Advisor recommendations, service health incidents, or quota increase requests.",
            Title);

        var ticket = new CommandGroup("ticket", "Azure support ticket operations - Commands for creating Azure support tickets in a subscription.");
        support.AddSubGroup(ticket);

        ticket.AddCommand<TicketCreateCommand>(serviceProvider);

        return support;
    }
}
