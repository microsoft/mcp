targetScope = 'resourceGroup'

@minLength(3)
@maxLength(20)
@description('The base resource name.')
param baseName string = take(resourceGroup().name, 20)

@description('The location of the resources. Defaults to westus2 because some test subscriptions have no VM SKUs enabled in westus.')
param location string = 'westus2'

@description('The location for the Cosmos DB account and the DPP backup vault. Azure Backup for Cosmos DB (DPP, preview) requires both to be in the same region (and in a preview-enabled region such as eastus2euap or centraluseuap). Defaults to the location parameter; override both parameters when targeting a different preview region.')
param cosmosLocation string = location

@description('The client OID to grant access to test resources.')
param testApplicationOid string

@description('Admin password for the SQL VM used in testing.')
@secure()
param sqlVmAdminPwd string = 'P${newGuid()}!'

@description('The VM size for the SQL VM used in testing.')
param sqlVmSize string = 'Standard_B2als_v2'

@description('Admin password for the Linux VM protected in the VM backup vault.')
@secure()
param backupVmAdminPwd string = 'P${newGuid()}!'

@description('The VM size for the Linux VM protected in the VM backup vault.')
param backupVmSize string = 'Standard_B1ls'

// Recovery Services Vault (RSV) - GeoRedundant for CRR support
resource rsvVault 'Microsoft.RecoveryServices/vaults@2024-04-01' = {
  name: '${baseName}-rsv'
  location: location
  sku: {
    name: 'RS0'
    tier: 'Standard'
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    publicNetworkAccess: 'Enabled'
  }
}

// Set RSV storage config to GeoRedundant (required for Cross-Region Restore)
resource rsvBackupConfig 'Microsoft.RecoveryServices/vaults/backupconfig@2024-04-01' = {
  parent: rsvVault
  name: 'vaultconfig'
  properties: {
    storageModelType: 'GeoRedundant'
  }
}

// Backup Vault (Data Protection / DPP) - GeoRedundant for CRR support
// Note: Cosmos DB (preview) DPP backup requires the vault to be in the same region as the Cosmos DB primary write region.
// `cosmosLocation` defaults to `location`, so by default the DPP vault and the Cosmos DB account are co-located.
// When overriding `cosmosLocation`, set `location` to the same preview-enabled region.
resource dppVault 'Microsoft.DataProtection/backupVaults@2024-04-01' = {
  name: '${baseName}-dpp'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    storageSettings: [
      {
        datastoreType: 'VaultStore'
        type: 'GeoRedundant'
      }
    ]
  }
}

// Backup Contributor role on RSV vault
resource backupContributorRoleDefinition 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '5e467623-bb1f-42f4-a55d-6e525e11384b'
}

resource appBackupContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(backupContributorRoleDefinition.id, testApplicationOid, rsvVault.id)
  scope: rsvVault
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: backupContributorRoleDefinition.id
    description: 'Backup Contributor for ${testApplicationOid}'
  }
}

// Backup Contributor role on DPP vault
resource appDppBackupContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(backupContributorRoleDefinition.id, testApplicationOid, dppVault.id)
  scope: dppVault
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: backupContributorRoleDefinition.id
    description: 'Backup Contributor for ${testApplicationOid}'
  }
}

// ─── Resources for Undelete Tests ───

// Managed Disk for DPP backup + undelete testing
resource testDisk 'Microsoft.Compute/disks@2023-10-02' = {
  name: '${baseName}-disk'
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    creationData: {
      createOption: 'Empty'
    }
    diskSizeGB: 4
  }
}

// Disk Snapshot Contributor role for DPP vault MSI on the resource group
// Required for DPP to take disk snapshots
resource diskSnapshotContributorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '7efff54f-a5b4-42b5-a1c5-5411624893ce' // Disk Snapshot Contributor
}

resource dppDiskSnapshotContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(diskSnapshotContributorRoleDef.id, dppVault.id, resourceGroup().id)
  properties: {
    principalId: dppVault.identity.principalId
    roleDefinitionId: diskSnapshotContributorRoleDef.id
    principalType: 'ServicePrincipal'
    description: 'Disk Snapshot Contributor for DPP vault MSI'
  }
}

// Disk Backup Reader role for DPP vault MSI on the disk
resource diskBackupReaderRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '3e5e47e6-65f7-47ef-90b5-e5dd4d455f24' // Disk Backup Reader
}

resource dppDiskBackupReaderRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(diskBackupReaderRoleDef.id, dppVault.id, testDisk.id)
  scope: testDisk
  properties: {
    principalId: dppVault.identity.principalId
    roleDefinitionId: diskBackupReaderRoleDef.id
    principalType: 'ServicePrincipal'
    description: 'Disk Backup Reader for DPP vault MSI'
  }
}

