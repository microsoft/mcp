// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ConfidentialLedger.Models;

namespace Azure.Mcp.Tools.ConfidentialLedger;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppendEntryResult))]
[JsonSerializable(typeof(LedgerEntryGetResult))]
public partial class ConfidentialLedgerJsonContext : JsonSerializerContext;
