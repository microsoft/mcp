// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Areas.Server.Commands;

internal sealed record IgnoreConditionSample(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] bool Deleted);
