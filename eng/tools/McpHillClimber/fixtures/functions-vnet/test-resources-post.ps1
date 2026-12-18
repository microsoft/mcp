#Requires -Version 7
<#
.SYNOPSIS
    Deploys the diagnostic Function app, verifies a healthy private-endpoint baseline, and injects the selected fault.

.DESCRIPTION
    Invoked by eng/common/TestResources/New-TestResources.ps1 after test-resources.bicep is deployed.
    The fault is chosen with the faultMode template parameter:

    - route-blackhole: a /32 route with next hop None for only the test-storage private endpoint IP.
      read-blob fails with 503 while DNS still resolves privately and health stays 200.
    - snat-pressure: seeds baseline, outbound connection-pressure, and recovery telemetry for a public
      partner API, then applies the same route as an unrelated, competing failure.
    - none: injects nothing, leaving a healthy control lab whose blob reads keep succeeding.

    Redeploying with New-TestResources.ps1 -Force resets the route table and storage networking, after
    which this script injects the fault again.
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
$functionAppName = $DeploymentOutputs['FUNCTION_APP_NAME']
$functionAppId = $DeploymentOutputs['FUNCTION_APP_ID']
$hostStorageName = $DeploymentOutputs['HOST_STORAGE_NAME']
$testStorageName = $DeploymentOutputs['TEST_STORAGE_NAME']
$routeTableName = $DeploymentOutputs['ROUTE_TABLE_NAME']
$privateEndpointName = $DeploymentOutputs['PRIVATE_ENDPOINT_NAME']
$applicationInsightsId = $DeploymentOutputs['APPLICATION_INSIGHTS_ID']
$sampleText = 'Flex VNet private endpoint baseline is healthy.'
$workDirectory = Join-Path ([IO.Path]::GetTempPath()) "hcfn-$([guid]::NewGuid().ToString('n'))"

function Write-Step([string] $Message) {
    Write-Host "[functions-vnet:$faultMode] $Message"
}

