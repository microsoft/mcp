# MCP hill-climber

A local runner that improves Azure MCP tool code and descriptions against fixed evaluations. It builds
the server from a commit, measures it with [vally](https://aka.ms/vally) evals, lets a Copilot CLI
agent propose a fix, and keeps the fix only if the evals measurably improve. Nothing is committed,
pushed, or deployed: the result is a patch for you to review.

It works with any Azure MCP toolset. Each experiment is a spec that names the evals to run, the files
the agent may change, and the goal. Some experiments also need Azure resources for the evals to run
against. The specs in this folder are [examples](#example-experiments); see
[Authoring experiments](docs/authoring.md) to target another tool or service, and
[How the hill-climber works](docs/how-it-works.md) for the loop, isolation, and acceptance rules.

## Prerequisites

- .NET SDK from `global.json`, Node.js 24.14.1+ (required by vally), PowerShell 7.4+, and Git
- [GitHub Copilot CLI](https://docs.github.com/copilot/how-tos/set-up/install-copilot-cli), signed in.
  The improvement agent runs it, and vally's Copilot SDK uses the same sign-in for answer and judge
  models.
- `az login` with access to the resources the evals target (see [Azure sign-in](#azure-sign-in))

## Setup

The hill-climber is an npm package in this folder. `package.json` pins its dependencies, including
[vally](https://aka.ms/vally), and defines the commands below. Install once, and again whenever
`package-lock.json` changes:

```powershell
cd eng/tools/McpHillClimber
npm ci
```

| Command | Runs |
| --- | --- |
| `npm run hillclimb -- <options>` | `hillclimb.mjs`: a dry run, baseline, or climb (see [Options](#options)) |
| `npm run summarize -- --run <run directory>` | `summarize.mjs` (see [Summarizing a run](#summarizing-a-run)) |
| `npm run lint -- --eval-spec <file> --param ...` | `vally lint --strict` on an eval (see [Writing evaluations](docs/authoring.md#writing-evaluations)) |
| `npm test` | The hill-climber's unit tests |

The examples below run from `eng/tools/McpHillClimber`. From the repo root, use
`npm --prefix eng/tools/McpHillClimber run <command> -- ...` instead. Either way, `--spec`, `--run`,
`--out`, and `--export` paths are relative to the directory you run npm from, and `--spec` also takes a
spec name from `specs/` (for example `--spec kql-errors`). `npm run lint` paths are relative to
`eng/tools/McpHillClimber`.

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
   deploy or reset them (see [Azure resources for evals](docs/authoring.md#azure-resources-for-evals)).

3. **Sign in to Azure** in the shell that will run the hill-climber (see [Azure sign-in](#azure-sign-in)):

   ```powershell
   az account set --subscription <subscription>
   $env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
   ```

4. **Preview the plan.** A dry run only reads the spec and evals, then prints the models, trial counts,
   limits, and skills setting:

   ```powershell
   npm run hillclimb -- --spec <spec> --baseline upstream/main --param <NAME>=<value> --dry-run
   ```

5. **Optionally measure the baseline only.** Run the same command with `--baseline-only` instead of
   `--dry-run`. This builds the server and runs the dev evals without the improvement agent, so you can
   confirm the evals fail for the reason you expect before you pay for a climb.

6. **Hill-climb.** Run the same command with no mode flag. The run directory is printed at the start;
   `report.md` there is updated after each iteration.

7. **Summarize and review.** Pass the run directory printed at the start:

   ```powershell
   npm run summarize -- --run <run directory>
   ```

   Read `detailed-summary.md`. If a patch was accepted and the held-out check passed, apply it on a
   branch with `git apply <run>/iteration-N/candidate.patch`, then review it like any PR: docs,
   changelog entry, and recorded tests.

8. **Clean up.** Remove the run's worktrees (listed in `report.json`) with `git worktree remove <path>`
   and `git worktree prune`, and restore your default subscription with `az account set`.

### Example Copilot CLI prompt

Instead of running the steps yourself, you can give Copilot CLI a prompt like this from the repo root.
Replace the placeholders; [kql-errors](docs/experiments.md#kql-errors) shows real `--param` names.

```text
Run a hill-climb for the Azure MCP repo using the framework in eng/tools/McpHillClimber
(read its README.md first, especially "Summarizing a run"; then, in its docs folder,
"Reducing failed tool calls" and "Skills and az CLI" in how-it-works.md, and the labs/ page
for my experiment's Azure resources).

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
1. Make sure my branch is up to date, then run `git fetch upstream` and `npm ci` in
   eng/tools/McpHillClimber.
2. If the evals need Azure resources (<resource groups> in subscription <subscription>), check that
   they exist and are in the state the evals expect, as described in the lab page for my
   experiment (for example, a fault is still injected or recent telemetry exists). If any are stale,
   missing, or expire before the run would finish, propose the redeploy command from that page and
   wait for my approval. If the evals need no resources, just confirm I'm signed in to Azure.
3. Do a --dry-run and show me the plan (models, trials, limits, skills).
4. After I approve, run in the background from eng/tools/McpHillClimber:
   npm run hillclimb -- --spec <spec> --baseline upstream/main --param <NAME>=<value> ...
   Give me brief progress updates (phase, iteration, decision).
5. When it finishes, run `npm run summarize` on the run directory and report:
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
| `--spec <name\|yaml>` | Experiment spec (required): a name from `specs/`, such as `kql-errors`, or a path to a spec file |
| `--param KEY=VALUE` | Value for a `${KEY}` placeholder in the evals; overrides `evaluations.params` |
| `--baseline <ref>` | MCP commit or branch to start from; overrides `target.baselineRef` |
| `--dry-run` | Print the plan and budget only |
| `--baseline-only` | Build and evaluate the baseline, without the improvement agent |
| `--answer-model <id>` | Repeatable; overrides `models.answers` |
| `--judge-model <id>` | Overrides `models.judges`. The judge must be from a different model family than every answer model, for example a GPT judge for Claude answers, because a judge tends to favor answers written by its own model family. |
| `--improvement-model <id>` | Overrides `improvementAgent.model` |
| `--skills none\|all` | `none` (default) keeps skills out of the run; `all` allows them. See [Skills](docs/how-it-works.md#skills-and-az-cli) |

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
- with a spec `diagnosis` section, failed trials by cause: tool gap, tool use, sign-in, or reasoning
  (see [Failed trials by cause](docs/authoring.md#failed-trials-by-cause)). Pass `--spec <name|yaml>`
  to apply a spec's current rules to an older run;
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
npm run summarize -- --run <run directory>
```

To share results, use `--export <dir>`. It copies the reports, plan, patches, and failing test logs,
with run, repository, and home paths and GUIDs replaced (except in patches). Add `--redact <text>`
(repeatable) for lab or resource group names.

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

These specs show the patterns in [Authoring experiments](docs/authoring.md). Copy one as a starting
point.

| Spec | Area | Shows |
| --- | --- | --- |
| `appconfig-smoke.yaml` | App Configuration tool selection | A cheap setup check; needs only `az login` |
| `functions-vnet.yaml` | Diagnosing Function App networking | Pass-rate objective with a [lab fixture](docs/labs/functions-vnet.md) |
| `kql-errors.yaml` | Azure Monitor log queries | `toolFailures` objective with held-out evals ([details](docs/experiments.md#kql-errors)) |
| `storage-network-acls.yaml` | Reporting a storage account's network rules | Pass-rate objective with a healthy control in held-out evals ([details](docs/experiments.md#storage-network-acls); [lab](docs/labs/storagesync.md)) |
| `storagesync-sync-errors.yaml` | Reporting a File Sync server endpoint's sync error code | Pass-rate objective whose gate requires the code from MCP output ([details](docs/experiments.md#storagesync-sync-errors); [lab](docs/labs/storagesync.md)) |

## Documentation

| Page | Covers |
| --- | --- |
| [How the hill-climber works](docs/how-it-works.md) | The loops, how the improvement agent and agent under test are isolated, skills and az CLI, acceptance, and reducing failed tool calls |
| [Authoring experiments](docs/authoring.md) | Adding an experiment, the spec reference, writing evaluations, and Azure resources for evals |
| [Example experiments](docs/experiments.md) | The kql-errors, storage-network-acls, and storagesync-sync-errors experiments |
| [Functions VNet lab](docs/labs/functions-vnet.md), [StorageSync lab](docs/labs/storagesync.md) | Deploying the lab fixtures the example evals run against |

## Tests

```powershell
npm test
```
