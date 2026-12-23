# StorageSync lab

Paths are relative to `eng/tools/McpHillClimber`; run the deploy commands from the repo root. The
[storage-network-acls](../experiments.md#storage-network-acls) experiment uses these labs.

`fixtures/storagesync/` provisions an Azure File Sync lab with the repo's test-resources tooling:

- `test-resources.bicep` creates a Storage Sync Service, a sync group, a storage account with an Azure
  file share, the Reader and Data Access role assignment for the Microsoft.StorageSync service
  principal, and a cloud endpoint. The role assignment needs the service principal's object ID in your
  tenant, passed as `storageSyncPrincipalId`; the post script fails if it isn't that principal. With
  `withServer` (default `true`) it also creates a Windows Server
  VM with no inbound access, outbound through a NAT gateway, and a managed identity with Contributor on
  the Storage Sync Service.
- `test-resources-post.ps1` checks the healthy state. With a server, it installs the Azure File Sync
  agent through run commands, registers the VM, creates a server endpoint, and waits up to 45 minutes
  for a successful upload. It then injects the fault set by `faultMode`, writes new files, and waits up
  to 45 more minutes. For a fault, it logs whether the fault shows up in the server endpoint's sync
  status (`lastSyncResult`, health) and warns if it doesn't. For the healthy control, it fails if new
  files don't sync.

| `faultMode` | Lab state | Placeholder |
| --- | --- | --- |
| `storage-firewall` | Storage network rules deny by default with bypass `None`, so trusted Azure services can't reach the share | `STORAGESYNC_FIREWALL_RESOURCE_GROUP` |
| `missing-rbac` | The Microsoft.StorageSync principal no longer has Reader and Data Access on the storage account | `STORAGESYNC_RBAC_RESOURCE_GROUP` |
| `none` | No fault; the healthy control | `STORAGESYNC_HEALTHY_RESOURCE_GROUP` |

The `missing-rbac` fault only works if the principal doesn't also hold Reader and Data Access at the
resource group, subscription, or management group; such a grant still gives File Sync access. The post
script checks for this before setting up the server and fails if it finds one, so deploy that lab in a
subscription without the grant.

With a server, each lab takes 30–90 minutes to deploy and costs about $2–3 a day (a `Standard_B2s`
Windows VM, a NAT gateway, and a disk) until it's deleted. With `withServer = $false`, a lab takes a few
minutes and costs little; faults then show up only in the cloud configuration, which is all
`storage-network-acls` checks.

```powershell
$fixture = 'eng/tools/McpHillClimber/fixtures/storagesync'
# The Microsoft.StorageSync application ID is global; its service principal's object ID is per tenant.
$storageSyncPrincipalId = (Get-AzADServicePrincipal -ApplicationId 9469b9f5-6722-4481-a2b2-14ed560b706f).Id
foreach ($mode in 'storage-firewall', 'missing-rbac', 'none') {
  ./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture `
    -BaseName "<prefix>$($mode.Substring(0, 4))" -Location eastus `
    -AdditionalParameters @{ faultMode = $mode; storageSyncPrincipalId = $storageSyncPrincipalId }
}
```

Each post-deployment script ends by printing the `--param` values to pass to the hill-climber.
