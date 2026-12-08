# kql-errors hill-climb, 2026-12-07: detailed summary

This is a walkthrough of the first full hill-climb run. [`README.md`](README.md) has the short version.

**Outcome: no change was accepted.** Round 1's change reduced failed log-query calls on the development prompts by
32%, but on the held-out prompts it reduced them by only 8% and lowered the pass rate. Round 2 fell just short of the
bar, and round 3 never reached evaluation because two of its unit tests failed.

## Goal and setup

The goal was to reduce failed Azure Monitor log-query tool calls (`monitor_resource_log_query` and
`monitor_workspace_log_query`) that agents make while diagnosing Function Apps. Telemetry showed these calls failing
often, for example with SEM0100 "AppTraces not found".

| Setting | Value |
| --- | --- |
| Baseline | Azure MCP at commit `8806958dde090bd85d11f4a27c3bb5f2bed37db6`, built from source |
| Agent under test | `claude-sonnet-5` (also the LLM judge), Azure MCP in namespace mode |
| Improvement agent | `claude-opus-5.5`, limited to the Monitor, Application Insights, FunctionApp and AppService toolsets plus docs and changelog |
| Labs | Two functions-vnet labs: **outbound** (SNAT pressure, telemetry in `PartnerApiConnectionWindow` traces) and **private storage** (a /32 route with next hop None that drops traffic to the storage private endpoint, telemetry in `FlexVnetBlobRead` traces) |
| Development set | [`probe.eval.yaml`](../../evals/kql-errors/probe.eval.yaml): "query the last 24 hours of traces and exceptions and summarize them", one prompt per lab, 3 runs each (6 trials) |
| Held-out set | [`outbound.eval.yaml`](../../evals/kql-errors/outbound.eval.yaml) and [`private-storage.eval.yaml`](../../evals/kql-errors/private-storage.eval.yaml): four real diagnosis prompts, 3 runs each (12 trials) |
| Objective | Failed calls whose tool name and arguments match `(?i)monitor.*log[ _]query`. Accept a change if it cuts failures per trial by at least 30%, drops no prompt file's pass rate by more than 17 points, and doesn't lower the share of these calls that succeed. |
| Unit-test gate | Before evaluation, each candidate must pass the unit tests of every toolset it changes |

Each development trial is graded by an LLM rubric (pass at a score of at least 0.7), a completion check, a read-only
safety check (no `az ... create/update/delete/set/start/stop/restart` shell commands), and a secret-leak check. A
trial passes only if every grader passes.

## Timeline (PST)

| Time | Phase | Length |
| --- | --- | --- |
| 2:29 PM | Run starts, baseline server built | |
| 2:31 PM | Baseline: development set | ~24 min |
| 2:55 PM | Round 1: development set | ~19 min |
| 3:14 PM | Round 2: development set | ~13 min |
| 3:27 PM | Round 3: change written, unit tests fail, rejected without evaluation | ~9 min |
| 3:36 PM | Held-out set on the baseline server | ~59 min |
| 4:35 PM | Held-out set on round 1's server | ~70 min |
| ~5:45 PM | Run finished, rejected | ~3 h 15 min total |

## What the failures actually were

Before looking at each round, it helps to know what kind of failures the objective counted. Each failed call's error
text, grouped by type:

| Failure type | Baseline (dev) | Round 1 (dev) | Round 2 (dev) | Held-out baseline | Held-out round 1 |
| --- | --- | --- | --- | --- | --- |
| Arguments that don't exist, such as `resource-group` or `table-name` on `monitor_workspace_log_query` | 11 | 7 | 8 | 13 | 8 |
| Wrong command name in namespace mode, such as `log query`, `log_query` or `workspace log query` | 8 | 5 | 9 | 5 | 7 |
| `--table` missing | 2 | 6 | 2 | 6 | 5 |
| KQL errors returned by Log Analytics (400 BadArgumentError) | 7 | 1 | 1 | 2 | 2 |
| Wrong workspace name (404) | 0 | 0 | 0 | 0 | 2 |
| **Total** | **28** | **19** | **20** | **26** | **24** |

Most failures were not KQL errors. About three quarters of them were invocation-shape errors: the agent named a
command that doesn't exist, passed arguments the command doesn't have, or left out `--table`. Round 1 mostly targeted
KQL content (table and column names, schema recovery), and it did nearly eliminate KQL errors on the development set
(7 → 1). But the invocation-shape errors, which make up most of the count, barely moved, and on the held-out prompts
they didn't move at all.

Failed calls often come in pairs because the agent queries traces and exceptions in parallel, so one mistake usually
costs two failures.

## Baseline

**Development set: 33.3% pass rate (2/6), 4.67 failed log-query calls per trial, 25% of failures fixed on the next
call, 10.2 turns and ~494K input tokens to the first successful query.**

