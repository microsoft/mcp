# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.

BeforeAll {
    foreach ($file in @('Test-Code.ps1', 'New-BuildInfo.ps1', 'Build-Code.ps1')) {
        $parseErrors = $null
        $ast = [System.Management.Automation.Language.Parser]::ParseFile(
            (Join-Path $PSScriptRoot $file), [ref]$null, [ref]$parseErrors)
        if ($parseErrors.Count -ne 0) {
            throw "Unable to parse $file"
        }
        foreach ($name in @('FilterTestProjects', 'CreateTestSolution', 'Get-TestProjects', 'Get-ChangedTestPaths',
                'Get-ServerProjectGraph', 'Get-ServersToPublish', 'GetServersFromBuildInfo', 'BuildServer')) {
            $definition = $ast.Find({
                param($node)
                $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name
            }, $true)
            if ($definition) {
                Set-Item -Path "Function:$name" -Value $definition.Body.GetScriptBlock()
            }
        }
    }

    function Invoke-LoggedMsBuildCommand {
        param([string] $Command, [switch] $GroupOutput)
        $script:capturedPublishCommand = $Command
    }

    function New-TestProjectFixture {
        param([string] $RelativePath, [bool] $Unit, [bool] $Live)

        $fullPath = Join-Path $RepoRoot $RelativePath
        New-Item -ItemType Directory -Path (Split-Path $fullPath -Parent) -Force | Out-Null
        Set-Content -LiteralPath $fullPath -Value @"
<Project>
  <PropertyGroup>
    <HasUnitTests>$Unit</HasUnitTests>
    <HasLiveTests>$Live</HasLiveTests>
  </PropertyGroup>
</Project>
"@
        return @{
            path = $RelativePath
            hasUnitTests = $Unit
            hasLiveTests = $Live
        }
    }
}

Describe 'Initialize test project manifest' {
    BeforeEach {
        $ErrorActionPreference = 'Stop'
        $RepoRoot = Join-Path $TestDrive 'checkout with spaces'
        $projects = @(
            (New-TestProjectFixture 'tools/Example/tests/Example.Tests/Example.Tests.csproj' $true $false),
            (New-TestProjectFixture 'tools/Example/tests/Additional.Tests/Additional.Tests.csproj' $false $true),
            (New-TestProjectFixture 'tools/ExampleExtra/tests/ExampleExtra.Tests/ExampleExtra.Tests.csproj' $true $false),
            (New-TestProjectFixture 'tools/Unrelated/tests/Unrelated.Tests/Unrelated.Tests.csproj' $true $false),
            (New-TestProjectFixture 'servers/Azure.Mcp.Server/tests/Azure.Mcp.Server.Tests/Azure.Mcp.Server.Tests.csproj' $true $false),
            (New-TestProjectFixture 'tools/Example/tests/Helper.Tests/Helper.Tests.csproj' $false $false)
        )
        Mock dotnet {
            $project = [xml](Get-Content -LiteralPath $args[1] -Raw)
            @{
                Properties = @{
                    HasUnitTests = $project.Project.PropertyGroup.HasUnitTests
                    HasLiveTests = $project.Project.PropertyGroup.HasLiveTests
                }
            } | ConvertTo-Json
        }
    }

    It 'reuses known metadata while retaining additional projects and prefix matching' {
        $scope = @(@{ path = 'tools/Example'; hasUnitTests = $true; hasLiveTests = $false })

        $actual = @(Get-TestProjects $scope)

        $actual.path | Should -Be (@($projects[0..2].path | Sort-Object))
        ($actual | Where-Object path -eq $projects[1].path).hasLiveTests | Should -BeTrue
        Should -Invoke dotnet -Times 3 -Exactly
    }

    It 'keeps an empty scope empty without evaluating any project' {
        @(Get-TestProjects @()).Count | Should -Be 0

        Should -Invoke dotnet -Times 0
    }

    It 'includes a flat analyzer test project from its build scope' {
        $analyzer = New-TestProjectFixture 'eng/analyzers/Microsoft.Mcp.Analyzers/tests/Microsoft.Mcp.Analyzers.Tests.csproj' $true $false
        $scope = @(@{ path = 'eng/analyzers/Microsoft.Mcp.Analyzers'; hasUnitTests = $true; hasLiveTests = $false })

        $actual = @(Get-TestProjects $scope)

        $actual.path | Should -Be $analyzer.path
        $actual[0].hasUnitTests | Should -BeTrue
        Should -Invoke dotnet -Times 0
    }
}

