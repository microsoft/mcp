// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Options;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Fabric.Mcp.Tools.OneLake.Commands.Shortcut;

[CommandMetadata(
    Id = "a1b2c3d4-2001-4000-8000-000000000011",
    Name = "create-shortcut-adls-gen2",
    Title = "Create OneLake Shortcut (ADLS Gen2 Target)",
    Description = """
        Create a shortcut pointing to an Azure Data Lake Storage Gen2 location.
        Requires a connection ID for authentication and a target URL. Requires
        OneLake.ReadWrite.All.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false)]
public sealed class ShortcutCreateAdlsGen2Command(ILogger<ShortcutCreateAdlsGen2Command> logger, IOneLakeService oneLakeService)
    : AuthenticatedCommand<ShortcutCreateAdlsGen2Options, ShortcutCreateAdlsGen2Command.ShortcutCreateAdlsGen2CommandResult>()
{
    private readonly ILogger<ShortcutCreateAdlsGen2Command> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, ShortcutCreateAdlsGen2Options options, CancellationToken cancellationToken)
    {
        try
        {
            var shortcut = new OneLakeShortcut
            {
                Path = options.ShortcutPath,
                Name = options.ShortcutName,
                Target = new ShortcutTarget
                {
                    AdlsGen2 = new AdlsGen2ShortcutTarget
                    {
                        Location = options.TargetLocation,
                        Subpath = options.TargetSubpath,
                        ConnectionId = options.TargetConnectionId
                    }
                }
            };

            var result = await _oneLakeService.CreateShortcutAsync(options.WorkspaceId, options.ItemId, shortcut, options.ShortcutConflictPolicy, cancellationToken);
            context.Response.Results = ResponseResult.Create(
                new ShortcutCreateAdlsGen2CommandResult(result),
                OneLakeJsonContext.Default.ShortcutCreateAdlsGen2CommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating ADLS Gen2 shortcut. Workspace: {Workspace}, Item: {Item}.", options.WorkspaceId, options.ItemId);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record ShortcutCreateAdlsGen2CommandResult([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] OneLakeShortcut Shortcut);
}