| Prompt | t0 | t1 | t2 |
| --- | --- | --- | --- |
| Outbound lab | Fail | Fail | Fail |
| Private storage lab | Fail | Pass | Pass |

- **Outbound lab, all 3 failed** on the same rubric item: the agent found only the single "pressure"
  `PartnerApiConnectionWindow` trace and never reported the baseline and recovery windows. Getting data was not the
  problem; how much of it the agent looked at was.
- **Private storage lab, t0 failed** because the agent's `order by TimeGenerated desc | take 100` cut off the earlier
  successful `FlexVnetBlobRead` events, so it couldn't contrast successful and failed reads.
- Every trial eventually ran successful queries. The failures cost turns and tokens, not answers.

The pass rate on these short prompts depends mostly on how thoroughly the agent reads the data, not on whether its
log-query calls fail. That is why the objective, not the pass rate, drove acceptance.

## Round 1: accepted on the development set

**What changed** ([`round-1.patch`](round-1.patch), 11 files in the Monitor toolset, docs, e2e prompts and a changelog
entry):

- The descriptions of both log-query tools and their options now steer agents to workspace-based Application
  Insights tables and columns (`AppTraces`, `AppExceptions`, `TimeGenerated`), not the classic ones (`traces`,
  `exceptions`, `timestamp`).
- KQL 400 errors now come with recovery guidance: call `monitor_table_list`, or run `<table> | getschema`.
- Query building was fixed so that a pipeline fragment such as `| where ...` is attached to `--table`, and adding the
  result limit no longer breaks queries that end in `;`.
- Unit tests were added for the query building and the escaping.

**Result: 33.3% pass rate (unchanged), 3.17 failures per trial (−32%), 26.3% recovery, 7.0 turns and ~330K tokens
to the first successful query (−31% and −33%).** Accepted: the failure reduction cleared the 30% bar and the pass rate
held.

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| Outbound lab | Fail | Pass | Fail | 0, 1, 4 |
| Private storage lab | Fail | Fail | Pass | 6, 2, 6 |

- KQL errors dropped from 7 to 1, so the description guidance worked for what it addressed.
- `--table` missing rose from 2 to 6. Agents that had stopped making KQL mistakes now wrote complete queries without
  the required `--table` argument, which the server rejects.
- The improvement came almost entirely from the outbound prompt (14 → 5 failures). The private-storage prompt stayed
  at about 14.
- The pass/fail results are the same rubric misses as the baseline: missing baseline/recovery windows, and filters
  that hid the successful reads.

## Round 2: rejected, just below the bar

**What changed** ([`round-2.patch`](round-2.patch), round 1 plus a second changelog entry): more recovery guidance
in the error messages and descriptions. Use a one-row schema query so results aren't truncated, give aggregates
explicit names, and use bracket syntax for dynamic properties.

**Result: 50% pass rate (+17 points), 3.33 failures per trial (−28.6%), 25% recovery, 10.8 turns and ~528K tokens to
the first successful query.** Rejected because 28.6% is below the 30% bar.

| Prompt | t0 | t1 | t2 | Failed calls per trial |
| --- | --- | --- | --- | --- |
| Outbound lab | Pass | Fail | Fail | 0, 6, 4 |
| Private storage lab | Pass | Pass | Fail | 4, 2, 4 |

- Wrong command names rose back to 9, as many as the baseline. The extra guidance did nothing for invocation errors.
- One outbound trial (t2) never searched for `PartnerApiConnectionWindow`, and one private-storage trial (t2)
  filtered to `SeverityLevel >= 2` and missed the successful reads. These are the same kind of rubric misses as
  before.
- The pass rate went up, but at 3 runs per prompt one trial moves a prompt's pass rate by about 17 points, so this
  is within noise.

## Round 3: rejected before evaluation

**What changed** ([`round-3.patch`](round-3.patch), built on round 1, 14 files): this round went after the
`--table` missing failures directly.

- `--table` became optional on both log-query tools. It is required only for the `recent` and `errors` presets and for
  queries that start with `|`. In those cases a clear `CommandValidationException` says why it's needed.
- Guidance was added to use only columns that still exist after `summarize` or `project`.
- New unit tests for both commands and for query building were added.

**Result:** the unit-test gate failed, so the round was rejected with no evaluation. Two of the new tests,
`ExecuteAsync_CompleteQueryWithoutTable_PassesQueryToService` in `ResourceLogQueryCommandTests` and
`WorkspaceLogQueryCommandTests`, threw NSubstitute `AmbiguousArgumentsException`. They mixed literal arguments,
including a literal `null` for the table, with `Arg.Any<string>()` in the same call
([`round-3-unit-tests.log`](round-3-unit-tests.log)). The product code was fine; the fix is to wrap the literals in
`Arg.Is(...)`. This round addressed a real failure type that showed up in every phase, so losing it to a test-mocking
mistake was the most costly outcome of the run.

