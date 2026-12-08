// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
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
using Microsoft.Mcp.Core.Services.Host;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Core.Services.Time;

internal class Program
{
    private static IAreaSetup[] Areas = RegisterAreas();

    private static async Task<int> Main(string[] args)
    {
        try
        {
            ServerStartCommand.ConfigureServices = ConfigureServices;
            ServerStartCommand.InitializeServicesAsync = InitializeServicesAsync;

            ServiceCollection services = new();
            ConfigureServices(services);

            services.AddLogging(builder =>
            {
                builder.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
                builder.SetMinimumLevel(LogLevel.Information);
            });

            var serviceProvider = services.BuildServiceProvider();
            await InitializeServicesAsync(serviceProvider);

            var commandFactory = serviceProvider.GetRequiredService<ICommandFactory>();
            var rootCommand = commandFactory.RootCommand;
            var parseResult = rootCommand.Parse(args);
            var command = parseResult.CommandResult.Command;
            int status = 0;

            if (command is ExtendedCommand extendedCommand &&
                (extendedCommand.BaseCommand is ServerStartCommand || extendedCommand.BaseCommand is PluginTelemetryCommand))
            {
                // One of the special commands that need to be handled differently.
                status = await parseResult.InvokeAsync();
            }
            else
            {
                // Command wasn't one of the registered ServerSetup commands, so bind up a Host of all the services
                // to run the command.
                var builder = Host.CreateApplicationBuilder();
                builder.Logging.ClearProviders();
                builder.Logging.AddEventSourceLogger();
                ConfigureServices(builder.Services);
                builder.Services.AddAzureMcpServer(new()
                {
                    Transport = TransportTypes.StdIo
                });

                using var host = builder.Build();

                await InitializeServicesAsync(host.Services);
                await host.StartAsync();

                commandFactory = host.Services.GetRequiredService<ICommandFactory>();
                rootCommand = commandFactory.RootCommand;
                parseResult = rootCommand.Parse(args);

                status = await parseResult.InvokeAsync();

                await host.StopAsync();
                await host.WaitForShutdownAsync();
            }

            if (status == 0)
            {
                status = (int)HttpStatusCode.OK;
            }

            return (status >= (int)HttpStatusCode.OK && status < (int)HttpStatusCode.MultipleChoices) ? 0 : 1;
        }
        catch (Exception ex)
        {
            WriteResponse(new CommandResponse
            {
                Status = HttpStatusCode.InternalServerError,
                Message = ex.Message,
                Duration = 0
            });
            return 1;
        }
    }
    private static IAreaSetup[] RegisterAreas()
    {

        return [
            // Register core areas
            new Microsoft.Mcp.Core.Areas.Server.ServerSetup(),
            new Microsoft.Mcp.Core.Areas.Tools.ToolsSetup(),
            // Register Fabric areas
            new Fabric.Mcp.Tools.Docs.FabricDocsSetup(),
            new Fabric.Mcp.Tools.OneLake.FabricOneLakeSetup(),
            new Fabric.Mcp.Tools.Core.FabricCoreSetup(),
            new Fabric.Mcp.Tools.Core.FabricJobsSetup(),
            new Fabric.Mcp.Tools.DataFactory.DataFactoryAreaSetup(),
        ];
    }

