// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Sql.Commands.Database;
using Azure.Mcp.Tools.Sql.Commands.ElasticPool;
using Azure.Mcp.Tools.Sql.Commands.EntraAdmin;
using Azure.Mcp.Tools.Sql.Commands.FirewallRule;
using Azure.Mcp.Tools.Sql.Commands.SensitivityLabel;
using Azure.Mcp.Tools.Sql.Commands.Server;
using Azure.Mcp.Tools.Sql.Models;
using Azure.Mcp.Tools.Sql.Services.Models;

namespace Azure.Mcp.Tools.Sql.Commands;

[JsonSerializable(typeof(DatabaseCreateCommand.DatabaseCreateResult))]
[JsonSerializable(typeof(DatabaseDeleteCommand.DatabaseDeleteResult))]
[JsonSerializable(typeof(DatabaseGetCommand.DatabaseGetListResult))]
[JsonSerializable(typeof(DatabaseRenameCommand.DatabaseRenameResult))]
[JsonSerializable(typeof(DatabaseSku))]
[JsonSerializable(typeof(DatabaseUpdateCommand.DatabaseUpdateResult))]
[JsonSerializable(typeof(ElasticPoolListCommand.ElasticPoolListResult))]
[JsonSerializable(typeof(ElasticPoolPerDatabaseSettings))]
[JsonSerializable(typeof(ElasticPoolSku))]
[JsonSerializable(typeof(EntraAdminListCommand.EntraAdminListResult))]
[JsonSerializable(typeof(FirewallRuleCreateCommand.FirewallRuleCreateResult))]
[JsonSerializable(typeof(FirewallRuleDeleteCommand.FirewallRuleDeleteResult))]
[JsonSerializable(typeof(FirewallRuleListCommand.FirewallRuleListResult))]
[JsonSerializable(typeof(SensitivityLabelListCommand.SensitivityLabelListResult))]
[JsonSerializable(typeof(ServerCreateCommand.ServerCreateResult))]
[JsonSerializable(typeof(ServerDeleteCommand.ServerDeleteResult))]
[JsonSerializable(typeof(ServerGetCommand.ServerGetCommandResult))]
[JsonSerializable(typeof(SqlDatabase))]
[JsonSerializable(typeof(SqlDatabaseData))]
[JsonSerializable(typeof(SqlDatabaseProperties))]
[JsonSerializable(typeof(SqlDatabaseSensitivityLabel))]
[JsonSerializable(typeof(SqlElasticPool))]
[JsonSerializable(typeof(SqlFirewallRuleData))]
[JsonSerializable(typeof(SqlServer))]
[JsonSerializable(typeof(SqlServerAadAdministratorData))]
[JsonSerializable(typeof(SqlServerEntraAdministrator))]
[JsonSerializable(typeof(SqlServerFirewallRule))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class SqlJsonContext : JsonSerializerContext;