// Output the resource IDs for the post-deployment script
output diskId string = testDisk.id
output diskName string = testDisk.name
output diskLocation string = testDisk.location

// ─── RSV Undelete Test Resources (Storage Account + File Share) ───

// Storage Account for RSV file share backup + undelete testing
// allowSharedKeyAccess=true is required for RSV file share backup integration.
// Policy requires Reason, ETA, and DisableLocalAuth tags when shared key is enabled.
resource testStorageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: take('${replace(baseName, '-', '')}sa', 24)
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    accessTier: 'Hot'
    allowSharedKeyAccess: true
  }
  tags: {
    DisableLocalAuth: 'false'
    Reason: 'RSV file share backup requires shared key auth'
    ETA: '2027-01-01'
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

resource testFileService 'Microsoft.Storage/storageAccounts/fileServices@2023-05-01' = {
  parent: testStorageAccount
  name: 'default'
}

resource testFileShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: testFileService
  name: '${baseName}-share'
  properties: {
    shareQuota: 1
  }
}

// The post-deployment script soft-deletes the other share's backup for the undelete test.
resource protectionTestShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: testFileService
  name: '${baseName}-protect'
  properties: {
    shareQuota: 1
  }
}

// Storage Account Backup Contributor for the test app on the storage account
resource storageBackupContributorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: 'e5e2a7ff-d759-4cd2-bb51-3152d37e2eb1' // Storage Account Backup Contributor
}

resource appStorageBackupContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageBackupContributorRoleDef.id, testApplicationOid, testStorageAccount.id)
  scope: testStorageAccount
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: storageBackupContributorRoleDef.id
    description: 'Storage Account Backup Contributor for ${testApplicationOid}'
  }
}

output storageAccountId string = testStorageAccount.id
output storageAccountName string = testStorageAccount.name
output fileShareName string = testFileShare.name
output protectionTestShareName string = protectionTestShare.name

// ─── Resources for CosmosDB Backup E2E Tests ───

// Cosmos DB account (NoSQL API) for DPP backup testing
resource cosmosDbAccount 'Microsoft.DocumentDB/databaseAccounts@2024-05-15' = {
  name: take('${replace(baseName, '-', '')}cosmos', 44)
  location: cosmosLocation
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    locations: [
      {
        locationName: cosmosLocation
        failoverPriority: 0
      }
    ]
    consistencyPolicy: {
      defaultConsistencyLevel: 'Session'
    }
    // Continuous backup mode (required for Azure Backup DPP long-term protection)
    backupPolicy: {
      type: 'Continuous'
      continuousModeProperties: {
        tier: 'Continuous7Days'
      }
    }
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

// Cosmos DB Operator role for DPP vault MSI on the Cosmos DB account
// Required for the backup vault to manage backup operations
resource cosmosDbOperatorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '230815da-be43-4aae-9cb4-875f7bd000aa' // Cosmos DB Operator
}

resource dppCosmosDbOperatorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(cosmosDbOperatorRoleDef.id, dppVault.id, cosmosDbAccount.id)
  scope: cosmosDbAccount
  properties: {
    principalId: dppVault.identity.principalId
    roleDefinitionId: cosmosDbOperatorRoleDef.id
    principalType: 'ServicePrincipal'
    description: 'Cosmos DB Operator for DPP vault MSI'
  }
}

// Reader role for DPP vault MSI on the Cosmos DB account resource group
// Some DPP datasources require Reader on the RG
resource readerRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: 'acdd72a7-3385-48ef-bd42-f606fba81ae7' // Reader
}

resource dppReaderOnRgForCosmosDb 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(readerRoleDef.id, dppVault.id, resourceGroup().id, 'cosmosdb')
  properties: {
    principalId: dppVault.identity.principalId
    roleDefinitionId: readerRoleDef.id
    principalType: 'ServicePrincipal'
    description: 'Reader for DPP vault MSI on RG (CosmosDB backup)'
  }
}

// Backup Contributor for the test app on the Cosmos DB account
resource appCosmosDbBackupContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(backupContributorRoleDefinition.id, testApplicationOid, cosmosDbAccount.id)
  scope: cosmosDbAccount
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: backupContributorRoleDefinition.id
    description: 'Backup Contributor for ${testApplicationOid} on CosmosDB'
  }
}

output cosmosDbAccountId string = cosmosDbAccount.id
output cosmosDbAccountName string = cosmosDbAccount.name
output cosmosDbAccountLocation string = cosmosLocation

// ─── SQL VM for ARM-Level Discovery Testing ───
// Low-cost config: 2 vCPUs, at most 8 GB RAM, SQL 2022 Developer (free license), and no public IP.
// The find-unprotected command discovers this VM via ARM Resource Graph as an unprotected resource.
// No RSV container registration is needed — ARM-level discovery finds VMs directly.

