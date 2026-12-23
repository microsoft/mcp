# Example experiments

<!-- cspell:ignore STORAGEACLSBYPASSNOTSET -->

These are the example specs with their own evals and labs. Run the commands from
`eng/tools/McpHillClimber` after `npm ci` (see the [README](../README.md#setup)).

The specs use Claude answer models and a GPT judge (`gpt-5.6-sol`). Earlier runs, including any results
quoted below, used `claude-sonnet-5` as the judge, so compare their `prompt` grader results with newer runs
only as a rough guide.

## kql-errors

`specs/kql-errors.yaml` targets KQL errors from `monitor_resource_log_query` and
`monitor_workspace_log_query`. One example is `SEM0100`, returned when an agent queries `AppTraces` at
Function App scope; the KQL detail arrives inside a raw HTTP dump.

- **Development:** `evals/kql-errors/probe.eval.yaml` drives the climb with cheap, focused prompts
  ("query the last 24 hours of traces and exceptions"). Its rubric checks that the answer comes from
  queries that succeeded, or says what couldn't be retrieved. It doesn't judge the depth of the
  diagnosis, so fewer failed calls can't come with worse answers.
- **Held out:** the four diagnosis prompts that produced most failures are in `outbound.eval.yaml` and
  `private-storage.eval.yaml`. They judge the full diagnosis and only confirm an accepted patch.

All three evals use the [Functions VNet labs](labs/functions-vnet.md). The probes need telemetry from the
last 24 hours, so redeploy a lab with `-Force` if it's older.

```powershell
npm run hillclimb -- --spec kql-errors `
  --param ROUTING_RESOURCE_GROUP=<routing-resource-group> --param SNAT_RESOURCE_GROUP=<snat-resource-group> `
  --param SUBSCRIPTION=<subscription> --baseline-only
```

## storage-network-acls

`specs/storage-network-acls.yaml` targets read-only reviews that must report a storage account's
network rules as evidence: the default action, the trusted Azure services bypass, and public network
access. The prompts are about storage accounts that Azure File Sync uses, and they run against the
[StorageSync labs](labs/storagesync.md).

- **Development:** `evals/storage-network-acls/dev.eval.yaml` has a locked-down account (the
  `storage-firewall` lab) and a healthy one (the `none` lab).
- **Held out:** `held-out.eval.yaml` rewords both and adds an exposure review of the `missing-rbac` lab,
  whose account allows all networks. Its healthy control accepts either `defaultAction` `Allow` or `Deny`
  with the `AzureServices` bypass, so a patch can't win by always reporting a fault.

```powershell
npm run hillclimb -- --spec storage-network-acls `
  --baseline <ref> --param SUBSCRIPTION=<subscription> `
  --param STORAGESYNC_FIREWALL_RESOURCE_GROUP=<storage-firewall-lab> `
  --param STORAGESYNC_RBAC_RESOURCE_GROUP=<missing-rbac-lab> `
  --param STORAGESYNC_HEALTHY_RESOURCE_GROUP=<healthy-lab>
```

## storagesync-sync-errors

`specs/storagesync-sync-errors.yaml` targets read-only diagnosis that must report the error code a File
Sync server endpoint's last sync session hit, read from Azure MCP output, and tie it to its cause. It
runs against the `storage-firewall` [StorageSync lab](labs/storagesync.md) deployed with a server (the
default), whose uploads and downloads fail with `0x80C83096` (`ECS_E_MGMT_STORAGEACLSBYPASSNOTSET`)
because the storage account doesn't allow the trusted Azure services bypass.

- **Development:** `evals/storagesync-sync-errors/dev.eval.yaml` asks for the failing sessions' error
  code, and for the last upload and download results. Its critical gate fails a code that appears in no
  tool output, so an answer recalled from documentation doesn't pass.
- **Held out:** `held-out.eval.yaml` asks why sync is stuck without naming the error code, and asks the
  same question about the healthy (`none`) lab, deployed with a server, as a control: the answer must
  report successful sync sessions instead of inventing a fault.
- **Graders** reject shell reads of File Sync, storage, and resource data (`az storagesync`,
  `az storage account`, `az resource`, `az graph query`, `az rest`, the matching `Get-Az*` cmdlets, and
  calls to `management.azure.com`) as well as any writes, so the code has to come from the MCP tools.

`storagesync serverendpoint get` before [microsoft/mcp#4534](https://github.com/microsoft/mcp/pull/4534)
shows only the endpoint's health, not the sync session result, so the gate measures that gap. With
`--baseline-only`, 5 repetitions, and `AZURE_TOKEN_CREDENTIALS=AzureCliCredential` (see the
[README](../README.md#azure-sign-in)), `main` passed 1 of 10 development trials and that PR passed 10 of
10; that measurement predates the held-out healthy control. The spec's `diagnosis` rules let
`summarize.mjs` split failures into tool gaps, tool use, sign-in, and reasoning (see
[Failed trials by cause](authoring.md#failed-trials-by-cause)).

```powershell
npm run hillclimb -- --spec storagesync-sync-errors `
  --baseline <ref> --param SUBSCRIPTION=<subscription> `
  --param STORAGESYNC_FIREWALL_RESOURCE_GROUP=<storage-firewall-lab> `
  --param STORAGESYNC_HEALTHY_RESOURCE_GROUP=<healthy-lab> --baseline-only
```
