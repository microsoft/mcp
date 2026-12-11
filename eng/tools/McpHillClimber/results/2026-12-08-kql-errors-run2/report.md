# kql-errors

Status: **rejected**

MCP baseline: `81ac4cbcf6c75e62efd8c5b5771bcdf2e0dd9f6e`
Evaluations: `eng/tools/McpHillClimber/evals` (sha256 `e67e1a7ed4296769f34696d7cb98379072d6cd8ab016252ef46f30b2c0123448`)

Baseline pass rate: 0.0%; score: 85.4%.

Baseline matching tool failures per trial: 6.50; recovery rate: 15.4%.

| Iteration | Pass rate | Score | Failures/trial | Agent credits | Decision | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 0.0% | 86.5% | 5.00 | - | Refined |  |
| 2 | 0.0% | 85.4% | 4.50 | - | Accepted |  |
| 3 | 0.0% | 87.5% | 4.83 | - | Rejected | Candidate did not reduce matching tool failures enough. |

## Held-out check

| Server | Pass rate | Score | Failures/trial |
| --- | --- | --- | --- |
| Baseline | 70.0% | 92.9% | 1.40 |
| Accepted candidate | 65.0% | 87.6% | 1.10 |

| Scenario | Pass rate | Failures/trial |
| --- | --- | --- |
| kql-errors/outbound.eval.yaml | 80.0% → 60.0% | 2.60 → 2.20 |
| kql-errors/private-storage.eval.yaml | 60.0% → 70.0% | 0.20 → 0.00 |

Decision: **Rejected** (failure reduction 21.4%). scenarios/kql-errors/outbound.eval.yaml exceeded its pass-rate regression limit.; Candidate has execution errors.

Full per-scenario/model metrics, decisions, and artifact paths are in report.json.
