// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.FileShares;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Lightweight projection of FileShare Snapshot with commonly useful metadata.
/// </summary>
public sealed record FileShareSnapshotInfo(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Type = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? SnapshotTime = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? InitiatorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ResourceGroup = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public FileShareSnapshotInfo() : this(null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a FileShareSnapshotInfo from a FileShareSnapshotResource.
    /// </summary>
    public static FileShareSnapshotInfo FromResource(FileShareSnapshotResource resource)
    {
        var data = resource.Data;
        var resourceGroup = Azure.Core.ResourceIdentifier.Parse(data.Id.ToString()).ResourceGroupName;
        var props = data.Properties;

        return new FileShareSnapshotInfo(
            Id: data.Id.ToString(),
            Name: data.Name,
            Type: data.ResourceType.ToString(),
            SnapshotTime: props?.SnapshotTime,
            InitiatorId: props?.InitiatorId,
            ResourceGroup: resourceGroup
        );
    }
}
