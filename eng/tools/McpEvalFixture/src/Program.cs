// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tools.Extension;
using Azure.Mcp.Tools.Extension.Services;
using McpEvalFixture.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Commands.ServerInstructions;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Services.Caching;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Core.Services.Time;

namespace McpEvalFixture;

/// <summary>
/// Test-only MCP server used by hillclimbing experiments. It hosts real production commands and
/// shared error handling, and replaces only the outbound backend with a deterministic scenario
/// selected by <see cref="FixtureScenarioResolver.EnvironmentVariableName"/>. It is not shipped.
/// </summary>
internal static class Program
{
    private static readonly IAreaSetup[] s_areas =
    [
        new Microsoft.Mcp.Core.Areas.Server.ServerSetup(),
        new Microsoft.Mcp.Core.Areas.Tools.ToolsSetup(),
        new ExtensionSetup()
    ];

    private static async Task<int> Main(string[] args)
    {
        try
        {
            ServerStartCommand.ConfigureServices = ConfigureServices;
            ServerStartCommand.InitializeServicesAsync = InitializeServicesAsync;

            ServiceCollection services = new();
            ConfigureServices(services);
            services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));

            var serviceProvider = services.BuildServiceProvider();
            await InitializeServicesAsync(serviceProvider);

            var parseResult = serviceProvider.GetRequiredService<ICommandFactory>().RootCommand.Parse(args);
            int status;

            if (parseResult.CommandResult.Command is ExtendedCommand { BaseCommand: ServerStartCommand })
            {
                status = await parseResult.InvokeAsync();
            }
            else
            {
                var builder = Host.CreateApplicationBuilder();
                builder.Logging.ClearProviders();
                ConfigureServices(builder.Services);
                builder.Services.AddAzureMcpServer(new() { Transport = TransportTypes.StdIo });

                using var host = builder.Build();
                await InitializeServicesAsync(host.Services);
                await host.StartAsync();

                parseResult = host.Services.GetRequiredService<ICommandFactory>().RootCommand.Parse(args);
                status = await parseResult.InvokeAsync();

                await host.StopAsync();
            }

            if (status == 0)
            {
                status = (int)HttpStatusCode.OK;
            }

            return status is >= (int)HttpStatusCode.OK and < (int)HttpStatusCode.MultipleChoices ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine(JsonSerializer.Serialize(
                new CommandResponse { Status = HttpStatusCode.InternalServerError, Message = ex.Message, Duration = 0 },
                ModelsJsonContext.Default.CommandResponse));
            return 1;
        }
    }

    internal static void ConfigureServices(IServiceCollection services)
    {
        services.InitializeConfigurationAndOptions(typeof(Program).Assembly);
        services.ConfigureOpenTelemetry();

        services.AddMemoryCache();
        services.AddSingleton<IExternalProcessService, ExternalProcessService>();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleUserCliCacheService(disabled: true);

        foreach (var area in s_areas)
        {
            services.AddSingleton(area);
            area.ConfigureServices(services);
        }

        // Replace only the outbound backend; the real command and error handling stay in place.
        services.Replace(ServiceDescriptor.Singleton<ICliGenerateService>(
            new FakeCliGenerateService(FixtureScenarioResolver.FromEnvironment())));

        services.AddSingleton<IRegistryRoot>(new RegistryRoot());
        services.AddSingleton<IServerInstructionsProvider>(new NullServerInstructionsProvider());
        services.AddSingleton<IConsolidatedToolDefinitionProvider>(new NullConsolidatedToolDefinitionProvider());
        services.AddSingleton<IPluginFileReferenceAllowlistProvider>(new NullPluginFileReferenceAllowlistProvider());
        services.AddSingleton<IPluginSkillNameAllowlistProvider>(new NullPluginSkillNameAllowlistProvider());
    }

    private static async Task InitializeServicesAsync(IServiceProvider serviceProvider)
    {
        await serviceProvider.GetRequiredService<ITelemetryService>().InitializeAsync();
    }
}
