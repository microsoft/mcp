// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceDetailsData(string OperationId, string Timestamp, string? EventId);
