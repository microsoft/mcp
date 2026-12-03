// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Extension.Models;

// Null-valued properties are written to preserve the result contract.
public sealed record CliGenerateResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Command,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string CliType);
