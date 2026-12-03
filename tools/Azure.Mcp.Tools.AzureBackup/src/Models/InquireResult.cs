// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record InquireResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Container,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Message);
