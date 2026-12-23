// cspell:ignore hcadmin smalldisk uefi
targetScope = 'resourceGroup'

@minLength(3)
@maxLength(24)
@description('The base resource name.')
param baseName string = resourceGroup().name

@description('The location of the resources. By default, this is the same as the resource group.')
param location string = resourceGroup().location

@description('The fault that test-resources-post.ps1 injects after verifying a healthy baseline; none leaves the lab healthy as a control.')
@allowed([
  'storage-firewall'
  'missing-rbac'
  'none'
])
param faultMode string = 'storage-firewall'

@description('Deploys a Windows Server VM that test-resources-post.ps1 registers as a File Sync server with a server endpoint, so faults surface as real sync errors.')
param withServer bool = true

@description('The region for the registered server VM and its network. A File Sync server can be in any region; the default avoids eastus VM capacity restrictions.')
param serverLocation string = 'westus2'

@description('The VM size for the registered server.')
param vmSize string = 'Standard_B2s'

@description('The local administrator user name for the registered server VM.')
param vmAdminUsername string = 'hcadmin'

@secure()
@description('The local administrator password for the registered server VM. Nobody signs in to it; the post script uses run commands.')
param vmAdminPassword string = 'Hc1!${newGuid()}'

// The object ID differs per tenant; the application ID 9469b9f5-6722-4481-a2b2-14ed560b706f doesn't.
@description('Object ID of the Microsoft.StorageSync service principal in this tenant: (Get-AzADServicePrincipal -ApplicationId 9469b9f5-6722-4481-a2b2-14ed560b706f).Id')
param storageSyncPrincipalId string

// Built-in Reader and Data Access role that the Microsoft.StorageSync principal needs on the storage account.
var readerAndDataAccessRoleId = 'c12c1c16-33a1-487b-954d-41c89c60f349'
var fileShareName = '${baseName}-share'

resource storageSyncService 'Microsoft.StorageSync/storageSyncServices@2022-06-01' = {
  name: baseName
  location: location
  properties: {
    incomingTrafficPolicy: 'AllowAllTraffic'
  }
}

resource syncGroup 'Microsoft.StorageSync/storageSyncServices/syncGroups@2022-06-01' = {
  name: baseName
  parent: storageSyncService
  properties: {}
}

// Redeploying resets networkAcls to this healthy state before the post script injects the fault.
resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: 'sa${uniqueString(resourceGroup().id, baseName)}'
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    accessTier: 'Hot'
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Allow'
    }
  }
}

resource roleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, storageSyncPrincipalId)
  scope: storageAccount
  properties: {
    principalId: storageSyncPrincipalId
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', readerAndDataAccessRoleId)
    principalType: 'ServicePrincipal'
  }
}

resource fileShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-01-01' = {
  name: '${storageAccount.name}/default/${fileShareName}'
  properties: {
    accessTier: 'TransactionOptimized'
    shareQuota: 100
  }
}

resource cloudEndpoint 'Microsoft.StorageSync/storageSyncServices/syncGroups/cloudEndpoints@2022-06-01' = {
  name: baseName
  parent: syncGroup
  properties: {
    storageAccountResourceId: storageAccount.id
    azureFileShareName: fileShareName
    storageAccountTenantId: subscription().tenantId
  }
  dependsOn: [
    fileShare
    roleAssignment
  ]
}

// The registered server: a VM with no inbound access whose outbound traffic leaves through a NAT gateway.
// Its managed identity registers the server with the Storage Sync Service.
var contributorRoleId = 'b24988ac-6180-42a0-ab88-20f7382dd24c'
var vmName = take('vm${baseName}', 15)

resource natPublicIp 'Microsoft.Network/publicIPAddresses@2023-11-01' = if (withServer) {
  name: '${baseName}-nat-ip'
  location: serverLocation
  sku: {
    name: 'Standard'
  }
  properties: {
    publicIPAllocationMethod: 'Static'
  }
}

resource natGateway 'Microsoft.Network/natGateways@2023-11-01' = if (withServer) {
  name: '${baseName}-nat'
  location: serverLocation
  sku: {
    name: 'Standard'
  }
  properties: {
    publicIpAddresses: [
      {
        id: natPublicIp.id
      }
    ]
  }
}

resource serverNsg 'Microsoft.Network/networkSecurityGroups@2023-11-01' = if (withServer) {
  name: '${baseName}-server-nsg'
  location: serverLocation
  properties: {
    securityRules: []
  }
}

resource vnet 'Microsoft.Network/virtualNetworks@2023-11-01' = if (withServer) {
  name: '${baseName}-vnet'
  location: serverLocation
  properties: {
    addressSpace: {
      addressPrefixes: [
        '10.40.0.0/24'
      ]
    }
    subnets: [
      {
        name: 'server'
        properties: {
          addressPrefix: '10.40.0.0/26'
          natGateway: {
            id: natGateway.id
          }
          networkSecurityGroup: {
            id: serverNsg.id
          }
        }
      }
    ]
  }
}

resource serverNic 'Microsoft.Network/networkInterfaces@2023-11-01' = if (withServer) {
  name: '${baseName}-server-nic'
  location: serverLocation
  properties: {
    ipConfigurations: [
      {
        name: 'ipconfig1'
        properties: {
          privateIPAllocationMethod: 'Dynamic'
          subnet: {
            id: vnet!.properties.subnets[0].id
          }
        }
      }
    ]
  }
}

resource serverVm 'Microsoft.Compute/virtualMachines@2024-03-01' = if (withServer) {
  name: vmName
  location: serverLocation
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    hardwareProfile: {
      vmSize: vmSize
    }
    osProfile: {
      computerName: vmName
      adminUsername: vmAdminUsername
      adminPassword: vmAdminPassword
    }
    storageProfile: {
      imageReference: {
        publisher: 'MicrosoftWindowsServer'
        offer: 'WindowsServer'
        sku: '2022-datacenter-azure-edition-smalldisk'
        version: 'latest'
      }
      osDisk: {
        createOption: 'FromImage'
        managedDisk: {
          storageAccountType: 'StandardSSD_LRS'
        }
        deleteOption: 'Delete'
      }
    }
    securityProfile: {
      securityType: 'TrustedLaunch'
      uefiSettings: {
        secureBootEnabled: true
        vTpmEnabled: true
      }
    }
    networkProfile: {
      networkInterfaces: [
        {
          id: serverNic.id
          properties: {
            deleteOption: 'Delete'
          }
        }
      ]
    }
  }
}

resource serverRegistrationRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (withServer) {
  name: guid(storageSyncService.id, vmName, contributorRoleId)
  scope: storageSyncService
  properties: {
    principalId: serverVm!.identity!.principalId!
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', contributorRoleId)
    principalType: 'ServicePrincipal'
  }
}

output FAULT_MODE string = faultMode
output SERVER_VM_NAME string = withServer ? vmName : ''
output SERVER_LOCAL_PATH string = 'C:\\SyncData'
output STORAGE_SYNC_SERVICE_NAME string = storageSyncService.name
output SYNC_GROUP_NAME string = syncGroup.name
output CLOUD_ENDPOINT_NAME string = cloudEndpoint.name
output STORAGE_ACCOUNT_NAME string = storageAccount.name
output STORAGE_ACCOUNT_ID string = storageAccount.id
output FILE_SHARE_NAME string = fileShareName
output STORAGE_SYNC_PRINCIPAL_ID string = storageSyncPrincipalId
output READER_AND_DATA_ACCESS_ROLE_ID string = readerAndDataAccessRoleId