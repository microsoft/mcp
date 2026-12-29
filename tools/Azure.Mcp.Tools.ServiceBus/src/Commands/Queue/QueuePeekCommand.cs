// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Net;
using Azure.Mcp.Tools.ServiceBus.Options.Queue;
using Azure.Mcp.Tools.ServiceBus.Services;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.ServiceBus.Commands.Queue;

[CommandMetadata(
    Id = "90c32c6c-0732-4079-b657-d5129293c67a",
    Name = "peek",
    Title = "Peek Messages from Service Bus Queue",
    Description = """
        Peek messages from a Service Bus queue without removing them.  Message browsing, or peeking, enables a
        Service Bus client to enumerate all messages in a queue, for diagnostic and debugging purposes.
        The peek operation returns active, locked, deferred, and scheduled messages in the queue.

        Returns message content, properties, and metadata.  Messages remain in the queue after peeking.
        Pass nextCursor with the same arguments to continue browsing. A cursor gives a resume position, not a snapshot or a guarantee of more messages.
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class QueuePeekCommand(ILogger<QueuePeekCommand> logger, IServiceBusService serviceBusService)
    : AuthenticatedCommand<QueuePeekOptions, QueuePeekCommand.QueuePeekCommandResult>
{
    private readonly ILogger<QueuePeekCommand> _logger = logger;
    private readonly IServiceBusService _serviceBusService = serviceBusService;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, QueuePeekOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var maxMessages = options.MaxMessages ?? 1;
            var cursor = new PaginationCursor(Id, options.Namespace, options.Queue, options.Tenant,
                maxMessages.ToString(CultureInfo.InvariantCulture));
            var messages = await _serviceBusService.PeekQueueMessages(
                options.Namespace,
                options.Queue,
                maxMessages,
                PeekPagination.Decode(cursor, options.Cursor),
                options.Tenant,
                cancellationToken);

            messages ??= [];
            context.Response.Results = ResponseResult.Create(
                new(messages) { NextCursor = PeekPagination.Encode(cursor, messages) },
                ServiceBusJsonContext.Default.QueuePeekCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error peeking messages from Service Bus queue");
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        ServiceBusException exception when exception.Reason == ServiceBusFailureReason.MessagingEntityNotFound =>
            $"Queue not found. Please check the queue name and try again.",
        _ => base.GetErrorMessage(ex)
    };

    protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
    {
        ServiceBusException sbEx when sbEx.Reason == ServiceBusFailureReason.MessagingEntityNotFound => HttpStatusCode.NotFound,
        _ => base.GetStatusCode(ex)
    };

    public sealed record QueuePeekCommandResult(List<ServiceBusReceivedMessage> Messages)
    {
        public string? NextCursor { get; init; }
    }
}
