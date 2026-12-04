#!/usr/bin/env pwsh
#Requires -Version 7
# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.

<#
.SYNOPSIS
    Runs an MCP hillclimbing experiment: build, evaluate with Vally, compare, and emit failure packets.

.DESCRIPTION
    Orchestrates the hillclimb loop described in docs/hillclimbing.md. Parsing, gates, decisions,
    failure packets, and reports are implemented by VallyEvaluator's `--mode hillclimb`; this script
    only runs processes (dotnet, vally, git, and optionally the Copilot CLI) and manages run state.

    Phases:
      init       Validate the experiment, freeze spec hashes, print the trial budget, create a run.
      baseline   Build, run the dev split (and the held-out split once), write iter-0 and iter-1/packet.md.
      candidate  Check edited paths, build, run unit tests, rerun the dev split, and decide.
      heldout    Run the held-out split on an accept-dev candidate and decide whether it is validated.
      report     Write report.md and results.json for the run.
      replay     Rerun one dev stimulus (by its `case` tag) against the current working tree.
      loop       Repeat (improvement agent -> candidate) until a stop condition. Requires
                 improvementAgent.enabled in experiment.yaml.

    All run output goes under <OutputRoot>/<experiment-id>/<run-id>/. The script never commits,
    pushes, or stages files. On `reject`, it restores only the files the rejected candidate changed,
    and only if they still match what was evaluated (use -NoRestore to keep them).

.PARAMETER Phase
    The phase to run.

.PARAMETER Experiment
    Experiment id (directory under eng/tools/McpEvalFixture/experiments) or a path to an
    experiment directory or experiment.yaml.

.PARAMETER OutputRoot
    Root directory for run output. Defaults to <repo>/.work/hillclimb (gitignored).

.PARAMETER RunId
    Run to operate on. `init` creates a new run (defaults to a timestamp); other phases default to
    the latest run of the experiment.

.PARAMETER ConfirmCost
    Required for phases that run Vally trials, because each trial invokes a paid agent model.

.PARAMETER Case
    For `replay`: the value of the stimulus `case` tag to rerun.

.PARAMETER VallyCommand
    The Vally CLI to invoke. Must be version 0.17.0 or later.

.PARAMETER CopilotCommand
    The Copilot CLI used by the `loop` phase.

.PARAMETER ResultsFile
    Use an existing Vally results.jsonl instead of running Vally (for offline analysis and tests).
    Skips the cost confirmation for that phase.

.PARAMETER NoRestore
    Keep the working tree unchanged when a candidate is rejected.

.EXAMPLE
    ./eng/scripts/Invoke-McpHillclimb.ps1 -Phase init -Experiment http-auth-classification
    ./eng/scripts/Invoke-McpHillclimb.ps1 -Phase baseline -Experiment http-auth-classification -ConfirmCost
    # ...edit editable paths using iter-1/packet.md...
    ./eng/scripts/Invoke-McpHillclimb.ps1 -Phase candidate -Experiment http-auth-classification -ConfirmCost
