# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.

BeforeAll {
    . (Join-Path $PSScriptRoot 'Invoke-McpHillclimb.ps1')

    function New-TestRepository {
        $root = Join-Path ([IO.Path]::GetTempPath()) "hillclimb-$([Guid]::NewGuid().ToString('N'))"
        New-Item -ItemType Directory -Path $root | Out-Null
        git -C $root init --quiet
        git -C $root config user.email 'test@example.com'
        git -C $root config user.name 'test'
        git -C $root config core.autocrlf false
        New-Item -ItemType Directory -Path (Join-Path $root 'src') | Out-Null
        Set-Content (Join-Path $root 'src/a.cs') 'original a'
        Set-Content (Join-Path $root 'src/b.cs') 'original b'
        git -C $root add . 2>$null
        git -C $root commit --quiet -m init
        return $root
    }
}

Describe 'Test-VallyVersion' {
    It 'accepts <Text> = <Expected>' -TestCases @(
        @{ Text = '0.17.0'; Expected = $true }
        @{ Text = 'vally 0.18.2'; Expected = $true }
        @{ Text = '1.0.0'; Expected = $true }
        @{ Text = '0.14.0'; Expected = $false }
        @{ Text = 'not found'; Expected = $false }
    ) {
        Test-VallyVersion $Text | Should -Be $Expected
    }
}

Describe 'Get-NextIteration' {
    It 'counts only iterations with a decision' {
        $run = Join-Path $TestDrive 'run'
        New-Item -ItemType Directory -Path "$run/iter-0", "$run/iter-1", "$run/iter-2" -Force | Out-Null
        Set-Content "$run/iter-0/decision.json" '{}'
        Set-Content "$run/iter-1/decision.json" '{}'
        # iter-2 only has the packet written by the iter-1 comparison.
        Set-Content "$run/iter-2/packet.md" 'packet'

        Get-NextIteration $run | Should -Be 2
    }

    It 'returns 0 for a new run' {
        Get-NextIteration (Join-Path $TestDrive 'empty') | Should -Be 0
    }
}

Describe 'Get-Budget' {
    It 'counts dev trials for every iteration and held-out trials twice' {
        $summary = [pscustomobject]@{ models = @('m1', 'm2'); runs = 3; maxIterations = 4; maxPaidTrials = 500 }

        $budget = Get-Budget $summary 5 2

        $budget.devTrialsPerRun | Should -Be 30
        $budget.maxDevTrials | Should -Be 150
        $budget.heldOutTrials | Should -Be 24
        $budget.maxTotalTrials | Should -Be 174
    }

    It 'treats no models as the default model' {
        $summary = [pscustomobject]@{ models = @(); runs = 1; maxIterations = 0; maxPaidTrials = 10 }

        (Get-Budget $summary 2 0).maxTotalTrials | Should -Be 2
    }

    It 'rejects a worst case above maxPaidTrials and treats 0 as uncapped' {
        { Assert-WithinBudget @{ maxTotalTrials = 81; maxPaidTrials = 80 } } | Should -Throw '*maxPaidTrials*'
        { Assert-WithinBudget @{ maxTotalTrials = 80; maxPaidTrials = 80 } } | Should -Not -Throw
        { Assert-WithinBudget @{ maxTotalTrials = 500; maxPaidTrials = 0 } } | Should -Not -Throw
    }
}

Describe 'Get-StimulusCount' {
    It 'counts stimulus entries' {
        $spec = Join-Path $TestDrive 'eval.yaml'
        Set-Content $spec "stimuli:`n  - name: one`n    prompt: a`n  - name: two`n    prompt: b`n"

        Get-StimulusCount $spec | Should -Be 2
        Get-StimulusCount $null | Should -Be 0
    }

    It 'ignores nested list items such as grader tool names' {
        $spec = Join-Path $TestDrive 'nested.eval.yaml'
        Set-Content $spec @"
name: spec
stimuli:
  - name: one
    graders:
      - type: tool-calls
        config:
          required:
            - name: tool_a
  - name: two
    rubric:
      - first
"@

        Get-StimulusCount $spec | Should -Be 2
    }
}

