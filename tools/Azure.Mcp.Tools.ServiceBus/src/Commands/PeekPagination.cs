// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using Azure.Messaging.ServiceBus;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.ServiceBus.Commands;

internal static class PeekPagination
{
    internal static long? Decode(PaginationCursor cursor, string? value)
    {
        var position = cursor.Decode(value);
        if (position is null)
        {
            return null;
        }

        if (!long.TryParse(position, NumberStyles.None, CultureInfo.InvariantCulture, out var sequenceNumber))
        {
            throw new CommandValidationException("--cursor must contain a valid Service Bus resume position. Reuse nextCursor from the previous peek.");
        }

        return sequenceNumber;
    }

    internal static string? Encode(PaginationCursor cursor, IReadOnlyList<ServiceBusReceivedMessage> messages)
    {
        // A short batch can still have more messages. Stop on an empty batch or at the sequence limit.
        return messages.Count > 0 && messages[^1].SequenceNumber < long.MaxValue
            ? cursor.Encode((messages[^1].SequenceNumber + 1).ToString(CultureInfo.InvariantCulture))
            : null;
    }
}
