// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

internal sealed record TraceExplorerState(string TraceAccountId, TraceExplorerFilters Traces);