resource testVnet 'Microsoft.Network/virtualNetworks@2024-01-01' = {
  name: '${baseName}-vnet'
  location: location
  properties: {
    addressSpace: {
      addressPrefixes: [
        '10.0.0.0/24'
      ]
    }
    subnets: [
      {
        name: 'default'
        properties: {
          addressPrefix: '10.0.0.0/24'
        }
      }
    ]
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

resource sqlVmNic 'Microsoft.Network/networkInterfaces@2024-01-01' = {
  name: '${baseName}-sqlvm-nic'
  location: location
  properties: {
    ipConfigurations: [
      {
        name: 'ipconfig1'
        properties: {
          subnet: {
            id: testVnet.properties.subnets[0].id
          }
          privateIPAllocationMethod: 'Dynamic'
        }
      }
    ]
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

resource sqlVm 'Microsoft.Compute/virtualMachines@2024-03-01' = {
  name: '${baseName}-sqlvm'
  location: location
  properties: {
    hardwareProfile: {
      vmSize: sqlVmSize
    }
    storageProfile: {
      imageReference: {
        publisher: 'MicrosoftSQLServer'
        offer: 'sql2022-ws2022'
        sku: 'sqldev-gen2'
        version: 'latest'
      }
      osDisk: {
        createOption: 'FromImage'
        managedDisk: {
          storageAccountType: 'Standard_LRS'
        }
      }
    }
    osProfile: {
      computerName: take('${replace(baseName, '-', '')}sq', 15)
      adminUsername: 'mcptestadmin'
      adminPassword: sqlVmAdminPwd
    }
    networkProfile: {
      networkInterfaces: [
        {
          id: sqlVmNic.id
        }
      ]
    }
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

output sqlVmId string = sqlVm.id
output sqlVmName string = sqlVm.name
output resourceGroupLocation string = location

// ─── Protected IaaS VM for Read-Path Tests ───
// A small Linux VM protected (by test-resources-post.ps1) in a dedicated RSV, so read tests have a real
// protected item, container and backup jobs. Kept separate from the SQL VM, which must stay unprotected
// for ARM discovery tests and is protected in '-rsv' by the selective disk backup test.
resource backupVmNic 'Microsoft.Network/networkInterfaces@2024-01-01' = {
  name: '${baseName}-backup-vm-nic'
  location: location
  properties: {
    ipConfigurations: [
      {
        name: 'ipconfig1'
        properties: {
          subnet: {
            id: testVnet.properties.subnets[0].id
          }
          privateIPAllocationMethod: 'Dynamic'
        }
      }
    ]
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

resource backupVm 'Microsoft.Compute/virtualMachines@2024-03-01' = {
  name: '${baseName}-backup-vm'
  location: location
  properties: {
    hardwareProfile: {
      vmSize: backupVmSize
    }
    storageProfile: {
      imageReference: {
        publisher: 'Canonical'
        offer: '0001-com-ubuntu-server-jammy'
        sku: '22_04-lts-gen2'
        version: 'latest'
      }
      osDisk: {
        createOption: 'FromImage'
        managedDisk: {
          storageAccountType: 'Standard_LRS'
        }
      }
    }
    osProfile: {
      computerName: '${baseName}-backup-vm'
      adminUsername: 'mcptestadmin'
      adminPassword: backupVmAdminPwd
      linuxConfiguration: {
        disablePasswordAuthentication: false
      }
    }
    networkProfile: {
      networkInterfaces: [
        {
          id: backupVmNic.id
        }
      ]
    }
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

resource vmRsvVault 'Microsoft.RecoveryServices/vaults@2024-04-01' = {
  name: '${baseName}-vmrsv'
  location: location
  sku: {
    name: 'RS0'
    tier: 'Standard'
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    publicNetworkAccess: 'Enabled'
  }
}

resource vmRsvBackupConfig 'Microsoft.RecoveryServices/vaults/backupconfig@2024-04-01' = {
  parent: vmRsvVault
  name: 'vaultconfig'
  properties: {
    storageModelType: 'LocallyRedundant'
  }
}

resource appBackupContributorRoleAssignmentVmRsv 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(backupContributorRoleDefinition.id, testApplicationOid, vmRsvVault.id)
  scope: vmRsvVault
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: backupContributorRoleDefinition.id
    description: 'Backup Contributor for ${testApplicationOid} on VM RSV vault'
  }
}

output backupVmName string = backupVm.name
output vmRsvVaultName string = vmRsvVault.name

// ─── Private Endpoint Test Resources (PR 4) ───
// Dedicated VNet + PE-compatible subnet and a fresh RSV with no protected items,
// no CRR. Required by the `azurebackup vault privateendpoint` command group
// because RSV rejects PE creation on a vault that has protected items.
resource peVnet 'Microsoft.Network/virtualNetworks@2024-01-01' = {
  name: '${baseName}-pe-vnet'
  location: location
  properties: {
    addressSpace: {
      addressPrefixes: [
        '10.10.0.0/24'
      ]
    }
    subnets: [
      {
        // Must have privateEndpointNetworkPolicies=Disabled so PEs can bind.
        name: 'pe-subnet'
        properties: {
          addressPrefix: '10.10.0.0/24'
          privateEndpointNetworkPolicies: 'Disabled'
        }
      }
    ]
  }
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

// Fresh RSV for PE lifecycle tests. LRS + no CRR so the vault has no protected
// items and is eligible for Private Endpoint creation (RSV requires 0 items).
resource rsvPeVault 'Microsoft.RecoveryServices/vaults@2024-04-01' = {
  name: '${baseName}-rsv-pe'
  location: location
  sku: {
    name: 'RS0'
    tier: 'Standard'
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    publicNetworkAccess: 'Enabled'
  }
}

resource rsvPeBackupConfig 'Microsoft.RecoveryServices/vaults/backupconfig@2024-04-01' = {
  parent: rsvPeVault
  name: 'vaultconfig'
  properties: {
    // LocallyRedundant is fine here — the PE tests do not exercise CRR, and PE
    // for SQL/HANA in IaasVM is incompatible with CRR per Learn.
    storageModelType: 'LocallyRedundant'
  }
}

// Backup Contributor on the fresh PE vault for the test app.
resource appBackupContributorRoleAssignmentPe 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(backupContributorRoleDefinition.id, testApplicationOid, rsvPeVault.id)
  scope: rsvPeVault
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: backupContributorRoleDefinition.id
    description: 'Backup Contributor for ${testApplicationOid} on RSV PE vault'
  }
}

// Network Contributor on the PE subnet so the test app can create the
// Microsoft.Network/privateEndpoints resource that binds to it.
resource networkContributorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '4d97b98b-1d4f-4787-a291-c67834d212e7' // Network Contributor
}

resource appNetworkContributorRoleAssignmentPeVnet 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(networkContributorRoleDef.id, testApplicationOid, peVnet.id)
  scope: peVnet
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: networkContributorRoleDef.id
    description: 'Network Contributor for ${testApplicationOid} on PE VNet'
  }
}

output rsvPeVaultName string = rsvPeVault.name
output peSubnetId string = peVnet.properties.subnets[0].id

// ─── Vault Identity + Networking Test Resources ───
// User-assigned managed identity attached to the PE vault by the
// `azurebackup vault update --identity-type ... --user-assigned-identity` test.
resource testUserAssignedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${baseName}-uami'
  location: location
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

// Managed Identity Operator on the UAMI for the test app so it can assign the
// user-assigned identity to the vault (requires the .../assign/action permission).
resource managedIdentityOperatorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: 'f1a07417-d97a-45cb-824c-7a7467783830' // Managed Identity Operator
}

resource appManagedIdentityOperatorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(managedIdentityOperatorRoleDef.id, testApplicationOid, testUserAssignedIdentity.id)
  scope: testUserAssignedIdentity
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: managedIdentityOperatorRoleDef.id
    description: 'Managed Identity Operator for ${testApplicationOid} on test UAMI'
  }
}

output userAssignedIdentityId string = testUserAssignedIdentity.id
output userAssignedIdentityName string = testUserAssignedIdentity.name

// Backup private DNS zone linked by the `azurebackup vault privateendpoint create
// --private-dns-zone-ids` test. Private DNS zones are global resources.
resource backupPrivateDnsZone 'Microsoft.Network/privateDnsZones@2020-06-01' = {
  name: 'privatelink.${baseName}.backup.windowsazure.com'
  location: 'global'
  tags: {
    Owner: 'azurebackup-mcp-tests'
    ServiceName: 'AzureBackup'
    Environment: 'Test'
  }
}

// Private DNS Zone Contributor on the zone for the test app so it can create the
// Private DNS zone group that links the zone to the new Private Endpoint.
resource privateDnsZoneContributorRoleDef 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: 'b12aa53e-6015-4669-85d0-8515ebb3ae7f' // Private DNS Zone Contributor
}

resource appPrivateDnsZoneContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(privateDnsZoneContributorRoleDef.id, testApplicationOid, backupPrivateDnsZone.id)
  scope: backupPrivateDnsZone
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: privateDnsZoneContributorRoleDef.id
    description: 'Private DNS Zone Contributor for ${testApplicationOid} on backup private DNS zone'
  }
}

output backupPrivateDnsZoneId string = backupPrivateDnsZone.id
output backupPrivateDnsZoneName string = backupPrivateDnsZone.name
