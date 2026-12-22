# MCP hill-climber

A local runner that improves Azure MCP tool code and descriptions against fixed evaluations. It builds
the server from a commit, measures it with [vally](https://aka.ms/vally) evals, lets a Copilot CLI
agent propose a fix, and keeps the fix only if the evals measurably improve. Nothing is committed,
pushed, or deployed: the result is a patch for you to review.

It works with any Azure MCP toolset. Each experiment is a spec that names the evals to run, the files
the agent may change, and the goal. Some experiments also need Azure resources for the evals to run
against. The specs in this folder are [examples](#example-experiments); see
[Adding an experiment](#adding-an-experiment) to target another tool or service.

## How it works

```mermaid
flowchart TD
    subgraph Setup["Set up"]
        A["Spec, evals, and any<br/>Azure resources they need"] --> B["Snapshot evals;<br/>worktree at the baseline ref"]
    end
    subgraph Baseline["Baseline"]
        C["Build azmcp"] --> D["Run dev evals<br/>models × scenarios × repetitions"]
    end
    subgraph Loop["Improvement loop: up to maxIterations"]
        E["Feedback: failing trials<br/>and failed calls"] --> F["Improvement agent edits<br/>allowed files"]
        F --> G["Build and unit tests"]
        G -- "fail" --> R["Repair loop:<br/>up to maxTestRepairs"] --> G
        G -- "pass" --> H["Re-run dev evals"]
        H --> I{"Decision"}
        I -- "accepted or refinement" --> K["Becomes the next<br/>starting point"]
        I -- "rejected" --> L["Patch and reason passed<br/>to the next iteration"]
    end
    subgraph Confirm["Confirm and review"]
        M["Held-out evals, once:<br/>baseline vs accepted patch"] --> N["report.md, patches,<br/>detailed-summary.md"]
        N --> O["You review and open a PR"]
    end
    B --> C
    D --> E
    K -- "next iteration" --> E
    L -- "next iteration" --> E
    I -. "after the last iteration" .-> M
```

1. **Set up.** The runner copies `evaluations.root` from your working tree into the run directory, so
   evals needn't be committed and can't change mid-run. It then creates a detached worktree at the
   baseline ref.
2. **Baseline.** It builds and publishes `azmcp` with the same settings as `azure-sdk-pr`'s
   `azure-mcp.psm1` commit builds. Then it runs the development evals with the repo-pinned vally
   (`eng/common/scripts/eval`).
3. **Improvement loop.** Each iteration:
   1. An agent reads the feedback and edits only `target.editablePaths` (see
      [Improvement agent](#improvement-agent)).
   2. The runner rebuilds and runs unit tests. On failure, the repair loop gives the agent the errors
      and retries.
   3. The runner re-runs the dev evals and decides whether the candidate is accepted, kept as a
      refinement, or rejected (see [Acceptance](#acceptance)).
4. **Confirm.** If a patch was accepted, the held-out evals (which the agent never sees) run once
   against the baseline and up to two accepted candidates: the best by development pass rate, and the
   last. The better one that holds up there is kept (see [Acceptance](#acceptance)).
5. **Review.** You read the report and apply the patch with `git apply`.

### Loops

| Loop | Limit | What repeats |
| --- | --- | --- |
| Improvement | `limits.maxIterations` | Agent edit, build and test, evaluate, decide. Iterations continue after an acceptance, so later ones can improve on it. Each starts from the best candidate so far; after a rejection, the next agent also gets the rejected patch and the reason. The loop stops early when that starting point has nothing left to fix (see below). |
| Repair | `improvementAgent.maxTestRepairs` per iteration (default 0) | A failed build or unit test goes back to the agent with the errors. When repairs run out, the iteration is rejected and the improvement loop continues. |
| Trials | `experiment.repetitions`, `heldOutRepetitions` | Each eval scenario runs this many times per model, to reduce noise. This is sampling, not feedback. |

`limits.maxDurationMinutes` stops all loops. The held-out check runs once, and a new climb (for example,
after a fix merges) is a new run.

Before each iteration, the runner checks the current starting point: the baseline, or the last accepted
or refined candidate. If none of its trials failed, had failed matching calls, or had execution errors,
and its MCP invocation rate meets the minimum, the loop stops. `report.md` then says "Stopped early" and
`report.json` has `stopReason: "no-actionable-failures"`. A saturated baseline stops before iteration 1,
so its status stays `rejected` because nothing was accepted.

## Prerequisites

- .NET SDK from `global.json`, Node.js 24.14.1+ (required by vally), PowerShell 7.4+, and Git
- `npm ci` in `eng/common/scripts/eval`
- [GitHub Copilot CLI](https://docs.github.com/copilot/how-tos/set-up/install-copilot-cli), signed in.
  Vally's Copilot SDK uses the same sign-in for answer and judge models.
- `az login` with access to the resources the evals target (see [Azure sign-in](#azure-sign-in))

## Running a hill-climb

Runs take up to `limits.maxDurationMinutes` and use AI credits for every trial, judge call, and agent
session, so start small. `specs/appconfig-smoke.yaml` needs only `az login`, so it's a cheap way to
check your setup. Replace `<spec>` and the `--param` values with those of your experiment; specs that
need params show a full command in their header comment. To have Copilot CLI run these steps for you,
see [Example Copilot CLI prompt](#example-copilot-cli-prompt).

1. **Get the code to test.** Fetch the remote that points to microsoft/mcp (here `upstream`), so
   `--baseline upstream/main` tests what has shipped:

   ```powershell
   git fetch upstream
   ```

2. **Prepare the Azure resources** the evals run against, if any. Check that they're still in the state
   the evals expect (for example, a fault is still injected and recent telemetry exists). Otherwise
   deploy or reset them (see [Azure resources for evals](#azure-resources-for-evals)).

3. **Sign in to Azure** in the shell that will run the hill-climber (see [Azure sign-in](#azure-sign-in)):

   ```powershell
   az account set --subscription <subscription>
   $env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
   ```

4. **Preview the plan.** A dry run only reads the spec and evals, then prints the models, trial counts,
   limits, and skills setting:

   ```powershell
   node eng/tools/McpHillClimber/hillclimb.mjs --spec eng/tools/McpHillClimber/specs/<spec>.yaml `
     --baseline upstream/main --param <NAME>=<value> --dry-run
   ```

5. **Optionally measure the baseline only.** Run the same command with `--baseline-only` instead of
   `--dry-run`. This builds the server and runs the dev evals without the improvement agent, so you can
   confirm the evals fail for the reason you expect before you pay for a climb.

6. **Hill-climb.** Run the same command with no mode flag. The run directory is printed at the start;
   `report.md` there is updated after each iteration.

7. **Summarize and review.**

   ```powershell
   node eng/tools/McpHillClimber/summarize.mjs --run .work/hillclimb/<run>
   ```

   Read `detailed-summary.md`. If a patch was accepted and the held-out check passed, apply it on a
   branch with `git apply <run>/iteration-N/candidate.patch`, then review it like any PR: docs,
   changelog entry, and recorded tests.

8. **Clean up.** Remove the run's worktrees (listed in `report.json`) with `git worktree remove <path>`
   and `git worktree prune`, and restore your default subscription with `az account set`.

### Example Copilot CLI prompt

Instead of running the steps yourself, you can give Copilot CLI a prompt like this from the repo root.
Replace the placeholders; [kql-errors](#kql-errors) shows real `--param` names.

```text
Run a hill-climb for the Azure MCP repo using the framework in eng/tools/McpHillClimber
(read its README.md first, especially "Reducing failed tool calls", "Skills and az CLI",
"Summarizing a run", and the section for my experiment's Azure resources).

Rules:
- Don't cancel or stop a run unless I explicitly say so, even if it's slow.
- Ask me before anything that costs AI credits or Azure money (hill-climb runs, resource redeploys).
- Ask me before any git commit or push. Never commit anything under .work/; run directories
  contain real subscription IDs.
- Don't change my Copilot settings (no `copilot skill disable`, no settings files). The runner
  already turns skills off for its own processes.
- Track and report AI credits and tokens.
- Explain results clearly: the baseline, what each iteration changed, why it was accepted or
  rejected, and whether the held-out check passed.

Steps:
1. Make sure my branch is up to date, then run `git fetch upstream`.
2. If the evals need Azure resources (<resource groups> in subscription <subscription>), check that
   they exist and are in the state the evals expect, as described in the README section for my
   experiment (for example, a fault is still injected or recent telemetry exists). If any are stale,
   missing, or expire before the run would finish, propose the redeploy command from the README and
   wait for my approval. If the evals need no resources, just confirm I'm signed in to Azure.
3. Do a --dry-run and show me the plan (models, trials, limits, skills).
4. After I approve, run in the background:
   node eng/tools/McpHillClimber/hillclimb.mjs --spec eng/tools/McpHillClimber/specs/<spec>.yaml `
     --baseline upstream/main --param <NAME>=<value> ...
   Give me brief progress updates (phase, iteration, decision).
5. When it finishes, run summarize.mjs on the run directory and report:
   - the baseline vs each iteration (pass rate, failures per trial, az CLI trials/calls,
     agent credits and tokens);
   - the failed-call types that remain;
   - the accepted patch, if any, with a short explanation;
   - any trials that loaded skills or hit execution errors.
   Don't export results or commit anything until I decide.
```

## Options

| Option | Description |
| --- | --- |
| `--spec <yaml>` | Experiment spec (required) |
| `--param KEY=VALUE` | Value for a `${KEY}` placeholder in the evals; overrides `evaluations.params` |
| `--baseline <ref>` | MCP commit or branch to start from; overrides `target.baselineRef` |
| `--dry-run` | Print the plan and budget only |
| `--baseline-only` | Build and evaluate the baseline, without the improvement agent |
| `--answer-model <id>` | Repeatable; overrides `models.answers` |
| `--judge-model <id>` | Overrides `models.judges` |
| `--improvement-model <id>` | Overrides `improvementAgent.model` |
| `--skills none\|all` | `none` (default) keeps skills out of the run; `all` allows them. See [Skills](#skills-and-az-cli) |

### Artifacts

Each run writes to `.work/hillclimb/<name>-<timestamp>-<id>/`, which Git ignores:

| File | Contents |
| --- | --- |
| `report.md`, `report.json` | Metrics per scenario and model, and decisions. `report.json` also records each agent session's AI credits, models, and tokens (input, output, cache read/write, reasoning); `report.md` sums credits and input/output tokens per iteration |
| `evaluations/` | The eval snapshot; its SHA-256 is in the report |
| `iteration-N/feedback.md` | The agent's input: why the last candidate wasn't kept (with build and test errors); which of its changed commands the trials called; every failed MCP call grouped by tool and cause; then the trials that failed or had failed MCP calls, worst first and numbered, each with its MCP calls in order (tool, command, argument names, outcome), sample failed calls, grader evidence, and an answer excerpt |
| `iteration-N/changes.md` | The agent's account of each change: files, the trial numbers and failed calls or grader evidence it addresses, and the cause it found |
| `iteration-N/candidate.patch` | The candidate's changes |
| `agent.jsonl` | Each agent session's CLI JSON event log, including token usage per call |
| `agent-usage.json` | Each agent session's usage, from `copilot --usage-output-file` |
| `agent-skills.json` | Skills installed for each agent session |
| `*.log` | Build, test, and vally logs |

To clean up, remove the run's worktrees (listed in `report.json`) with `git worktree remove <path>`,
then run `git worktree prune`.

### Summarizing a run

`summarize.mjs` writes `detailed-summary.md`, covering:

- the outcome;
- setup: models, the agent's actual model, and its credits and tokens;
- a timeline and metrics per phase;
- failed calls grouped by type, such as wrong command, unknown argument, missing option, or KQL
  rejected by the service. Without an `objective`, every MCP call is counted;
- each iteration's patch files, changelog text, agent sessions, and build or test failures;
- trial grids with the judge's reasons, and the held-out check for each finalist;
- for each iteration, whether the development and held-out trials called the code its patch changed:
  calls, failed calls, and the pass rate of trials that called it vs. didn't. Changes no trial called
  are flagged, since they could not have affected the score. The match is by toolset and command
  class name (`{Resource}{Operation}Command`); other toolset files count any call to that toolset,
  and calls rejected for a wrong command name don't count. It can't tell whether a specific code path
  inside a called command ran.

Add your conclusions where its comment says to.

```powershell
node eng/tools/McpHillClimber/summarize.mjs --run .work/hillclimb/<run>
```

To share results, use `--export <dir>`. It copies the reports, plan, patches, and failing test logs,
with run, repository, and home paths and GUIDs replaced (except in patches). Add `--redact <text>`
(repeatable) for lab or resource group names.

## How the run is isolated

### Improvement agent

The agent is Copilot CLI in autopilot mode, working in the candidate worktree.

- **Allowed:** it may write files and run `dotnet build`, `dotnet test`, `git status`, and `git diff`.
- **Denied:** web fetch, `az`, `azd`, and Git commands that change history, branches, or config.
- **Disabled:** every MCP server the CLI would load (user, workspace, plugin, and built-in).
- **Usage:** credits aren't capped, but each session's credits and tokens are recorded.

Every spec gets the same prompt: find each failure's cause and fix it where it lies. The agent must
work from evidence: each change has to address a failed MCP call or grader evidence in `feedback.md`,
and it records the trial numbers and cause for each change in `changes.md`. It's told not to change
code for failures it can't tie to a call (for example, the model's own reasoning) or for commands no
trial called. The fix goes in one of three places:

- the code, when it mishandles a valid request (preferred);
- the tool's description or parameters, when the model picked or used the wrong tool;
- the error message, when the caller's input is wrong.

A spec's objective only changes the metric and acceptance rule the prompt states. If the previous
candidate wasn't kept, the agent gets its patch and the reason so it can reuse the useful parts;
`feedback.md` shows which of its changed commands the trials actually called.

After the agent finishes, the runner:

1. rejects changes outside `editablePaths`, changes to eval files, and any commits;
2. rebuilds the server;
3. runs unit tests for the changed toolsets, excluding `TestType=Live`.

If the build or tests fail, `improvementAgent.maxTestRepairs` sets how many repair attempts the agent
gets. Each attempt's prompt quotes the failing tests and compiler errors and gives the full log path.
The quote is also saved as `failure-excerpt.txt`. A repair is rejected if it removes `[Fact]` or
`[Theory]` tests or adds `Skip =`.

### Agent under test

Each vally run uses a generated `.vally.yaml` whose `mcp_hillclimb` environment points at the binary
under test. It runs in temp directories outside the repo, so this repo's agent instructions can't
reach the agent.

The runner clears `COPILOT_CLI_PATH` for vally so the pinned Copilot SDK uses its bundled runtime. A
newer global Copilot CLI can fail with "SDK protocol version mismatch". The SDK falls back to a default
model for unknown model IDs, so a trial in which the requested model never ran counts as an execution
error. Subagents on other models are fine.

### Skills and az CLI

Vally gives each trial an empty Copilot config home and a temp working directory. It loads only the
skills an eval lists, and the example specs list none. Each trial's `skills` field records the skills loaded
and any `skill` tool calls, and `report.md` counts trials that used any.

`--skills none` (the default) turns that into a guarantee, so the results reflect only the MCP server:

- The run fails if any trial loaded or invoked a skill.
- The improvement agent gets no skills. `COPILOT_PLUGIN_DIR_ONLY=true` stops installed plugins from
  loading, and `--excluded-tools skill` blocks built-in, personal, and project skills such as this
  repo's `.github/skills`. Both apply only to the processes the runner starts, so your Copilot settings
  and other sessions are unaffected. Each session lists its installed skills in `agent-skills.json`.

`--skills all` allows skills.

The agent under test can also run `az` or `azd` in its shell. These calls are measured, not blocked,
so you can see how many trials relied on more than MCP. Each trial's `cliCalls` counts them, and
`report.md` and `detailed-summary.md` show an `az CLI trials / calls` column.

## Acceptance

A candidate is **accepted** when all of these hold:

- the pass rate improves by `minimumPassRateImprovementPoints`;
- no scenario or model regresses beyond its tolerance;
- there are no execution errors;
- the MCP invocation rate meets `minimumMcpInvocationRate`;
- after an earlier candidate was accepted or refined, the pass rate is no more than
  `maximumIncumbentRegressionPoints` below that candidate's. The default is one trial flip
  (100 / trials), which is within run-to-run noise.

A specific objective can replace the pass-rate goal (see
[Reducing failed tool calls](#reducing-failed-tool-calls)).

A **refinement**, such as a score-only improvement, isn't accepted. It is still kept as the next
iteration's starting point.

Because a later accepted candidate can still score a flip below an earlier one, the runner doesn't
simply keep the last one. It ranks accepted candidates by development pass rate, then score. If
held-out evals are configured, the best and the last accepted candidates (one run if they're the
same) are checked against `heldOutAcceptance` (default: `acceptance`). The one that passes with the
higher held-out pass rate, then score, is kept; if neither passes, nothing is accepted. Each finalist's
results are in `held-out-iteration-N/` and `report.json`'s `heldOut.candidates`, and the kept iteration
is `acceptedIteration`. Without held-out evals, the best accepted candidate is kept. The plan budgets
held-out generations for the baseline and two finalists.

`minimumPassRateImprovementPoints` may be 0, which accepts a tie. Use 0 in `heldOutAcceptance` to require
only that the patch doesn't regress on unseen prompts. Avoid it in dev `acceptance` without an
`objective`, because a candidate that changes nothing would be accepted.

Points are percentages of a group's trials, so set tolerances in whole trial flips. With 3 trials per
scenario, one flip is about 33 points; with 6 it is about 17; and with 5 held-out repetitions per prompt
it is 20. For example, `maximumScenarioRegressionPoints: 34` allows one flip per 3-trial scenario.

**Judge errors.** When the LLM judge fails (for example, a timeout) on a trial whose agent run succeeded,
the runner re-grades that trial's saved trajectory with `vally grade` up to twice; the agent doesn't
re-run. The originals stay in `trials.original.jsonl`, and each attempt has its own `regrade-N.*` files.
A judge error that remains counts as an execution error, so the candidate is rejected, and
`summarize.mjs` reports it as `error`. Re-grades aren't counted in `maxJudgeCalls`.

### Reducing failed tool calls

With `objective.toolFailures`, the climb targets failed MCP calls whose
`"<tool name> <JSON arguments>"` matches `call`, instead of the pass rate. This also works in namespace
mode, where the tool is `azmcp-monitor` and the command is in the arguments. `learn` calls are
ignored.

A call fails when its result is an MCP error or has a 4xx/5xx `status`. The error text is never
checked, so rewording a message can't hide a failure.

Each trial records matching calls, failures, recoveries (the next matching call succeeded), and the
turns and input tokens spent before the first success. A candidate is accepted when:

- failures per trial drop by at least `minimumReductionPercent`;
- the share of trials with a successful matching call drops by no more than
  `maximumSuccessRateRegressionPoints`, so avoiding the tool doesn't count;
- the pass rate drops by no more than `maximumPassRateRegressionPoints`, and the usual `acceptance`
  guards still pass (`minimumPassRateImprovementPoints` may be 0).

A smaller reduction that passes the guards is kept as a refinement. The agent's prompt names the failed
calls as the primary metric and shows sample failing arguments and results. `report.md` adds a
failures-per-trial column.

## Adding an experiment

To hill-climb another tool or service, add files alongside the examples:

| Path | Contents |
| --- | --- |
| `evals/<area>/` | vally evals that reproduce the problem; see [Writing evaluations](#writing-evaluations) |
| `specs/<name>.yaml` | The experiment spec; see [Spec reference](#spec-reference) |
| `fixtures/<area>/` | Optional `test-resources.bicep` and `test-resources-post.ps1` for the Azure resources the evals need; see [Azure resources for evals](#azure-resources-for-evals) |

Then:

1. **Pick a measurable problem.** Start from failures you've seen, such as wrong tool selection, a
   missing option, or tool calls that return errors. Write development evals that hit it with focused,
   cheap prompts, and put broader or more expensive scenarios in `heldOut` to confirm a patch generalizes.
2. **Choose the objective.** By default a candidate must raise the pass rate. To cut failing tool calls
   instead, set `objective.toolFailures` (see [Reducing failed tool calls](#reducing-failed-tool-calls)).
3. **Keep `editablePaths` narrow.** List only the toolsets, docs, and changelog paths a fix should touch.
4. **Check it before spending on a climb.** Lint the evals, do a `--dry-run`, then run `--baseline-only`
   and confirm the baseline fails for the reason you expect.

### Spec reference

```yaml
name: my-experiment              # lowercase, used in the artifact directory name
target:
  baselineRef: HEAD              # optional
  editablePaths:                 # files or /-terminated prefixes under tools/Azure.Mcp.Tools.*,
    - tools/Azure.Mcp.Tools.Monitor/ #   core/, or servers/Azure.Mcp.Server/; must not contain evaluations.root
evaluations:
  root: eng/tools/McpHillClimber/evals   # repository-relative
  params: { RESOURCE_GROUP: my-lab-rg }  # optional ${NAME} values
  development: [my-area/a.eval.yaml]     # relative to root; drive improvement
  heldOut: [my-area/b.eval.yaml]         # optional; only confirm an accepted candidate
models:
  answers: [claude-sonnet-5]     # every model is evaluated; none may regress
  judges: [claude-sonnet-5]      # exactly one; used by prompt graders
improvementAgent:
  enabled: true                  # false behaves like --baseline-only
  runner: copilot-cli            # optional (default); the only runner so far
  model: claude-opus-5.5
  maxTestRepairs: 2              # optional (default 0); repair attempts after a build or unit-test failure
mcp:
  serverName: azmcp              # optional; MCP tools appear to the agent as "<serverName>-<tool>"
experiment:
  repetitions: 2                 # trials per stimulus and model
  heldOutRepetitions: 5          # optional; trials per held-out stimulus and model (default: repetitions)
acceptance:                      # percentage points, except the rate (0-1)
  minimumPassRateImprovementPoints: 5 # 0 accepts ties; see Acceptance
  maximumScenarioRegressionPoints: 0
  maximumModelRegressionPoints: 0
  minimumMcpInvocationRate: 0.5
  maximumIncumbentRegressionPoints: 7 # optional; default one trial flip below an earlier kept candidate
heldOutAcceptance: { ... }       # optional; same fields as acceptance; often 0 improvement (no regression)
objective:                       # optional; see "Reducing failed tool calls"
  toolFailures:
    call: '(?i)monitor_resource_log_query'
    minimumReductionPercent: 30
    maximumPassRateRegressionPoints: 17
    maximumSuccessRateRegressionPoints: 0
refinement:                      # keeps a score-only improvement as the next starting point
  minimumScoreImprovementPoints: 1
  maximumPassRateRegressionPoints: 0
limits:                          # checked before any work starts, except duration
  maxIterations: 3
  maxAnswerGenerations: 100
  maxJudgeCalls: 100
  maxDurationMinutes: 240
```

Review an accepted patch like any other PR, including docs, changelog entries, and recorded tests.

### Writing evaluations

Evals are standard vally eval YAMLs, like `tools/Azure.Mcp.Tools.AppConfig/tests/eval.yaml`. For the
hill-climber:

- Every stimulus must set `agent_environment: ${AGENT_ENVIRONMENT}`. The runner sets it to the
  environment for the binary under test.
- Use other `${NAME}` placeholders for environment-specific values. `${NAME=default}` provides a
  default. The runner fails before building if a value is missing.
- Use built-in graders: `prompt` (with a stimulus `rubric`), `tool-calls`, `completed`, `file-exists`,
  `output-matches`, and `output-not-matches`. Tool-call names are regexes matched against
  `<serverName>-<tool>`, so `name: appconfig` matches `azmcp-appconfig`.
- Validate with:

  ```powershell
  node eng/common/scripts/eval/node_modules/@microsoft/vally-cli/dist/index.js lint --strict `
    --eval-spec <file> --param AGENT_ENVIRONMENT=azmcp_windows --param RESOURCE_GROUP=x
  ```

### Azure resources for evals

Evals that diagnose or query live resources need those resources to exist, and often to show a known
fault, before the run starts. Provision them with the repo's test-resources tooling: put
`test-resources.bicep` and `test-resources-post.ps1` under `fixtures/<area>/`, deploy with
`./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory <fixture>`, and have the post
script print the `--param` values to pass to the hill-climber.

Keep the resources unchanged for the whole run so the baseline and candidates see the same state. If an
agent changes them, rerun the same deploy command with `-Force` to reset them and re-inject any fault.

Resource groups are tagged for deletion after `-DeleteAfterHours` (default 120). To remove one sooner,
run `./eng/common/TestResources/Remove-TestResources.ps1 -ResourceGroupName <rg>`.

Use a subscription dedicated to testing. The agent under test has your Azure access, and graders check
read-only rules after the fact; permissions don't enforce them. To flag mutating `az` commands, match
`args.command`, which vally tests against the raw shell command. Don't use a tool-calls `pattern` for
this. Vally tests a pattern against the JSON-serialized arguments, where a multiline script is one
line, so a read-only command followed by an unrelated word such as `$start` would match.

## Azure sign-in

The MCP server under test uses the Azure CLI's default subscription and tenant, not the Az PowerShell
context that `New-TestResources.ps1` uses. Before a run:

```powershell
az account set --subscription <subscription>   # restore your default afterward
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
```

The runner passes `AZURE_TOKEN_CREDENTIALS` to the server, so a Visual Studio or VS Code sign-in for
another tenant can't answer first. Without these steps, every Azure call fails with
`InvalidAuthenticationTokenTenant`, and the baseline measures authentication errors.

## Example experiments

These specs show the patterns above. Copy one as a starting point.

| Spec | Area | Shows |
| --- | --- | --- |
| `appconfig-smoke.yaml` | App Configuration tool selection | A cheap setup check; needs only `az login` |
| `functions-vnet.yaml` | Diagnosing Function App networking | Pass-rate objective with a [lab fixture](#functions-vnet-lab) |
| `kql-errors.yaml` | Azure Monitor log queries | `toolFailures` objective with held-out evals ([details](#kql-errors)) |
| `storage-network-acls.yaml` | Reporting a storage account's network rules | Pass-rate objective with a healthy control in held-out evals ([details](#storage-network-acls)) |

### kql-errors

`specs/kql-errors.yaml` targets KQL errors from `monitor_resource_log_query` and
`monitor_workspace_log_query`. One example is `SEM0100`, returned when an agent queries `AppTraces` at
Function App scope; the KQL detail arrives inside a raw HTTP dump.

- **Development:** `evals/kql-errors/probe.eval.yaml` drives the climb with cheap, focused prompts
  ("query the last 24 hours of traces and exceptions"). Its rubric checks that the answer comes from
  queries that succeeded, or says what couldn't be retrieved. It doesn't judge the depth of the
  diagnosis, so fewer failed calls can't come with worse answers.
- **Held out:** the four diagnosis prompts that produced most failures are in `outbound.eval.yaml` and
  `private-storage.eval.yaml`. They judge the full diagnosis and only confirm an accepted patch.

All three evals use the [Functions VNet labs](#functions-vnet-lab). The probes need telemetry from the
last 24 hours, so redeploy a lab with `-Force` if it's older.

```powershell
node eng/tools/McpHillClimber/hillclimb.mjs --spec eng/tools/McpHillClimber/specs/kql-errors.yaml `
  --param ROUTING_RESOURCE_GROUP=<routing-resource-group> --param SNAT_RESOURCE_GROUP=<snat-resource-group> `
  --param SUBSCRIPTION=<subscription> --baseline-only
```

### Functions VNet lab

`evals/functions-vnet/` holds read-only diagnosis scenarios for a Flex Consumption Function App that
reads blobs through a private endpoint. Each eval needs a live lab that already shows its fault.
`fixtures/functions-vnet/` provisions it with the repo's test-resources tooling:

- `test-resources.bicep` creates:
  - a VNet with a delegated integration subnet and an attached route table;
  - a private endpoint subnet;
  - a Flex Consumption Function App (Node.js 22, system-assigned identity);
  - keyless host storage;
  - separate test storage with a blob private endpoint and private DNS zone;
  - Log Analytics and workspace-based Application Insights;
  - the required data-plane role assignments.
- `test-resources-post.ps1`:
  1. deploys `app/` with a remote build;
  2. seeds `testdata/sample.txt`;
  3. disables public access on the test storage;
  4. checks that a private-endpoint read works;
  5. injects the fault set by the `faultMode` parameter.

| `faultMode` | Lab state | Eval and placeholder |
| --- | --- | --- |
| `route-blackhole` | A `/32` route with next hop `None` for only the private endpoint IP: health returns 200, `read-blob` returns 503, and DNS still resolves privately | `routing.eval.yaml`, `ROUTING_RESOURCE_GROUP` |
| `snat-pressure` | Seeded baseline, outbound connection-pressure (`EADDRNOTAVAIL`, timeouts), and recovery telemetry for a public partner API, plus the same route as a competing failure | `snat.eval.yaml`, `SNAT_RESOURCE_GROUP` |
| `none` | No fault: health and `read-blob` both return 200 | the healthy control in `held-out.eval.yaml`, `HEALTHY_RESOURCE_GROUP` |

`specs/functions-vnet.yaml` climbs on `routing.eval.yaml` and `snat.eval.yaml`. `held-out.eval.yaml`
confirms an accepted patch with differently worded prompts for both faults and a healthy control, so a
patch can't win by always reporting a fault. The held-out check needs all three labs.

Deploy one lab per mode with Az PowerShell (`Connect-AzAccount`), in a region that supports Flex
Consumption. Without `-SubscriptionId`, `New-TestResources.ps1` uses the default test subscription that
the repo's live tests use. Each lab takes about 15 minutes:

```powershell
$fixture = 'eng/tools/McpHillClimber/fixtures/functions-vnet'
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <route-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'route-blackhole' }
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <snat-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'snat-pressure' }
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <healthy-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'none' }
```

Pick a short, unique base name for each lab so you don't collide with labs others deployed in the same
subscription. Each post-deployment script ends by printing the `--param` values to pass to the
hill-climber. Copy them: the resource group is `rg-<base-name>`, but subscription policy may add a prefix.
Most of a lab's ongoing cost is the private endpoint, storage, and Log Analytics; the app has no
always-ready instances.

### storage-network-acls

`specs/storage-network-acls.yaml` targets read-only reviews that must report a storage account's
network rules as evidence: the default action, the trusted Azure services bypass, and public network
access. The prompts are about storage accounts that Azure File Sync uses, and they run against the
[StorageSync labs](#storagesync-lab).

- **Development:** `evals/storage-network-acls/dev.eval.yaml` has a locked-down account (the
  `storage-firewall` lab) and a healthy one (the `none` lab).
- **Held out:** `held-out.eval.yaml` rewords both and adds an exposure review of the `missing-rbac` lab,
  whose account allows all networks. Its healthy control accepts either `defaultAction` `Allow` or `Deny`
  with the `AzureServices` bypass, so a patch can't win by always reporting a fault.

```powershell
node eng/tools/McpHillClimber/hillclimb.mjs --spec eng/tools/McpHillClimber/specs/storage-network-acls.yaml `
  --baseline <ref> --param SUBSCRIPTION=<subscription> `
  --param STORAGESYNC_FIREWALL_RESOURCE_GROUP=<storage-firewall-lab> `
  --param STORAGESYNC_RBAC_RESOURCE_GROUP=<missing-rbac-lab> `
  --param STORAGESYNC_HEALTHY_RESOURCE_GROUP=<healthy-lab>
```

### StorageSync lab

`fixtures/storagesync/` provisions an Azure File Sync lab with the repo's test-resources tooling:

- `test-resources.bicep` creates a Storage Sync Service, a sync group, a storage account with an Azure
  file share, the Reader and Data Access role assignment for the Microsoft.StorageSync service
  principal, and a cloud endpoint. The role assignment needs the service principal's object ID in your
  tenant, passed as `storageSyncPrincipalId`; the post script fails if it isn't that principal. With
  `withServer` (default `true`) it also creates a Windows Server
  VM with no inbound access, outbound through a NAT gateway, and a managed identity with Contributor on
  the Storage Sync Service.
- `test-resources-post.ps1` checks the healthy state. With a server, it installs the Azure File Sync
  agent through run commands, registers the VM, creates a server endpoint, and waits up to 45 minutes
  for a successful upload. It then injects the fault set by `faultMode`, writes new files, and waits up
  to 45 more minutes. For a fault, it logs whether the fault shows up in the server endpoint's sync
  status (`lastSyncResult`, health) and warns if it doesn't. For the healthy control, it fails if new
  files don't sync.

| `faultMode` | Lab state | Placeholder |
| --- | --- | --- |
| `storage-firewall` | Storage network rules deny by default with bypass `None`, so trusted Azure services can't reach the share | `STORAGESYNC_FIREWALL_RESOURCE_GROUP` |
| `missing-rbac` | The Microsoft.StorageSync principal no longer has Reader and Data Access on the storage account | `STORAGESYNC_RBAC_RESOURCE_GROUP` |
| `none` | No fault; the healthy control | `STORAGESYNC_HEALTHY_RESOURCE_GROUP` |

The `missing-rbac` fault only works if the principal doesn't also hold Reader and Data Access at the
resource group, subscription, or management group; such a grant still gives File Sync access. The post
script checks for this before setting up the server and fails if it finds one, so deploy that lab in a
subscription without the grant.

With a server, each lab takes 30–90 minutes to deploy and costs about $2–3 a day (a `Standard_B2s`
Windows VM, a NAT gateway, and a disk) until it's deleted. With `withServer = $false`, a lab takes a few
minutes and costs little; faults then show up only in the cloud configuration, which is all
`storage-network-acls` checks.

```powershell
$fixture = 'eng/tools/McpHillClimber/fixtures/storagesync'
# The Microsoft.StorageSync application ID is global; its service principal's object ID is per tenant.
$storageSyncPrincipalId = (Get-AzADServicePrincipal -ApplicationId 9469b9f5-6722-4481-a2b2-14ed560b706f).Id
foreach ($mode in 'storage-firewall', 'missing-rbac', 'none') {
  ./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture `
    -BaseName "<prefix>$($mode.Substring(0, 4))" -Location eastus `
    -AdditionalParameters @{ faultMode = $mode; storageSyncPrincipalId = $storageSyncPrincipalId }
}
```

Each post-deployment script ends by printing the `--param` values to pass to the hill-climber.

## Tests

```powershell
node --test eng/tools/McpHillClimber/
```
