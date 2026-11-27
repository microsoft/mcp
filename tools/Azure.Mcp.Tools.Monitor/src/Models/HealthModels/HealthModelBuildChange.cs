// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>One value an update changes, at the path of that value in the CloudHealth API object.</summary>
public sealed record HealthModelBuildChange(
    [property: Description("The path of the value, such as properties.signalGroups.azureResource.signals[cpu].evaluationRules.unhealthyRule.threshold.")]
    string Path,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("The live value; absent when the update adds it.")]
    JsonElement? Before,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("The new value; absent when the update removes it.")]
    JsonElement? After);
