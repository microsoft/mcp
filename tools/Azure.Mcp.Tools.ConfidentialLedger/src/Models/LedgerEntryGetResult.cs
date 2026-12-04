// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ConfidentialLedger.Models;

public sealed record LedgerEntryGetResult(
    string LedgerName,
    string TransactionId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Contents);
