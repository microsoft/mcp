// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Assessment;

/// <summary>Options for the assessment settings command, which only shows the settings card.</summary>
public sealed class ShowAssessmentSettingsOptions
{
    /// <summary>Gets or sets the target region the user already gave, to prefill the card.</summary>
    [Option(Description = "Optional. Target Azure region the user already gave, such as 'eastus', to prefill the card. Never invent it.")]
    public string? TargetRegion { get; set; }

    /// <summary>Gets or sets the inventory session, which the card passes to the create tool.</summary>
    [Option(Description = "ID of the user's inventory session ('sessionId' from the inventory tools), so the card can start the " +
        "assessment. Pass the latest 'sessionId' in the conversation.")]
    public string? SessionId { get; set; }

    /// <summary>Gets or sets the latest inventory operation of <see cref="SessionId"/>, which the card passes to the create tool.</summary>
    [Option(Description = "The 'operationId' (a GUID) of the latest inventory operation of that session, from the inventory tools.")]
    public string? InventoryOperationId { get; set; }
}
