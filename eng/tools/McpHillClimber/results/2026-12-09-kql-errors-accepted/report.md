# kql-errors

Status: **accepted**

MCP baseline: `3161683f5187c02aa95adbdf7d85c7e72dbe6a1d`
Evaluations: `eng/tools/McpHillClimber/evals` (sha256 `4490091f6868c8bbec4d4f5d1731a874038443af12df4081175ecda06d2163b9`)

Skills: `none` (no skills for the improvement agent; trials that load a skill fail the run)

Baseline pass rate: 100.0%; score: 97.9%.

Baseline matching tool failures per trial: 5.33; recovery rate: 15.6%.

| Iteration | Pass rate | Score | Failures/trial | az CLI trials / calls | Agent credits | Agent tokens (in / out) | Decision | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 100.0% | 100.0% | 3.83 | 0 / 0 | 174.22 | 3.6M / 24k | Refined |  |
| 2 | 100.0% | 100.0% | 3.33 | 0 / 0 | 124.79 | 2.1M / 18k | Accepted |  |
| 3 | 100.0% | 100.0% | 2.50 | 0 / 0 | 127.27 | 2.2M / 17k | Accepted |  |

## Held-out check

| Server | Pass rate | Score | Failures/trial |
| --- | --- | --- | --- |
| Baseline | 40.0% | 90.8% | 1.40 |
| Accepted candidate | 60.0% | 92.3% | 0.70 |

| Scenario | Pass rate | Failures/trial |
| --- | --- | --- |
| kql-errors/outbound.eval.yaml | 50.0% → 60.0% | 2.80 → 1.40 |
| kql-errors/private-storage.eval.yaml | 30.0% → 60.0% | 0.00 → 0.00 |

Decision: **Accepted** (failure reduction 50.0%)

Accepted patch: `<run>\iteration-3\candidate.patch`

Full per-scenario/model metrics, decisions, and artifact paths are in report.json.
