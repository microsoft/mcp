#Requires -Version 7

<#
.SYNOPSIS
    Hosts the CIMD client metadata document (client.json) in a public GitHub Gist.

.DESCRIPTION
    The document's client_id must equal the URL it is served from, so the script creates the gist first,
    derives its stable raw URL (without a commit hash), then writes the final document and waits until the
    raw URL serves it. Reuse the same gist across runs: Entra treats the URL as the client's identity.

    Requires the GitHub CLI signed in with the gist scope (gh auth refresh -s gist).
#>
[CmdletBinding()]
param(
    # Existing gist to update. Defaults to the gist recorded in the state file.
    [string] $GistId,

    [ValidatePattern('^http://(localhost|127\.0\.0\.1):\d+/[^?#]*$')]
    [string] $RedirectUri = 'http://localhost:8090/callback',

    [string] $ClientName = 'Azure MCP CIMD test client',

    [string] $StatePath
)

. "$PSScriptRoot/CimdCommon.ps1"
if (-not $StatePath) { $StatePath = $DefaultStatePath }

$state = Read-CimdState -Path $StatePath
if (-not $GistId) { $GistId = $state.gistId }

function Invoke-GhGistApi([string] $Method, [string] $Endpoint, [hashtable] $Body) {
    $bodyPath = Join-Path ([IO.Path]::GetTempPath()) "cimd-gist-$([guid]::NewGuid()).json"
    try {
        $Body | ConvertTo-Json -Depth 8 | Set-Content $bodyPath
        $output = & gh api --method $Method $Endpoint --input $bodyPath
        if ($LASTEXITCODE -ne 0) { throw "gh api $Method $Endpoint failed. Run 'gh auth refresh -s gist' if the gist scope is missing." }
        return ($output -join "`n") | ConvertFrom-Json
    }
    finally {
        Remove-Item $bodyPath -ErrorAction SilentlyContinue
    }
}

function New-ClientDocument([string] $ClientId) {
    $document = [ordered]@{
        client_id                  = $ClientId
        client_name                = $ClientName
        redirect_uris              = @($RedirectUri)
        grant_types                = @('authorization_code', 'refresh_token')
        response_types             = @('code')
        token_endpoint_auth_method = 'none'
    }
    return $document | ConvertTo-Json -Depth 4
}

if (-not $GistId) {
    Write-Host '==> Creating public gist'
    $gist = Invoke-GhGistApi POST 'gists' @{
        description = $ClientName
        public      = $true
        files       = @{ 'client.json' = @{ content = (New-ClientDocument 'pending') } }
    }
    $GistId = $gist.id
}
else {
    $gist = (& gh api "gists/$GistId") -join "`n" | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw "Gist $GistId was not found." }
}

$cimdUrl = "https://gist.githubusercontent.com/$($gist.owner.login)/$GistId/raw/client.json"
$content = New-ClientDocument $cimdUrl

Write-Host "==> Writing client.json to gist $GistId"
Invoke-GhGistApi PATCH "gists/$GistId" @{ files = @{ 'client.json' = @{ content = $content } } } | Out-Null

# The raw URL is cached, so edits can take a few minutes to appear.
Wait-Until -Description "$cimdUrl to serve the updated document" -TimeoutSeconds 900 -IntervalSeconds 30 -Condition {
    $served = (Invoke-WebRequest -Uri $cimdUrl).Content | ConvertFrom-Json
    $served.client_id -eq $cimdUrl -and $served.redirect_uris[0] -eq $RedirectUri
}

$state.gistId = $GistId
$state.cimdUrl = $cimdUrl
$state.redirectUri = $RedirectUri
Write-CimdState -State $state -Path $StatePath

Write-Host ''
Write-Host "Client metadata document: $cimdUrl"
Write-Host 'Next: run New-CimdTestClient.ps1, then Invoke-CimdTestClient.ps1. Entra discovers the CIMD client on first sign-in; tenant policy may require an administrator to add the client or grant consent.'
