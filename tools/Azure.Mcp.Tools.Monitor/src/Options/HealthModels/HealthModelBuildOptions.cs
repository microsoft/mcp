// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.HealthModels;

public sealed class HealthModelBuildOptions : ISubscriptionOption
{
    [Option(Description = "The name of the health model to build or change. Its root entity is named the same.")]
    public required string HealthModel { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "The desired state: one JSON object of CloudHealth API objects, as 'inspect' returns them. Every section is optional. "
        + "healthModel: {location, tags, identity}. authenticationSettings, signalDefinitions, entities, relationships, discoveryRules: arrays of {name, properties}. "
        + "An object merges into the live one with the same name (null removes a property; arrays of named objects, such as signals, merge by name) and is created when there is none. "
        + "patches: array of {kind, names, set, remove} that edits the named objects: set is {\"/json/pointer\": value}, remove is [\"/json/pointer\"], "
        + "and a pointer segment that meets an array is an element's name, as in /properties/signalGroups/azureResource/signals/cpu/evaluationRules/unhealthyRule/threshold. "
        + "delete: {<section>: [names]} or {healthModel: true}; deleting an entity deletes its relationships. "
        + "An entity with no properties.canvasPosition gets one from its depth in the relationships. A field the API cannot store is rejected by name.")]
    public required string Manifest { get; set; }

    [Option(Description = "Preview (default) reports the changes and writes nothing. Apply makes them.")]
    public HealthModelBuildMode? Mode { get; set; }

    [Option(Description = "The planId of the preview to apply. Needed when the plan holds a change marked High risk: a delete of anything but a relationship, or a signal or part of one removed from an entity. The apply writes nothing when the plan is no longer that one.")]
    public string? ExpectedPlan { get; set; }

    [Option(Description = "What to list besides the counts: Compact (default unless applied: every change), ErrorsOnly (default when applied: what was blocked, failed or skipped), Summary (nothing), Full (every object with its CloudHealth API object).")]
    public HealthModelBuildOutput? Output { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }
}
