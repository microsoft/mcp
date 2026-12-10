// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureBackup.Commands.Backup;
using Azure.Mcp.Tools.AzureBackup.Commands.Container;
using Azure.Mcp.Tools.AzureBackup.Commands.DisasterRecovery;
using Azure.Mcp.Tools.AzureBackup.Commands.Governance;
using Azure.Mcp.Tools.AzureBackup.Commands.Job;
using Azure.Mcp.Tools.AzureBackup.Commands.Operation;
using Azure.Mcp.Tools.AzureBackup.Commands.Policy;
using Azure.Mcp.Tools.AzureBackup.Commands.ProtectableItem;
using Azure.Mcp.Tools.AzureBackup.Commands.ProtectedItem;
using Azure.Mcp.Tools.AzureBackup.Commands.RecoveryPoint;
using Azure.Mcp.Tools.AzureBackup.Commands.ResourceGuard;
using Azure.Mcp.Tools.AzureBackup.Commands.Security;
using Azure.Mcp.Tools.AzureBackup.Commands.Vault;
using Azure.Mcp.Tools.AzureBackup.Commands.Vault.PrivateEndpoint;
using Azure.Mcp.Tools.AzureBackup.Models;

namespace Azure.Mcp.Tools.AzureBackup.Commands;

[JsonSerializable(typeof(BackupContainerInfo))]
[JsonSerializable(typeof(BackupJobErrorInfo))]
[JsonSerializable(typeof(BackupJobInfo))]
[JsonSerializable(typeof(BackupJobTaskInfo))]
[JsonSerializable(typeof(BackupOperationError))]
[JsonSerializable(typeof(BackupOperationInfo))]
[JsonSerializable(typeof(BackupPolicyDetails))]
[JsonSerializable(typeof(BackupPolicyDppDetails))]
[JsonSerializable(typeof(BackupPolicyInfo))]
[JsonSerializable(typeof(BackupStatusCommand.BackupStatusCommandResult))]
[JsonSerializable(typeof(BackupStatusResult))]
[JsonSerializable(typeof(BackupVaultIdentityDetails))]
[JsonSerializable(typeof(BackupVaultInfo))]
[JsonSerializable(typeof(BackupVaultUserAssignedIdentity))]
[JsonSerializable(typeof(ContainerGetCommand.ContainerGetCommandResult))]
[JsonSerializable(typeof(ContainerListAvailableCommand.ContainerListAvailableCommandResult))]
[JsonSerializable(typeof(ContainerRefreshCommand.ContainerRefreshCommandResult))]
[JsonSerializable(typeof(ContainerRegisterCommand.ContainerRegisterCommandResult))]
[JsonSerializable(typeof(DisasterRecoveryEnableCrrCommand.DisasterRecoveryEnableCrrCommandResult))]
[JsonSerializable(typeof(GovernanceFindUnprotectedCommand.GovernanceFindUnprotectedCommandResult))]
[JsonSerializable(typeof(GovernanceImmutabilityCommand.GovernanceImmutabilityCommandResult))]
[JsonSerializable(typeof(GovernanceSoftDeleteCommand.GovernanceSoftDeleteCommandResult))]
[JsonSerializable(typeof(JobGetCommand.JobGetCommandResult))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(List<ResourceGuardInfo>))]
[JsonSerializable(typeof(OperationGetCommand.OperationGetCommandResult))]
[JsonSerializable(typeof(OperationResult))]
[JsonSerializable(typeof(PolicyCreateCommand.PolicyCreateCommandResult))]
[JsonSerializable(typeof(PolicyGetCommand.PolicyGetCommandResult))]
[JsonSerializable(typeof(PolicyUpdateCommand.PolicyUpdateCommandResult))]
[JsonSerializable(typeof(PrivateEndpointApproveRejectCommand.PrivateEndpointApproveRejectCommandResult))]
[JsonSerializable(typeof(PrivateEndpointConnectionInfo))]
[JsonSerializable(typeof(PrivateEndpointCreateCommand.PrivateEndpointCreateCommandResult))]
[JsonSerializable(typeof(PrivateEndpointDeleteCommand.PrivateEndpointDeleteCommandResult))]
[JsonSerializable(typeof(PrivateEndpointGetCommand.PrivateEndpointGetCommandResult))]
[JsonSerializable(typeof(ProtectResult))]
[JsonSerializable(typeof(ProtectableContainerInfo))]
[JsonSerializable(typeof(ProtectableItemInfo))]
[JsonSerializable(typeof(ProtectableItemInquireCommand.ProtectableItemInquireCommandResult))]
[JsonSerializable(typeof(ProtectableItemListCommand.ProtectableItemListCommandResult))]
[JsonSerializable(typeof(ProtectedItemGetCommand.ProtectedItemGetCommandResult))]
[JsonSerializable(typeof(ProtectedItemInfo))]
[JsonSerializable(typeof(ProtectedItemProtectCommand.ProtectedItemProtectCommandResult))]
[JsonSerializable(typeof(ProtectedItemUndeleteCommand.ProtectedItemUndeleteCommandResult))]
[JsonSerializable(typeof(ProtectedItemUpdateProtectionCommand.ProtectedItemUpdateProtectionCommandResult))]
[JsonSerializable(typeof(RecoveryPointGetCommand.RecoveryPointGetCommandResult))]
[JsonSerializable(typeof(RecoveryPointInfo))]
[JsonSerializable(typeof(ResourceGuardCreateCommand.ResourceGuardCreateCommandResult))]
[JsonSerializable(typeof(ResourceGuardDeleteCommand.ResourceGuardDeleteCommandResult))]
[JsonSerializable(typeof(ResourceGuardGetCommand.ResourceGuardGetCommandResult))]
[JsonSerializable(typeof(ResourceGuardInfo))]
[JsonSerializable(typeof(SecurityConfigureEncryptionCommand.SecurityConfigureEncryptionCommandResult))]
[JsonSerializable(typeof(SecurityDisableMuaCommand.SecurityDisableMuaCommandResult))]
[JsonSerializable(typeof(SecurityEnableMuaCommand.SecurityEnableMuaCommandResult))]
[JsonSerializable(typeof(UnprotectedResourceInfo))]
[JsonSerializable(typeof(VaultCreateCommand.VaultCreateCommandResult))]
[JsonSerializable(typeof(VaultCreateResult))]
[JsonSerializable(typeof(VaultGetCommand.VaultGetCommandResult))]
[JsonSerializable(typeof(VaultUpdateCommand.VaultUpdateCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class AzureBackupJsonContext : JsonSerializerContext
{
}
