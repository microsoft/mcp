// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceExplorerSpanFilter(int Indent, bool Include, bool Direct, List<TraceExplorerSelection> Value);