#>
[CmdletBinding()]
param(
    [ValidateSet('init', 'baseline', 'candidate', 'heldout', 'report', 'replay', 'loop')]
    [string] $Phase,
    [string] $Experiment,
    [string] $OutputRoot,
    [string] $RunId,
    [switch] $ConfirmCost,
    [string] $Case,
    [string] $VallyCommand = 'vally',
    [string] $CopilotCommand = 'copilot',
    [string] $ResultsFile,
    [switch] $NoRestore
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3

$script:RepoRoot = (Resolve-Path "$PSScriptRoot/../..").Path
$script:MinimumVallyVersion = [version]'0.17.0'
$script:ExperimentsRoot = Join-Path $script:RepoRoot 'eng/tools/McpEvalFixture/experiments'
$script:EvaluatorBuildDir = Join-Path $script:RepoRoot '.work/build/VallyEvaluator'
$script:FixtureBuildDir = Join-Path $script:RepoRoot '.work/build/McpEvalFixture'
# .vally.yaml references the fixture through this variable because agents run in a temporary workspace.
$env:MCP_EVAL_FIXTURE_DIR = $script:FixtureBuildDir

function ConvertTo-RepoPath([string] $Path) {
    $relative = [IO.Path]::GetRelativePath($script:RepoRoot, $Path)
    return $relative.Replace('\', '/')
}

function Resolve-ExperimentPath([string] $Value) {
    if (!$Value) { throw "-Experiment is required." }
    if (Test-Path $Value) { return (Resolve-Path $Value).Path }
    $candidate = Join-Path $script:ExperimentsRoot $Value
    if (Test-Path $candidate) { return $candidate }
    throw "Experiment '$Value' not found as a path or under $(ConvertTo-RepoPath $script:ExperimentsRoot)."
}

function Test-VallyVersion([string] $VersionText) {
    if ($VersionText -notmatch '(\d+\.\d+\.\d+)') { return $false }
    return [version]$Matches[1] -ge $script:MinimumVallyVersion
}

function Get-NextIteration([string] $RunDir) {
    $max = -1
    foreach ($dir in Get-ChildItem -Path $RunDir -Directory -Filter 'iter-*' -ErrorAction SilentlyContinue) {
        if ($dir.Name -match '^iter-(\d+)$' -and (Test-Path (Join-Path $dir.FullName 'decision.json'))) {
            $max = [Math]::Max($max, [int]$Matches[1])
        }
    }
    return $max + 1
}

function Get-LatestDecision([string] $RunDir) {
    $next = Get-NextIteration $RunDir
    if ($next -le 0) { return $null }
    return Get-Content (Join-Path $RunDir "iter-$($next - 1)/decision.json") -Raw | ConvertFrom-Json
}

function Get-StimulusCount([string] $SpecPath) {
    if (!$SpecPath -or !(Test-Path $SpecPath)) { return 0 }
    # Count only the top-level items under 'stimuli:'; nested lists (graders, rubric) are deeper.
    $count = 0
    $inStimuli = $false
    $itemIndent = $null
    foreach ($line in Get-Content $SpecPath) {
        if ($line -match '^stimuli:\s*$') { $inStimuli = $true; continue }
        if (!$inStimuli -or $line -match '^\s*(#|$)') { continue }
        if ($line -match '^\S') { break }
        if ($line -match '^(\s*)-\s') {
            $indent = $Matches[1].Length
            if ($null -eq $itemIndent) { $itemIndent = $indent }
            if ($indent -eq $itemIndent) { $count++ }
        }
    }
    return $count
}

function Get-Budget($Summary, [int] $DevStimuli, [int] $HeldOutStimuli) {
    $models = [Math]::Max(1, @($Summary.models).Count)
    $perDevRun = $DevStimuli * $models * $Summary.runs
    $perHeldOutRun = $HeldOutStimuli * $models * $Summary.runs
    $devTrials = $perDevRun * (1 + $Summary.maxIterations)
    $heldOutTrials = $perHeldOutRun * 2
    return [ordered]@{
        devTrialsPerRun     = $perDevRun
        heldOutTrialsPerRun = $perHeldOutRun
        maxDevTrials        = $devTrials
        heldOutTrials       = $heldOutTrials
        maxTotalTrials      = $devTrials + $heldOutTrials
        maxPaidTrials       = $Summary.maxPaidTrials
        note                = 'Each trial is one agent session; LLM judge graders add judge calls per trial.'
    }
}

function Assert-WithinBudget($Budget) {
    if ($Budget.maxPaidTrials -gt 0 -and $Budget.maxTotalTrials -gt $Budget.maxPaidTrials) {
        throw "The worst-case run needs $($Budget.maxTotalTrials) trials, above bounds.maxPaidTrials ($($Budget.maxPaidTrials)). Reduce runs, stimuli, or maxIterations, or raise the cap."
    }
}

function Invoke-Logged {
    param([string] $FilePath, [string[]] $Arguments, [string] $LogFile, [string] $WorkingDirectory = $script:RepoRoot)
    Push-Location $WorkingDirectory
    try {
        $display = "$FilePath $($Arguments -join ' ')"
        Write-Host "> $display" -ForegroundColor DarkGray
        if ($LogFile) {
            New-Item -ItemType Directory -Force -Path (Split-Path $LogFile) | Out-Null
            "> $display" | Out-File -FilePath $LogFile -Append
            & $FilePath @Arguments 2>&1 | Tee-Object -FilePath $LogFile -Append | Out-Host
        }
        else {
            & $FilePath @Arguments 2>&1 | Out-Host
        }
        return $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}

function Initialize-Evaluator {
    $dll = Join-Path $script:EvaluatorBuildDir 'VallyEvaluator.dll'
    $code = Invoke-Logged dotnet @('build', (Join-Path $script:RepoRoot 'eng/tools/VallyEvaluator/src'), '-o', $script:EvaluatorBuildDir, '--nologo', '-v', 'q')
    if ($code -ne 0) { throw "Failed to build VallyEvaluator." }
    return $dll
}

function Invoke-Hillclimb {
    param([string] $HillclimbPhase, [hashtable] $Options, [int[]] $AllowedExitCodes = @(0))
    $arguments = @($script:EvaluatorDll, '--mode=hillclimb', "--phase=$HillclimbPhase")
    foreach ($key in $Options.Keys) {
        if ($null -ne $Options[$key] -and "$($Options[$key])" -ne '') {
            $arguments += "--$key=$($Options[$key])"
        }
    }
    $output = & dotnet @arguments
    $code = $LASTEXITCODE
    if ($code -notin $AllowedExitCodes) {
        throw "VallyEvaluator hillclimb phase '$HillclimbPhase' failed with exit code $code."
    }
    return ($output -join "`n")
}

function Get-ExperimentSummary([string] $ExperimentPath) {
    $json = Invoke-Hillclimb validate @{ experiment = $ExperimentPath } -AllowedExitCodes 0, 1, 2
    if (!$json) { throw "Experiment at '$ExperimentPath' could not be loaded; see the error above." }
    return $json | ConvertFrom-Json
}

function Assert-Runnable($Summary) {
    if (@($Summary.validationErrors).Count -gt 0) {
        throw "Experiment '$($Summary.id)' is invalid:`n - $(@($Summary.validationErrors) -join "`n - ")"
    }
    if ($Summary.status -ne 'ready') {
        throw "Experiment '$($Summary.id)' has status '$($Summary.status)' and cannot run."
    }
    if ($Summary.environment -ne 'fixture') {
        throw "Experiment '$($Summary.id)' uses environment '$($Summary.environment)'. Only fixture experiments are runnable; live runs need separate authorization and a prebuilt server."
    }
}

function Assert-CostConfirmed([string] $What) {
    if ($ResultsFile) { return }
    if (!$ConfirmCost) {
        throw "$What runs paid agent trials. Review the budget from '-Phase init' and pass -ConfirmCost to proceed."
    }
    $version = (& $VallyCommand --version 2>&1) -join ' '
    if (!(Test-VallyVersion $version)) {
        throw "Vally $script:MinimumVallyVersion or later is required (found '$version'). Install @microsoft/vally-cli or pass -VallyCommand."
    }
}

function Get-RunDirectory($Summary, [switch] $Create) {
    $experimentRoot = Join-Path $OutputRoot $Summary.id
    if ($Create) {
        $id = if ($RunId) { $RunId } else { Get-Date -Format 'yyyyMMdd-HHmmss' }
        $dir = Join-Path $experimentRoot $id
        if (Test-Path $dir) { throw "Run '$id' already exists at $dir." }
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        return $dir
    }
    if ($RunId) {
        $dir = Join-Path $experimentRoot $RunId
    }
    else {
        $dir = Get-ChildItem $experimentRoot -Directory -ErrorAction SilentlyContinue |
            Where-Object { Test-Path (Join-Path $_.FullName 'manifest.json') } |
            Sort-Object Name | Select-Object -Last 1 -ExpandProperty FullName
    }
    if (!$dir -or !(Test-Path (Join-Path $dir 'manifest.json'))) {
        throw "No initialized run found for '$($Summary.id)'. Run '-Phase init' first."
    }
    return $dir
}

function Assert-Frozen($Summary, [string] $RunDir) {
    $manifest = Get-Content (Join-Path $RunDir 'manifest.json') -Raw | ConvertFrom-Json -AsHashtable
    $frozen = $manifest.experiment.fileHashes
    foreach ($path in $frozen.Keys) {
        $current = $Summary.fileHashes.$path
        if ($current -ne $frozen[$path]) {
            throw "Frozen experiment file '$path' changed since init. Start a new run instead of editing the experiment or its specs."
        }
    }
}

function Get-WorkingState {
    $files = @(git -C $script:RepoRoot diff --name-only HEAD) + @(git -C $script:RepoRoot ls-files --others --exclude-standard)
    $outputPrefix = (ConvertTo-RepoPath $OutputRoot) + '/'
    $state = [ordered]@{}
    foreach ($file in ($files | Where-Object { $_ } | Sort-Object -Unique)) {
        if ($file.StartsWith($outputPrefix)) { continue }
        $full = Join-Path $script:RepoRoot $file
        $state[$file] = if (Test-Path $full -PathType Leaf) { (Get-FileHash $full -Algorithm SHA256).Hash } else { '' }
    }
    return $state
}

function Get-ChangedFiles([System.Collections.IDictionary] $From, [System.Collections.IDictionary] $To) {
    $changed = foreach ($path in (@($From.Keys) + @($To.Keys) | Sort-Object -Unique)) {
        $before = if ($From.Contains($path)) { $From[$path] } else { $null }
        $after = if ($To.Contains($path)) { $To[$path] } else { $null }
        if ($before -ne $after) { $path }
    }
    return @($changed)
}

function Read-State([string] $Path) {
    if (!(Test-Path $Path)) { return [ordered]@{} }
    $table = Get-Content $Path -Raw | ConvertFrom-Json -AsHashtable
    $ordered = [ordered]@{}
    foreach ($key in ($table.Keys | Sort-Object)) { $ordered[$key] = $table[$key] }
    return $ordered
}

function Save-AcceptedState([string] $RunDir, [string[]] $Files, [System.Collections.IDictionary] $Current) {
    $stateDir = Join-Path $RunDir 'state'
    $accepted = Read-State (Join-Path $stateDir 'accepted.json')
    foreach ($file in $Files) {
        $copy = Join-Path $stateDir "accepted-files/$file"
        if ($Current.Contains($file)) {
            $accepted[$file] = $Current[$file]
            if ($Current[$file]) {
                New-Item -ItemType Directory -Force -Path (Split-Path $copy) | Out-Null
                Copy-Item (Join-Path $script:RepoRoot $file) $copy -Force
            }
        }
        else {
            $accepted.Remove($file)
            Remove-Item $copy -Force -ErrorAction SilentlyContinue
        }
    }
    New-Item -ItemType Directory -Force -Path $stateDir | Out-Null
    $accepted | ConvertTo-Json | Set-Content (Join-Path $stateDir 'accepted.json')
}

function Restore-AcceptedFiles([string] $RunDir, [string[]] $Files, [System.Collections.IDictionary] $Evaluated) {
    $stateDir = Join-Path $RunDir 'state'
    $accepted = Read-State (Join-Path $stateDir 'accepted.json')
    $current = Get-WorkingState
    $skipped = @()
    foreach ($file in $Files) {
        $now = if ($current.Contains($file)) { $current[$file] } else { $null }
        $then = if ($Evaluated.Contains($file)) { $Evaluated[$file] } else { $null }
        if ($now -ne $then) {
            $skipped += $file
            continue
        }
        $full = Join-Path $script:RepoRoot $file
        if ($accepted.Contains($file)) {
            if ($accepted[$file]) {
                New-Item -ItemType Directory -Force -Path (Split-Path $full) | Out-Null
                Copy-Item (Join-Path $stateDir "accepted-files/$file") $full -Force
            }
            else {
                Remove-Item $full -Force -ErrorAction SilentlyContinue
            }
        }
        elseif (git -C $script:RepoRoot ls-files -- $file) {
            git -C $script:RepoRoot restore --source=HEAD --worktree -- $file
        }
        else {
            Remove-Item $full -Force -ErrorAction SilentlyContinue
        }
    }
    return $skipped
}

function Save-CandidatePatch([string] $RunDir, [string[]] $Files, [string] $PatchPath) {
    $accepted = Read-State (Join-Path $RunDir 'state/accepted.json')
    $empty = Join-Path $RunDir 'state/empty'
    New-Item -ItemType File -Force -Path $empty | Out-Null
    $patch = foreach ($file in $Files) {
        $full = Join-Path $script:RepoRoot $file
        $after = if (Test-Path $full -PathType Leaf) { $full } else { $empty }
        if ($accepted.Contains($file)) {
            $before = if ($accepted[$file]) { Join-Path $RunDir "state/accepted-files/$file" } else { $empty }
            git -C $script:RepoRoot diff --no-index --no-color -- $before $after
        }
        elseif (git -C $script:RepoRoot ls-files -- $file) {
            git -C $script:RepoRoot diff --no-color HEAD -- $file
        }
        else {
            git -C $script:RepoRoot diff --no-index --no-color -- $empty $after
        }
    }
    $global:LASTEXITCODE = 0
    ($patch -join "`n") | Set-Content $PatchPath
}

function Build-Target($Summary, [string] $LogFile) {
    $project = Join-Path $script:RepoRoot 'eng/tools/McpEvalFixture/src'
    return (Invoke-Logged dotnet @('build', $project, '-o', $script:FixtureBuildDir, '--nologo') -LogFile $LogFile) -eq 0
}

function Invoke-UnitTests($Summary, [string] $LogFile) {
    foreach ($entry in @($Summary.unitTests)) {
        $parts = $entry -split '::', 2
        $dir = Join-Path $script:RepoRoot $parts[0]
        $arguments = @('test', '--nologo')
        if ($parts.Count -gt 1) { $arguments += @('--', '--filter-class', $parts[1]) }
        if ((Invoke-Logged dotnet $arguments -LogFile $LogFile -WorkingDirectory $dir) -ne 0) { return $false }
    }
    return $true
}

function Invoke-Vally($Summary, [string] $Spec, [string] $OutputDir, [string[]] $ExtraArguments = @()) {
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $results = Join-Path $OutputDir 'results.jsonl'
    if ($ResultsFile) {
        Copy-Item $ResultsFile $results -Force
        return $results
    }

    $arguments = @('eval', '--eval-spec', $Spec, '--output-dir', $OutputDir, '--runs', "$($Summary.runs)")
    if (@($Summary.models).Count -gt 0) { $arguments += @('--model', (@($Summary.models) -join ',')) }
    if ($Summary.judgeModel) { $arguments += @('--judge-model', $Summary.judgeModel) }
    $arguments += $ExtraArguments
    $null = Invoke-Logged $VallyCommand $arguments -LogFile (Join-Path $OutputDir 'vally.log')

    # Vally writes into a timestamped subfolder of --output-dir.
    $produced = Get-ChildItem $OutputDir -Recurse -Filter 'results.jsonl' |
        Where-Object { $_.FullName -ne $results } | Sort-Object LastWriteTime | Select-Object -Last 1
    if (!$produced) {
        New-Item -ItemType File -Force -Path $results | Out-Null
        Write-Warning "Vally produced no results.jsonl in $OutputDir; the decision will be 'blocked'."
    }
    else {
        Copy-Item $produced.FullName $results -Force
    }
    return $results
}

function Get-SourceIdentity {
    $sha = (git -C $script:RepoRoot rev-parse HEAD).Trim()
    $diff = (git -C $script:RepoRoot diff HEAD --no-color) -join "`n"
    $bytes = [Text.Encoding]::UTF8.GetBytes($diff)
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).Substring(0, 16).ToLowerInvariant()
    return @{ sha = $sha; diffHash = $hash }
}

function Get-ReplayCommand($Summary) {
    return "pwsh eng/scripts/Invoke-McpHillclimb.ps1 -Phase replay -Experiment $($Summary.id) -Case <case> -ConfirmCost"
}

function Invoke-Init($Summary, [string] $ExperimentPath) {
    $budget = Get-Budget $Summary (Get-StimulusCount $Summary.devSpec) (Get-StimulusCount $Summary.heldOutSpec)
    Assert-WithinBudget $budget
    $runDir = Get-RunDirectory $Summary -Create
    $versions = [ordered]@{
        dotnet = ((& dotnet --version) -join '').Trim()
        node   = $(try { ((& node --version) -join '').Trim() } catch { 'not found' })
        vally  = $(try { ((& $VallyCommand --version 2>&1) -join ' ').Trim() } catch { 'not found' })
    }
    $manifest = [ordered]@{
        runId        = Split-Path $runDir -Leaf
        createdUtc   = (Get-Date).ToUniversalTime().ToString('o')
        experiment   = $Summary
        source       = Get-SourceIdentity
        toolVersions = $versions
        budget       = $budget
    }
    $manifest | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $runDir 'manifest.json')

    $indexPath = Join-Path $OutputRoot 'index.json'
    $index = if (Test-Path $indexPath) { @(Get-Content $indexPath -Raw | ConvertFrom-Json) } else { @() }
    $index += [pscustomobject]@{ experiment = $Summary.id; runId = $manifest.runId; createdUtc = $manifest.createdUtc; path = $runDir }
    ConvertTo-Json -InputObject @($index) -Depth 5 | Set-Content $indexPath

    Write-Host "Initialized run $($manifest.runId) at $runDir"
    $budget.GetEnumerator() | ForEach-Object { Write-Host ("  {0,-20} {1}" -f $_.Key, $_.Value) }
    if (!(Test-VallyVersion $versions.vally)) {
        Write-Warning "Vally $script:MinimumVallyVersion or later is required for paid phases (found '$($versions.vally)')."
    }
}

function Invoke-Baseline($Summary, [string] $RunDir) {
    if (Test-Path (Join-Path $RunDir 'iter-0/decision.json')) { throw "Baseline already exists for this run." }
    Assert-CostConfirmed 'The baseline phase'
    $iterDir = Join-Path $RunDir 'iter-0'
    if (!(Build-Target $Summary (Join-Path $iterDir 'build.log'))) { throw "Baseline build failed; see $iterDir/build.log." }

    $state = Get-WorkingState
    Save-AcceptedState $RunDir @($state.Keys) $state
    $state | ConvertTo-Json | Set-Content (Join-Path $RunDir 'state/baseline.json')

    $devResults = Invoke-Vally $Summary $Summary.devSpec $iterDir
    if ($Summary.heldOutSpec) {
        # Held-out baseline is measured once, up front, and is never included in packets.
        $null = Invoke-Vally $Summary $Summary.heldOutSpec (Join-Path $RunDir 'heldout/baseline')
    }

    $identity = Get-SourceIdentity
    $decision = Invoke-Hillclimb compare @{
        experiment     = $Summary.experimentDirectory
        baseline       = $devResults
        candidate      = $devResults
        outputDir      = $iterDir
        runDir         = $RunDir
        iteration      = 0
        buildSucceeded = 'true'
        sourceSha      = $identity.sha
        diffHash       = $identity.diffHash
        buildLog       = (Join-Path $iterDir 'build.log')
        replayCommand  = (Get-ReplayCommand $Summary)
        results        = $devResults
    }
    Write-Host "Baseline decision: $decision"
    if (Test-Path (Join-Path $RunDir 'iter-1/packet.md')) {
        Write-Host "Failure packet: $(Join-Path $RunDir 'iter-1/packet.md')"
    }
}

function Invoke-Candidate($Summary, [string] $RunDir) {
    $iteration = Get-NextIteration $RunDir
    if ($iteration -eq 0) { throw "Run the baseline phase first." }
    $latest = Get-LatestDecision $RunDir
    if ($latest.decision -in @('accept-dev', 'blocked')) {
        throw "The latest decision is '$($latest.decision)'; no further candidates are needed. Run '-Phase heldout' or '-Phase report'."
    }
    Assert-CostConfirmed 'The candidate phase'
    $iterDir = Join-Path $RunDir "iter-$iteration"
    New-Item -ItemType Directory -Force -Path $iterDir | Out-Null

    $baselineState = Read-State (Join-Path $RunDir 'state/baseline.json')
    $acceptedState = Read-State (Join-Path $RunDir 'state/accepted.json')
    $current = Get-WorkingState
    $cumulative = @(Get-ChangedFiles $baselineState $current)
    $iterationFiles = @(Get-ChangedFiles $acceptedState $current)
    if ($iterationFiles.Count -eq 0) { throw "No changes since the last accepted state; edit the editable paths first." }

    $changedPath = Join-Path $iterDir 'changed-files.txt'
    Set-Content $changedPath $cumulative
    $current | ConvertTo-Json | Set-Content (Join-Path $iterDir 'worktree-state.json')
    Save-CandidatePatch $RunDir $iterationFiles (Join-Path $iterDir 'candidate.patch')

    $paths = Invoke-Hillclimb check-paths @{ experiment = $Summary.experimentDirectory; changedFiles = $changedPath } | ConvertFrom-Json
    $buildOk = $true
    $testsOk = $true
    $empty = Join-Path $iterDir 'skipped.results.jsonl'
    $candidateResults = $empty
    if (@($paths.frozenViolations).Count -gt 0 -or @($paths.outsideEditable).Count -gt 0) {
        Write-Warning "Path policy violated; skipping build and evaluation."
        New-Item -ItemType File -Force -Path $empty | Out-Null
    }
    elseif (!(Build-Target $Summary (Join-Path $iterDir 'build.log'))) {
        $buildOk = $false
        New-Item -ItemType File -Force -Path $empty | Out-Null
    }
    elseif (!(Invoke-UnitTests $Summary (Join-Path $iterDir 'tests.log'))) {
        $testsOk = $false
        New-Item -ItemType File -Force -Path $empty | Out-Null
    }
    else {
        $candidateResults = Invoke-Vally $Summary $Summary.devSpec $iterDir
    }

    $identity = Get-SourceIdentity
    $decision = Invoke-Hillclimb compare @{
        experiment     = $Summary.experimentDirectory
        baseline       = (Join-Path $RunDir 'iter-0/results.jsonl')
        candidate      = $candidateResults
        outputDir      = $iterDir
        runDir         = $RunDir
        iteration      = $iteration
        changedFiles   = $changedPath
        buildSucceeded = "$buildOk".ToLowerInvariant()
        testsSucceeded = "$testsOk".ToLowerInvariant()
        sourceSha      = $identity.sha
        diffHash       = $identity.diffHash
        buildLog       = (Join-Path $iterDir 'build.log')
        replayCommand  = (Get-ReplayCommand $Summary)
        results        = $candidateResults
    }
    Write-Host "Iteration $iteration decision: $decision"

    switch ($decision) {
        { $_ -in @('accept-dev', 'refine') } { Save-AcceptedState $RunDir $iterationFiles $current }
        'reject' {
            if ($NoRestore) {
                Write-Warning "Rejected candidate left in place (-NoRestore). Patch: $iterDir/candidate.patch"
            }
            else {
                $skipped = @(Restore-AcceptedFiles $RunDir $iterationFiles $current)
                Write-Host "Restored $($iterationFiles.Count - $skipped.Count) file(s) to the last accepted state. Patch: $iterDir/candidate.patch"
                if ($skipped.Count -gt 0) { Write-Warning "Not restored (changed after evaluation): $($skipped -join ', ')" }
            }
        }
    }
    $next = Join-Path $RunDir "iter-$($iteration + 1)/packet.md"
    if (Test-Path $next) { Write-Host "Next failure packet: $next" }
    return $decision
}

function Invoke-HeldOut($Summary, [string] $RunDir) {
    $latest = Get-LatestDecision $RunDir
    if (!$latest -or $latest.decision -ne 'accept-dev') { throw "Held-out evaluation requires the latest decision to be 'accept-dev'." }
    if (!$Summary.heldOutSpec) { throw "Experiment '$($Summary.id)' has no held-out split." }
    Assert-CostConfirmed 'The held-out phase'
    $heldOutDir = Join-Path $RunDir 'heldout'
    if (!(Build-Target $Summary (Join-Path $heldOutDir 'build.log'))) { throw "Candidate build failed." }
    $candidate = Invoke-Vally $Summary $Summary.heldOutSpec (Join-Path $heldOutDir 'candidate')
    $identity = Get-SourceIdentity
    $decision = Invoke-Hillclimb compare @{
        experiment     = $Summary.experimentDirectory
        baseline       = (Join-Path $heldOutDir 'baseline/results.jsonl')
        candidate      = $candidate
        outputDir      = $heldOutDir
        runDir         = $RunDir
        iteration      = $latest.iteration
        split          = 'heldout'
        buildSucceeded = 'true'
        sourceSha      = $identity.sha
        diffHash       = $identity.diffHash
        results        = $candidate
    }
    Write-Host "Held-out decision: $decision"
    return $decision
}

function Invoke-Replay($Summary, [string] $RunDir) {
    if (!$Case) { throw "-Case is required for replay (the stimulus 'case' tag)." }
    Assert-CostConfirmed 'The replay phase'
    $replayDir = Join-Path $RunDir "replay/$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    if (!(Build-Target $Summary (Join-Path $replayDir 'build.log'))) { throw "Build failed." }
    $results = Invoke-Vally $Summary $Summary.devSpec $replayDir @('--tag', "case=$Case", '--runs', '1')
    Invoke-Hillclimb summarize @{ experiment = $Summary.experimentDirectory; results = $results; output = (Join-Path $replayDir 'summary.json') } | Out-Null
    Write-Host "Replay results: $results"
}

function Invoke-Loop($Summary, [string] $RunDir) {
    if (!$Summary.improvementAgentEnabled) {
        throw "The loop phase requires improvementAgent.enabled: true in experiment.yaml. Otherwise, edit manually and run '-Phase candidate'."
    }
    Assert-CostConfirmed 'The loop phase'
    if ((Get-NextIteration $RunDir) -eq 0) { Invoke-Baseline $Summary $RunDir }
    $deadline = (Get-Date).AddMinutes($Summary.timeoutMinutes)
    while ((Get-Date) -lt $deadline) {
        $latest = Get-LatestDecision $RunDir
        if ($latest.decision -eq 'accept-dev') { $null = Invoke-HeldOut $Summary $RunDir; break }
        if ($latest.decision -eq 'blocked') { break }
        $iteration = Get-NextIteration $RunDir
        $packet = Join-Path $RunDir "iter-$iteration/packet.md"
        if (!(Test-Path $packet)) { break }
        $prompt = @"
Read the hillclimb failure packet at '$packet' and the runbook in docs/hillclimbing.md.
Write your hypothesis to '$(Join-Path $RunDir "iter-$iteration/hypothesis.md")'.
Edit only these paths: $(@($Summary.editablePaths) -join ', '). Never edit: $(@($Summary.frozenPaths) -join ', ').
Add or update unit tests that fail before your change and pass after it, then build and run them.
Do not commit, push, or run evaluations; the runner decides the outcome.
"@
        $arguments = @('-p', $prompt, '--allow-all-tools')
        if ($Summary.improvementAgentModel) { $arguments += @('--model', $Summary.improvementAgentModel) }
        $null = Invoke-Logged $CopilotCommand $arguments -LogFile (Join-Path $RunDir "iter-$iteration/agent.log")
        $null = Invoke-Candidate $Summary $RunDir
    }
    Invoke-Report $RunDir
}

function Invoke-Report([string] $RunDir) {
    $decision = Invoke-Hillclimb report @{ runDir = $RunDir }
    Write-Host "Final decision: $decision"
    Write-Host "Report: $(Join-Path $RunDir 'report.md')"
}

if ($MyInvocation.InvocationName -eq '.') {
    return
}

if (!$Phase) { throw "-Phase is required." }
if (!$OutputRoot) { $OutputRoot = Join-Path $script:RepoRoot '.work/hillclimb' }
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
if ($ResultsFile) { $ResultsFile = (Resolve-Path $ResultsFile).Path }

$script:EvaluatorDll = Initialize-Evaluator
$experimentPath = Resolve-ExperimentPath $Experiment
$summary = Get-ExperimentSummary $experimentPath
Assert-Runnable $summary

if ($Phase -eq 'init') {
    Invoke-Init $summary $experimentPath
    return
}

$runDir = Get-RunDirectory $summary
Assert-Frozen $summary $runDir
switch ($Phase) {
    'baseline' { Invoke-Baseline $summary $runDir }
    'candidate' { $null = Invoke-Candidate $summary $runDir }
    'heldout' { $null = Invoke-HeldOut $summary $runDir }
    'report' { Invoke-Report $runDir }
    'replay' { Invoke-Replay $summary $runDir }
    'loop' { Invoke-Loop $summary $runDir }
}
