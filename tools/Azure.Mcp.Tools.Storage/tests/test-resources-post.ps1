param(
    [string] $TenantId,
    [string] $TestApplicationId,
    [string] $ResourceGroupName,
    [string] $BaseName,
    [hashtable] $DeploymentOutputs,
    [hashtable] $AdditionalParameters
)

$ErrorActionPreference = "Stop"

. "$PSScriptRoot/../../../eng/common/scripts/common.ps1"
. "$PSScriptRoot/../../../eng/scripts/helpers/TestResourcesHelpers.ps1"

$testSettings = New-TestSettings @PSBoundParameters -OutputPath $PSScriptRoot

$vmName = $testSettings.DeploymentOutputs['VMNAME']
$vmResourceId = $testSettings.DeploymentOutputs['VMRESOURCEID']
Write-Host "Storage disk diagnosis VM: $vmName" -ForegroundColor Cyan
Write-Host "Storage disk diagnosis VM size: $($testSettings.DeploymentOutputs['DISKTESTVMSIZE'])" -ForegroundColor Cyan
Write-Host "Storage disk diagnosis VM location: $($testSettings.DeploymentOutputs['DISKTESTVMLOCATION'])" -ForegroundColor Cyan
Write-Host "Waiting for the Storage disk diagnosis VM to be ready..." -ForegroundColor Yellow

$vmReady = $false
for ($retry = 1; $retry -le 30; $retry++) {
    $instanceViewResponse = Invoke-AzRestMethod `
        -Method GET `
        -Path "$vmResourceId/instanceView?api-version=2024-03-01"
    $instanceView = $instanceViewResponse.Content | ConvertFrom-Json
    $provisioningState = $instanceView.statuses |
        Where-Object { $_.code -like 'ProvisioningState/*' } |
        Select-Object -First 1
    $powerState = $instanceView.statuses |
        Where-Object { $_.code -like 'PowerState/*' } |
        Select-Object -First 1

    if ($provisioningState.code -eq 'ProvisioningState/succeeded' -and
        $powerState.code -eq 'PowerState/running') {
        $vmReady = $true
        break
    }

    Write-Host "  Retry $retry/30 - Provisioning: $($provisioningState.code), Power: $($powerState.code)" -ForegroundColor Gray
    Start-Sleep -Seconds 10
}

if (-not $vmReady) {
    throw "Storage disk diagnosis VM '$vmName' did not become ready within five minutes."
}

# Write a blob to storage
$context = New-AzStorageContext -StorageAccountName $testSettings.ResourceBaseName -UseConnectedAccount

# Seed deterministic query fixtures with Microsoft Entra authentication, not account keys.
# PUT without If-Match performs Insert Or Replace, so rerunning setup is safe.
$storageToken = Get-AzAccessToken -ResourceUrl 'https://storage.azure.com/' -AsSecureString
$tableEndpoint = $context.TableEndPoint.TrimEnd('/')
foreach ($row in @(
    @{ RowKey = '001'; CustomerName = 'Alice'; Age = 25 },
    @{ RowKey = '002'; CustomerName = 'Bob'; Age = 42 },
    @{ RowKey = '003'; CustomerName = "O'Brien"; Age = 55 }
)) {
    $entity = @{
        PartitionKey = 'querytest'
        RowKey = $row.RowKey
        CustomerName = $row.CustomerName
        Age = $row.Age
    } | ConvertTo-Json -Compress
    Invoke-WebRequest -Method Put `
        -Uri "$tableEndpoint/foo(PartitionKey='querytest',RowKey='$($row.RowKey)')" `
        -Authentication Bearer -Token $storageToken.Token `
        -ContentType 'application/json' -Body $entity `
        -Headers @{ 'x-ms-version' = '2019-02-02'; Accept = 'application/json;odata=nometadata' } `
        -ProgressAction SilentlyContinue | Out-Null
}

foreach ($blob in @(
    "README.md",
    "hierarchy/root.txt",
    "hierarchy/second.txt",
    "hierarchy/subfolder/child.txt",
    "hierarchy/subfolder/nested/deep.txt"
)) {
    Write-Host "Uploading $blob to blob storage: $BaseName/bar" -ForegroundColor Yellow
    Set-AzStorageBlobContent `
        -File "$RepoRoot/README.md" `
        -Container "bar" `
        -Blob $blob `
        -Context $context `
        -Force `
        -ProgressAction SilentlyContinue
    | Out-Null
}

$paginationFile = New-TemporaryFile
try {
    Set-Content -LiteralPath $paginationFile.FullName -Value "Pagination test fixture" -NoNewline
    for ($index = 0; $index -lt 101; $index++) {
        Set-AzStorageBlobContent `
            -File $paginationFile.FullName `
            -Container "bar" `
            -Blob ("pagination-{0:D3}" -f $index) `
            -Context $context `
            -Force `
            -ProgressAction SilentlyContinue
        | Out-Null
    }
}
finally {
    Remove-Item -LiteralPath $paginationFile.FullName -Force
}
