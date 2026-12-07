// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

[CommandMetadata(
    Id = "a3d939f7-a268-4f78-b29a-2043f1b76fd2",
    Name = "test",
    Title = "Test subscription",
    Description = "Local subscription test command.",
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class TestSubscriptionCommand(ITestSubscriptionService service, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<TestSubscriptionOptions, string>(subscriptionResolver)
{
    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, TestSubscriptionOptions options, CancellationToken cancellationToken)
    {
        try
        {
            await service.ExecuteAsync(options.Subscription!, cancellationToken);
        }
        catch (Exception ex)
        {
            HandleException(context, ex);
        }
        return context.Response;
    }
}
