// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.CommandLine.Parsing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Services.Caching;
using Microsoft.Mcp.Core.Services.Host;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Core.Services.Time;
using NSubstitute;

namespace Azure.Mcp.Core.Tests.Areas.Server;

internal static class CommandFactoryHelpers
{
    public static ICommandFactory CreateCommandFactory(IServiceProvider? serviceProvider = default)
    {
        IAreaSetup[] areaSetups = GetAreaSetups();

        var services = serviceProvider ?? CreateDefaultServiceProvider();
        var logger = services.GetRequiredService<ILogger<CommandFactory>>();
        var configurationOptions = Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
        {
            Name = "Test Server",
            ShortName = "test",
            Version = "Test Version",
            DisplayName = "Test Display",
            Description = "Test Description",
            RootCommandGroupName = "azmcp"
        });
        var telemetryService = services.GetService<ITelemetryService>() ?? new NoopTelemetryService();
        var commandFactory = new CommandFactory(services, areaSetups, telemetryService, configurationOptions, logger);

        return commandFactory;
    }

    public static IServiceProvider CreateDefaultServiceProvider()
    {
        return SetupCommonServices().BuildServiceProvider();
    }

    public static IServiceCollection SetupCommonServices()
    {
        IAreaSetup[] areaSetups = GetAreaSetups();

        var builder = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ITelemetryService, NoopTelemetryService>()
            .AddSingleton(Substitute.For<IAzureService>())
            .AddSingleton(Substitute.For<IHttpClientFactory>())
            .AddSingleton(Substitute.For<ICacheService>())
            .AddSingleton(Substitute.For<IDateTimeProvider>())
            .AddSingleton(Substitute.For<IExternalProcessService>())
            .AddSingleton(Substitute.For<IAzureTokenCredentialProvider>())
            .AddSingleton(Substitute.For<IAzureCloudConfiguration>())
            .AddSingleton(Substitute.For<ISubscriptionResolver>())
            .AddSingleton(Substitute.For<IPluginFileReferenceAllowlistProvider>())
            .AddSingleton(Substitute.For<IPluginSkillNameAllowlistProvider>());

        builder.AddHostServices();

        foreach (var area in areaSetups)
        {
            area.ConfigureServices(builder);
        }

        return builder;
    }

    private static IAreaSetup[] GetAreaSetups()
    {
        return
        [
            CreateArea("storage", ("account", ["get", "create"])),
            CreateArea("keyvault", ("secret", ["get"]), ("key", ["get"])),
            CreateArea("appconfig", ("kv", ["set"]), ("account", ["list"])),
            CreateArea("subscription", (null, ["list"])),
            CreateArea("appservice", ("webapp", ["get"])),
            new ServerSetup()
        ];
    }

    private static IAreaSetup CreateArea(string name, params (string? Group, string[] Commands)[] definitions)
    {
        var area = Substitute.For<IAreaSetup>();
        area.Name.Returns(name);
        area.RegisterCommands(Arg.Any<IServiceProvider>()).Returns(_ =>
        {
            var group = new CommandGroup(name, $"Local {name} test commands");
            foreach (var (subGroupName, commands) in definitions)
            {
                var target = group;
                if (subGroupName is not null)
                {
                    target = new CommandGroup(subGroupName, $"Local {subGroupName} test commands");
                    group.AddSubGroup(target);
                }

                foreach (var commandName in commands)
                {
                    var command = Substitute.For<IBaseCommand>();
                    var definition = new Command(commandName, "Local command fixture with string, boolean, and array options.");
                    definition.Options.Add(new Option<string>("--subscription") { Description = "Subscription for the test." });
                    definition.Options.Add(new Option<bool>("--enabled") { Description = "Enable the test setting." });
                    definition.Options.Add(new Option<string[]>("--tags") { Description = "Tags for the test." });
                    command.Name.Returns(commandName);
                    command.NamespaceOperationName.Returns((string?)null);
                    command.Title.Returns($"Local {commandName} command");
                    var commandId = new Guid(SHA256.HashData(
                        Encoding.UTF8.GetBytes($"{name}_{subGroupName}_{commandName}")).AsSpan(0, 16)).ToString();
                    command.Id.Returns(commandId);
                    command.GetCommand().Returns(definition);
                    command.Metadata.Returns(new ToolMetadata
                    {
                        Destructive = false,
                        ReadOnly = commandName != "create" && commandName != "set"
                    });
                    command.Validate(Arg.Any<CommandResult>(), Arg.Any<CommandResponse?>()).Returns(new ValidationResult());
                    command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
                        .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Local command executed." });
                    target.AddCommand(command);
                }
            }
            return group;
        });
        return area;
    }
}
