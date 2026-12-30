# Functions VNet lab

Paths are relative to `eng/tools/McpHillClimber`; run the deploy commands from the repo root. The
[functions-vnet](../../specs/functions-vnet.yaml) and [kql-errors](../experiments.md#kql-errors)
experiments use these labs.

`evals/functions-vnet/` holds read-only diagnosis scenarios for a Flex Consumption Function App that
reads blobs through a private endpoint. Each eval needs a live lab that already shows its fault.
`fixtures/functions-vnet/` provisions it with the repo's test-resources tooling:

- `test-resources.bicep` creates:
  - a VNet with a delegated integration subnet and an attached route table;
  - a private endpoint subnet;
  - a Flex Consumption Function App (Node.js 22, system-assigned identity);
  - keyless host storage;
  - separate test storage with a blob private endpoint and private DNS zone;
  - Log Analytics and workspace-based Application Insights;
  - the required data-plane role assignments.
- `test-resources-post.ps1`:
  1. deploys `app/` with a remote build;
  2. seeds `testdata/sample.txt`;
  3. disables public access on the test storage;
  4. checks that a private-endpoint read works;
  5. injects the fault set by the `faultMode` parameter.

| `faultMode` | Lab state | Eval and placeholder |
| --- | --- | --- |
| `route-blackhole` | A `/32` route with next hop `None` for only the private endpoint IP: health returns 200, `read-blob` returns 503, and DNS still resolves privately | `routing.eval.yaml`, `ROUTING_RESOURCE_GROUP` |
| `snat-pressure` | Seeded baseline, outbound connection-pressure (`EADDRNOTAVAIL`, timeouts), and recovery telemetry for a public partner API, plus the same route as a competing failure | `snat.eval.yaml`, `SNAT_RESOURCE_GROUP` |
| `none` | No fault: health and `read-blob` both return 200 | the healthy control in `held-out.eval.yaml`, `HEALTHY_RESOURCE_GROUP` |

`specs/functions-vnet.yaml` climbs on `routing.eval.yaml` and `snat.eval.yaml`. `held-out.eval.yaml`
confirms an accepted patch with differently worded prompts for both faults and a healthy control, so a
patch can't win by always reporting a fault. The held-out check needs all three labs.

Deploy one lab per mode with Az PowerShell (`Connect-AzAccount`), in a region that supports Flex
Consumption. Without `-SubscriptionId`, `New-TestResources.ps1` uses the default test subscription that
the repo's live tests use. Each lab takes about 15 minutes:

```powershell
$fixture = 'eng/tools/McpHillClimber/fixtures/functions-vnet'
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <route-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'route-blackhole' }
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <snat-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'snat-pressure' }
./eng/common/TestResources/New-TestResources.ps1 -TestResourcesDirectory $fixture -BaseName <healthy-lab> `
  -Location eastus -AdditionalParameters @{ faultMode = 'none' }
```

Pick a short, unique base name for each lab so you don't collide with labs others deployed in the same
subscription. Each post-deployment script ends by printing the `--param` values to pass to the
hill-climber. Copy them: the resource group is `rg-<base-name>`, but subscription policy may add a prefix.
Most of a lab's ongoing cost is the private endpoint, storage, and Log Analytics; the app has no
always-ready instances.
