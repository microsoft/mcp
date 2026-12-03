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
    Id = "a1b2c3d4-2001-4000-8000-000000000012",
    Name = "create-shortcut-amazon-s3",
    Title = "Create OneLake Shortcut (Amazon S3 Target)",
    Description = """
        Create a shortcut pointing to an Amazon S3 location. Requires a connection
        ID for authentication and a target URL. Requires OneLake.ReadWrite.All.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false)]
public sealed class ShortcutCreateAmazonS3Command(ILogger<ShortcutCreateAmazonS3Command> logger, IOneLakeService oneLakeService)
    : AuthenticatedCommand<ShortcutCreateAmazonS3Options, ShortcutCreateAmazonS3Command.ShortcutCreateAmazonS3CommandResult>()
{
    private readonly ILogger<ShortcutCreateAmazonS3Command> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, ShortcutCreateAmazonS3Options options, CancellationToken cancellationToken)
    {
        try
        {
            var shortcut = new OneLakeShortcut
            {
                Path = options.ShortcutPath,
                Name = options.ShortcutName,
                Target = new ShortcutTarget
                {
                    AmazonS3 = new AmazonS3ShortcutTarget
                    {
                        Location = options.TargetLocation,
                        Subpath = options.TargetSubpath,
                        ConnectionId = options.TargetConnectionId
                    }
                }
            };

            var result = await _oneLakeService.CreateShortcutAsync(options.WorkspaceId, options.ItemId, shortcut, options.ShortcutConflictPolicy, cancellationToken);
            context.Response.Results = ResponseResult.Create(
                new ShortcutCreateAmazonS3CommandResult(result),
                OneLakeJsonContext.Default.ShortcutCreateAmazonS3CommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating Amazon S3 shortcut. Workspace: {Workspace}, Item: {Item}.", options.WorkspaceId, options.ItemId);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record ShortcutCreateAmazonS3CommandResult([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] OneLakeShortcut Shortcut);
}
