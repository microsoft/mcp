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

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ETag { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<DecisionRule>? DecisionRules { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DataAccessRoleMembers? Members { get; set; }
}

/// <summary>
/// Decision rule within a data access role defining access permissions.
/// </summary>
public sealed class DecisionRule
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Effect { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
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
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TablePath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string>? ColumnNames { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ColumnEffect { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string>? ColumnAction { get; set; }
}

/// <summary>
/// Row-level security constraint for a specific table using a T-SQL predicate.
/// </summary>
public sealed class RowConstraint
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TablePath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Value { get; set; }
}

/// <summary>
/// Scope definition for a decision rule permission.
/// </summary>
public sealed class DecisionRuleScope
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AttributeName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string>? AttributeValueIncludedIn { get; set; }
}

/// <summary>
/// Members of a data access role.
/// </summary>
public sealed class DataAccessRoleMembers
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<FabricItemMember>? FabricItemMembers { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<MicrosoftEntraMember>? MicrosoftEntraMembers { get; set; }
}

/// <summary>
/// A Fabric item member in a data access role.
/// </summary>
public sealed class FabricItemMember
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? SourcePath { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public List<string>? ItemAccess { get; set; }
}

/// <summary>
/// A Microsoft Entra member in a data access role.
/// </summary>
public sealed class MicrosoftEntraMember
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ObjectId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ObjectType { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TenantId { get; set; }
}

/// <summary>
/// Response from the List Data Access Roles API.
/// </summary>
public sealed class DataAccessRoleListResponse
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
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
