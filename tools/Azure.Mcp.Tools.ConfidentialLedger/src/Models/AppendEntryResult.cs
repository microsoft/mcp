// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.ConfidentialLedger.Models;

public sealed record AppendEntryResult(
    string TransactionId,
    string State); // e.g. Committed / Pending