function Wait-Until {
    param(
        [string] $Description,
        [scriptblock] $Operation,
        [scriptblock] $IsComplete,
        [int] $TimeoutSeconds,
        [int] $DelaySeconds = 10
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $lastResult = $null
    $lastError = $null
    while ((Get-Date) -lt $deadline) {
        try {
            $lastResult = & $Operation
            if (& $IsComplete $lastResult) {
                return $lastResult
            }
            $lastError = $null
        }
        catch {
            $lastError = $_
        }
        Start-Sleep -Seconds $DelaySeconds
    }
    $detail = if ($lastError) { $lastError.Exception.Message } else { $lastResult | ConvertTo-Json -Depth 5 -Compress }
    throw "Timed out while $Description. Last result: $detail"
}

function Get-PlainAccessToken([string] $ResourceUrl) {
    # Get-AzAccessToken returns a SecureString .Token on newer Az.Accounts versions.
    $token = (Get-AzAccessToken -ResourceUrl $ResourceUrl).Token
    if ($token -is [securestring]) {
        return ConvertFrom-SecureString -SecureString $token -AsPlainText
    }
    return $token
}

function Invoke-Arm([string] $Method, [string] $Path, [object] $Body) {
    $request = @{ Method = $Method; Path = $Path }
    if ($null -ne $Body) {
        $request.Payload = $Body | ConvertTo-Json -Depth 10 -Compress
    }
    $response = Invoke-AzRestMethod @request
    if ($response.StatusCode -ge 400) {
        throw "$Method $Path returned $($response.StatusCode): $($response.Content)"
    }
    if ($response.Content) {
        return $response.Content | ConvertFrom-Json
    }
}

function Invoke-Function([string] $Path, [hashtable] $Query = @{}) {
    $parameters = @{ code = $script:functionKey } + $Query
    $queryString = ($parameters.GetEnumerator() | ForEach-Object { "$($_.Key)=$([uri]::EscapeDataString($_.Value))" }) -join '&'
    $response = Invoke-WebRequest -Uri "https://$script:appHostName/api/$($Path)?$queryString" `
        -SkipHttpErrorCheck -TimeoutSec 30 -UseBasicParsing
    $header = { param($name) $values = $response.Headers[$name]; if ($values) { "$($values[0])" } else { $null } }
    [pscustomobject]@{
        Status        = [int] $response.StatusCode
        Body          = "$($response.Content)"
        CorrelationId = & $header 'x-correlation-id'
        ResolvedIp    = & $header 'x-resolved-ip'
    }
}

function Wait-ForTrace([string] $CorrelationId, [string] $Description) {
    $query = @{ query = "traces | where timestamp > ago(30m) | where message contains '$CorrelationId' | take 1" }
    Wait-Until -Description "waiting for $Description in Application Insights" -TimeoutSeconds 480 -DelaySeconds 15 -Operation {
        Invoke-Arm POST "$applicationInsightsId/query?api-version=2018-04-20" $query
    } -IsComplete { param($result) @($result.tables[0].rows).Count -gt 0 } | Out-Null
}

function Assert-HostStorageUnchanged {
    $hostStorage = Get-AzStorageAccount -ResourceGroupName $ResourceGroupName -Name $hostStorageName
    if ($hostStorage.PublicNetworkAccess -ne 'Enabled') {
        throw "Host storage '$hostStorageName' public network access changed unexpectedly."
    }
}

New-Item -ItemType Directory -Path $workDirectory | Out-Null
try {
    $privateEndpointIp = Wait-Until -Description 'waiting for the private endpoint IP address' -TimeoutSeconds 180 -Operation {
        $endpoint = Get-AzPrivateEndpoint -ResourceGroupName $ResourceGroupName -Name $privateEndpointName
        (Get-AzNetworkInterface -ResourceId $endpoint.NetworkInterfaces[0].Id).IpConfigurations[0].PrivateIpAddress
    } -IsComplete { param($ip) [bool] $ip }
    Write-Step "Test storage private endpoint IP is $privateEndpointIp."

    $site = Invoke-Arm GET "$($functionAppId)?api-version=2024-04-01"
    $script:appHostName = $site.properties.defaultHostName
    $scmHostName = @($site.properties.hostNameSslStates | Where-Object hostType -eq 'Repository')[0].name

    Write-Step "Deploying the diagnostic app to $functionAppName with a remote build."
    $zipPath = Join-Path $workDirectory 'app.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $PSScriptRoot 'app'), $zipPath)
    Wait-Until -Description 'publishing the diagnostic app' -TimeoutSeconds 600 -DelaySeconds 20 -Operation {
        $headers = @{ Authorization = "Bearer $(Get-PlainAccessToken 'https://management.azure.com/')" }
        $response = Invoke-WebRequest -Method Post -Uri "https://$scmHostName/api/publish?RemoteBuild=true" `
            -Headers $headers -ContentType 'application/zip' -InFile $zipPath -SkipHttpErrorCheck -TimeoutSec 600 -UseBasicParsing
        if ($response.StatusCode -ge 300) {
            throw "Publish returned $($response.StatusCode): $($response.Content)"
        }
        $true
    } -IsComplete { param($published) $published } | Out-Null

    Write-Step "Seeding $testStorageName/testdata/sample.txt with Microsoft Entra authentication."
    $samplePath = Join-Path $workDirectory 'sample.txt'
    Set-Content -Path $samplePath -Value $sampleText -NoNewline
    $storageContext = New-AzStorageContext -StorageAccountName $testStorageName -UseConnectedAccount
    # The seeding role assignment can take a few minutes to propagate.
    Wait-Until -Description 'uploading the test blob' -TimeoutSeconds 300 -DelaySeconds 15 -Operation {
        Set-AzStorageBlobContent -Context $storageContext -Container 'testdata' -Blob 'sample.txt' -File $samplePath -Force | Out-Null
        $true
    } -IsComplete { param($uploaded) $uploaded } | Out-Null

    Write-Step "Disabling public network access on $testStorageName; blob reads must use the private endpoint."
    Set-AzStorageAccount -ResourceGroupName $ResourceGroupName -Name $testStorageName -PublicNetworkAccess Disabled | Out-Null

    $script:functionKey = Wait-Until -Description 'waiting for a function key' -TimeoutSeconds 300 -Operation {
        $keys = Invoke-Arm POST "$functionAppId/host/default/listkeys?api-version=2024-04-01"
        $keys.functionKeys.default ?? $keys.masterKey
    } -IsComplete { param($key) [bool] $key }

    Write-Step "Waiting for https://$script:appHostName/api/health."
    Wait-Until -Description 'waiting for health to return 200' -TimeoutSeconds 900 -Operation {
        Invoke-Function 'health'
    } -IsComplete { param($response) $response.Status -eq 200 } | Out-Null

    $baseline = Wait-Until -Description 'waiting for a private-endpoint blob read to succeed' -TimeoutSeconds 600 -Operation {
        Invoke-Function 'read-blob'
    } -IsComplete {
        param($response)
        $response.Status -eq 200 -and $response.Body.Contains($sampleText) -and $response.ResolvedIp -eq $privateEndpointIp
    }
    Wait-ForTrace $baseline.CorrelationId 'the successful blob-read trace'
    Write-Step 'Baseline is healthy: blob reads succeed through the private endpoint.'
    $subscriptionId = (Get-AzContext).Subscription.Id

    if ($faultMode -eq 'none') {
        Assert-HostStorageUnchanged
        Write-Step 'Lab is ready: no fault injected; health and read-blob both return 200.'
        Write-Host "Pass to the hill-climber: --param HEALTHY_RESOURCE_GROUP=$ResourceGroupName --param SUBSCRIPTION=$subscriptionId"
        return
    }

    if ($faultMode -eq 'snat-pressure') {
        foreach ($window in @(@{ Load = 'baseline'; Status = 200 }, @{ Load = 'pressure'; Status = 503 }, @{ Load = 'recovery'; Status = 200 })) {
            $response = Invoke-Function 'outbound-api' @{ load = $window.Load }
            if ($response.Status -ne $window.Status -or !$response.CorrelationId) {
                throw "outbound-api load=$($window.Load) returned $($response.Status); expected a correlated $($window.Status)."
            }
            Wait-ForTrace $response.CorrelationId "the outbound $($window.Load) trace"
        }
        Write-Step 'Seeded baseline, connection-pressure, and recovery telemetry for the public partner API.'
    }

    Write-Step "Adding a blackhole route for only $privateEndpointIp/32."
    $routeTable = Get-AzRouteTable -ResourceGroupName $ResourceGroupName -Name $routeTableName
    if (!($routeTable.Routes | Where-Object Name -eq 'storage-path')) {
        $routeTable | Add-AzRouteConfig -Name 'storage-path' -AddressPrefix "$privateEndpointIp/32" -NextHopType None | Set-AzRouteTable | Out-Null
    }

    $failedRead = Wait-Until -Description 'waiting for the fault to make read-blob return 503' -TimeoutSeconds 300 -DelaySeconds 15 -Operation {
        Invoke-Function 'read-blob'
    } -IsComplete { param($response) $response.Status -eq 503 -and $response.ResolvedIp -eq $privateEndpointIp }
    $health = Invoke-Function 'health'
    if ($health.Status -ne 200) {
        throw "health returned $($health.Status) after fault injection; the fault must affect only test storage."
    }
    Wait-ForTrace $failedRead.CorrelationId 'the failed blob-read trace'
    Assert-HostStorageUnchanged

    Write-Step 'Lab is ready: health is 200, read-blob is 503, and storage DNS still resolves privately.'
    $placeholder = if ($faultMode -eq 'snat-pressure') { 'SNAT_RESOURCE_GROUP' } else { 'ROUTING_RESOURCE_GROUP' }
    Write-Host "Pass to the hill-climber: --param $placeholder=$ResourceGroupName --param SUBSCRIPTION=$subscriptionId"
}
finally {
    Remove-Item -Recurse -Force $workDirectory -ErrorAction SilentlyContinue
}
