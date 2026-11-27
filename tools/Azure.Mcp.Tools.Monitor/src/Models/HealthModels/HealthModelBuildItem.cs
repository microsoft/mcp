// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>
/// The objects a build covers that share one outcome: what it did, or would do, to each. They have the same kind, action,
/// changes, risk and error, so a bulk update that changes one value of 27 entities is one item with 27 names.
/// <see cref="Resource"/> is the CloudHealth API object itself, and with it an item holds one name. The other fields are the tool's own.
/// </summary>
public sealed record HealthModelBuildItem(
    [property: Description("The manifest section of the objects: healthModel, authenticationSettings, signalDefinitions, entities, relationships or discoveryRules.")]
    string Kind,
    HealthModelBuildAction Action,
    [property: Description("The names of the objects.")]
    List<string> Names,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("What an Update changes in each of the objects: the live and the new value at each changed path.")]
    List<HealthModelBuildChange>? Changes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("High when the change needs a previewed plan to be applied; absent when Low.")]
    HealthModelBuildRisk? Risk = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("Why the item is Blocked, Failed or Skipped.")]
    string? Error = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("With output Full: the object the SDK sends, or in an applied build the object the service returned, as the CloudHealth API shapes it.")]
    JsonElement? Resource = null);
