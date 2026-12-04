# Hillclimbing MCP Behavior with Vally

Hillclimbing is a loop for improving how agents experience MCP tools. You change MCP source, build it, run a
fixed set of [Vally](testing-with-vally.md) evaluations against that build, and compare the result with a
baseline. A runner, not the person or agent editing the code, decides whether each candidate is accepted.

The loop has three parts:

| Part | Location | Responsibility |
|---|---|---|
| Experiments | `eng/tools/McpEvalFixture/experiments/<id>/` | Problem statement, eval specs, gates, bounds, and allowed edit paths. |
| Runner | `eng/tools/VallyEvaluator` (`--mode hillclimb`) | Validates experiments, parses Vally results, compares runs, decides, and writes failure packets and reports. |
| Orchestrator | `eng/scripts/Invoke-McpHillclimb.ps1` | Builds, runs unit tests and Vally, checks edited paths, and manages run state. |

Experiments with `environment: fixture` run against **McpEvalFixture**, a test MCP server that hosts real
production commands with fake backend services. The `MCP_FIXTURE_SCENARIO` environment variable selects a
deterministic outcome (`success`, `401`, `403`, `400`, `503`, or `network`). The matching
`mcpevalfixture_*` agent environments are defined in [`.vally.yaml`](../.vally.yaml). Production error handling
runs unchanged, so the agent sees exactly the text a user would see, without Azure resources or credentials.

Agents run in a temporary workspace, so the environments locate the fixture through the `MCP_EVAL_FIXTURE_DIR`
environment variable. The orchestrator sets it to `.work/build/McpEvalFixture`; set it to that absolute path
yourself when you run `vally eval` directly. If it is unset, the MCP server fails to load and Vally aborts the trial.

## Prerequisites

