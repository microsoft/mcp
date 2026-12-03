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
    Id = "a1b2c3d4-2001-4000-8000-000000000005",
    Name = "reset-shortcut-cache",
    Title = "Reset OneLake Shortcut Cache",
    Description = """
        Drop cached shortcut reads for a workspace, forcing the next read to
        re-resolve from the destination. Use sparingly — primarily for debugging
        stale-cache issues. Requires OneLake.ReadWrite.All.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false)]
public sealed class ShortcutResetCacheCommand(ILogger<ShortcutResetCacheCommand> logger, IOneLakeService oneLakeService)
    : AuthenticatedCommand<ShortcutResetCacheOptions, ShortcutResetCacheCommand.ShortcutResetCacheCommandResult>()
{
    private readonly ILogger<ShortcutResetCacheCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, ShortcutResetCacheOptions options, CancellationToken cancellationToken)
    {
        try
        {

            await _oneLakeService.ResetShortcutCacheAsync(options.WorkspaceId, cancellationToken);
            var result = new ShortcutResetCacheCommandResult("Shortcut cache reset successfully.");
            context.Response.Results = ResponseResult.Create(result, OneLakeJsonContext.Default.ShortcutResetCacheCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting shortcut cache. Workspace: {Workspace}.", options.WorkspaceId);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record ShortcutResetCacheCommandResult([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Message);
}

