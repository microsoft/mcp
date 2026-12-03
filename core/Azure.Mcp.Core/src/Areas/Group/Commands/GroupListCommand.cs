// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Core.Areas.Group.Options;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Models.ResourceGroup;

namespace Azure.Mcp.Core.Areas.Group.Commands;

[CommandMetadata(
    Id = "a0049f31-9a32-4b5e-91ec-e7b074fc7246",
    Name = "list",
    Title = "List Resource Groups",
    Description = """
        List all resource groups in a subscription. This command retrieves all resource groups available
        in the specified subscription. Results include resource group names and IDs,
        returned as a JSON array.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    LocalRequired = false,
    Secret = false)]
public sealed class GroupListCommand(ILogger<GroupListCommand> logger, IAzureService azureService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<BaseGroupOptions, GroupListCommand.Result>(subscriptionResolver)
{
    private readonly ILogger<GroupListCommand> _logger = logger;
    private readonly IAzureService _azureService = azureService;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, BaseGroupOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var groups = await _azureService.GetResourceGroups(
                options.Subscription!,
                options.Tenant,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(new(groups ?? []), GroupJsonContext.Default.Result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An exception occurred listing resource groups.");
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record class Result([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<ResourceGroupInfo> Groups);
}