Describe 'Get-ChangedFiles' {
    It 'reports added, removed and modified paths' {
        $from = [ordered]@{ 'a' = '1'; 'b' = '2'; 'c' = '3' }
        $to = [ordered]@{ 'a' = '1'; 'b' = '9'; 'd' = '4' }

        Get-ChangedFiles $from $to | Should -Be @('b', 'c', 'd')
    }
}

Describe 'Working tree state' {
    BeforeEach {
        $script:RepoRoot = New-TestRepository
        $OutputRoot = Join-Path $script:RepoRoot '.work/hillclimb'
        $run = Join-Path $OutputRoot 'exp/run'
        New-Item -ItemType Directory -Path $run -Force | Out-Null
    }

    AfterEach {
        Remove-Item $script:RepoRoot -Recurse -Force -ErrorAction SilentlyContinue
    }

    It 'includes modified and untracked files but not run output' {
        Set-Content (Join-Path $script:RepoRoot 'src/a.cs') 'edited a'
        Set-Content (Join-Path $script:RepoRoot 'src/new.cs') 'new'
        Set-Content (Join-Path $run 'note.txt') 'output'

        $state = Get-WorkingState

        @($state.Keys) | Should -Be @('src/a.cs', 'src/new.cs')
    }

    It 'restores a rejected candidate to the accepted state' {
        Set-Content (Join-Path $script:RepoRoot 'src/a.cs') 'accepted a'
        $accepted = Get-WorkingState
        Save-AcceptedState $run @($accepted.Keys) $accepted

        Set-Content (Join-Path $script:RepoRoot 'src/a.cs') 'rejected a'
        Set-Content (Join-Path $script:RepoRoot 'src/b.cs') 'rejected b'
        Set-Content (Join-Path $script:RepoRoot 'src/new.cs') 'rejected new'
        $candidate = Get-WorkingState
        $files = @(Get-ChangedFiles $accepted $candidate)

        $skipped = @(Restore-AcceptedFiles $run $files $candidate)

        $skipped | Should -BeNullOrEmpty
        Get-Content (Join-Path $script:RepoRoot 'src/a.cs') | Should -Be 'accepted a'
        Get-Content (Join-Path $script:RepoRoot 'src/b.cs') | Should -Be 'original b'
        Test-Path (Join-Path $script:RepoRoot 'src/new.cs') | Should -BeFalse
    }

    It 'does not restore files edited after evaluation' {
        $accepted = Get-WorkingState
        Save-AcceptedState $run @($accepted.Keys) $accepted
        Set-Content (Join-Path $script:RepoRoot 'src/b.cs') 'evaluated b'
        $candidate = Get-WorkingState
        Set-Content (Join-Path $script:RepoRoot 'src/b.cs') 'edited later'

        $skipped = @(Restore-AcceptedFiles $run @('src/b.cs') $candidate)

        $skipped | Should -Be @('src/b.cs')
        Get-Content (Join-Path $script:RepoRoot 'src/b.cs') | Should -Be 'edited later'
    }

    It 'writes a patch for the candidate changes' {
        $accepted = Get-WorkingState
        Save-AcceptedState $run @($accepted.Keys) $accepted
        Set-Content (Join-Path $script:RepoRoot 'src/a.cs') 'candidate a'
        $patchPath = Join-Path $run 'candidate.patch'

        Save-CandidatePatch $run @('src/a.cs') $patchPath

        $patch = Get-Content $patchPath -Raw
        $patch | Should -Match '-original a'
        $patch | Should -Match '\+candidate a'
    }
}

Describe 'Assert-Runnable' {
    It 'rejects <Name>' -TestCases @(
        @{ Name = 'invalid experiments'; Summary = [pscustomobject]@{ id = 'x'; status = 'ready'; environment = 'fixture'; validationErrors = @('bad') }; Message = '*invalid*' }
        @{ Name = 'not-implemented experiments'; Summary = [pscustomobject]@{ id = 'x'; status = 'not-implemented'; environment = 'fixture'; validationErrors = @() }; Message = '*cannot run*' }
        @{ Name = 'live experiments'; Summary = [pscustomobject]@{ id = 'x'; status = 'ready'; environment = 'live'; validationErrors = @() }; Message = '*Only fixture*' }
    ) {
        { Assert-Runnable $Summary } | Should -Throw -ExpectedMessage $Message
    }
}
