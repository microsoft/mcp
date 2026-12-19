// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.Models;

namespace Azure.Mcp.Tools.FileShares.Models;

/// <summary>
/// Represents Azure Resource Manager system metadata for created/modified tracking.
/// Per ARM specification, systemData is automatically managed and tracks:
/// - Creator and creation timestamp
/// - Last modifier and modification timestamp
/// - Creator/modifier types (User, Application, ManagedIdentity, Key)
/// </summary>
public sealed record SystemDataSchema(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? CreatedBy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? CreatedByType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? CreatedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastModifiedBy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LastModifiedByType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTime? LastModifiedAt = null)
{
    /// <summary>
    /// Default constructor for deserialization.
    /// </summary>
    public SystemDataSchema() : this(null, null, null, null, null, null) { }

    /// <summary>
    /// Creates a SystemDataSchema from SystemData.
    /// </summary>
    public static SystemDataSchema FromSystemData(SystemData systemData)
    {
        return new SystemDataSchema(
            systemData.CreatedBy,
            systemData.CreatedByType?.ToString(),
            systemData.CreatedOn?.DateTime,
            systemData.LastModifiedBy,
            systemData.LastModifiedByType?.ToString(),
            systemData.LastModifiedOn?.DateTime
        );
    }
}
