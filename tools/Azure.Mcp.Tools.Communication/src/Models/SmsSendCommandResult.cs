// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Communication.Models;

public sealed record SmsSendCommandResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<SmsResult> Results);