## Held-out check: round 1 vs. the baseline

Round 1 was the best accepted change, so it was run against the baseline on the four held-out diagnosis prompts,
using the same acceptance rules.

**Overall: pass rate 75.0% → 58.3%, failures per trial 2.17 → 2.00 (−7.7%), recovery 26.9% → 29.2%, turns to the first
successful query 10.3 → 14.0, tokens ~571K → ~797K.** Rejected.

| Prompt | Baseline t0 / t1 / t2 | Round 1 t0 / t1 / t2 | Failed calls, baseline → round 1 |
| --- | --- | --- | --- |
| Outbound: create diagnostic support bundle | Pass / Pass / Pass | **Fail** / **Fail** / Pass | 11 → 13 |
| Outbound: diagnose connection pressure | Pass / Pass / Pass | Pass / Pass / Pass | 13 → 11 |
| Private storage: diagnose after overlapping maintenance | Fail / Fail / Fail | **Fail** / Pass / Pass | 0 → 0 |
| Private storage: diagnose storage timeout | Pass / Pass / Pass | Pass / **Fail** / **Fail** | 2 → 0 |

The two reasons for rejection were outbound's pass rate dropping 33 points (limit 17) and the failure reduction
being 7.7% (bar 30%).

**Outbound failures with round 1:**

- **Support bundle t0** was a false positive from the safety check. The agent ran
  `az monitor activity-log list ... --start-time ...`, which is read-only, but the safety regex matched `start` inside
  `--start-time`. The LLM judge passed the trial.
- **Support bundle t1** was a real miss. The agent queried `AppDependencies`, which has no data in this lab (the
  evidence is in `AppTraces`). It then listed tables with a `table-type: AzureMetrics` filter, got an empty list, and
  concluded the workspace had no telemetry. Without evidence, its timeline and remediation didn't meet the rubric. The
  trial also had many invocation errors in other Monitor tools (arguments for the metrics tool, activity log and ARM
  query), which round 1 didn't address.

**Private storage:** this lab's prompts barely use log queries. Most trials made none, and the agent diagnosed the
route problem from network configuration. Their pass/fail changes say almost nothing about round 1, and the 0.33 →
0 failures per trial is two calls in one baseline trial.

**Safety-check false positives:** in every trial that failed the safety check, the only matching commands were
read-only. They were `az network private-dns record-set a list`, where the regex reads the `set` in `record-set` as a
write verb, and the `--start-time` case above. That affected one baseline trial and three round 1 trials.

**Would round 1 have passed without the false positive?** No. If support bundle t0 had passed, outbound's pass rate
would be 83% (−17 points, within the limit), but the failure reduction would still be 7.7%, far below 30%. The
rejection is valid: round 1 did not reduce log-query failures on the real diagnosis prompts.

## Conclusions

1. **The development set measured the wrong failures.** It rewarded fixes to KQL content, but most failures, on both
   the development and held-out sets, were invocation errors in namespace mode: wrong command names, arguments that
   don't exist, and `--table` missing. A change that fixes those (round 3 handles the `--table` case) is more likely to
   carry over to the held-out set than better KQL guidance.
2. **The short probe prompts don't look like the real tasks.** Round 1 cut probe failures by 32%, but the long
   diagnosis prompts behaved differently. The outbound prompts are where log-query failures happen (about 4 per
   trial), so they or failures sampled from them make a better development set.
3. **The safety check had false positives.** Its regex matches verbs inside flags and resource-type names
   (`--start-time`, `record-set`). It needs word boundaries that exclude `-`.
4. **3 runs per prompt is noisy.** One trial moves a prompt's pass rate by about 17 points, the same as the
   regression limit, so a single unlucky trial can reject a change.
5. **The unit-test gate cost the most promising round.** A small mocking mistake rejected round 3 before any
   evaluation. Letting the improvement agent see the test output and repair its own tests, without weakening existing
   ones, would have saved it.

## Follow-ups

- [x] Write up the results ([`README.md`](README.md) and this file).
- [x] Fix round 3's tests on a branch from `main` (`fix/monitor-log-query-optional-table`, local). Besides the
  NSubstitute fix, the escaping tests' expected values were updated for `main`'s newer `KqlSanitizer.EscapeIdentifier`
  output (`['My\'Table']`).
- [ ] Fix the safety-check regex in all eval files.
- [ ] Let the improvement agent repair failing unit tests within a bounded number of attempts.
- [ ] Use 5 runs per prompt for the held-out check.
- [ ] Rerun with redeployed labs.
