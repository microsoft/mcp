// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Options;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Options;

namespace Fabric.Mcp.Tools.OneLake.Commands.Item;

/// <summary>
/// Command to list OneLake items in a workspace using the OneLake DFS (Data Lake File System) API.
/// </summary>
[CommandMetadata(
    Id = "8925d0c4-becf-4b5a-8af1-3e998c1058ec",
    Name = "list-items-dfs",
    Title = "List OneLake Items (Data API)",
    Description = "List one page of OneLake items in a workspace using the OneLake DFS (Data Lake File System) API. Pass nextCursor with the same workspace and recursive option to continue.",
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    LocalRequired = false,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false)]
public sealed class OneLakeItemDataListCommand(ILogger<OneLakeItemDataListCommand> logger, IOneLakeService oneLakeService)
    : AuthenticatedCommand<OneLakeItemDataListOptions, OneLakeItemDataListCommand.OneLakeItemDataListCommandResult>
{
    private readonly ILogger<OneLakeItemDataListCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IOneLakeService _oneLakeService = oneLakeService ?? throw new ArgumentNullException(nameof(oneLakeService));

    public override void ValidateOptions(OneLakeItemDataListOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        if (string.IsNullOrWhiteSpace(options.WorkspaceId) && string.IsNullOrWhiteSpace(options.Workspace))
        {
            const string message = "Workspace identifier is required. Provide --workspace or --workspace-id.";
            validationResult.AddError(message, message);
        }

        if (options.Cursor is not null && options.ContinuationToken is not null)
        {
            const string message = "Provide either --cursor or --continuation-token, not both.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, OneLakeItemDataListOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var workspaceIdentifier = !string.IsNullOrWhiteSpace(options.WorkspaceId)
                ? options.WorkspaceId
                : options.Workspace!;

            var cursor = new PaginationCursor(Id, workspaceIdentifier, options.Recursive ? "true" : "false");
            var page = await _oneLakeService.ListOneLakeItemPathsPageAsync(
                workspaceIdentifier,
                recursive: options.Recursive,
                continuationToken: cursor.Decode(options.Cursor) ?? options.ContinuationToken,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(
                new OneLakeItemDataListCommandResult(page.JsonResponse)
                {
                    NextCursor = cursor.Encode(page.ContinuationToken),
                },
                OneLakeJsonContext.Default.OneLakeItemDataListCommandResult);
        }
        catch (CommandValidationException ex)
        {
            HandleException(context, ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing OneLake items (data API) in workspace {WorkspaceId}.", options.WorkspaceId);
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) =>
        OneLakeCommandValidators.GetErrorMessage(ex, base.GetErrorMessage);

    protected override HttpStatusCode GetStatusCode(Exception ex) =>
        OneLakeCommandValidators.GetStatusCode(ex, base.GetStatusCode);

    public sealed record OneLakeItemDataListCommandResult([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? JsonResponse)
    {
        public string? NextCursor { get; init; }
    }
}

public sealed class OneLakeItemDataListOptions : ICursorOption
{
    [Option(Description = ICursorOption.CursorDescription)]
    public string? Cursor { get; set; }

    [Option(Description = OneLakeOptionDescriptions.WorkspaceId)]
    public string? WorkspaceId { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Workspace)]
    public string? Workspace { get; set; }

    [Option(Description = OneLakeOptionDescriptions.Recursive)]
    public bool Recursive { get; set; }

    [Option(Description = OneLakeOptionDescriptions.ContinuationToken)]
    public string? ContinuationToken { get; set; }
}
