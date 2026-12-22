# Example experiments

These are the example specs with their own evals and labs. Run the commands from
`eng/tools/McpHillClimber` after `npm ci` (see the [README](../README.md#setup)).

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
