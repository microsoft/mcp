# Service Bus peek pagination

The queue and topic subscription peek commands are not currently registered with Azure MCP.
Pagination does not change their registration or message-body format.

Each call peeks at most `maxMessages` messages (default: one). It doesn't remove or settle
messages. A nonempty page returns `nextCursor` for the sequence number after its last
message, unless the sequence number is already at its maximum. The caller passes that
cursor unchanged with the same namespace, entity, tenant and effective message limit.
The next call uses a new receiver, with normal authentication and endpoint validation.

A short page can have a continuation. A cursor gives a position to resume, not a guarantee
that another message exists. An empty peek ends the current traversal. Peeks do not give
a snapshot: messages may be added or removed between calls, and sequence numbers can have
gaps. Queue peeks can include scheduled messages; subscription peeks don't.

See [Browse or peek messages](https://learn.microsoft.com/azure/service-bus-messaging/message-browsing).
