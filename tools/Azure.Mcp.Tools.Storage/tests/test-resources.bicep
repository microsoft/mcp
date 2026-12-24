targetScope = 'resourceGroup'

@minLength(3)
@maxLength(24)
@description('The base resource name.')
param baseName string = resourceGroup().name

@description('The location of the resource. By default, this is the same as the resource group.')
param location string = resourceGroup().location

@description('The tenant ID to which the application and resources belong.')
param tenantId string = '72f988bf-86f1-41af-91ab-2d7cd011db47'

@description('The client OID to grant access to test resources.')
param testApplicationOid string

@description('The owner tag applied to test resources.')
param ownerTag string = 'AzureMcpTests'

@description('Admin username for the disk diagnosis test VM.')
param adminUsername string = 'azureuser'

@description('Admin password for the disk diagnosis test VM.')
@secure()
param adminPassword string = newGuid()

@allowed([
  'eastus2'
  'westus2'
])
@description('The Azure region for the V6 disk diagnosis test VM.')
param diskTestLocation string = 'westus2'

@description('The size of the disk diagnosis test VM.')
param vmSize string = 'Standard_D2ds_v6'

resource storageAccount 'Microsoft.Storage/storageAccounts@2022-09-01' = {
  name: baseName
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    isHnsEnabled: true
  }
  tags: {
    Owner: ownerTag
  }

  resource blobServices 'blobServices' = {
    name: 'default'
    resource fooContainer 'containers' = { name: 'foo' }
    resource barContainer 'containers' = { name: 'bar' }
    resource bazContainer 'containers' = { name: 'baz' }
    resource paginationContainers 'containers' = [for index in range(0, 101): {
      name: 'pagination-${padLeft(string(index), 3, '0')}'
      properties: {
        publicAccess: 'None'
      }
    }]
    resource testFileSystem 'containers' = { 
      name: 'testfilesystem'
      properties: {
        publicAccess: 'None'
      }
    }
  }

  resource tableServices 'tableServices' = {
    name: 'default'
    resource fooTable 'tables' = { name: 'foo' }
    resource barTable 'tables' = { name: 'bar' }
    resource bazTable 'tables' = { name: 'baz' }
    resource paginationTables 'tables' = [for index in range(0, 101): {
      name: 'Pagination${padLeft(string(index), 3, '0')}'
    }]
  }
}

resource diskTestVnet 'Microsoft.Network/virtualNetworks@2023-05-01' = {
  name: '${baseName}-disk-vnet'
  location: diskTestLocation
  properties: {
    addressSpace: {
      addressPrefixes: [
        '10.0.0.0/16'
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
    Owner: ownerTag
  }
}

resource diskTestNic 'Microsoft.Network/networkInterfaces@2023-05-01' = {
  name: '${baseName}-disk-nic'
  location: diskTestLocation
  properties: {
    ipConfigurations: [
      {
        name: 'ipconfig1'
        properties: {
          subnet: {
            id: diskTestVnet.properties.subnets[0].id
          }
          privateIPAllocationMethod: 'Dynamic'
        }
      }
    ]
  }
  tags: {
    Owner: ownerTag
  }
}

resource diskTestVm 'Microsoft.Compute/virtualMachines@2024-03-01' = {
  name: '${baseName}-disk-vm'
  location: diskTestLocation
  properties: {
    hardwareProfile: {
      vmSize: vmSize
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
      diskControllerType: 'NVMe'
    }
    osProfile: {
      computerName: '${baseName}-disk-vm'
      adminUsername: adminUsername
      adminPassword: adminPassword
      linuxConfiguration: {
        disablePasswordAuthentication: false
      }
    }
    networkProfile: {
      networkInterfaces: [
        {
          id: diskTestNic.id
          properties: {
            primary: true
          }
        }
      ]
    }
  }
  tags: {
    Owner: ownerTag
    environment: 'test'
    purpose: 'storage-disk-diagnosis'
  }
}

resource blobContributorRoleDefinition 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  // This is the Storage Blob Data Contributor role.
  // Read, write, and delete Azure Storage containers and blobs
  // See https://learn.microsoft.com/en-us/azure/role-based-access-control/built-in-roles#storage
  name: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
}

resource appBlobRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' =  {
  name: guid(blobContributorRoleDefinition.id, testApplicationOid, storageAccount.id)
  scope: storageAccount
  properties:{
    principalId: testApplicationOid
    roleDefinitionId: blobContributorRoleDefinition.id
    description: 'Blob Contributor for testApplicationOid'
  }
}

resource tableReaderRoleDefinition 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  name: '76199698-9eea-4c19-bc75-cec21354c6b6'
}

resource appTableRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(tableReaderRoleDefinition.id, testApplicationOid, storageAccount.id)
  scope: storageAccount
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: tableReaderRoleDefinition.id
    description: 'Table Data Reader for testApplicationOid'
  }
}

resource appTableContributorRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid('storage-table-data-contributor', testApplicationOid, storageAccount.id)
  scope: storageAccount
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3')
    description: 'Table data access for entity query tests'
  }
}

output vmName string = diskTestVm.name
output vmResourceId string = diskTestVm.id
output diskTestVmSize string = vmSize
output diskTestVmLocation string = diskTestLocation