- Everything in [Testing with Vally](testing-with-vally.md#prerequisites).
- **Vally 0.17.0 or later.** The experiment specs use graders (`max-repeat`, `output-not-matches`) and
  stimulus `rubric` lists that older versions reject. `-Phase init` warns when the installed version is too old.
  Pass a specific CLI with `-VallyCommand <path>`.
- For `-Phase loop` only: the Copilot CLI (`-CopilotCommand`).

## Cost

Every Vally trial is one paid agent session, and `prompt` graders add an LLM judge call per trial. Phases that
run trials (`baseline`, `candidate`, `heldout`, `replay`, and `loop`) refuse to start without `-ConfirmCost`.

`-Phase init` runs no trials. It prints the worst-case budget:

- Dev trials per run = dev stimuli × models × `runs`.
- Held-out trials per run = held-out stimuli × models × `runs`.
- Worst case = dev per run × (1 + `bounds.maxIterations`) + held-out per run × 2 (baseline and candidate).

If the worst case is above `bounds.maxPaidTrials`, `init` fails. Set `maxPaidTrials: 0` to disable the cap.
To analyze existing results without paying for new trials, pass `-ResultsFile <results.jsonl>`.

## Workflow

```mermaid
flowchart LR
    init --> baseline
    baseline -->|iter-1/packet.md| edit[Edit editable paths]
    edit --> candidate
    candidate -->|refine| edit
    candidate -->|accept-dev| heldout
    candidate -->|reject / blocked| report
    heldout --> report
```

```powershell
# 1. Validate the experiment, record source and tool versions, and print the budget. Free.
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase init -Experiment http-auth-classification

# 2. Build the current tree, run the dev split and the held-out split once, and write iter-1/packet.md.
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase baseline -Experiment http-auth-classification -ConfirmCost

# 3. Edit files under editablePaths using the failure packet, then evaluate the candidate.
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase candidate -Experiment http-auth-classification -ConfirmCost

# 4. After accept-dev, confirm the change generalizes to the held-out split.
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase heldout -Experiment http-auth-classification -ConfirmCost

# 5. Write report.md and results.json.
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase report -Experiment http-auth-classification
```

To debug one case, rerun a single dev stimulus by its `case` tag:

```powershell
./eng/scripts/Invoke-McpHillclimb.ps1 -Phase replay -Experiment http-auth-classification -Case dev-401-storage -ConfirmCost
```

The baseline is measured on the working tree as it is when you run `baseline`. To reproduce an issue, start
from a tree that still contains the bug.

### Phases

| Phase | What it does |
|---|---|
| `init` | Validates the experiment, records spec hashes, source identity, and tool versions, checks the budget, and creates a run. |
| `baseline` | Builds, runs the dev split, and runs the held-out split once. Held-out results are never included in failure packets. |
| `candidate` | Rejects edits outside `editablePaths` or inside `frozenPaths`, builds, runs `unitTests`, reruns the dev split, and decides. |
| `heldout` | Runs the held-out split for an `accept-dev` candidate and returns `validated` or `reject`. |
| `report` | Writes `report.md` and `results.json` for the run. |
| `replay` | Reruns one dev stimulus once against the current tree. It doesn't affect decisions. |
| `loop` | Repeats improvement agent → `candidate` until a stop condition. Requires `improvementAgent.enabled: true`. |

### Decisions

Repeated trials are combined per stimulus and model. A stimulus passes when most trials pass and no grader in
`gates.mustPassGraders` fails in most trials. A stimulus is *flaky* when its trials disagree. A change between
baseline and candidate counts as an improvement or regression only when neither side is flaky; otherwise it is
reported as noise.

| Decision | Meaning |
|---|---|
| `accept-dev` | The dev pass rate meets `gates.minPassRate` with no more than `gates.maxRegressions` regressions. Run `heldout` next. |
| `refine` | The dev pass rate is below the gate and iterations remain. A new failure packet is written. |
| `reject` | Frozen or out-of-scope edits, a build or unit test failure, too many regressions, or a held-out failure. Files changed by the candidate are restored unless they changed again or `-NoRestore` is set. |
| `blocked` | The evidence is incomplete (malformed results, no trials, or mostly errored trials), or `bounds.maxIterations` is reached. |
| `validated` | The candidate also meets the gate on the held-out split. |

The `loop` phase also stops when `bounds.timeoutMinutes` elapses.

### Run output

Runs are written to `.work/hillclimb/<experiment>/<run-id>/` (gitignored), or under `-OutputRoot`:

- `manifest.json`: experiment summary, source identity, tool versions, and budget.
- `iter-<n>/`: `results.jsonl`, `decision.json`, `build.log`, `tests.log`, `changed-files.txt`,
  `candidate.patch`, and the next iteration's `packet.md`.
- `heldout/`: held-out baseline and candidate results.
- `report.md` and `results.json`: the final summary.

Failure packets list failing stimuli, failed graders, and sanitized excerpts of the agent trajectory, so an
editor can form a hypothesis without seeing the held-out split.

The orchestrator never commits, pushes, or stages files.

## Experiment schema

Each experiment is a directory under `eng/tools/McpEvalFixture/experiments/` whose name matches its `id`.
`experiment.yaml` contains:

| Field | Required | Description |
|---|---|---|
| `id` | Yes | Lowercase slug matching the directory name. |
| `issue` | Yes | The issue the experiment targets, such as `microsoft/mcp#4191`. |
| `title`, `description` | | What is wrong and how the experiment reproduces it. |
| `status` | Yes | `ready`, `not-implemented`, or `blocked`. Only `ready` experiments can run. |
| `environment` | Yes | `fixture`, `live`, or `offline`. |
| `instructions` | | Agent instructions injected into each trial, such as `AGENTS.md`. |
| `splits.dev`, `splits.heldOut` | When ready | Vally eval specs. Tag each stimulus with a unique `case` value. |
| `agentEnvironments` | When ready | The `.vally.yaml` environments the specs use. |
| `runs` | | Trials per stimulus and model. Use at least 3 to detect flakiness. |
| `models` | | Agent models to compare. Defaults to the Vally default model. |
| `judgeModel` | | Model for LLM judge graders. |
| `editablePaths` | When ready | Globs the editor may change. |
| `frozenPaths` | | Globs the editor must not change. Must cover `experiment.yaml` and both split specs; also freeze the fixture, the runner, and `.vally.yaml`. |
| `gates` | | `minPassRate` (0–1), `maxRegressions`, and `mustPassGraders` (grader names, or grader types when unnamed). Set `minPassRate` above the expected baseline pass rate (for example `1.0` for a targeted fix): a baseline that already meets the gate is accepted and no candidate can be evaluated. |
| `bounds` | | `maxIterations`, `maxPaidTrials` (0 means uncapped), and `timeoutMinutes`. |
| `unitTests` | | Entries of the form `<test project dir>::<class filter>` that run before each candidate is evaluated. |
| `metrics`, `hints`, `limitations` | | Notes for reports and editors. `limitations` must explain why a non-ready experiment can't run. |
| `improvementAgent` | | `enabled` and optional `model` for the `loop` phase. Disabled by default. |
| `output.draftPullRequest` | | `never` (default) or `accepted-candidate-only`. The orchestrator doesn't open pull requests yet. |

Validate an experiment without running trials:

```powershell
dotnet build eng/tools/VallyEvaluator/src -o .work/build/VallyEvaluator
dotnet .work/build/VallyEvaluator/VallyEvaluator.dll --mode=hillclimb --phase=validate --experiment=eng/tools/McpEvalFixture/experiments/http-auth-classification
```

Exit code 0 means ready, 2 means valid but not runnable, and 1 means invalid. Lint the specs with
`vally lint --eval-spec <spec>`.

### Writing specs

- Grader names must be unique within a file. Leave graders unnamed and use grader types in `mustPassGraders`.
- MCP tools appear to the agent as `<server>-<tool>`. The `tool-calls` grader matches `name` as a regular expression.
- `prompt` graders read the stimulus-level `rubric` list.
- Include control stimuli (success and genuine outages) so a fix for one failure can't regress the others.
- Keep instructions neutral; they must not hint at the expected answer.

## Experiments

| Experiment | Issue | Status |
|---|---|---|
| `http-auth-classification` | [#4191](https://github.com/microsoft/mcp/issues/4191) | Ready |
| `appservice-diagnose-time-format` | [#4190](https://github.com/microsoft/mcp/issues/4190) | Not implemented |
| `namespace-misselection-large-discovery` | [#4068](https://github.com/microsoft/mcp/issues/4068) | Not implemented |
| `namespace-mode-token-usage` | [#3183](https://github.com/microsoft/mcp/issues/3183) | Not implemented |
| `bestpractices-advertised-operations` | [#4089](https://github.com/microsoft/mcp/issues/4089) | Not implemented |
| `tool-output-size-telemetry` | [#3200](https://github.com/microsoft/mcp/issues/3200) | Not implemented |
| `docs-search-duplicate-variants` | [#4090](https://github.com/microsoft/mcp/issues/4090) | Not implemented |
| `arm-masked-keys-and-errors` | [#4195](https://github.com/microsoft/mcp/issues/4195) | Not implemented |

Each `not-implemented` experiment lists what is missing in `limitations`.

### `http-auth-classification`

`AuthenticatedCommand` reported every `HttpRequestException` as "Service unavailable or network connectivity
issues", so agents told users to retry later instead of signing in or fixing permissions. The fixture injects
401, 403, and 400 responses into the real `extension_cli_generate` command. The dev split has two failure cases
and three controls (503, network, and success). The held-out split covers different services and a 400 case.

## Known limitations

- Fixture experiments prove behavior against simulated failures, not real Azure endpoints.
- LLM judge (`prompt` grader) thresholds are uncalibrated until paid baseline runs are reviewed.
- Draft pull request output is a setting only; the orchestrator doesn't create pull requests.
