#Requires -Version 7
# cspell:ignore HKLM msiexec norestart schtasks
<#
.SYNOPSIS
    Verifies a healthy Azure File Sync cloud configuration and injects the selected misconfiguration.

.DESCRIPTION
    Invoked by eng/common/TestResources/New-TestResources.ps1 after test-resources.bicep is deployed.
    The lab has a Storage Sync Service, a sync group, and a cloud endpoint for an Azure file share. When
    withServer is true (the default), it also installs the Azure File Sync agent on the lab VM, registers
    it, creates a server endpoint, and waits for a healthy sync before injecting the fault. It then writes
    new files and records whether the fault shows up in the server endpoint's sync status. The fault is
    chosen with the faultMode template parameter:

    - storage-firewall: sets the storage account's default network action to Deny with bypass None,
      which removes the trusted Azure services exception that Azure File Sync relies on.
    - missing-rbac: removes the Reader and Data Access role assignment for the Microsoft.StorageSync
      service principal on the storage account.
    - none: injects nothing, leaving a healthy control lab.

    Redeploying with New-TestResources.ps1 -Force restores the healthy network rules and role assignment,
    after which this script injects the fault again.
#>
param(
    [string] $TenantId,
    [string] $TestApplicationId,
    [string] $ResourceGroupName,
    [string] $BaseName,
    [hashtable] $DeploymentOutputs,
    [hashtable] $AdditionalParameters
)

$ErrorActionPreference = 'Stop'

# $DeploymentOutputs keys are all uppercase.
$faultMode = $DeploymentOutputs['FAULT_MODE']
$storageSyncServiceName = $DeploymentOutputs['STORAGE_SYNC_SERVICE_NAME']
$syncGroupName = $DeploymentOutputs['SYNC_GROUP_NAME']
$cloudEndpointName = $DeploymentOutputs['CLOUD_ENDPOINT_NAME']
$storageAccountName = $DeploymentOutputs['STORAGE_ACCOUNT_NAME']
$storageAccountId = $DeploymentOutputs['STORAGE_ACCOUNT_ID']
$storageSyncPrincipalId = $DeploymentOutputs['STORAGE_SYNC_PRINCIPAL_ID']
$roleDefinitionId = $DeploymentOutputs['READER_AND_DATA_ACCESS_ROLE_ID']
$serverVmName = $DeploymentOutputs['SERVER_VM_NAME']
$serverLocalPath = $DeploymentOutputs['SERVER_LOCAL_PATH']
$subscriptionId = (Get-AzContext).Subscription.Id

function Write-Step([string] $Message) {
    Write-Host "[storagesync:$faultMode] $Message"
}

function Get-SyncRoleAssignment {
    Get-AzRoleAssignment -Scope $storageAccountId -ObjectId $storageSyncPrincipalId -ErrorAction SilentlyContinue |
        Where-Object { $_.RoleDefinitionId -eq $roleDefinitionId -and $_.Scope -eq $storageAccountId }
}

# Assignments of the role at a parent scope (resource group, subscription, management group) still
# grant access after the account-scope assignment is removed, which would hide the missing-rbac fault.
function Get-InheritedSyncRoleAssignment {
    Get-AzRoleAssignment -Scope $storageAccountId -ObjectId $storageSyncPrincipalId -ErrorAction SilentlyContinue |
        Where-Object {
            $_.RoleDefinitionId -eq $roleDefinitionId -and $_.Scope -ne $storageAccountId -and
            $storageAccountId.StartsWith($_.Scope.TrimEnd('/') + '/', [StringComparison]::OrdinalIgnoreCase)
        }
}

function Invoke-ServerScript([string] $Script) {
    $result = Invoke-AzVMRunCommand -ResourceGroupName $ResourceGroupName -VMName $serverVmName `
        -CommandId RunPowerShellScript -ScriptString $Script
    $stdout = ($result.Value | Where-Object Code -like '*StdOut*').Message
    $stderr = ($result.Value | Where-Object Code -like '*StdErr*').Message
    if ($stderr) {
        Write-Warning "Run command stderr on ${serverVmName}: $stderr"
    }
    return $stdout
}

function Get-RegisteredServer {
    Get-AzStorageSyncServer -ResourceGroupName $ResourceGroupName -StorageSyncServiceName $storageSyncServiceName `
        -ErrorAction SilentlyContinue | Where-Object { $_.FriendlyName -eq $serverVmName }
}

