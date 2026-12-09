// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceExplorerTraceFilter(int Indent, List<TraceExplorerSelection> Value);
