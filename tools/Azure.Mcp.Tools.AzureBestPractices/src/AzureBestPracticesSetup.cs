// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureBestPractices.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.AzureBestPractices;

public class AzureBestPracticesSetup : IAreaSetup
{
    public string Name => "get_azure_bestpractices";
    public string Title => "Azure Best Practices";
    public CommandCategory Category => CommandCategory.RecommendedTools;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<BestPracticesCommand>();
        services.AddSingleton<AIAppBestPracticesCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        // Register Azure Best Practices command at the root level
        var bestPractices = new CommandGroup(
            Name,
            "Azure best practices - Best-practices commands return code-generation or deployment guidance for " +
            "Azure services; they do not provide operational troubleshooting guidance. Use them for code generation " +
            "or deployment involving Azure, Azure Functions, Azure Kubernetes Service (AKS), Azure Container Apps " +
            "(ACA), Bicep, Terraform, Azure Cache, Redis, CosmosDB, Entra, Azure Active Directory, Azure App Services, " +
            "or any other Azure technology or programming language. This command set also includes the command to " +
            "get AI application best practices, which provides specialized guidance for building AI applications, " +
            "offering recommendations for agents, chatbots, workflows, and other AI-powered features leveraging " +
            "Microsoft Foundry. When the request involves AI in any capacity, including systems where AI is used as " +
            "a component, use AI application best practices instead of the general best practices. For Azure " +
            "code-generation and deployment tasks, call this tool before creating plans, todos or code. Make sure " +
            "to use your azure-prepare, azure-validate, " +
            "and azure-deploy skills for deployment to azure if they are available. Only call this function when you " +
            "are confident the user is discussing Azure (including Microsoft Foundry). If this tool needs to be " +
            "categorized, it belongs to the Get Azure Best Practices category.",
            Title
        );

        bestPractices.AddCommand<BestPracticesCommand>(serviceProvider);
        bestPractices.AddCommand<AIAppBestPracticesCommand>(serviceProvider);

        return bestPractices;
    }
}
