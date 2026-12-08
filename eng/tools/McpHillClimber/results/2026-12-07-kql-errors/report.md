# kql-errors

Status: **rejected**

MCP baseline: `8806958dde090bd85d11f4a27c3bb5f2bed37db6`
Evaluations: `eng/tools/McpHillClimber/evals` (sha256 `35e224860acc4d5258106cdeb606a11c7cfb3d6aca04a8e926cd29ff17e1ba30`)

Baseline pass rate: 33.3%; score: 90.6%.

Baseline matching tool failures per trial: 4.67; recovery rate: 25.0%.

| Iteration | Pass rate | Score | Failures/trial | Decision | Notes |
| --- | --- | --- | --- | --- | --- |
| 1 | 33.3% | 90.6% | 3.17 | Accepted |  |
| 2 | 50.0% | 91.7% | 3.33 | Rejected | Candidate did not reduce matching tool failures enough. |
| 3 | - | - | - | Rejected | dotnet exited 2. See C:\code\mcp\.work\hillclimb\kql-errors-1796682592833-d94b572b\iteration-3\Azure.Mcp.Tools.Monitor.tests.log |

## Held-out check

| Server | Pass rate | Score | Failures/trial |
| --- | --- | --- | --- |
| Baseline | 75.0% | 90.4% | 2.17 |
| Accepted candidate | 58.3% | 87.3% | 2.00 |

| Scenario | Pass rate | Failures/trial |
| --- | --- | --- |
| kql-errors/outbound.eval.yaml | 100.0% → 66.7% | 4.00 → 4.00 |
| kql-errors/private-storage.eval.yaml | 50.0% → 50.0% | 0.33 → 0.00 |

Decision: **Rejected** (failure reduction 7.7%). scenarios/kql-errors/outbound.eval.yaml exceeded its pass-rate regression limit.

Full per-scenario/model metrics, decisions, and artifact paths are in report.json.
