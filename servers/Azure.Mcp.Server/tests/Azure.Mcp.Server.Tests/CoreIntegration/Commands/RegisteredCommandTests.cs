// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server;
using Azure.Mcp.Tools.Compute.Commands.Vmss;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.AutoimportJob;
using Azure.Mcp.Tools.ManagedLustre.Commands.FileSystem.ImportJob;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Commands;

public class RegisteredCommandTests()
{
    [Fact]
    public void AllRegisteredCommands_HaveValidUniqueIds()
    {
        HashSet<Type> commandsWithLegacyInvalidIds =
        [
            typeof(VmssGetCommand),
            typeof(AutoimportJobCancelCommand),
            typeof(AutoimportJobDeleteCommand),
            typeof(ImportJobCancelCommand),
            typeof(ImportJobDeleteCommand),
            typeof(ImportJobGetCommand)
        ];
        var commandFactory = CommandFactoryHelpers.CreateCommandFactory();
        var commandIds = new HashSet<Guid>();

        Assert.NotEmpty(commandFactory.AllCommands);
        Assert.All(commandFactory.AllCommands, entry =>
        {
            if (commandsWithLegacyInvalidIds.Contains(entry.Value.Command.GetType()))
            {
                return;
            }

            Assert.True(Guid.TryParse(entry.Value.Command.Id, out var commandId),
                $"{entry.Key} declares an invalid command ID: '{entry.Value.Command.Id}'.");
            Assert.NotEqual(Guid.Empty, commandId);
            Assert.True(commandIds.Add(commandId),
                $"{entry.Key} declares a duplicate command ID: '{entry.Value.Command.Id}'.");
        });
    }
}
