Describe "Submit-PullRequest.ps1" {
    BeforeAll {
        $submitScript = Join-Path (Join-Path $PSScriptRoot "..") "Submit-PullRequest.ps1"
    }

    BeforeEach {
        $global:ReleaseAuthRequests = [System.Collections.Generic.List[object]]::new()
        Mock Invoke-RestMethod {
            param($Method, $Uri, $Body, $Headers)

            $global:ReleaseAuthRequests.Add([PSCustomObject]@{
                Method = $Method
                Uri = $Uri
                Body = $Body
                Headers = $Headers
            })

            if ($Method -eq "POST") {
                return [PSCustomObject]@{
                    number = 42
                    html_url = "https://github.com/microsoft/mcp/pull/42"
                    user = [PSCustomObject]@{ login = "test-bot" }
                }
            }
        }

        $submitArguments = @{
            RepoOwner = "microsoft"
            RepoName = "mcp"
            BaseBranch = "release"
            PROwner = "azure-sdk"
            PRBranch = "increment-version"
            AuthToken = "test-app-token"
            PRTitle = "Increment version"
            AddBuildSummary = $false
        }
    }

    AfterEach {
        Remove-Variable ReleaseAuthRequests -Scope Global -ErrorAction SilentlyContinue
    }

    It "allows cross-fork PR creation without granting fork maintainer access" {
        & $submitScript @submitArguments -MaintainerCanModify $false

        $creation = @($global:ReleaseAuthRequests | Where-Object Method -eq "POST")[0]
        $body = $creation.Body | ConvertFrom-Json
        $body.head | Should -Be "azure-sdk:increment-version"
        $body.maintainer_can_modify | Should -BeFalse
        $creation.Headers.Authorization | Should -Be "bearer test-app-token"
    }

    It "preserves maintainer access by default for existing callers" {
        & $submitScript @submitArguments

        $creation = @($global:ReleaseAuthRequests | Where-Object Method -eq "POST")[0]
        ($creation.Body | ConvertFrom-Json).maintainer_can_modify | Should -BeTrue
    }
}

Describe "git-branch-push.ps1" {
    BeforeAll {
        $pushScript = Join-Path (Join-Path $PSScriptRoot "..") "git-branch-push.ps1"
    }

    BeforeEach {
        $global:ReleaseAuthGitCalls = [System.Collections.Generic.List[object]]::new()
        $global:ReleaseAuthExistingUrl = "https://old-token@github.com/azure-sdk/mcp.git"
        $global:ReleaseAuthSetUrlExitCode = 0
        Mock git {
            $gitArguments = @($args)
            $global:ReleaseAuthGitCalls.Add([PSCustomObject]@{ Arguments = $gitArguments })
            $global:LASTEXITCODE = 0

            if ($gitArguments.Count -eq 1 -and $gitArguments[0] -eq "remote") {
                return "azure-sdk-fork"
            }
            if ($gitArguments[0] -eq "remote" -and $gitArguments[1] -eq "get-url") {
                return $global:ReleaseAuthExistingUrl
            }
            if ($gitArguments[0] -eq "remote" -and $gitArguments[1] -eq "set-url") {
                $global:LASTEXITCODE = $global:ReleaseAuthSetUrlExitCode
                return
            }
            if ($gitArguments[0] -in @("remote", "show-ref", "checkout", "push")) {
                return
            }
            throw "Unexpected git command: $($gitArguments[0])"
        }
    }

    AfterEach {
        Remove-Variable ReleaseAuthGitCalls, ReleaseAuthExistingUrl, ReleaseAuthSetUrlExitCode -Scope Global -ErrorAction SilentlyContinue
    }

    It "refreshes an existing remote with the new installation token before pushing" {
        $newUrl = "https://x-access-token:fresh-token@github.com/azure-sdk/mcp.git"
        $output = @(& $pushScript -PRBranchName "increment-version" -CommitMsg "Increment version" -GitUrl $newUrl -SkipCommit $true 6>&1)

        $setUrl = @($global:ReleaseAuthGitCalls | Where-Object {
            $_.Arguments[0] -eq "remote" -and $_.Arguments[1] -eq "set-url"
        })
        $setUrl.Count | Should -Be 1
        $setUrl[0].Arguments[2] | Should -Be "azure-sdk-fork"
        $setUrl[0].Arguments[3] | Should -Be $newUrl
        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[0] -eq "push" }).Count | Should -Be 1
        ($output -join "`n") | Should -Not -Match "old-token|fresh-token"
    }

    It "rejects a remote that points to a different repository" {
        $global:ReleaseAuthExistingUrl = "https://old-token@github.com/other/repo.git"
        $newUrl = "https://x-access-token:fresh-token@github.com/azure-sdk/mcp.git"
        $output = @(& $pushScript -PRBranchName "increment-version" -CommitMsg "Increment version" -GitUrl $newUrl -SkipCommit $true 2>&1 6>&1)

        $LASTEXITCODE | Should -Be 1
        ($output -join "`n") | Should -Match "incompatible destination"
        ($output -join "`n") | Should -Not -Match "old-token|fresh-token"
        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[1] -eq "set-url" }).Count | Should -Be 0
        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[0] -eq "push" }).Count | Should -Be 0
    }

    It "refreshes tokens that differ only by case" {
        $global:ReleaseAuthExistingUrl = "https://x-access-token:FRESH-token@github.com/azure-sdk/mcp.git"
        $newUrl = "https://x-access-token:fresh-token@github.com/azure-sdk/mcp.git"
        & $pushScript -PRBranchName "increment-version" -CommitMsg "Increment version" -GitUrl $newUrl -SkipCommit $true

        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[1] -eq "set-url" }).Count | Should -Be 1
    }

    It "accepts case differences in the GitHub repository path" {
        $global:ReleaseAuthExistingUrl = "https://old-token@github.com/Azure-SDK/MCP.git"
        $newUrl = "https://x-access-token:fresh-token@github.com/azure-sdk/mcp.git"
        & $pushScript -PRBranchName "increment-version" -CommitMsg "Increment version" -GitUrl $newUrl -SkipCommit $true

        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[1] -eq "set-url" }).Count | Should -Be 1
        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[0] -eq "push" }).Count | Should -Be 1
    }

    It "stops if refreshing the remote credentials fails" {
        $global:ReleaseAuthSetUrlExitCode = 2
        $newUrl = "https://x-access-token:fresh-token@github.com/azure-sdk/mcp.git"
        $output = @(& $pushScript -PRBranchName "increment-version" -CommitMsg "Increment version" -GitUrl $newUrl -SkipCommit $true 2>&1 6>&1)

        $LASTEXITCODE | Should -Be 2
        ($output -join "`n") | Should -Match "Unable to update remote"
        @($global:ReleaseAuthGitCalls | Where-Object { $_.Arguments[0] -eq "push" }).Count | Should -Be 0
    }
}
