#Requires -Version 7

<#
.SYNOPSIS
    Deploys the current branch's Azure MCP Server to Azure Container Apps, configured for CIMD validation.

.DESCRIPTION
    1. Deploys shared infrastructure (managed identity, ACR, Log Analytics, Container Apps environment).
    2. Creates or updates the MCP server Entra app registration so that its Application ID URI equals the
       canonical MCP endpoint (https://<app-fqdn>/mcp), it exposes Mcp.Tools.ReadWrite, and it issues v2 tokens.
    3. Publishes the server for linux-musl-x64 and builds the image in ACR with the repository Dockerfile.
    4. Deploys the container app with the McpServer settings and the forwarded-headers flag.
    5. Waits for the protected resource metadata endpoint and saves the results to the state file.

    Test use only. Run it against a test subscription and tenant.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $SubscriptionId,

    [Parameter(Mandatory)]
    [string] $ResourceGroup,

    [string] $Location = 'eastus2',

    [ValidatePattern('^[a-z][a-z0-9-]{2,19}$')]
    [string] $NamePrefix = 'azmcp-cimd',

    [ValidatePattern('^[a-z][a-z0-9-]{1,30}[a-z0-9]$')]
    [string] $AppName = "$NamePrefix-server",

    # Reuse an existing server app registration instead of creating one.
    [string] $ServerAppClientId,

    [string] $ServerAppDisplayName = "$NamePrefix-server",

    # Optional scope (subscription or resource group ID) where the server's managed identity gets Reader,
    # so that read-only tool calls return data.
    [string] $ReaderScope,

    # Redeploy configuration without rebuilding the image.
    [switch] $SkipBuild,

    [string] $StatePath
)

. "$PSScriptRoot/CimdCommon.ps1"
if (-not $StatePath) { $StatePath = $DefaultStatePath }

$McpScopeValue = 'Mcp.Tools.ReadWrite'
$BicepPath = Join-Path $PSScriptRoot '../infra/main.bicep'
$state = Read-CimdState -Path $StatePath

Write-Host "==> Selecting subscription $SubscriptionId"
Invoke-Az account set --subscription $SubscriptionId | Out-Null
$tenantId = (Invoke-AzJson account show).tenantId

Write-Host "==> Ensuring resource group $ResourceGroup"
Invoke-Az group create --name $ResourceGroup --location $Location --output none | Out-Null

function Deploy-Template([hashtable] $Parameters) {
    $parameterArgs = $Parameters.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }
    $deployment = Invoke-AzJson deployment group create `
        --resource-group $ResourceGroup `
        --name "$NamePrefix-$(Get-Date -Format 'yyyyMMddHHmmss')" `
        --template-file $BicepPath `
        --parameters @parameterArgs
    return $deployment.properties.outputs
}

Write-Host '==> Deploying shared infrastructure'
$outputs = Deploy-Template @{ namePrefix = $NamePrefix; appName = $AppName }
$appFqdn = $outputs.appFqdn.value
$acrName = $outputs.acrName.value
$acrLoginServer = $outputs.acrLoginServer.value
$identityPrincipalId = $outputs.identityPrincipalId.value

$mcpResource = "https://$appFqdn/mcp"
$authorizationServer = "https://login.microsoftonline.com/$tenantId/oauth21/2026-08"
Write-Host "    MCP resource:         $mcpResource"
Write-Host "    Authorization server: $authorizationServer"

Write-Host '==> Configuring the server app registration'
if ($ServerAppClientId) {
    $application = Invoke-AzJson ad app show --id $ServerAppClientId
}
else {
    $application = (Invoke-AzJson ad app list --display-name $ServerAppDisplayName) | Select-Object -First 1
    if (-not $application) {
        Write-Host "    Creating app registration '$ServerAppDisplayName'"
        $application = Invoke-AzJson ad app create --display-name $ServerAppDisplayName --sign-in-audience AzureADMyOrg
    }
}

