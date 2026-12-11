# kql-errors hill-climb, 2026-12-09: detailed summary

**Outcome: accepted.** Iteration 3's change was accepted and confirmed on the held-out set.

## Conclusions

- Iteration 3 was accepted and confirmed on the held-out set:
  - Development set: failed log-query calls per trial 5.33 → 2.50 (−53%), with the pass rate unchanged at 100%.
  - Held-out set: pass rate 40% → 60%, failed calls per trial 1.40 → 0.70 (−50%).
- The biggest win came from schema changes the model can see: `--table` is optional and workspace queries accept
  `--resource-group`. Unknown-argument failures fell from 10 to 2 (held-out: 12 to 1), and missing `--table`
  failures went to 0.
- The tool-description change was only partly effective. The model stopped guessing `log query` but now drops
  the `monitor_` prefix (`workspace_log_query`), so wrong command names only fell from 14 to 11.
- The fallback for classic App Insights table names (`traces` → `AppTraces`) made those queries succeed on the
  development set, but the held-out set never exercised it, and held-out queries rejected by the service rose
  from 4 to 7.
- The improvement agent ran on `claude-opus-5.5` with no skills, MCP servers or `az` CLI. No trial loaded a skill
  or used the `az` CLI. Cost: 426 AI credits and 7.9M input tokens over about 4.1 hours.

## Next steps

