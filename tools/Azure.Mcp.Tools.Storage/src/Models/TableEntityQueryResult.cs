// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Azure.Mcp.Tools.Storage.Models;

public sealed record TableEntityQueryResult(List<JsonElement> Entities, string? ContinuationToken);
