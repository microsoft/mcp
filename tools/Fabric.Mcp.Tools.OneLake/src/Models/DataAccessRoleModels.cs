// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

/// <summary>
/// Represents a data access role defined on a OneLake item.
/// </summary>
public sealed class DataAccessRole
{
    public string Name { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    [JsonPropertyName("eTag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ETag { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; set; }

    public List<DecisionRule>? DecisionRules { get; set; }

    public DataAccessRoleMembers? Members { get; set; }
}

/// <summary>
/// Decision rule within a data access role defining access permissions.
/// </summary>
public sealed class DecisionRule
{
    public string? Effect { get; set; }

    public List<DecisionRuleScope>? Permission { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Constraints? Constraints { get; set; }
}

/// <summary>
/// Row and column constraints for a decision rule (row/column level security).
/// </summary>
public sealed class Constraints
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ColumnConstraint>? Columns { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RowConstraint>? Rows { get; set; }
}

/// <summary>
/// Column-level security constraint for a specific table.
/// </summary>
public sealed class ColumnConstraint
{
    public string? TablePath { get; set; }

    public List<string>? ColumnNames { get; set; }

    public string? ColumnEffect { get; set; }

    public List<string>? ColumnAction { get; set; }
}

/// <summary>
/// Row-level security constraint for a specific table using a T-SQL predicate.
/// </summary>
public sealed class RowConstraint
{
    public string? TablePath { get; set; }

    public string? Value { get; set; }
}

/// <summary>
/// Scope definition for a decision rule permission.
/// </summary>
public sealed class DecisionRuleScope
{
    public string? AttributeName { get; set; }

    public List<string>? AttributeValueIncludedIn { get; set; }
}

/// <summary>
/// Members of a data access role.
/// </summary>
public sealed class DataAccessRoleMembers
{
    public List<FabricItemMember>? FabricItemMembers { get; set; }

    public List<MicrosoftEntraMember>? MicrosoftEntraMembers { get; set; }
}

/// <summary>
/// A Fabric item member in a data access role.
/// </summary>
public sealed class FabricItemMember
{
    public string? SourcePath { get; set; }

    public List<string>? ItemAccess { get; set; }
}

/// <summary>
/// A Microsoft Entra member in a data access role.
/// </summary>
public sealed class MicrosoftEntraMember
{
    public string? ObjectId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ObjectType { get; set; }

    public string? TenantId { get; set; }
}

/// <summary>
/// Response from the List Data Access Roles API.
/// </summary>
public sealed class DataAccessRoleListResponse
{
    public List<DataAccessRole>? Value { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContinuationToken { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContinuationUri { get; set; }
}

/// <summary>
/// Request body for the PUT Data Access Roles API (bulk replace). Only 'value' is accepted.
/// </summary>
public sealed class DataAccessRolePutRequest
{
    public List<DataAccessRole> Value { get; set; } = [];
}