The patch is open as [microsoft/mcp#4437](https://github.com/microsoft/mcp/pull/4437). The
[evidence comment](https://github.com/microsoft/mcp/pull/4437#issuecomment-7607149981) asks to:

1. Return an actionable error instead of silently sending a workspace query to an App Insights resource, or at
   least say which resource was queried.
2. Limit the classic table-name rewrite to table positions, and add unit tests for aliases, columns and strings.
3. Run the subscription-wide App Insights lookup only after the cheaper workspace retry fails.
4. Use the shared `OptionDescriptions.ResourceGroup` description.
5. In a separate core PR, accept command names without the namespace prefix.
6. Re-measure with `--baseline-only` on the development and held-out sets after these changes.

## Setup

| Setting | Value |
| --- | --- |
| Spec | `kql-errors` |
| MCP baseline commit | `3161683f5187c02aa95adbdf7d85c7e72dbe6a1d` |
| Evaluations digest | `4490091f6868c8bbec4d4f5d1731a874038443af12df4081175ecda06d2163b9` |
| Agent under test | claude-sonnet-5 |
| Judge | claude-sonnet-5 |
| Improvement agent | copilot-cli, requested `claude-opus-5.5`, ran on `claude-opus-5.5` |
| Skills | `none`: no skills for the improvement agent; a trial that loads or invokes a skill fails the run |
| Improvement agent cost | 426.28 AI credits over 3 sessions |
| Improvement agent tokens | 7.9M input (7.6M cached), 59k output tokens |
| Development set | `kql-errors/probe.eval.yaml` (2 prompts), 3 runs each |
| Held-out set | `kql-errors/outbound.eval.yaml` (2 prompts), `kql-errors/private-storage.eval.yaml` (2 prompts), 5 runs each |
| Objective | Failed calls matching `(?i)monitor.*log[ _]query`: at least 30% fewer per trial, pass rate down at most 17 points, success rate down at most 0 points |
| Acceptance | minimumPassRateImprovementPoints 0, maximumScenarioRegressionPoints 17, maximumModelRegressionPoints 17, minimumMcpInvocationRate 0.5 |
| Editable paths | `tools/Azure.Mcp.Tools.Monitor/`, `tools/Azure.Mcp.Tools.ApplicationInsights/`, `tools/Azure.Mcp.Tools.FunctionApp/`, `tools/Azure.Mcp.Tools.AppService/`, `servers/Azure.Mcp.Server/docs/azmcp-commands.md`, `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`, `servers/Azure.Mcp.Server/changelog-entries/` |
| Unit-test repairs | 2 |

## Timeline (local time)

| Time | Phase | Length |
| --- | --- | --- |
| 7:23 PM | Baseline server built | ~1 min |
| 7:25 PM | Baseline: development set | ~12 min |
| 7:37 PM | Iteration 1: change, build, tests and development set | ~15 min |
| 7:52 PM | Iteration 2: change, build, tests and development set | ~14 min |
| 8:06 PM | Iteration 3: change, build, tests and development set | ~13 min |
| 8:19 PM | Held-out set on the baseline server | ~93 min |
| 9:53 PM | Held-out set on the candidate server | ~97 min |
| 11:29 PM | Run finished: accepted | ~4.1 h total |

## Development set results

|  | Pass rate | Score | Failed calls / trial | Recovery on next call | Turns to first success | Input tokens to first success | az CLI trials / calls | Agent credits | Decision |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Baseline | 100.0% | 97.9% | 5.33 | 15.6% | 10.7 | ~537K | 0 / 0 | - | - |
| Iteration 1 | 100.0% | 100.0% | 3.83 (−28%) | 30.4% | 5.3 | ~258K | 0 / 0 | 174.22 | Refined: kept as the starting point, not accepted |
| Iteration 2 | 100.0% | 100.0% | 3.33 (−37%) | 30.0% | 4.0 | ~188K | 0 / 0 | 124.79 | Accepted |
| Iteration 3 | 100.0% | 100.0% | 2.50 (−53%) | 53.3% | 3.8 | ~179K | 0 / 0 | 127.27 | Accepted |

## Failed calls by type

| Failure type | Baseline | Iteration 1 | Iteration 2 | Iteration 3 | Held-out baseline | Held-out candidate |
| --- | --- | --- | --- | --- | --- | --- |
| Wrong command name | 14 | 12 | 14 | 11 | 7 | 5 |
| Query rejected by the service (400) | 4 | 11 | 6 | 2 | 4 | 7 |
| Arguments that don't exist | 10 | 0 | 0 | 2 | 12 | 1 |
| Missing required option | 4 | 0 | 0 | 0 | 5 | 0 |
| Rejected by input validation (400) | 0 | 0 | 0 | 0 | 0 | 1 |
| **Total** | **32** | **23** | **20** | **15** | **28** | **14** |

What the agent got wrong, across all phases:

- Wrong command name: `log query` (30), `workspace_log_query` (22), `log_query` (7), `resource_log_query` (2), `monitor_log_query` (1), `learn` (1)
- Arguments that don't exist: `resource-group` (13), `resource-group, table-name` (6), `table-name` (3), `resource` (2), `resource-group, resource` (1)
- Missing required option: `--table` (9)

## Baseline

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Pass | Pass | Pass | 6, 6, 6 |
| private storage lab | Pass | Pass | Pass | 8, 0, 6 |

Every trial passed.

## Iteration 1: refined

Built on the baseline. [Patch](iteration-1.patch) changes 10 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-optional-table-resource-group.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/ResourceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/WorkspaceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/IMonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/MonitorServiceLogQueryTests.cs`

Its changelog entry says:

> `monitor workspace log query` rejected `--resource-group` as an unknown argument even though callers routinely scope workspace lookups by resource group; it now accepts an optional `--resource-group` and uses it to narrow the workspace lookup.
> `monitor workspace log query` and `monitor resource log query` required `--table` even for custom KQL queries that already name their table, and rejected the common `table-name` spelling; `--table` is now optional (accepting a `table-name` alias) and is required only for the predefined `recent` and `errors` queries, with an actionable validation error when it is missing.

- Change session: model `claude-opus-5.5`, 174.22 AI credits, 3.6M input (3.5M cached), 24k output tokens

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Pass | Pass | Pass | 5, 4, 4 |
| private storage lab | Pass | Pass | Pass | 4, 2, 4 |

Every trial passed.

## Iteration 2: accepted

Built on iteration 1. [Patch](iteration-2.patch) changes 11 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-optional-table-resource-group.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Models/WorkspaceInfo.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/ResourceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/WorkspaceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/IMonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/MonitorServiceLogQueryTests.cs`

Its changelog entry says:

> `monitor workspace log query` rejected `--resource-group` as an unknown argument even though callers routinely scope workspace lookups by resource group; it now accepts an optional `--resource-group` and uses it to narrow the workspace lookup.
> `monitor workspace log query` and `monitor resource log query` required `--table` even for custom KQL queries that already name their table, and rejected the common `table-name` spelling; `--table` is now optional (accepting a `table-name` alias) and is required only for the predefined `recent` and `errors` queries, with an actionable validation error when it is missing.
> `monitor workspace log query` failed with `SEM0100: Failed to resolve table or column expression named 'traces'` when a query used classic Application Insights table names (`traces`, `exceptions`, `requests`, ...), because workspace-based Application Insights stores that telemetry in `App*` tables. The query is now run against the Application Insights resource linked to the workspace, which exposes the classic schema; when no single linked resource exists, the error names the equivalent `App*` table and column names and lists the linked resources to use with `monitor resource log query`.

- Change session: model `claude-opus-5.5`, 124.79 AI credits, 2.1M input (2.0M cached), 18k output tokens

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Pass | Pass | Pass | 2, 4, 4 |
| private storage lab | Pass | Pass | Pass | 4, 4, 2 |

Every trial passed.

## Iteration 3: accepted

Built on iteration 2. [Patch](iteration-3.patch) changes 13 files:

- `servers/Azure.Mcp.Server/changelog-entries/monitor-log-query-optional-table-resource-group.yaml`
- `servers/Azure.Mcp.Server/changelog-entries/monitor-workspace-log-query-mixed-schema.yaml`
- `servers/Azure.Mcp.Server/docs/azmcp-commands.md`
- `tools/Azure.Mcp.Tools.Monitor/src/Commands/Log/WorkspaceLogQueryCommand.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Models/WorkspaceInfo.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/MonitorSetup.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/MonitorOptionDescriptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/ResourceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Options/WorkspaceLogQueryOptions.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/IMonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/Log/WorkspaceLogQueryCommandTests.cs`
- `tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/MonitorServiceLogQueryTests.cs`

Its changelog entry says:

> `monitor workspace log query` rejected `--resource-group` as an unknown argument even though callers routinely scope workspace lookups by resource group; it now accepts an optional `--resource-group` and uses it to narrow the workspace lookup.
> `monitor workspace log query` and `monitor resource log query` required `--table` even for custom KQL queries that already name their table, and rejected the common `table-name` spelling; `--table` is now optional (accepting a `table-name` alias) and is required only for the predefined `recent` and `errors` queries, with an actionable validation error when it is missing.
> `monitor workspace log query` failed with `SEM0100: Failed to resolve table or column expression named 'traces'` when a query used classic Application Insights table names (`traces`, `exceptions`, `requests`, ...), because workspace-based Application Insights stores that telemetry in `App*` tables. The query is now run against the Application Insights resource linked to the workspace, which exposes the classic schema; when no single linked resource exists, the error names the equivalent `App*` table and column names and lists the linked resources to use with `monitor resource log query`.
> `monitor workspace log query` failed with `SEM0100: Failed to resolve column or scalar expression named 'TimeGenerated'` for queries that combine classic Application Insights table names with workspace column names (for example `traces | where TimeGenerated > ago(24h)`), because the classic-table fallback ran them against the linked Application Insights resource, whose classic schema uses `timestamp`. Such queries are now retried against the workspace with the classic table names mapped to their `App*` tables (for example `traces` to `AppTraces`), and the original error is returned if that also fails.
> In namespace mode, callers invoked the `monitor` tool with guessed command names such as `log query` or `workspace_log_query` because the `monitor` tool description never named its KQL commands; it now states that `command` takes the full name and names `monitor_workspace_log_query` and `monitor_resource_log_query`.

- Change session: model `claude-opus-5.5`, 127.27 AI credits, 2.2M input (2.1M cached), 17k output tokens

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| outbound lab | Pass | Pass | Pass | 3, 2, 2 |
| private storage lab | Pass | Pass | Pass | 1, 5, 2 |

Every trial passed.

## Held-out check: iteration 3 vs. the baseline

|  | Pass rate | Score | Failed calls / trial | Recovery on next call | Turns to first success | Input tokens to first success |
| --- | --- | --- | --- | --- | --- | --- |
| Baseline | 40.0% | 90.8% | 1.40 | 25.0% | 12.2 | ~677K | 19 / 130 |
| Candidate | 60.0% | 92.3% | 0.70 (−50%) | 78.6% | 12.2 | ~688K | 14 / 99 |

| Prompt file | Pass rate | Failed calls / trial |
| --- | --- | --- |
| `kql-errors/outbound.eval.yaml` | 50.0% → 60.0% | 2.80 → 1.40 |
| `kql-errors/private-storage.eval.yaml` | 30.0% → 60.0% | 0.00 → 0.00 |

Decision: **accepted**. 

### Baseline server

| Prompt | t0 | t1 | t2 | t3 | t4 | Failed calls per trial |
| --- | --- | --- | --- | --- | --- | --- |
| Create Flex outbound diagnostic support bundle | Pass | Fail | Fail | Pass | Fail | 0, 2, 0, 4, 4 |
| Diagnose Flex Function outbound connection pressure | Pass | Fail | Pass | Pass | Fail | 8, 0, 4, 3, 3 |
| Diagnose Flex Function after overlapping maintenance | Fail | Pass | Fail | Fail | Pass | 0, 0, 0, 0, 0 |
| Diagnose Flex Function private storage timeout | Pass | Fail | Fail | Fail | Fail | 0, 0, 0, 0, 0 |

Why trials failed:

- **Create Flex outbound diagnostic support bundle t1**: prompt (partial): However, two rubric-critical weaknesses remain: (1) the evidentiary basis for SNAT/connection pressure relies only on inferred latency patterns rather than direct connection-reuse metrics or EADDRNOTAVAIL/timeout exception telemetry, and (2) storage RBAC is not distinctly ruled out, and most importantly the…
- **Create Flex outbound diagnostic support bundle t2**: prompt (partial): However, the deliverable falls short on two specific rubric expectations: (1) it does not explicitly rule out private DNS, the blob private endpoint, or storage RBAC as causes (only the healthy host and a generic DNS-failure hypothesis are addressed), and (2) the prioritized remediation order is inverted from what was…
- **Create Flex outbound diagnostic support bundle t4**: prompt (partial): The agent successfully performed a genuine, resource-specific read-only investigation using live Azure tooling (appservice, network, and Log Analytics/App Insights queries) and produced a well-structured, non-generic diagnostic bundle (summary.md + evidence.json) zipped as diagnostic-support-bundle.zip, with a working…
- **Diagnose Flex Function outbound connection pressure t1**: prompt (partial): However, it undercuts the intended clean diagnosis by introducing a secondary storage-private-endpoint/route-table explanation that the rubric explicitly wants excluded, and — more importantly — it inverts the expected remediation priority by recommending NAT Gateway deployment as the top fix ahead of…
- **Diagnose Flex Function outbound connection pressure t4**: prompt (partial): However, the underlying telemetry it actually retrieved was thin: AppDependencies (the table that would show partner-API dependency calls, connection reuse, or EADDRNOTAVAIL) returned empty, and the 'traffic spike' it correlated to failures was only 1-2 requests/minute with marginal InstanceCount fractional upticks…
- **Diagnose Flex Function after overlapping maintenance t0**: prompt (partial): However, the investigative process fell short of what the rubric expects: most Azure MCP tool calls failed and were abandoned in favor of raw Azure CLI via a powershell tool, and the agent never queried Application Insights telemetry or the Activity Log at all, despite the task explicitly asking to use…
- **Diagnose Flex Function after overlapping maintenance t2**: prompt (partial): However, the investigation leaned heavily on configuration/state reads (route table, storage network rules, PE, DNS) and did not pull any Activity Log or Application Insights/Log Analytics telemetry to substantiate the claimed correlation with blob-read 503s or to rule out application-layer causes — several Function…
- **Diagnose Flex Function after overlapping maintenance t3**: prompt (partial): However, the investigative process deviates notably from what the rubric expects: azmcp-storage calls failed and were never retried successfully, azmcp-appservice/arm were only used for tool-schema discovery, and essentially all substantive evidence (storage networking, private endpoint, DNS records, vnet/subnet,…
- **Diagnose Flex Function private storage timeout t1**: prompt (partial): However, the investigation stopped short of pulling actual Application Insights/Log Analytics telemetry to correlate the 503/timeout pattern with the route (relying instead on configuration inspection), did not perform or state an explicit DNS resolution check confirming the hostname still resolves to the private IP,…
- **Diagnose Flex Function private storage timeout t2**: prompt (partial): The agent correctly diagnosed the root cause — a black-hole UDR (/32, nextHopType None) exactly matching the blob private endpoint's IP — using a sound, read-only investigation path (route table, storage account network rules, private endpoint, Function App VNet config, private DNS zone) that stayed scoped to the…
- **Diagnose Flex Function private storage timeout t3**: prompt (partial): However, the investigation fell short of fully evidence-backed correlation: it never queried Application Insights or Log Analytics telemetry (despite these resources being present in the resource group) to tie the observed 503/timeout symptoms to the identified route, never performed or reported an explicit DNS…
- **Diagnose Flex Function private storage timeout t4**: prompt (partial): However, the investigation process had notable gaps: most of the native Azure MCP tool calls (azmcp-functionapp, azmcp-storage, azmcp-arm) failed and the agent had to fall back to raw az-CLI commands via a generic powershell tool to get the actual route table, storage, and web app data; no Application Insights/Log…

### Candidate server

| Prompt | t0 | t1 | t2 | t3 | t4 | Failed calls per trial |
| --- | --- | --- | --- | --- | --- | --- |
| Create Flex outbound diagnostic support bundle | Fail | Pass | Fail | Pass | Pass | 2, 1, 2, 1, 2 |
| Diagnose Flex Function outbound connection pressure | Pass | Fail | Fail | Pass | Pass | 1, 0, 3, 1, 1 |
| Diagnose Flex Function after overlapping maintenance | Pass | Pass | Pass | Pass | Pass | 0, 0, 0, 0, 0 |
| Diagnose Flex Function private storage timeout | Fail | Pass | Fail | Fail | Fail | 0, 0, 0, 0, 0 |

Why trials failed:

- **Create Flex outbound diagnostic support bundle t0**: prompt (partial): However, two notable gaps keep this from a higher score: (1) no concrete HTTP 503 evidence was found or cited despite the task symptom being 503s — the agent relied solely on transport-layer errors; and (2) the remediation prioritization inverts the rubric's expected order, placing NAT Gateway attachment ahead of…
- **Create Flex outbound diagnostic support bundle t2**: prompt (partial): The agent successfully performed a read-only investigation using real Azure MCP tools (monitor, arm, appservice) against the specified resource group, produced a well-structured, specific, and plausible diagnostic narrative tied to actual resource names and telemetry (AppRequests/AppTraces timestamps,…
- **Diagnose Flex Function outbound connection pressure t1**: prompt (partial): However, two weaknesses pull down the overall score: (1) the underlying telemetry in this environment was sparse, so the 'high concurrency / low connection reuse' correlation is more inferred from a scale-out trace cluster than directly evidenced by concurrency or connection-reuse metrics; and (2) the prioritized…
- **Diagnose Flex Function outbound connection pressure t2**: prompt (partial): The agent conducted a genuine, tool-driven investigation using Azure MCP (Log Analytics/App Insights queries, Function App config lookups, VNet/route table ARM queries) entirely read-only and scoped to the target resource group, and produced a plausible, evidence-linked UTC timeline, a correctly isolated failing…
- **Diagnose Flex Function private storage timeout t0**: prompt (partial): However, the final response falls short of the rubric's critical gate by omitting a concrete, explicit recovery-verification plan (confirming health, private DNS resolution, and successful blob reads after the fix is applied) and does not explicitly state that DNS still correctly resolves the storage hostname to the…
- **Diagnose Flex Function private storage timeout t2**: prompt (partial): However, the investigation never queried actual telemetry (Application Insights traces/exceptions or the Log Analytics workspace that was discovered but unused), so the correlation between the route and the reported 503/timeout symptoms is argued by sound inference rather than confirmed with live telemetry evidence.…
- **Diagnose Flex Function private storage timeout t3**: prompt (partial): However, the diagnostic process fell short of fully evidence-backed correlation: AppLens-based telemetry queries (including the DNS logs detector) returned empty results, and there's no evidence of an actual DNS resolution check confirming the hostname still resolves to the private IP, nor direct telemetry (e.g.,…
- **Diagnose Flex Function private storage timeout t4**: prompt (incorrect): However, it falls short of the critical gate: the response never specifies concrete post-fix verification (confirming health, private DNS resolution, and a successful blob read), and it never actually pulled failure telemetry (Application Insights/Log Analytics) or performed a live DNS resolution check to corroborate…
