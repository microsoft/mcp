// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.Monitor.Options.HealthModels;

public sealed class HealthModelBuildOptions : ISubscriptionOption
{
    [Option(Description = "Specify the name of the health model to change.")]
    public required string HealthModel { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public required string ResourceGroup { get; set; }

    [Option(Description = "Provide one JSON object. Every section is optional. "
        + "Set authenticationSettings, signalDefinitions, entities, relationships, and discoveryRules to arrays of {name, properties}. Use the object shapes that 'inspect' returns. "
        + "Set 'delete' to {<section>: [names]} to delete resources. "
        + "The command merges each resource with the live resource that has the same name. A null value removes a property. An array replaces the live array. "
        + "To remove a signal, send the complete signals array of the entity without it. "
        + "Example: {\"entities\":[{\"name\":\"web\",\"properties\":{\"displayName\":\"Web\"}}],\"delete\":{\"relationships\":[\"old\"]}}")]
    public required string Manifest { get; set; }

    [Option(Description = "Specify the Azure region of a new health model, for example swedencentral. Set it only to create the health model. "
        + "The command creates the health model with a system-assigned identity. When the health model exists, its region must be the same.")]
    public string? Location { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }
}
