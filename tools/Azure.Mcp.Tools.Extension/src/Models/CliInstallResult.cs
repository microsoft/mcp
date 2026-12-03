// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Extension.Models;

// Null-valued properties are written to preserve the result contract.
public sealed record CliInstallResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string InstallationInstructions,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string CliType);