    private static void WriteResponse(CommandResponse response)
    {
        Console.WriteLine(JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse));
    }

    /// <summary>
    /// <para>
    /// Configures services for dependency injection.
    /// </para>
    /// <para>
    /// WARNING: This method is being used for TWO DEPENDENCY INJECTION CONTAINERS:
    /// </para>
    /// <list type="number">
    /// <item>
    /// <see cref="Main"/>'s command picking: The container used to populate instances of
    /// <see cref="IBaseCommand"/> and selected by <see cref="CommandFactory"/>
    /// based on the command line input. This container is a local variable in
    /// <see cref="Main"/>, and it is not tied to
    /// <c>Microsoft.Extensions.Hosting.IHostBuilder</c> (stdio) nor any
    /// <c>Microsoft.AspNetCore.Hosting.IWebHostBuilder</c> (http).
    /// </item>
    /// <item>
    /// <see cref="ServerStartCommand"/>'s execution: The container is created by some
    /// dynamically created <c>Microsoft.Extensions.Hosting.IHostBuilder</c> (stdio) or
    /// <c>Microsoft.AspNetCore.Hosting.IWebHostBuilder</c> (http). While the
    /// <see cref="IBaseCommand.ExecuteAsync"/>instance of <see cref="ServerStartCommand"/>
    /// is created by the first container, this second container it creates and runs is
    /// built separately during <see cref="ServerStartCommand.ExecuteAsync"/>. Thus, this
    /// container is built and this <see cref="ConfigureServices"/> method is called sometime
    /// during that method execution.
    /// </item>
    /// </list>
    /// <para>
    /// DUE TO THIS DUAL USAGE, PLEASE BE VERY CAREFUL WHEN MODIFYING THIS METHOD. This
    /// method may have some expectations, but it and all methods it calls must be safe for
    /// both the stdio and http transport modes.
    /// </para>
    /// <para>
    /// For example, most <see cref="IBaseCommand"/> instances take an indirect dependency
    /// on <see cref="IAzureService"/> or <see cref="ICacheService"/>, both of which have
    /// transport-specific implementations. This method can add the stdio-specific
    /// implementation to allow the first container (used for command picking) to work,
    /// but such transport-specific registrations must be overridden within
    /// <see cref="ServerStartCommand.ExecuteAsync"/> with the appropriate
    /// transport-specific implementation based on command line arguments.
    /// </para>
    /// <para>
    /// This large doc comment is copy/pasta in each Program.cs file of this repo, so if
    /// you're reading this, please keep them in sync and/or add specific warnings per
    /// project if needed. Below is the list of known differences:
    /// </para>
    /// <list type="bullet">
    /// <item>No differences. This is also copy/pasta as a placeholder for this project.</item>
    /// </list>
    /// </summary>
    /// <param name="services">A service collection.</param>
    internal static void ConfigureServices(IServiceCollection services)
    {
        var thisAssembly = typeof(Program).Assembly;

        services.InitializeConfigurationAndOptions(thisAssembly);
        services.ConfigureOpenTelemetry();

        services.AddMemoryCache();
        services.AddSingleton<IExternalProcessService, ExternalProcessService>();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<ICommandFactory, CommandFactory>();

        // !!! WARNING !!!
        // stdio-transport-specific implementations of ICacheService.
        // The http-transport-specific implementations and configurations must be registered
        // within ServerStartCommand.ExecuteAsync().
        services.AddHttpClientServices();
        services.AddSingleUserCliCacheService(disabled: true);

        foreach (var area in Areas)
        {
            services.AddSingleton(area);
            area.ConfigureServices(services);
        }

        // There's no need to use assembly resource based registration if we know we have an empty registry.
        services.AddSingleton<IRegistryRoot>(new RegistryRoot());

        // Until there are server instructions to provide, just use an empty provider
        services.AddSingleton<IServerInstructionsProvider>(new NullServerInstructionsProvider());

        // Until there is a consolidated tool list, just use an empty provider
        services.AddSingleton<IConsolidatedToolDefinitionProvider>(new NullConsolidatedToolDefinitionProvider());

        // Plugin telemetry is not supported in Fabric - register no-op providers
        services.AddSingleton<IPluginFileReferenceAllowlistProvider>(new NullPluginFileReferenceAllowlistProvider());
        services.AddSingleton<IPluginSkillNameAllowlistProvider>(new NullPluginSkillNameAllowlistProvider());
    }

    internal static async Task InitializeServicesAsync(IServiceProvider serviceProvider)
    {
        // Perform any initialization before starting the service.
        // If the initialization operation fails, do not continue because we do not want
        // invalid telemetry published.
        var telemetryService = serviceProvider.GetRequiredService<ITelemetryService>();
        await telemetryService.InitializeAsync();
    }
}
