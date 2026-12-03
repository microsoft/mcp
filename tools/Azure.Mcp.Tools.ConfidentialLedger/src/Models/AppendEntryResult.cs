// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ConfidentialLedger.Models;

public sealed record AppendEntryResult(
    [property: JsonPropertyName("transactionId"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string TransactionId,
    [property: JsonPropertyName("state"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string State); // e.g. Committed / Pending
