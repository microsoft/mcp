// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.Traces;

public sealed record TracePortalLinkResult(string View, string Url, string? ScopeNotice = null);
