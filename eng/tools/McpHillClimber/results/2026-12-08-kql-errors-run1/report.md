# kql-errors

Status: **rejected**

MCP baseline: `4cbe7356e6ff5245dba42b688afc549637bb4b32`
Evaluations: `eng/tools/McpHillClimber/evals` (sha256 `e67e1a7ed4296769f34696d7cb98379072d6cd8ab016252ef46f30b2c0123448`)

Baseline pass rate: 16.7%; score: 88.5%.

Baseline matching tool failures per trial: 6.33; recovery rate: 18.4%.

| Iteration | Pass rate | Score | Failures/trial | Decision | Notes |
| --- | --- | --- | --- | --- | --- |
| 1 | 0.0% | 85.4% | 6.00 | Rejected | Candidate did not reduce matching tool failures enough. |
| 2 | - | - | - | Rejected | dotnet exited 2. See <run>\iteration-2\repair-2\Azure.Mcp.Tools.Monitor.tests.log |
| 3 | 16.7% | 87.5% | 5.00 | Refined |  |

Full per-scenario/model metrics, decisions, and artifact paths are in report.json.
