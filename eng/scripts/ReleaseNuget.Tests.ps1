Describe "NuGet ESRP staging" {
    BeforeAll {
        $templatePath = Join-Path -Path (Join-Path $PSScriptRoot "..") -ChildPath "pipelines" -AdditionalChildPath @(
            "templates", "jobs", "nuget", "release-nuget.yml"
        )
        $template = Get-Content -LiteralPath $templatePath -Raw
        $match = [regex]::Match(
            $template,
            '(?ms)^ {10}- pwsh: \|\r?\n(?<script>.*?)^ {12}displayName: Stage NuGet packages for ESRP\r?$'
        )
        if (!$match.Success) {
            throw "Could not find the NuGet ESRP staging script."
        }
        $stageScript = $match.Groups["script"].Value -replace '(?m)^ {14}', ''

        function Invoke-NuGetStaging([string] $Workspace) {
            $scriptText = $stageScript.Replace('$(Pipeline.Workspace)', $Workspace).
                Replace('${{ parameters.ServerName }}', 'Azure.Mcp.Server')
            & ([scriptblock]::Create($scriptText))
        }
    }

    It "stages product packages separately and removes stale and symbol packages" {
        $workspace = Join-Path $TestDrive "success"
        $serverDrop = Join-Path (Join-Path $workspace "drop") "Azure.Mcp.Server"
        $serverStage = Join-Path (Join-Path $workspace "esrp") "Azure.Mcp.Server"
        $platform = Join-Path $serverDrop "platform"
        $wrapper = Join-Path $serverDrop "wrapper"
        $oldStage = Join-Path $serverStage "platform"
        New-Item -ItemType Directory -Path $platform, $wrapper, $oldStage -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $platform "platform.nupkg") -Value "platform"
        Set-Content -LiteralPath (Join-Path $platform "platform.symbols.nupkg") -Value "symbols"
        Set-Content -LiteralPath (Join-Path $wrapper "wrapper.nupkg") -Value "wrapper"
        Set-Content -LiteralPath (Join-Path $oldStage "stale.nupkg") -Value "stale"

        Invoke-NuGetStaging $workspace

        @(Get-ChildItem -LiteralPath (Join-Path $serverStage "platform") -Name) | Should -Be "platform.nupkg"
        @(Get-ChildItem -LiteralPath (Join-Path $serverStage "wrapper") -Name) | Should -Be "wrapper.nupkg"
    }

    It "fails when a package group has no product packages" {
        $workspace = Join-Path $TestDrive "missing"
        $serverDrop = Join-Path (Join-Path $workspace "drop") "Azure.Mcp.Server"
        $platform = Join-Path $serverDrop "platform"
        $wrapper = Join-Path $serverDrop "wrapper"
        New-Item -ItemType Directory -Path $platform, $wrapper -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $platform "platform.symbols.nupkg") -Value "symbols"
        Set-Content -LiteralPath (Join-Path $wrapper "wrapper.nupkg") -Value "wrapper"

        { Invoke-NuGetStaging $workspace } | Should -Throw "*No product NuGet packages found*"
    }
}
