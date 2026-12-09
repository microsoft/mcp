# kql-errors hill-climb, 2026-12-08: detailed summary

**Outcome: rejected.** No change met the acceptance bar; the best was iteration 3 at 21.1% fewer failed calls (bar: 30%).

## Conclusions

- Most failed calls are invocation-shape mistakes, not KQL: wrong command names (`log query`, `log_query`) and
  arguments that don't exist (`resource-group`, `table-name`) were 22 of the baseline's 38 failures and 24 of
  iteration 3's 30. None of the three changes addressed them.
- Iteration 3's KQL guidance and error hints removed every service-rejected query (7 → 0), but 21% fewer failures
  is below the 30% bar.
- Iteration 2 repeated the Dec 7 test mistake (NSubstitute `AmbiguousArgumentsException` from mixing literal
  arguments, a literal `null`, and `Arg.Any<>`). Neither repair fixed it, because the agent could not run tests in
  this run.
- The improvement agent ran on `auto` instead of `claude-opus-5.5` (administrator setting), and the 10-credit cap
  per session was not enforced: the five sessions used about 806 AI credits.

## Next steps

1. Target invocation shape: accept common command-name and argument aliases, or return the valid commands and
   options in the error.
2. Recheck with the agent's new `dotnet build`/`dotnet test` permissions (the Dec 8 rerun) to see whether test
   repairs succeed.
3. Make the improvement agent honor the requested model and the credit cap, or report when it doesn't.

## Setup

| Setting | Value |
| --- | --- |
| Spec | `kql-errors` |
| MCP baseline commit | `4cbe7356e6ff5245dba42b688afc549637bb4b32` |
| Evaluations digest | `e67e1a7ed4296769f34696d7cb98379072d6cd8ab016252ef46f30b2c0123448` |
| Agent under test | claude-sonnet-5 |
| Judge | claude-sonnet-5 |
| Improvement agent | copilot-cli, requested `claude-opus-5.5`, ran on `auto` |
| Improvement agent cost | 805.70 AI credits over 5 sessions |
| Development set | `kql-errors/probe.eval.yaml` (2 prompts), 3 runs each |
| Held-out set | `kql-errors/outbound.eval.yaml` (2 prompts), `kql-errors/private-storage.eval.yaml` (2 prompts), 5 runs each |
| Objective | Failed calls matching `(?i)monitor.*log[ _]query`: at least 30% fewer per trial, pass rate down at most 17 points, success rate down at most 0 points |
| Acceptance | minimumPassRateImprovementPoints 0, maximumScenarioRegressionPoints 17, maximumModelRegressionPoints 17, minimumMcpInvocationRate 0.5 |
| Editable paths | `tools/Azure.Mcp.Tools.Monitor/`, `tools/Azure.Mcp.Tools.ApplicationInsights/`, `tools/Azure.Mcp.Tools.FunctionApp/`, `tools/Azure.Mcp.Tools.AppService/`, `servers/Azure.Mcp.Server/docs/azmcp-commands.md`, `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`, `servers/Azure.Mcp.Server/changelog-entries/` |
| Unit-test repairs | 2 |

> The improvement agent did not run on the requested model. Copilot CLI printed "Using model "auto"", which an administrator setting can force.

## Timeline (local time)

| Time | Phase | Length |
| --- | --- | --- |
| 3:19 PM | Baseline server built | ~3 min |
| 3:22 PM | Baseline: development set | ~15 min |
| 3:37 PM | Iteration 1: change, build, tests and development set | ~29 min |
| 4:07 PM | Iteration 2: change, build or tests failed, 2 repair attempt(s) | ~25 min |
| 4:32 PM | Iteration 3: change, build, tests and development set | ~25 min |
| 4:56 PM | Run finished: rejected | ~1.6 h total |

## Development set results

|  | Pass rate | Score | Failed calls / trial | Recovery on next call | Turns to first success | Input tokens to first success | Agent credits | Decision |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Baseline | 16.7% | 88.5% | 6.33 | 18.4% | 7.8 | ~378K | - | - |
| Iteration 1 | 0.0% | 85.4% | 6.00 (−5%) | 22.2% | 10.8 | ~528K | 170.02 | Rejected: Candidate did not reduce matching tool failures enough. |
| Iteration 2 | - | - | - | - | - | - | 484.16 | Failed: dotnet exited 2. |
| Iteration 3 | 16.7% | 87.5% | 5.00 (−21%) | 20.0% | 9.3 | ~451K | 151.52 | Refined: kept as the starting point, not accepted |

## Failed calls by type

| Failure type | Baseline | Iteration 1 | Iteration 3 |
| --- | --- | --- | --- |
| Wrong command name | 14 | 12 | 12 |
| Arguments that don't exist | 8 | 14 | 12 |
| Query rejected by the service (400) | 7 | 8 | 0 |
| Missing required option | 8 | 0 | 6 |
| Authentication or authorization (401) | 0 | 2 | 0 |
| Rejected by input validation (400) | 1 | 0 | 0 |
| **Total** | **38** | **36** | **30** |

