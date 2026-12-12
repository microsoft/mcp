#Requires -Version 7

<#
.SYNOPSIS
    Removes the resources created for CIMD validation.

.DESCRIPTION
    Deletes the resource group. Optionally deletes the server app registration and the gist.
    Keep the gist if you plan to validate again: its URL is the client identity approved in the tenant.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [switch] $DeleteAppRegistration,

    [switch] $DeleteGist,

    [string] $StatePath
)

. "$PSScriptRoot/CimdCommon.ps1"
if (-not $StatePath) { $StatePath = $DefaultStatePath }

$state = Read-CimdState -Path $StatePath

if ($state.resourceGroup -and $PSCmdlet.ShouldProcess($state.resourceGroup, 'Delete resource group')) {
    Invoke-Az account set --subscription $state.subscriptionId | Out-Null
    Invoke-Az group delete --name $state.resourceGroup --yes --no-wait | Out-Null
    Write-Host "Deleting resource group $($state.resourceGroup) (in the background)."
    $state.Remove('image')
}

if ($DeleteAppRegistration -and $state.serverAppObjectId -and $PSCmdlet.ShouldProcess($state.serverClientId, 'Delete app registration')) {
    Invoke-Az ad app delete --id $state.serverAppObjectId | Out-Null
    Write-Host "Deleted app registration $($state.serverClientId)."
    $state.Remove('serverAppObjectId')
    $state.Remove('serverClientId')
}

if ($DeleteGist -and $state.gistId -and $PSCmdlet.ShouldProcess($state.gistId, 'Delete gist')) {
    & gh api --method DELETE "gists/$($state.gistId)" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to delete gist $($state.gistId)." }
    Write-Host "Deleted gist $($state.gistId)."
    $state.Remove('gistId')
    $state.Remove('cimdUrl')
}

Write-CimdState -State $state -Path $StatePath