Describe 'PR changed path selection' {
    It 'adds the Azure server when tool source changes' {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @('tools/Azure.Mcp.Tools.Storage/src/StorageService.cs') `
            -KnownPaths @('tools/Azure.Mcp.Tools.Storage', 'servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeFalse
        $actual.Paths | Should -Be @('servers/Azure.Mcp.Server', 'tools/Azure.Mcp.Tools.Storage')
    }

    It 'limits a tool test-only change to its project' {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @('tools/Azure.Mcp.Tools.Storage/tests/Azure.Mcp.Tools.Storage.Tests/StorageTests.cs') `
            -KnownPaths @('tools/Azure.Mcp.Tools.Storage', 'servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeFalse
        $actual.Paths | Should -Be @('tools/Azure.Mcp.Tools.Storage')
    }

    It 'skips test and build projects when only excluded documentation changes' {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @('servers/Azure.Mcp.Server/CHANGELOG.md') `
            -KnownPaths @('servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeFalse
        $actual.Paths.Count | Should -Be 0
    }

    It 'scopes a tool changelog entry to its owning project' {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @('tools/Azure.Mcp.Tools.Storage/changelog-entries/fix.yaml') `
            -KnownPaths @('tools/Azure.Mcp.Tools.Storage', 'servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeFalse
        $actual.Paths | Should -Be @('tools/Azure.Mcp.Tools.Storage')
    }

    It 'keeps the full scope for shared engineering changes' {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @('eng/scripts/Test-Code.ps1') `
            -KnownPaths @('servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeTrue
    }

    It 'keeps the full scope for <file>' -ForEach @(
        @{ file = 'core/Microsoft.Mcp.Core/tests/Microsoft.Mcp.Tests/Client/RecordedCommandTestsBase.cs' }
        @{ file = 'core/Azure.Mcp.Core/tests/Azure.Mcp.Tests/Helpers.cs' }
        @{ file = 'Directory.Build.targets' }
        @{ file = 'global.json' }
    ) {
        $actual = Get-ChangedTestPaths `
            -ChangedFiles @($file) `
            -KnownPaths @('servers/Azure.Mcp.Server', 'core/Microsoft.Mcp.Core', 'core/Azure.Mcp.Core') `
            -CommonCodeBuildsAll $true

        $actual.BuildAll | Should -BeTrue
    }
}

Describe 'PR server publish selection' {
    BeforeEach {
        $RepoRoot = Join-Path $TestDrive 'publish checkout'
        $servers = @(
            @{ name = 'Azure.Mcp.Server'; path = 'servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj' }
            @{ name = 'Fabric.Mcp.Server'; path = 'servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj' }
            @{ name = 'Template.Mcp.Server'; path = 'servers/Template.Mcp.Server/src/Template.Mcp.Server.csproj' }
        )
        Mock Get-ServerProjectGraph {
            $ProjectPath
            switch -Wildcard ($ProjectPath) {
                '*Azure.Mcp.Server.csproj' {
                    Join-Path $RepoRoot 'tools/Azure.Mcp.Tools.Storage/src/Azure.Mcp.Tools.Storage.csproj'
                    Join-Path $RepoRoot 'tools/Transitive/src/Transitive.csproj'
                }
                '*Fabric.Mcp.Server.csproj' {
                    Join-Path $RepoRoot 'tools/Fabric.Mcp.Tools.Core/src/Fabric.Mcp.Tools.Core.csproj'
                    Join-Path $RepoRoot 'tools/Transitive/src/Transitive.csproj'
                }
            }
        }
    }

    It 'publishes only the server that references the changed tool' {
        Get-ServersToPublish $servers @('tools/Azure.Mcp.Tools.Storage/src/StorageService.cs') |
            Should -Be 'Azure.Mcp.Server'
    }

    It 'selects every server with a transitive reference to a changed project' {
        $selected = @(Get-ServersToPublish $servers @('tools/Transitive/src/Service.cs'))
        $selected | Should -Be @('Azure.Mcp.Server', 'Fabric.Mcp.Server')
    }

    It 'selects a directly changed server' {
        Get-ServersToPublish $servers @('servers/Fabric.Mcp.Server/src/Program.cs') |
            Should -Be 'Fabric.Mcp.Server'
    }

    It 'retains all servers for <path> even alongside a scoped change' -ForEach @(
        @{ path = 'core/Microsoft.Mcp.Core/src/Shared.cs' }
        @{ path = 'eng/scripts/Build-Code.ps1' }
        @{ path = 'tools/Azure.Mcp.Tools.StorageExtra/src/Service.cs' }
        @{ path = 'tools/Azure.Mcp.Tools.Storage/src/Removed.csproj' }
        @{ path = 'servers/Azure.Mcp.Server/vscode/package-lock.json' }
    ) {
        $selected = @(Get-ServersToPublish $servers @('tools/Azure.Mcp.Tools.Storage/src/StorageService.cs', $path))
        $selected | Should -Be $servers.name
    }

    It 'retains all servers when graph discovery fails after one server was selected' {
        function LogWarning($Message) { Write-Warning $Message }
        Mock LogWarning {}
        Mock Get-ServerProjectGraph { throw 'Graph evaluation failed' } -ParameterFilter { $ProjectPath -like '*Fabric.Mcp.Server.csproj' }
        $selected = @(Get-ServersToPublish $servers @('tools/Azure.Mcp.Tools.Storage/src/StorageService.cs'))
        $selected | Should -Be $servers.name
        Should -Invoke LogWarning -Times 1 -Exactly
    }

    It 'uses the publish scope for Release builds without changing unscoped or explicitly named builds' {
        $buildInfoPath = Join-Path $TestDrive 'publish-info.json'
        @{ servers = $servers; serversToPublish = @('Azure.Mcp.Server') } |
            ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $buildInfoPath

        $ReleaseBuild = $true
        $ServerName = $null
        @(GetServersFromBuildInfo).name | Should -Be 'Azure.Mcp.Server'

        $ServerName = 'Fabric.Mcp.Server'
        @(GetServersFromBuildInfo).name | Should -Be 'Fabric.Mcp.Server'

        $ServerName = $null
        $ReleaseBuild = $false
        @(GetServersFromBuildInfo).name | Should -Be $servers.name
    }
}

Describe 'BuildServer runtime-scoped publish' {
    BeforeEach {
        $OutputPath = Join-Path $TestDrive 'publish-output'
        $PlatformName = $null
        $ReleaseBuild = $true
        $SelfContained = $true
        $SingleFile = $true
        $ReadyToRun = $false
        $SmokeTest = $false
        $script:capturedPublishCommand = $null
        Mock Test-Path { $true }
    }

    It 'limits <kind> publish to the requested runtime' -ForEach @(
        @{ kind = 'trimmed'; trimmed = $true; native = $false }
        @{ kind = 'native'; trimmed = $false; native = $true }
    ) {
        param($kind, $trimmed, $native)
        $server = @{
            name = 'Azure.Mcp.Server'
            path = 'servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj'
            version = '1.0.0'
            cliName = 'azmcp'
            platforms = @(@{
                    name = 'windows-x64'
                    dotnetOs = 'win'
                    architecture = 'x64'
                    extension = '.exe'
                    artifactPath = 'win-x64'
                    trimmed = $trimmed
                    native = $native
                })
        }

        BuildServer $server

        $script:capturedPublishCommand | Should -Match '/p:RuntimeIdentifiers=win-x64'
    }

    It 'does not override runtime identifiers for an untrimmed publish' {
        $server = @{
            name = 'Azure.Mcp.Server'
            path = 'servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj'
            version = '1.0.0'
            cliName = 'azmcp'
            platforms = @(@{
                    name = 'windows-x64'
                    dotnetOs = 'win'
                    architecture = 'x64'
                    extension = '.exe'
                    artifactPath = 'win-x64'
                    trimmed = $false
                    native = $false
                })
        }

        BuildServer $server

        $script:capturedPublishCommand | Should -Not -Match '/p:RuntimeIdentifiers='
    }
}

Describe 'Test-Code cached selection' {
    BeforeEach {
        $ErrorActionPreference = 'Stop'
        $RepoRoot = Join-Path $TestDrive 'different checkout & spaces'
        $projects = @(
            (New-TestProjectFixture 'tools/Example/tests/Unit & More.Tests/Unit.Tests.csproj' $true $false),
            (New-TestProjectFixture 'tools/Example/tests/Live.Tests/Live.Tests.csproj' $false $true),
            (New-TestProjectFixture 'tools/Example/tests/Both.Tests/Both.Tests.csproj' $true $true),
            (New-TestProjectFixture 'tools/Example/tests/Legacy.Tests/Legacy.Tests.csproj' $false $true),
            (New-TestProjectFixture 'tools/Other/tests/Other.Tests/Other.Tests.csproj' $true $false)
        )
        foreach ($project in $projects[1..2]) {
            Set-Content -LiteralPath (Join-Path (Split-Path (Join-Path $RepoRoot $project.path) -Parent) 'assets.json') -Value '{}'
        }
        $BuildInfo = @{
            pathsToTest = @(@{ path = 'tools/Example' })
            testProjects = $projects
        } | ConvertTo-Json -Depth 5 | ConvertFrom-Json -AsHashtable
        $useCachedTestProjects = $true
        $TestType = 'All'
        $Paths = $null
        Mock dotnet { throw 'Cached selection must not evaluate projects.' }
    }

    It 'selects <mode> projects from a JSON-round-tripped manifest' -TestCases @(
        @{ mode = 'Unit'; indexes = @(0, 2) },
        @{ mode = 'Live'; indexes = @(1, 2, 3) },
        @{ mode = 'Recorded'; indexes = @(1, 2) },
        @{ mode = 'All'; indexes = @(0, 1, 2, 3) }
    ) {
        param($mode, $indexes)
        $TestType = $mode

        $actual = @(FilterTestProjects)
        $expected = @($indexes | ForEach-Object { Join-Path $RepoRoot $projects[$_].path })

        $actual | Should -Be $expected
        Should -Invoke dotnet -Times 0
    }

    It 'preserves normalized wildcard path filters' {
        $Paths = @('Example\tests\B*')

        @(FilterTestProjects) | Should -Be @(Join-Path $RepoRoot $projects[2].path)
    }

    It 'selects analyzer tests from a cached scoped manifest' {
        $analyzer = New-TestProjectFixture 'eng/analyzers/Microsoft.Mcp.Analyzers/tests/Microsoft.Mcp.Analyzers.Tests.csproj' $true $false
        $BuildInfo.pathsToTest += @{ path = 'eng/analyzers/Microsoft.Mcp.Analyzers' }
        $BuildInfo.testProjects += $analyzer

        @(FilterTestProjects) | Should -Contain (Join-Path $RepoRoot $analyzer.path)
        Should -Invoke dotnet -Times 0
    }

    It 'does not fall back to discovery for an explicitly empty manifest' {
        $BuildInfo.testProjects = @()

        { FilterTestProjects } | Should -Throw '*No test projects found*'
        Should -Invoke dotnet -Times 0
    }

    It 'reports a missing manifest project' {
        $BuildInfo.testProjects[0].path = 'tools/missing/Missing.Tests.csproj'

        { FilterTestProjects } | Should -Throw '*Test project from build info not found*'
        Should -Invoke dotnet -Times 0
    }

    It 'creates a portable and XML-escaped solution without invoking dotnet' {
        $selectedProjects = @(FilterTestProjects)
        $workPath = Join-Path $RepoRoot '.work\tests'
        New-Item -ItemType Directory -Path $workPath -Force | Out-Null

        $solution = CreateTestSolution -workPath $workPath -testProjects $selectedProjects
        $xml = [xml](Get-Content -LiteralPath $solution -Raw)
        $xml.Solution.Project.Count | Should -Be $selectedProjects.Count
        $actual = @($xml.Solution.Project | ForEach-Object {
            [IO.Path]::IsPathRooted($_.Path) | Should -BeFalse
            [IO.Path]::GetFullPath((Join-Path $workPath $_.Path))
        })
        $actual | Should -Be @($selectedProjects | ForEach-Object { [IO.Path]::GetFullPath($_) })
        Should -Invoke dotnet -Times 0
    }

    It 'retains discovery for local runs and older build info' -TestCases @(
        @{ scoped = $false },
        @{ scoped = $true }
    ) {
        param($scoped)
        $useCachedTestProjects = $false
        if ($scoped) {
            $BuildInfo.Remove('testProjects')
        }
        else {
            $BuildInfo = $null
        }
        Mock dotnet {
            $project = [xml](Get-Content -LiteralPath $args[1] -Raw)
            @{
                Properties = @{
                    HasUnitTests = $project.Project.PropertyGroup.HasUnitTests
                    HasLiveTests = $project.Project.PropertyGroup.HasLiveTests
                }
            } | ConvertTo-Json
        }

        $actual = @(FilterTestProjects | ForEach-Object { $_.Replace('\', '/') } | Sort-Object)
        $expected = @($projects | Where-Object { !$scoped -or $_.path.StartsWith('tools/Example') } |
            ForEach-Object { (Join-Path $RepoRoot $_.path).Replace('\', '/') } | Sort-Object)

        $actual | Should -Be $expected
        Should -Invoke dotnet -Times $projects.Count -Exactly
    }
}
