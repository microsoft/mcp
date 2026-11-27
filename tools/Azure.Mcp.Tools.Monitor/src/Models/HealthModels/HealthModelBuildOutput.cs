// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>How much of a build the result lists. The counts are always there.</summary>
public enum HealthModelBuildOutput
{
    /// <summary>Every object that changes, without its body. The default when nothing was written.</summary>
    Compact,

    /// <summary>Only the objects that are Blocked, Failed or Skipped. The default after an apply.</summary>
    ErrorsOnly,

    /// <summary>The counts alone.</summary>
    Summary,

    /// <summary>Every object, unchanged ones too, each with its body: what would be sent, or what the service returned.</summary>
    Full,
}
