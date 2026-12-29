# How the hill-climber works

This page explains what a run does and how it decides. To run one, see the [README](../README.md).

## Overview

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
   `azure-mcp.psm1` commit builds. Then it runs the development evals with the vally version pinned in
   this tool's `package.json`.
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
2. rejects test files under `tests/` that lose `[Fact]` or `[Theory]` tests or gain `Skip =`,
   compared with the baseline;
3. rebuilds the server;
4. runs unit tests for the changed toolsets (`tools/Azure.Mcp.Tools.<X>`) and core packages
   (`core/<X>`), excluding `TestType=Live`.

If the build or tests fail, `improvementAgent.maxTestRepairs` sets how many repair attempts the agent
gets. Each attempt's prompt quotes the failing tests and compiler errors and gives the full log path.
The quote is also saved as `failure-excerpt.txt`. A proposal or repair is rejected if it removes
`[Fact]` or `[Theory]` tests or adds `Skip =`. Stopping the run (Ctrl+C) ends it instead of moving on
to the next iteration.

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
- each prompt in `evaluations.healthyControls` maintains its baseline pass rate or better per scenario and model;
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