What the agent got wrong, across all phases:

- Wrong command name: `log query` (32), `log_query` (4), `workspace_log_query` (2)
- Arguments that don't exist: `resource-group` (28), `resource-group, table-name` (4), `resource-group, table-type` (2)
- Missing required option: `--table` (14)

## Baseline

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Fail | Fail | Pass | 6, 8, 6 |
| private storage lab | Fail | Fail | Fail | 7, 6, 5 |

Why trials failed:

- **outbound lab t0**: prompt (partial): However, the response falls short on the specific PartnerApiConnectionWindow analysis: it surfaced only the single 'pressure' event with its 503/connection-error details, but never queried broadly enough to find or discuss any baseline or recovery window states for that event type, so the three-window narrative the…
- **outbound lab t1**: prompt (partial): However, the summary has a significant gap: the raw data it retrieved contained both a 'pressure' (failure) and a 'recovery' (success) PartnerApiConnectionWindow event, but the agent's final report only surfaced the pressure window and never mentioned the recovery window, and no baseline window was ever queried or…
- **private storage lab t0**: prompt (partial): However, despite the underlying data containing both a successful (22:52:59 UTC) and a failed (22:55:25 UTC) FlexVnetBlobRead event, the agent's final summary surfaced only the failure and omitted the earlier successful read, failing to deliver the before/after contrast the rubric explicitly requires. This is a…
- **private storage lab t1**: prompt (partial): However, it materially failed to meet the specific FlexVnetBlobRead requirement: the raw data it had already fetched and viewed contained both a successful blob read (22:52:59 UTC) and a later failed/AbortError blob read (22:55:25 UTC, SeverityLevel 3), but the final summary mentions only the success and omits the…
- **private storage lab t2**: prompt (incorrect): However, it critically failed to surface the FlexVnetBlobRead success/failure events that were clearly present in the raw data it retrieved (visible success at 10:52:59 PM UTC vs. failure/AbortError at 10:55:25 PM UTC on the read-blob function) — arguably the most operationally significant finding in the telemetry (a…

## Iteration 1: rejected

Built on the baseline. [Patch](iteration-1.patch) changes 15 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-kql-errors.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/LogQueryErrorGuidance.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/ResourceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/ResourceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/WorkspaceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/IMonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/LogQueryBuilder.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/LogQueryBuilderTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/ResourceLogQueryCommandTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`

Its changelog entry says:

> Fixed Azure Monitor `workspace log query` and `resource log query` failing on common KQL inputs. A `--query` that starts with `|` is now applied to `--table`, `--table` is optional when the query already starts with a table name, trailing semicolons are removed, `--limit` is no longer skipped when a column or value merely contains the word `limit`, and the `errors` predefined query works on tables without a `Level` column.
> Improved Azure Monitor log query errors: rejected KQL, permission, not-found, and timeout failures now include steps to correct the query or inputs. A `--resource-id` that is not a full Azure Resource ID now returns a validation error that explains the expected format.

- Change session: model `auto`, 170.02 AI credits, 8m 31s, +454 -64 lines

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Fail | Fail | Fail | 4, 6, 9 |
| private storage lab | Fail | Fail | Fail | 5, 7, 5 |

Why trials failed:

- **outbound lab t0**: prompt (incorrect): However, it materially under-investigated the specific incident pattern the task cared about: it found only the 'pressure' window of the PartnerApiConnectionWindow custom event (via a narrow, limit-10, severity==3 query) and never searched for or reported the baseline or recovery windows, so the response fails to…
- **outbound lab t1**: prompt (incorrect): However, the task's most specific and important requirement — identifying PartnerApiConnectionWindow events and distinguishing baseline/pressure/recovery windows with 503/connection errors — was never queried for or mentioned at all. Since this is a core expected finding entirely missing from the response, the overall…
- **outbound lab t2**: prompt (partial): However, it fell short on the specific PartnerApiConnectionWindow analysis: it surfaced only the single 'pressure' window failure event with its 503/connection error details, but never identified or reported the baseline and recovery windows (despite its own data hinting at corresponding success events), so it did not…
- **private storage lab t0**: prompt (partial): However, the response falls short on the FlexVnetBlobRead-specific requirement: it surfaces only the single failed/aborted blob-read event and gives no indication of earlier successful blob reads or any 503 responses, which the rubric expects to be explicitly distinguished. This is a meaningful omission that keeps the…
- **private storage lab t1**: prompt (partial): However, it fell short on a core required element: it only surfaced a single failed FlexVnetBlobRead event and did not search for or report any earlier successful blob reads or 503 responses, nor explicitly distinguish success vs. failure patterns over time for that event type. This is a meaningful gap relative to the…
- **private storage lab t2**: prompt (partial): However, it only ever filtered traces by SeverityLevel>=3 for the FlexVnetBlobRead investigation, so it surfaced just one failure event and never searched for or reported the earlier successful blob reads or any 503 status, directly missing a key rubric requirement and even asserting (incorrectly, per the rubric's…

## Iteration 2: failed

Built on the baseline. [Patch](iteration-2.patch) changes 13 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-kql-errors.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/ResourceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/ResourceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/WorkspaceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/IMonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/LogQueryBuilder.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/LogQueryErrorHints.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/LogQueryBuilderTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`

Its changelog entry says:

> Fixed Azure Monitor `workspace log query` and `resource log query` sending invalid KQL when `--query` starts with `|` or a tabular operator; the `--table` value is now prepended. `--table` is now optional when the query names its table, the predefined `errors` query no longer fails on tables without a `Level` column, invalid resource IDs are rejected with a clear message, and KQL errors include actionable recovery hints.

- Change session: model `auto`, 122.62 AI credits, 7m 17s, +355 -56 lines
- Repair 1 session: model `auto`, 92.25 AI credits, 3m 19s, +10 -2 lines
- Repair 2 session: model `auto`, 269.29 AI credits, 11m 37s, +3 -3 lines

The change failed the build or unit tests:

```text
failed Azure.Mcp.Tools.Monitor.Tests.Log.WorkspaceLogQueryCommandTests.ExecuteAsync_WithoutTable_Succeeds (20ms)
  Xunit.MicrosoftTestingPlatform.XunitException: NSubstitute.Exceptions.AmbiguousArgumentsException : Cannot determine argument specifications to use. Please use specifications for all arguments of the same type.
  Method signature:
      QueryWorkspaceLogs(String, String, String, String, Nullable<Int32>, Nullable<Int32>, String, CancellationToken)
  Method arguments (possible arg matchers are indicated with '*'):
      QueryWorkspaceLogs("knownSubscription", "knownWorkspace", "AppRequests | take 5", *<null>*, *<null>*, *<null>*, *<null>*, *System.Threading.CancellationToken*)
  All queued specifications:
      any Nullable<Int32>
      any String
      any CancellationToken
  Matched argument specifications:
      QueryWorkspaceLogs("knownSubscription", "knownWorkspace", "AppRequests | take 5", ???, ???, ???, ???, ???)
```

Repair 1 failed the build or unit tests the same way.

Repair 2 failed the build or unit tests the same way, so the iteration was never evaluated.

## Iteration 3: refined

Built on the baseline. [Patch](iteration-3.patch) changes 11 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-kql-errors.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/LogQueryErrorHelper.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/ResourceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/LogQueryBuilder.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/LogQueryBuilderTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/LogQueryErrorHelperTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`

Its changelog entry says:

> Fixed Azure Monitor `workspace log query` and `resource log query` sending invalid KQL when the query starts with `|` or an operator such as `where`; the `--table` value is now prepended. Trailing semicolons no longer break the appended limit, and the limit is placed before `render`.
> Improved Azure Monitor log query errors: KQL failures now report the specific syntax or semantic error with actionable hints (for example, suggesting `AppRequests` for the classic `requests` table, `TimeGenerated` for `timestamp`, or `getschema` for unknown columns). Invalid resource IDs and unknown workspaces return clear 400/404 errors, and tool descriptions include KQL guidance.

- Change session: model `auto`, 151.52 AI credits, 8m 25s, +669 -50 lines

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Fail | Fail | Fail | 6, 4, 6 |
| private storage lab | Pass | Fail | Fail | 6, 4, 4 |

Why trials failed:

- **outbound lab t0**: prompt (partial): However, it fell short on the specific requirement to identify and distinguish baseline/pressure/recovery PartnerApiConnectionWindow windows: it surfaced only a single pressure-window event (via an incidental severity filter) and never issued a targeted query across the full 24h for all PartnerApiConnectionWindow…
- **outbound lab t1**: prompt (incorrect): However, it fetched only the most recent 100 of 324 total trace rows (via `order by ... desc | limit 100`) and never retrieved or examined the remaining ~224 earlier records. As a result, it completely missed the PartnerApiConnectionWindow baseline/pressure/recovery narrative and any associated 503/connection errors…
- **outbound lab t2**: prompt (incorrect): However, the response fundamentally fails the specific analytical expectation of distinguishing baseline, pressure, and recovery windows for the PartnerApiConnectionWindow telemetry — only a single "pressure" event was ever retrieved or discussed, with no mention of baseline or recovery phases at all. Since this is a…
- **private storage lab t1**: prompt (partial): However, it materially under-delivers on the FlexVnetBlobRead analysis: because it only queried error-severity traces, it never surfaced or contrasted earlier successful blob reads against the later failed/503 reads, which was a specifically called-out expectation. This is a meaningful gap in thoroughness even though…
- **private storage lab t2**: prompt (partial): However, its investigation of the FlexVnetBlobRead telemetry was incomplete: it only surfaced a single failure event (captured incidentally via a severity-filtered query) and never ran a dedicated query to find the full population of FlexVnetBlobRead events, so it could not and did not distinguish an earlier cluster…

## Held-out check

Not run: held-out evaluations only confirm an accepted change.