$graphApplication = Invoke-AzJson rest --method GET --url "https://graph.microsoft.com/v1.0/applications/$($application.id)"
$api = $graphApplication.api
$api.requestedAccessTokenVersion = 2
if (-not ($api.oauth2PermissionScopes | Where-Object value -EQ $McpScopeValue)) {
    $api.oauth2PermissionScopes = @($api.oauth2PermissionScopes) + [ordered]@{
        id                      = [guid]::NewGuid().ToString()
        value                   = $McpScopeValue
        type                    = 'User'
        isEnabled               = $true
        adminConsentDisplayName = 'Use Azure MCP Server tools'
        adminConsentDescription = 'Allows the application to call Azure MCP Server tools on behalf of the signed-in user.'
        userConsentDisplayName  = 'Use Azure MCP Server tools'
        userConsentDescription  = 'Allows the application to call Azure MCP Server tools on your behalf.'
    }
}
$identifierUris = @(@($graphApplication.identifierUris) + $mcpResource | Where-Object { $_ } | Select-Object -Unique)

$patchPath = Join-Path ([IO.Path]::GetTempPath()) "cimd-app-$([guid]::NewGuid()).json"
try {
    @{ identifierUris = $identifierUris; api = $api } | ConvertTo-Json -Depth 16 | Set-Content $patchPath
    Invoke-Az rest --method PATCH `
        --url "https://graph.microsoft.com/v1.0/applications/$($application.id)" `
        --headers 'Content-Type=application/json' `
        --body "@$patchPath" | Out-Null
}
finally {
    Remove-Item $patchPath -ErrorAction SilentlyContinue
}

& az ad sp show --id $application.appId --output none 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host '    Creating service principal'
    Invoke-Az ad sp create --id $application.appId --output none | Out-Null
}
$serverClientId = $application.appId
Write-Host "    Server app client ID: $serverClientId"

if ($SkipBuild -and $state.image) {
    $image = $state.image
    Write-Host "==> Reusing image $image"
}
else {
    $publishRoot = Join-Path $RepoRoot '.work/cimd/image'
    $publishDir = Join-Path $publishRoot 'publish'
    Remove-Item $publishRoot -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

    Write-Host '==> Publishing Azure MCP Server for linux-musl-x64'
    $projectPath = Join-Path $RepoRoot 'servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj'
    & dotnet publish $projectPath --configuration Release --runtime linux-musl-x64 --self-contained --output $publishDir
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
    Copy-Item (Join-Path $RepoRoot 'Dockerfile') $publishRoot

    $commit = (& git -C $RepoRoot rev-parse --short HEAD).Trim()
    $imageName = "azmcp-cimd:$commit-$(Get-Date -Format 'yyyyMMddHHmmss')"
    $image = "$acrLoginServer/$imageName"
    Write-Host "==> Building $image in ACR"
    Invoke-Az acr build `
        --registry $acrName `
        --image $imageName `
        --platform linux/amd64 `
        --build-arg PUBLISH_DIR=publish `
        --build-arg EXECUTABLE_NAME=azmcp `
        --file (Join-Path $publishRoot 'Dockerfile') `
        $publishRoot | Out-Host
}

Write-Host '==> Deploying the container app'
Deploy-Template @{
    namePrefix          = $NamePrefix
    appName             = $AppName
    image               = $image
    tenantId            = $tenantId
    serverClientId      = $serverClientId
    mcpResource         = $mcpResource
    authorizationServer = $authorizationServer
} | Out-Null

if ($ReaderScope) {
    Write-Host "==> Granting Reader on $ReaderScope to the server identity"
    Invoke-Az role assignment create `
        --assignee-object-id $identityPrincipalId `
        --assignee-principal-type ServicePrincipal `
        --role Reader `
        --scope $ReaderScope `
        --output none | Out-Null
}

$metadataUrl = "https://$appFqdn/.well-known/oauth-protected-resource/mcp"
Wait-Until -Description $metadataUrl -TimeoutSeconds 600 -Condition {
    (Invoke-WebRequest -Uri $metadataUrl -SkipHttpErrorCheck).StatusCode -eq 200
}

$state.subscriptionId = $SubscriptionId
$state.tenantId = $tenantId
$state.resourceGroup = $ResourceGroup
$state.appName = $AppName
$state.serverAppObjectId = $application.id
$state.serverClientId = $serverClientId
$state.image = $image
$state.mcpServerUrl = $mcpResource
$state.metadataUrl = $metadataUrl
$state.authorizationServer = $authorizationServer
Write-CimdState -State $state -Path $StatePath

Write-Host ''
Write-Host "Server deployed: $mcpResource"
Write-Host 'Next: run Publish-CimdClientMetadata.ps1.'
