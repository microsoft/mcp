// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Communication.Models;

public sealed record SmsResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MessageId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? To,
    bool Successful,
    int HttpStatusCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ErrorMessage);
