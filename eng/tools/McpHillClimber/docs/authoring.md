# Authoring experiments

This page covers adding an experiment for another tool or service. Paths are relative to
`eng/tools/McpHillClimber`. To run an experiment, see the [README](../README.md).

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
   instead, set `objective.toolFailures` (see [Reducing failed tool calls](how-it-works.md#reducing-failed-tool-calls)).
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
  healthyControls: ["Check a healthy system"]  # optional; exact stimulus names
  heldOut: [my-area/b.eval.yaml]         # optional; only confirm an accepted candidate
models:
  answers: [claude-sonnet-5]     # every model is evaluated; none may regress
  judges: [gpt-5.6-sol]          # exactly one; used by prompt graders; must be from another model family than every answer model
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
diagnosis:                       # optional; summary only, see "Failed trials by cause" below
  evidence:                      # first rule whose stimulus matches a prompt's name applies
    - stimulus: '(?i)healthy control'
      evidence: '(?i)lastSyncResult\W{1,4}0\b'
    - stimulus: '.'
      evidence: '(?i)80C83096'
      tools: '(?i)storagesync'   # optional; default any Azure MCP tool except documentation
limits:                          # checked before any work starts, except duration
  maxIterations: 3
  maxAnswerGenerations: 100
  maxJudgeCalls: 100
  maxDurationMinutes: 240
```

Use `evaluations.healthyControls` for prompts where the correct answer is that nothing is wrong.
Each name must match a stimulus in a development or held-out evaluation. For each matching prompt,
the pass rate must stay at or above baseline for each evaluation file and answer model, even when
other prompts improve. This also applies to refinements and to specs with `heldOutAcceptance`.

Review an accepted patch like any other PR, including docs, changelog entries, and recorded tests.

#### Failed trials by cause

`diagnosis.evidence` names, for each prompt, the fact a correct answer must read from Azure MCP output,
such as the error code a fault produces. `summarize.mjs` uses it to sort each failed trial into one cause:

| Cause | Meaning | Can an MCP change fix it? |
| --- | --- | --- |
| Reasoning | A successful Azure MCP call returned the evidence, and the answer was still wrong (for example a resource-instance rule instead of the trusted-services exception, or a fault reported on the healthy control) | No; fix the model's guidance or the prompt |
| Sign-in or tenant error | Sign-in failed and no other Azure MCP call worked | No; fix the environment |
| Tool use | Other trials of the same prompt got the evidence, this one didn't | Yes: descriptions, parameters, errors |
| Tool gap | No trial of the prompt got the evidence | Yes: the tool must return it |

Documentation and best-practice tools never count as evidence, since they can quote an error code without
reading the resource. Keep evidence patterns specific: a broad pattern can match unrelated output. The
section is only a report; acceptance still depends on pass rates, including the held-out set and its
healthy controls. A useful MCP change should lower tool gaps or tool use, not just move failures into
reasoning.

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
- Validate from `eng/tools/McpHillClimber` with:

  ```powershell
  npm run lint -- --eval-spec evals/<area>/<file> `
    --param AGENT_ENVIRONMENT=azmcp_windows --param RESOURCE_GROUP=x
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
