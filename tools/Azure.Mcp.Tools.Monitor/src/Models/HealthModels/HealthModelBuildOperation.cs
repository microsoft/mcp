// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>What a build may do to an object. The server's policy names these.</summary>
public enum HealthModelBuildOperation
{
    Create,
    Update,
    Delete,
}
