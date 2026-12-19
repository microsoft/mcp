// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Sql.Models;

/// <summary>
/// Represents the current sensitivity label on a column of an Azure SQL database.
/// </summary>
public record SqlDatabaseSensitivityLabel(
    string? SchemaName,
    string? TableName,
    string? ColumnName,
    string? LabelName,
    string? LabelId,
    string? InformationType,
    string? InformationTypeId,
    string? Rank
);
