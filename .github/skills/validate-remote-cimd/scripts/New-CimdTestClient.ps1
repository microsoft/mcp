#Requires -Version 7

<#
.SYNOPSIS
    Scaffolds the CIMD test client (client.ts + package.json) and installs its dependencies.
#>
[CmdletBinding()]
param(
    [string] $Path,

    [string] $StatePath
)

. "$PSScriptRoot/CimdCommon.ps1"
if (-not $StatePath) { $StatePath = $DefaultStatePath }
if (-not $Path) { $Path = Join-Path $RepoRoot '.work/cimd/client' }

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw 'Node.js 20 or later is required.'
}
$nodeMajor = [int]((& node --version).TrimStart('v').Split('.')[0])
if ($nodeMajor -lt 20) {
    throw "Node.js 20 or later is required (found $(& node --version))."
}

Write-Host "==> Scaffolding the client in $Path"
New-Item -ItemType Directory -Force -Path $Path | Out-Null
Copy-Item (Join-Path $PSScriptRoot '../templates/client.ts') $Path -Force
Copy-Item (Join-Path $PSScriptRoot '../templates/package.json') $Path -Force

Push-Location $Path
try {
    & npm install --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'npm install failed.' }
}
finally {
    Pop-Location
}

$state = Read-CimdState -Path $StatePath
$state.clientPath = (Resolve-Path $Path).Path
Write-CimdState -State $state -Path $StatePath

Write-Host ''
Write-Host 'Next: run Invoke-CimdTestClient.ps1.'
