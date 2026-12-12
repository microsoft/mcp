#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Saves PowerShell modules pinned by test resource scripts into the azure-sdk-tools feed.

.DESCRIPTION
Test resource scripts install modules with Install-ModuleIfNotInstalled from
eng/common, which reads the azure-sdk-tools feed anonymously. Anonymous reads only
return versions already saved in the feed, so a newly pinned version fails to install.
This script finds Install-ModuleIfNotInstalled calls with literal module names and
versions, then downloads them with the pipeline access token so the feed saves them
(and their dependencies) from its PSGallery upstream.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $TestResourcesDirectory,

    [string] $AccessToken = $env:SYSTEM_ACCESSTOKEN
)

$ErrorActionPreference = 'Stop'

$feedUrl = 'https://pkgs.dev.azure.com/azure-sdk/public/_packaging/azure-sdk-tools/nuget/v2'
$pattern = 'Install-ModuleIfNotInstalled\s+["'']([\w.\-]+)["'']\s+["'']([\d.]+)["'']'

$modules = Get-ChildItem -Path $TestResourcesDirectory -Filter '*.ps1' -File -ErrorAction SilentlyContinue |
    Select-String -Pattern $pattern -AllMatches |
    ForEach-Object { $_.Matches } |
    ForEach-Object { [pscustomobject]@{ Name = $_.Groups[1].Value; Version = $_.Groups[2].Value } } |
    Sort-Object Name, Version -Unique

if (-not $modules) {
    Write-Host "No pinned PowerShell modules found in '$TestResourcesDirectory'."
    return
}

if (-not $AccessToken) {
    Write-Host "No access token available; skipping feed initialization for: $($modules.Name -join ', ')"
    return
}

$credential = [System.Management.Automation.PSCredential]::new('build', (ConvertTo-SecureString $AccessToken -AsPlainText -Force))
$repositoryName = "azure-sdk-tools-authenticated-$PID"
$savePath = Join-Path ([IO.Path]::GetTempPath()) $repositoryName

Register-PSRepository -Name $repositoryName -SourceLocation $feedUrl -InstallationPolicy Trusted -Credential $credential
try {
    $null = New-Item -ItemType Directory -Path $savePath -Force
    foreach ($module in $modules) {
        Write-Host "Ensuring $($module.Name) $($module.Version) is saved in $feedUrl"
        Save-Module -Name $module.Name -RequiredVersion $module.Version -Repository $repositoryName -Credential $credential -Path $savePath -Force
    }
}
finally {
    Unregister-PSRepository -Name $repositoryName
    Remove-Item -Path $savePath -Recurse -Force -ErrorAction SilentlyContinue
}
