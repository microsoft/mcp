// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.ServiceBus.Options.Queue;

public sealed class QueuePeekOptions : BaseQueueOptions, ICursorOption
{
    [Option(Description = ICursorOption.CursorDescription)]
    public string? Cursor { get; set; }

    /// <summary>
    /// Maximum number of messages to peek from queue.
    /// </summary>
    [Option(Description = ServiceBusOptionDefinitions.MaxMessagesDescription)]
    public int? MaxMessages { get; set; }
}
