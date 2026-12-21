// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.BicepSchema.Commands;
using Azure.Mcp.Tools.BicepSchema.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.BicepSchema;

public class BicepSchemaSetup : IAreaSetup
{
    public string Name => "bicepschema";

    public string Title => "Azure Bicep Schema";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IBicepSchemaService, BicepSchemaService>();

        services.AddSingleton<BicepSchemaGetCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var bicepschema = new CommandGroup(Name,
            "Bicep schema: retrieve Azure Bicep resource schemas, templates, and resource definitions for " +
            "infrastructure-as-code generation.",
            Title);

        // Register Bicep Schema command
        bicepschema.AddCommand<BicepSchemaGetCommand>(serviceProvider);

        return bicepschema;
    }
}
