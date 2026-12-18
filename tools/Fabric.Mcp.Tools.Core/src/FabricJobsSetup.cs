// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using Fabric.Mcp.Tools.Core.Commands;
using Fabric.Mcp.Tools.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Fabric.Mcp.Tools.Core;

/// <summary>Exposes Jobs independently while reusing the Fabric services configured by the host's Core area.</summary>
public sealed class FabricJobsSetup() : IAreaSetup
{
    public string Name => "jobs";
    public string Title => "Microsoft Fabric Jobs";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ItemJobInstanceCancelCommand>(static serviceProvider =>
        {
            var command = new ItemJobInstanceCancelCommand(
                serviceProvider.GetRequiredService<ILogger<ItemJobInstanceCancelCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each job cancellation option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemJobInstanceGetCommand>();
        services.AddSingleton<ItemJobInstanceListCommand>(static serviceProvider =>
        {
            var command = new ItemJobInstanceListCommand(
                serviceProvider.GetRequiredService<ILogger<ItemJobInstanceListCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each job listing option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemJobRunCommand>(static serviceProvider =>
        {
            var command = new ItemJobRunCommand(
                serviceProvider.GetRequiredService<ILogger<ItemJobRunCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each job submission option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemScheduleCreateCommand>(static serviceProvider =>
        {
            var command = new ItemScheduleCreateCommand(
                serviceProvider.GetRequiredService<ILogger<ItemScheduleCreateCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            ConfigureScheduleMutationOptions(command.GetCommand(), "creation");
            return command;
        });
        services.AddSingleton<ItemScheduleDeleteCommand>(static serviceProvider =>
        {
            var command = new ItemScheduleDeleteCommand(
                serviceProvider.GetRequiredService<ILogger<ItemScheduleDeleteCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each schedule deletion option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemScheduleGetCommand>(static serviceProvider =>
        {
            var command = new ItemScheduleGetCommand(
                serviceProvider.GetRequiredService<ILogger<ItemScheduleGetCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each schedule lookup option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemScheduleListCommand>(static serviceProvider =>
        {
            var command = new ItemScheduleListCommand(
                serviceProvider.GetRequiredService<ILogger<ItemScheduleListCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            var definition = command.GetCommand();
            definition.Validators.Add(result =>
            {
                if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
                {
                    result.AddError("Specify each schedule listing option at most once.");
                }
            });
            return command;
        });
        services.AddSingleton<ItemScheduleUpdateCommand>(static serviceProvider =>
        {
            var command = new ItemScheduleUpdateCommand(
                serviceProvider.GetRequiredService<ILogger<ItemScheduleUpdateCommand>>(),
                serviceProvider.GetRequiredService<IFabricCoreService>());
            ConfigureScheduleMutationOptions(command.GetCommand(), "update");
            return command;
        });
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var jobs = new CommandGroup(Name,
            "Microsoft Fabric item jobs and schedules, addressed by explicit workspace, item, job-instance, or schedule " +
            "IDs. Run, cancel, get, or list jobs; get, list, create, update, or delete schedules. Runs may consume compute " +
            "or change data. Run, cancel, and schedule writes require the relevant permissions and consent. Run and cancel " +
            "return acceptance receipts, not final state; cancellation may not roll back work. Deleting a schedule does not " +
            "cancel running jobs. Before consent, confirm timing: an enabled schedule with a past start time may run " +
            "immediately. Schedule updates replace the full configuration, not a partial patch; set enabled explicitly. " +
            "Disabling a schedule does not cancel existing jobs. Do not assume omitted execution data is preserved or " +
            "cleared. Schedule configuration and " +
            "execution data may be sensitive; obtain consent before disclosure, even in read-only mode. No tool polls or " +
            "retries; after an uncertain write, inspect the target before another attempt. Verify asynchronous outcomes with " +
            "job-status tools; use distinct schedule, job-instance, and operation IDs.");
        jobs.AddCommand<ItemJobInstanceCancelCommand>(serviceProvider);
        jobs.AddCommand<ItemJobInstanceGetCommand>(serviceProvider);
        jobs.AddCommand<ItemJobInstanceListCommand>(serviceProvider);
        jobs.AddCommand<ItemScheduleCreateCommand>(serviceProvider);
        jobs.AddCommand<ItemScheduleDeleteCommand>(serviceProvider);
        jobs.AddCommand<ItemScheduleGetCommand>(serviceProvider);
        jobs.AddCommand<ItemScheduleListCommand>(serviceProvider);
        jobs.AddCommand<ItemScheduleUpdateCommand>(serviceProvider);
        jobs.AddCommand<ItemJobRunCommand>(serviceProvider);
        return jobs;
    }

    private static void ConfigureScheduleMutationOptions(Command definition, string operation)
    {
        if (definition.Options.Single(static option => option.Name == "--enabled") is not Option<bool> enabled ||
            !enabled.Required)
        {
            throw new InvalidOperationException($"Schedule {operation} requires Boolean --enabled without a default.");
        }
        // A bool flag's implicit false default is not explicit scheduling intent.
        enabled.DefaultValueFactory = null;
        enabled.Arity = ArgumentArity.ExactlyOne;
        definition.Validators.Add(result =>
        {
            if (definition.Options.Any(option => result.GetResult(option) is { IdentifierTokenCount: > 1 }))
            {
                result.AddError($"Specify each schedule {operation} option at most once.");
            }
            var value = result.GetResult(enabled);
            if (value is null || value.Implicit || value.Tokens.Count != 1 || !bool.TryParse(value.Tokens[0].Value, out _))
            {
                result.AddError("Specify --enabled with an explicit true or false value.");
            }
        });
    }
}
