// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Support.Models;

namespace Azure.Mcp.Tools.Support.Services;

public interface ISupportService
{
    Task<SupportTicket> CreateTicketAsync(
        string subscription,
        SupportTicketCreateRequest request,
        string? tenant,
        CancellationToken cancellationToken);
}
