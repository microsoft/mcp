// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureTerraformBestPractices.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.AzureTerraformBestPractices;

public class AzureTerraformBestPracticesSetup : IAreaSetup
{
    public string Name => "azureterraformbestpractices";

    public string Title => "Azure Terraform Best Practices";

    public CommandCategory Category => CommandCategory.RecommendedTools;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<AzureTerraformBestPracticesGetCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        // Register Azure Terraform Best Practices command at the root level
        var azureTerraformBestPractices = new CommandGroup(
            Name,
            "Return Terraform best practices for Azure. Call before generating Terraform code for Azure providers.",
            Title
        );

        azureTerraformBestPractices.AddCommand<AzureTerraformBestPracticesGetCommand>(serviceProvider);

        return azureTerraformBestPractices;
    }
}
