// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureMigrate.Options.Assessment;

/// <summary>
/// Options for the assessment status command. Nothing is stored on the server: every value comes from 'nextStatusParameters' of the
/// previous create or status result, and none of them is a SAS URL.
/// </summary>
public sealed class GetAssessmentStatusOptions
{
    /// <summary>Gets or sets the inventory session, exported again for the on-premises cost and HA evaluation.</summary>
    [Option(Description = "Required. ID of the user's inventory session, from 'nextStatusParameters'.")]
    public string? SessionId { get; set; }

    /// <summary>Gets or sets the assessment name, for display only.</summary>
    [Option(Description = "Optional. Name of the assessment, from 'nextStatusParameters'.")]
    public string? AssessmentName { get; set; }

    /// <summary>Gets or sets the machine assessment operation id.</summary>
    [Option(Description = "Required. Machine assessment operation ID (GUID), from 'nextStatusParameters'.")]
    public string? MachineOperationId { get; set; }

    /// <summary>Gets or sets the SQL assessment operation id.</summary>
    [Option(Description = "Optional. SQL assessment operation ID (GUID), from 'nextStatusParameters' when present.")]
    public string? SqlOperationId { get; set; }

    /// <summary>Gets or sets the HA report operation id.</summary>
    [Option(Description = "Optional. HA report operation ID, from 'nextStatusParameters' when present.")]
    public string? HaOperationId { get; set; }
}