function Get-ServerEndpoint {
    Get-AzStorageSyncServerEndpoint -ResourceGroupName $ResourceGroupName -StorageSyncServiceName $storageSyncServiceName `
        -SyncGroupName $syncGroupName -ErrorAction SilentlyContinue | Select-Object -First 1
}

function Format-SyncStatus($Endpoint) {
    $status = $Endpoint.SyncStatus
    "combined=$($status.CombinedHealth) upload=$($status.UploadHealth) download=$($status.DownloadHealth) " +
        "uploadResult=$($status.UploadStatus.LastSyncResult) downloadResult=$($status.DownloadStatus.LastSyncResult) " +
        "uploadItemErrors=$($status.UploadStatus.LastSyncPerItemErrorCount) notSyncing=$($status.TotalPersistentFilesNotSyncingCount) " +
        "updated=$($status.LastUpdatedTimestamp)"
}

# Installs the Azure File Sync agent through a SYSTEM scheduled task, because the installer closes
# PowerShell sessions, then registers the server with the VM's managed identity and seeds files.
function Initialize-RegisteredServer {
    if (Get-RegisteredServer) {
        Write-Step "Server $serverVmName is already registered."
        return
    }
    Write-Step "Installing the Azure File Sync agent on $serverVmName."
    Invoke-ServerScript @'
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
if (Get-Service FileSyncSvc -ErrorAction SilentlyContinue) { 'AGENT_PRESENT'; return }
Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components\{A509B1A7-37EF-4b3f-8CFC-4F3A74704073}' -Name IsInstalled -Value 0 -Force
Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components\{A509B1A8-37EF-4b3f-8CFC-4F3A74704073}' -Name IsInstalled -Value 0 -Force
New-Item C:\AfsSetup -ItemType Directory -Force | Out-Null
Invoke-WebRequest -Uri https://aka.ms/afs/agent/Server2022 -OutFile C:\AfsSetup\StorageSyncAgent.msi -UseBasicParsing
schtasks /create /tn AfsAgentInstall /ru SYSTEM /sc once /st 00:00 /f /tr 'msiexec.exe /i C:\AfsSetup\StorageSyncAgent.msi /qn /norestart /l*v C:\AfsSetup\install.log' | Out-Null
schtasks /run /tn AfsAgentInstall | Out-Null
'AGENT_INSTALL_STARTED'
'@ | Write-Host

    Write-Step "Registering $serverVmName with $storageSyncServiceName."
    $script = @'
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$deadline = (Get-Date).AddMinutes(20)
while (!(Get-Service FileSyncSvc -ErrorAction SilentlyContinue)) {
    if ((Get-Date) -gt $deadline) { throw 'The Azure File Sync agent did not finish installing; see C:\AfsSetup\install.log.' }
    Start-Sleep -Seconds 20
}
Install-PackageProvider -Name NuGet -MinimumVersion 2.8.5.201 -Force -Scope AllUsers | Out-Null
Install-Module Az.Accounts, Az.StorageSync -Repository PSGallery -Scope AllUsers -Force -AllowClobber
Import-Module Az.StorageSync
Connect-AzAccount -Identity -Subscription '__SUBSCRIPTION__' | Out-Null
$attempt = 0
while ($true) {
    try {
        Register-AzStorageSyncServer -ResourceGroupName '__RESOURCE_GROUP__' -StorageSyncServiceName '__SERVICE__' | Out-Null
        break
    } catch {
        # The managed identity's role assignment can take a few minutes to propagate.
        if (++$attempt -ge 6) { throw }
        Start-Sleep -Seconds 60
    }
}
New-Item '__LOCAL_PATH__' -ItemType Directory -Force | Out-Null
1..20 | ForEach-Object { Set-Content (Join-Path '__LOCAL_PATH__' "seed-$_.txt") "seed $_ $(Get-Date -Format o)" }
'SERVER_REGISTERED'
'@
    $script = $script.Replace('__SUBSCRIPTION__', $subscriptionId)
    $script = $script.Replace('__RESOURCE_GROUP__', $ResourceGroupName)
    $script = $script.Replace('__SERVICE__', $storageSyncServiceName)
    $script = $script.Replace('__LOCAL_PATH__', $serverLocalPath)
    $output = Invoke-ServerScript $script
    Write-Host $output
    if (!(Get-RegisteredServer)) {
        throw "Server $serverVmName is not registered with $storageSyncServiceName after setup."
    }
}

function Initialize-ServerEndpoint {
    if (Get-ServerEndpoint) {
        Write-Step 'The server endpoint already exists.'
        return
    }
    $server = Get-RegisteredServer
    New-AzStorageSyncServerEndpoint -ResourceGroupName $ResourceGroupName -StorageSyncServiceName $storageSyncServiceName `
        -SyncGroupName $syncGroupName -Name $serverVmName -ServerResourceId $server.ResourceId `
        -ServerLocalPath $serverLocalPath | Out-Null
    Write-Step "Created a server endpoint for $serverLocalPath on $serverVmName."
}

function Add-ServerFiles([string] $Label) {
    Invoke-ServerScript (@'
1..10 | ForEach-Object { Set-Content (Join-Path '__LOCAL_PATH__' "__LABEL__-$_.txt") "__LABEL__ $_ $(Get-Date -Format o)" }
'FILES_WRITTEN'
'@).Replace('__LOCAL_PATH__', $serverLocalPath).Replace('__LABEL__', $Label) | Out-Null
}

# Waits until sync is healthy and an upload session has succeeded since $Since.
function Wait-SyncHealthy([datetime] $Since, [int] $Minutes) {
    $deadline = (Get-Date).AddMinutes($Minutes)
    while ((Get-Date) -lt $deadline) {
        $endpoint = Get-ServerEndpoint
        $status = $endpoint.SyncStatus
        $lastSuccess = $status.UploadStatus.LastSyncSuccessTimestamp
        if ($status.CombinedHealth -eq 'Healthy' -and $status.UploadStatus.LastSyncResult -eq 0 -and
            $lastSuccess -and ([datetime] $lastSuccess).ToUniversalTime() -gt $Since.ToUniversalTime()) {
            Write-Step "Sync is healthy: $(Format-SyncStatus $endpoint)"
            return $true
        }
        Write-Step "Waiting for healthy sync: $(Format-SyncStatus $endpoint)"
        Start-Sleep -Seconds 120
    }
    return $false
}

# Records whether the injected fault shows up as a sync error. This is informational: a fault that
# leaves no sync error still matches the cloud-only lab, so it warns instead of failing.
function Watch-SyncFault([int] $Minutes) {
    $deadline = (Get-Date).AddMinutes($Minutes)
    while ((Get-Date) -lt $deadline) {
        $endpoint = Get-ServerEndpoint
        $status = $endpoint.SyncStatus
        $results = @($status.UploadStatus.LastSyncResult, $status.DownloadStatus.LastSyncResult) | Where-Object { $_ }
        if ($status.CombinedHealth -ne 'Healthy' -or $results) {
            Write-Step "Fault is visible in sync status: $(Format-SyncStatus $endpoint)"
            return
        }
        Write-Step "Waiting for the fault to surface: $(Format-SyncStatus $endpoint)"
        Start-Sleep -Seconds 120
    }
    Write-Warning "[storagesync:$faultMode] No sync error appeared within $Minutes minutes; the fault is only visible in the cloud configuration."
}

$storageSyncAppId = '9469b9f5-6722-4481-a2b2-14ed560b706f'
$storageSyncServicePrincipal = Get-AzADServicePrincipal -ApplicationId $storageSyncAppId
if (!$storageSyncServicePrincipal -or $storageSyncServicePrincipal.Id -ne $storageSyncPrincipalId) {
    throw "storageSyncPrincipalId '$storageSyncPrincipalId' is not the object ID of the Microsoft.StorageSync service principal " +
        "(expected '$($storageSyncServicePrincipal.Id)'). Pass (Get-AzADServicePrincipal -ApplicationId $storageSyncAppId).Id."
}

$cloudEndpoint = Get-AzStorageSyncCloudEndpoint -ResourceGroupName $ResourceGroupName `
    -StorageSyncServiceName $storageSyncServiceName -SyncGroupName $syncGroupName -Name $cloudEndpointName
if ($cloudEndpoint.StorageAccountResourceId -ne $storageAccountId) {
    throw "Cloud endpoint $cloudEndpointName points at $($cloudEndpoint.StorageAccountResourceId), not $storageAccountId."
}
$rules = Get-AzStorageAccountNetworkRuleSet -ResourceGroupName $ResourceGroupName -Name $storageAccountName
if ($rules.DefaultAction -ne 'Allow' -or $rules.Bypass -notmatch 'AzureServices') {
    throw "Storage account $storageAccountName is not in the healthy network state (default action $($rules.DefaultAction), bypass $($rules.Bypass))."
}
if (!(Get-SyncRoleAssignment)) {
    throw "The Microsoft.StorageSync principal has no Reader and Data Access assignment on $storageAccountName."
}
if ($faultMode -eq 'missing-rbac') {
    $inherited = @(Get-InheritedSyncRoleAssignment)
    if ($inherited) {
        throw 'The missing-rbac fault would have no effect: the Microsoft.StorageSync principal also has Reader and Data Access at ' +
            (($inherited | ForEach-Object Scope) -join ', ') + '. Deploy this lab in a subscription without that grant.'
    }
}
Write-Step 'Baseline is healthy: cloud endpoint, network rules, and role assignment are in place.'

if ($serverVmName) {
    Initialize-RegisteredServer
    Initialize-ServerEndpoint
    $since = Get-Date
    Add-ServerFiles 'baseline'
    if (!(Wait-SyncHealthy -Since $since -Minutes 45)) {
        throw "Sync did not become healthy within 45 minutes: $(Format-SyncStatus (Get-ServerEndpoint))"
    }
}

switch ($faultMode) {
    'storage-firewall' {
        Update-AzStorageAccountNetworkRuleSet -ResourceGroupName $ResourceGroupName -Name $storageAccountName `
            -DefaultAction Deny -Bypass None | Out-Null
        $rules = Get-AzStorageAccountNetworkRuleSet -ResourceGroupName $ResourceGroupName -Name $storageAccountName
        if ($rules.DefaultAction -ne 'Deny' -or $rules.Bypass -ne 'None') {
            throw "Firewall fault was not applied (default action $($rules.DefaultAction), bypass $($rules.Bypass))."
        }
        Write-Step 'Fault injected: storage firewall denies all traffic and no longer trusts Azure services.'
        $placeholder = 'STORAGESYNC_FIREWALL_RESOURCE_GROUP'
    }
    'missing-rbac' {
        Get-SyncRoleAssignment | ForEach-Object {
            Remove-AzRoleAssignment -Scope $storageAccountId -ObjectId $storageSyncPrincipalId `
                -RoleDefinitionId $_.RoleDefinitionId | Out-Null
        }
        if (Get-SyncRoleAssignment) {
            throw 'The Reader and Data Access assignment is still present after removal.'
        }
        Write-Step 'Fault injected: the Microsoft.StorageSync principal lost Reader and Data Access on the storage account.'
        $placeholder = 'STORAGESYNC_RBAC_RESOURCE_GROUP'
    }
    'none' {
        Write-Step 'No fault injected.'
        $placeholder = 'STORAGESYNC_HEALTHY_RESOURCE_GROUP'
    }
    default {
        throw "Unknown faultMode '$faultMode'."
    }
}

Write-Host "Pass to the hill-climber: --param $placeholder=$ResourceGroupName --param SUBSCRIPTION=$subscriptionId"

if ($serverVmName) {
    $since = Get-Date
    Add-ServerFiles 'after-fault'
    if ($faultMode -eq 'none') {
        if (!(Wait-SyncHealthy -Since $since -Minutes 45)) {
            throw "The healthy control did not sync new files within 45 minutes: $(Format-SyncStatus (Get-ServerEndpoint))"
        }
    }
    else {
        Watch-SyncFault -Minutes 45
    }
}