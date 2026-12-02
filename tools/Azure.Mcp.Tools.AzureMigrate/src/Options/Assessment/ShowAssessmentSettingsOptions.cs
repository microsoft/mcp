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
}
