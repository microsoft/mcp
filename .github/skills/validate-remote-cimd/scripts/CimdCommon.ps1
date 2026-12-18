#Requires -Version 7

# Shared helpers for the validate-remote-cimd skill scripts.

$ErrorActionPreference = 'Stop'

$script:RepoRoot = (Resolve-Path "$PSScriptRoot/../../../..").Path
$script:DefaultStatePath = Join-Path $script:RepoRoot '.work/cimd/state.json'

# Simple functions (no param block) so that `--flag` arguments pass through $args unchanged.
function Invoke-Az {
    $output = & az @args
    if ($LASTEXITCODE -ne 0) {
        throw "az $($args[0..1] -join ' ') failed with exit code $LASTEXITCODE."
    }
    return $output
}

function Invoke-AzJson {
    $output = Invoke-Az @args --output json
    if (-not $output) {
        return $null
    }
    return ($output -join "`n") | ConvertFrom-Json -Depth 32
}

function Read-CimdState {
    param([string] $Path = $script:DefaultStatePath)

    if (-not (Test-Path $Path)) {
        return [ordered]@{}
    }
    return Get-Content $Path -Raw | ConvertFrom-Json -AsHashtable
}

function Write-CimdState {
    param(
        [Parameter(Mandatory)] [System.Collections.IDictionary] $State,
        [string] $Path = $script:DefaultStatePath
    )

    New-Item -ItemType Directory -Force -Path (Split-Path $Path) | Out-Null
    $State | ConvertTo-Json -Depth 8 | Set-Content -Path $Path
    Write-Host "State saved to $Path"
}

function Get-RequiredStateValue {
    param(
        [Parameter(Mandatory)] [System.Collections.IDictionary] $State,
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $ProducedBy
    )

    if (-not $State[$Name]) {
        throw "State value '$Name' is missing. Run $ProducedBy first."
    }
    return $State[$Name]
}

function Wait-Until {
    param(
        [Parameter(Mandatory)] [scriptblock] $Condition,
        [Parameter(Mandatory)] [string] $Description,
        [int] $TimeoutSeconds = 600,
        [int] $IntervalSeconds = 15
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ($true) {
        try {
            if (& $Condition) {
                return
            }
        }
        catch {
            Write-Verbose $_
        }

        if ((Get-Date) -gt $deadline) {
            throw "Timed out after $TimeoutSeconds seconds waiting for $Description."
        }
        Write-Host "Waiting for $Description..."
        Start-Sleep -Seconds $IntervalSeconds
    }
}
