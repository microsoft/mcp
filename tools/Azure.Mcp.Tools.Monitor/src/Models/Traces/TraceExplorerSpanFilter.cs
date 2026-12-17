// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceExplorerSpanFilter(string Id, TraceExplorerSelection[] Value, int Indent, bool Include, bool Direct);
