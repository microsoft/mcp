// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Extension.Commands;
using Azure.Mcp.Tools.Extension.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Services.Host;

namespace Azure.Mcp.Tools.Extension;

public sealed class ExtensionSetup : IAreaSetup
{
    public string Name => "extension";

    public string Title => "Azure VM Extensions";

    public CommandCategory Category => CommandCategory.RecommendedTools;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddHttpClientServices();
        services.AddSingleton<ICliGenerateService, CliGenerateService>();
        services.AddSingleton<IAzqrCliService, AzqrCliService>();
        services.AddSingleton<AzqrCommand>();
        services.AddSingleton<CliGenerateCommand>();
        services.AddSingleton<ICliInstallService, CliInstallService>();
        services.AddSingleton<CliInstallCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        bool exposeAzqr = ShouldExposeExternalProcessCommands(serviceProvider)
            && serviceProvider.GetRequiredService<IAzqrCliService>().GetSupportedExecutablePath() is not null;

        string description = exposeAzqr
            ? "Extension commands for CLI tooling related to Azure. Includes running Azure Quick Review (azqr) to scan a subscription for compliance issues and generate compliance and security reports with compliance recommendations, generating Azure CLI commands from user intent, and providing installation instructions for Azure CLI (az), Azure Developer CLI (azd), and Azure Functions Core Tools (func)."
            : "Extension commands for CLI tooling related to Azure. Includes generating Azure CLI commands from user intent and providing installation instructions for Azure CLI (az), Azure Developer CLI (azd), and Azure Functions Core Tools (func).";

        var extension = new CommandGroup(Name, description, Title);

        if (exposeAzqr)
        {
            extension.AddCommand<AzqrCommand>(serviceProvider);
        }

        var cli = new CommandGroup("cli", "Commands for helping users to use CLI tools for Azure services operations. Includes operations for generating Azure CLI commands and getting installation instructions for Azure CLI (az), Azure Developer CLI (azd), and Azure Core Function Tools CLI (func).");
        extension.AddSubGroup(cli);
        cli.AddCommand<CliGenerateCommand>(serviceProvider);
        cli.AddCommand<CliInstallCommand>(serviceProvider);
        return extension;
    }

    /// <summary>
    /// Determines whether extension commands that use external process execution should be exposed.
    /// External process commands (like azqr) use <see cref="IExternalProcessService"/> to spawn
    /// local processes. In HTTP (remote) mode, spawning child processes on a remote server is a security
    /// risk: processes run under the server's host identity (not the caller's context), and malicious or
    /// excessive requests could exhaust resources leading to denial-of-service.
    /// </summary>
    /// <param name="serviceProvider">The service provider to resolve ServerRuntimeConfiguration from.</param>
    /// <returns>True if external process commands should be exposed; false otherwise.</returns>
    private static bool ShouldExposeExternalProcessCommands(IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService<ServerRuntimeConfiguration>() is ServerRuntimeConfiguration configuration)
        {
            return !configuration.IsHttpMode;
        }

        // ServerRuntimeConfiguration is unavailable in the first DI container (CLI routing), where all commands
        // are exposed. See: ConfigureServices method in https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/src/Program.cs
        return true;
    }
}
