// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Support.Commands.Ticket;
using Azure.Mcp.Tools.Support.Models;

namespace Azure.Mcp.Tools.Support.Commands;

[JsonSerializable(typeof(TicketCreateCommand.TicketCreateCommandResult))]
[JsonSerializable(typeof(SupportTicket))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class SupportJsonContext : JsonSerializerContext;
