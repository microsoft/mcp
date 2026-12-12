#Requires -Version 7

<#
.SYNOPSIS
    Runs preflight checks against the deployed server, then runs client.ts with the right environment variables.

.DESCRIPTION
    Preflight checks:
    - An unauthenticated POST to the MCP endpoint returns 401 with an https resource_metadata URL.
    - The protected resource metadata has the expected resource, authorization server, and scope.
    - The authorization server advertises client_id_metadata_document_supported.
    - The client metadata document's client_id equals its URL.

    Then client.ts opens a browser for sign-in, prints the authorize URL and token claims, lists tools,
    and optionally calls one tool.
#>
[CmdletBinding()]
param(
    # Tool to call after tools/list. Omit on the first run to see the available tools.
    [string] $Tool,

    # JSON object with the tool arguments.
    [string] $ToolArgs = '{}',

    [switch] $SkipPreflight,

    [string] $StatePath
)

. "$PSScriptRoot/CimdCommon.ps1"
if (-not $StatePath) { $StatePath = $DefaultStatePath }

$state = Read-CimdState -Path $StatePath
$mcpServerUrl = Get-RequiredStateValue $state 'mcpServerUrl' 'Deploy-CimdServer.ps1'
$metadataUrl = Get-RequiredStateValue $state 'metadataUrl' 'Deploy-CimdServer.ps1'
$authorizationServer = Get-RequiredStateValue $state 'authorizationServer' 'Deploy-CimdServer.ps1'
$cimdUrl = Get-RequiredStateValue $state 'cimdUrl' 'Publish-CimdClientMetadata.ps1'
$redirectUri = Get-RequiredStateValue $state 'redirectUri' 'Publish-CimdClientMetadata.ps1'
$clientPath = Get-RequiredStateValue $state 'clientPath' 'New-CimdTestClient.ps1'

$null = $ToolArgs | ConvertFrom-Json -ErrorAction Stop

function Assert-Check([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw "Preflight failed: $Message" }
    Write-Host "  [ok] $Message"
}

if (-not $SkipPreflight) {
    Write-Host '==> Preflight'

    $challenge = Invoke-WebRequest -Uri $mcpServerUrl -Method Post -ContentType 'application/json' -Body '{}' -SkipHttpErrorCheck
    $wwwAuthenticate = "$($challenge.Headers['WWW-Authenticate'])"
    Assert-Check ($challenge.StatusCode -eq 401) "POST $mcpServerUrl returns 401"
    Assert-Check ($wwwAuthenticate -match "resource_metadata=`"$([regex]::Escape($metadataUrl))`"") "challenge advertises $metadataUrl"

    $metadata = Invoke-RestMethod -Uri $metadataUrl
    $expectedScope = "$mcpServerUrl/Mcp.Tools.ReadWrite"
    Assert-Check ($metadata.resource -ceq $mcpServerUrl) "metadata resource is $mcpServerUrl"
    Assert-Check ($metadata.authorization_servers -contains $authorizationServer) "metadata authorization server is $authorizationServer"
    Assert-Check ($metadata.scopes_supported -contains $expectedScope) "metadata scope is $expectedScope"

    $openIdConfiguration = Invoke-RestMethod -Uri "$authorizationServer/.well-known/openid-configuration"
    Assert-Check ($openIdConfiguration.client_id_metadata_document_supported -eq $true) 'authorization server supports CIMD'

    $document = (Invoke-WebRequest -Uri $cimdUrl).Content | ConvertFrom-Json
    Assert-Check ($document.client_id -ceq $cimdUrl) 'client metadata client_id equals its URL'
    Assert-Check ($document.redirect_uris -contains $redirectUri) "client metadata allows $redirectUri"
}

Write-Host '==> Running client.ts (sign in when the browser opens)'
$variables = @{
    MCP_SERVER_URL = $mcpServerUrl
    CIMD_URL       = $cimdUrl
    REDIRECT_URL   = $redirectUri
    TOOL           = $Tool
    TOOL_ARGS      = $ToolArgs
}
$previous = @{}
foreach ($name in $variables.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $variables[$name])
}

Push-Location $clientPath
try {
    & npx --no-install tsx client.ts
    if ($LASTEXITCODE -ne 0) { throw "client.ts exited with code $LASTEXITCODE." }
}
finally {
    Pop-Location
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}
