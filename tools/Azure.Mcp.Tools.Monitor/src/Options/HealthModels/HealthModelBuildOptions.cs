// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.HealthModels;

public sealed class HealthModelBuildOptions : ISubscriptionOption
{
    [Option(Description = "The name of the health model to build or change.")]
    public required string HealthModel { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "One JSON object that contains CloudHealth API objects in the shapes returned by 'inspect'. Every section is optional. "
        + "Set 'healthModel' to {location, tags, identity}. Set authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules to arrays of {name, properties}. "
        + "Set 'delete' to {<section>: [names]} for any child resource section. The health model itself cannot be deleted. "
        + "A resource merges into the live resource with the same name. A null value removes a property. An array replaces the live array. To remove a signal, send the entity's signals array without that signal. "
        + "Example: {\"entities\":[{\"name\":\"web\",\"properties\":{\"displayName\":\"Web\"}}],\"delete\":{\"relationships\":[\"old\"]}}")]
    public required string Manifest { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }
}
