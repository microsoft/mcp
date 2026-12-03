// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.HealthModels;

public sealed class HealthModelBuildOptions : ISubscriptionOption
{
    [Option(Description = "Specify the name of the health model to build or change.")]
    public required string HealthModel { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "Provide one JSON object. Use the CloudHealth API object shapes that 'inspect' returns. Every section is optional. "
        + "Set 'model' to {location, tags, identity}. Set authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules to arrays of {name, properties}. "
        + "Set 'delete' to {<section>: [names]} to delete child resources. The command cannot delete the health model. "
        + "The command merges a resource with the live resource that has the same name. A null value removes a property. An array replaces the live array. To remove a signal, omit it from the entity's complete signals array. "
        + "Example: {\"entities\":[{\"name\":\"web\",\"properties\":{\"displayName\":\"Web\"}}],\"delete\":{\"relationships\":[\"old\"]}}")]
    public required string Manifest { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }
}
