// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Search.Commands.Index;
using Azure.Mcp.Tools.Search.Commands.Knowledge;
using Azure.Mcp.Tools.Search.Commands.Service;
using Azure.Mcp.Tools.Search.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Search;

public class SearchSetup : IAreaSetup
{
    public string Name => "search";

    public string Title => "Foundry IQ (Azure AI Search)";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISearchService, SearchService>();

        services.AddSingleton<ServiceListCommand>();
        services.AddSingleton<IndexGetCommand>();
        services.AddSingleton<IndexQueryCommand>();
        services.AddSingleton<KnowledgeSourceGetCommand>();
        services.AddSingleton<KnowledgeBaseGetCommand>();
        services.AddSingleton<KnowledgeBaseRetrieveCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var search = new CommandGroup(Name,
            "Search operations – Commands to manage and query Foundry IQ (Azure AI Search) services, indexes, " +
            "knowledge sources, and knowledge bases. Supports enterprise search, document search, and knowledge mining. Not " +
            "intended for database queries or Azure Monitor logs. This is a hierarchical MCP command " +
            "router using the command field and parameters; set learn=true to discover available " +
            "sub-commands.",
            Title);

        var service = new CommandGroup("service", "Foundry IQ (formerly known as \"Azure AI Search\" and \"Azure Cognitive Search\") service operations - Commands for listing and managing search services in your Azure subscription.");
        search.AddSubGroup(service);

        service.AddCommand<ServiceListCommand>(serviceProvider);

        var index = new CommandGroup("index", "Foundry IQ (formerly known as \"Azure AI Search\" and \"Azure Cognitive Search\") index operations - Commands for listing, managing, and querying search indexes in a specific search service.");
        search.AddSubGroup(index);

        index.AddCommand<IndexGetCommand>(serviceProvider);
        index.AddCommand<IndexQueryCommand>(serviceProvider);

        var knowledge = new CommandGroup("knowledge", "Foundry IQ (Azure AI Search) knowledge operations - Commands retrieving data from knowledge sources, listing knowledge sources and knowledge bases in a search service.");
        search.AddSubGroup(knowledge);

        var knowledgeSource = new CommandGroup("source", "Knowledge source operations - get knowledge sources associated with a service.");
        knowledge.AddSubGroup(knowledgeSource);

        knowledgeSource.AddCommand<KnowledgeSourceGetCommand>(serviceProvider);

        var knowledgeBase = new CommandGroup("base", "Knowledge base operations - get knowledge bases associated with a service.");
        knowledge.AddSubGroup(knowledgeBase);

        knowledgeBase.AddCommand<KnowledgeBaseGetCommand>(serviceProvider);
        knowledgeBase.AddCommand<KnowledgeBaseRetrieveCommand>(serviceProvider);

        return search;
    }
}
