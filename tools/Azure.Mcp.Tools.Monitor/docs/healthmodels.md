# Azure Monitor Health Models

The toolset provides four health model commands. `healthmodels list` and `healthmodels get` read the model as an Azure resource.
They return properties such as its name, resource group, location, provisioning state, and overall health.
`healthmodels inspect` reads the model's contents, including its entities, signals, dependency graph, and history.
`healthmodels build` creates, updates, and deletes health model resources from a CloudHealth manifest. The manifest uses the
object shapes that `inspect` returns.

## Inspect a model

`inspect` passes CloudHealth API objects through unchanged. It uses API version 2026-11-01, so the fields match the
[CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
Each selected entity becomes one item:

| Item field | What it holds |
|---|---|
| `entity` | The entity resource |
| `history` | The `getHistory` response, with `--include History` |
| `signalHistory` | One `getSignalHistory` response per signal, with `--include SignalHistory` |
| `annotations` | The `getDataAnnotations` response, with `--include Annotations` |
| `path` | The entity names from the walk's start to this entity. The tool adds this field. |
| `errors` | The reads that failed for this entity. The tool adds this field. |

With `--include Signals`, `signalDefinitions` appears next to the items. It contains the definitions named by the
returned signals.

Run this command to list every entity that is not healthy. The command also returns each entity's signal groups:

```bash
azmcp monitor healthmodels inspect --subscription <subscription> --resource-group <resource-group> \
  --health-model shop --where-health NotHealthy --include Signals
```

To find the cause of a degraded state, use `--walk Causes`. The walk starts at the root entity. The root entity name
matches the model name. The walk follows a Degraded or Unhealthy child when the child is not suppressed. For a `BestOf`
rollup, the walk follows that child only when no sibling is healthier. The walk follows an Unknown child only when the
rollup uses Unknown states. This includes an Unknown parent. It also includes a `MinHealthy` or `MaxNotHealthy` rollup
with `ignoreUnknown: false`.

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals
```

Run this command to list the entities that depend on a target entity. The command also returns the target entity's history from a date:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --entity db --walk Dependents
azmcp monitor healthmodels inspect ... --health-model shop --entity db --include History --start-at 2026-10-25T00:00:00Z
```

Run this command to read the model as it exists at a specified instant. The command returns its entities, relationships,
and history windows at that instant:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals --timestamp 2026-10-30T12:00:00Z
```

## Fields

The entity payload includes these fields: name, display name, health state, impact, health objective, discovery rule,
provisioning state, tags, signal aggregation groups, and dependency rollup (`properties.signalGroups.dependencies`).
`--include Signals` adds its signal groups.

## Options

| Option | Values |
|---|---|
| `--entity` | Select the entity to read or the entity where a walk starts. A walk starts at the root entity by default. |
| `--where-health` | `Healthy`, `Degraded`, `Unhealthy`, `Unknown`, `NotHealthy` (any of the last three) |
| `--walk` | `Causes` (down through the children that drive each state), `Dependencies` (everything below), `Dependents` (everything above) |
| `--include` | `Signals`, `History`, `SignalHistory` (needs `--entity`), `Annotations` |
| `--start-at`, `--end-at` | Set the API `startAt` and `endAt` values for history, signal history, and annotations. If you provide only an end value, the command sets the start to one day before the end. |
| `--timestamp` | Set the API's `timestamp`. Read entities and relationships as they existed at this instant. |
| `--top`, `--cursor` | Page size (default 50, at most 500) and the result's `nextCursor` for the next page |

## Results and limits

- `total` counts all entities that match the selection. The command sets `nextCursor` when more entities remain. Entities that change
  between calls can move between pages.
- The command lists at most 5,000 entities, relationships, and signal definitions. The command sets `truncated` to true
  when the model has more resources than the command lists.
- The command runs at most 8 Azure requests concurrently.
- History, signal history, and annotations contain the first API page. The API page contains `nextMarker` when more results exist.
- If a read fails for one entity, its error appears in `errors`. Authentication and authorization failures stop the
  command.
- The command uses read-only POST operations for history, signal history, and annotations.

## Build a model

`azmcp monitor healthmodels build` creates, updates, and deletes resources in one health model from a CloudHealth manifest.
The manifest contains CloudHealth API objects. The command calls only the CloudHealth API.

```bash
azmcp monitor healthmodels build --subscription <subscription> --resource-group <resource-group> \
    --health-model <health-model-name> --manifest '<manifest-json>'
```

### Manifest

Every section is optional. Resource bodies have the shape that `inspect` returns.

| Section | Holds |
| --- | --- |
| `model` | `{location, tags, identity}` of the model itself |
| `authenticationSettings`, `signalDefinitions`, `entities`, `relationships`, `discoveryRules` | `[{name, properties}]` |
| `delete` | Use `{<section>: [names]}` for any child resource section. The command does not delete the model. |

- The build command merges each named resource with the live resource. It creates the resource when no live resource exists.
  The build merges each property. A `null` value removes a property. An array replaces the live array. To remove a
  signal, omit it from the entity's complete `signals` array.
- When you delete an entity, the CloudHealth API deletes its relationships. The build reports `Unchanged` when the resource
  to delete is absent. A delete fails when the model does not exist. The model check prevents a misspelled model name from
  producing a successful delete result.
- The command rejects each unsupported field by name before it starts a write. The build removes fields that only the
  service sets, such as `id`, `systemData`, `provisioningState`, and `healthState`. You can send a resource from
  `inspect` without removing these fields first.
- The build does not repeat the API validation rules. The CloudHealth API validates names, lengths, values, and
  references. When the API rejects a resource, the resource error contains the API message. See the complete rules in the
  [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
- A manifest can contain at most 1,000,000 characters and 1,000 named resources.
- The build runs at most 8 Azure requests concurrently.

### Create a model

```json
{
  "model": { "location": "swedencentral", "identity": { "type": "SystemAssigned" } },
  "authenticationSettings": [ { "name": "auth-system", "properties": { "authenticationKind": "ManagedIdentity", "managedIdentityName": "SystemAssigned" } } ],
  "entities": [ { "name": "shop", "properties": { "displayName": "Shop" } }, { "name": "api", "properties": { "displayName": "API" } } ],
  "relationships": [ { "name": "shop-api", "properties": { "parentEntityName": "shop", "childEntityName": "api" } } ]
}
```

The root entity name matches the health model name.

### Change one property

```json
{ "entities": [ { "name": "api", "properties": { "displayName": "Checkout API" } } ] }
```

The command changes only the named property. To change a signal, send the entity's complete `signals` array with the change.

### Delete

```json
{ "delete": { "entities": ["worker"], "relationships": ["shop-old"] } }
```

### Order and result

- The build writes resource kinds in this order: model, authentication settings, signal definitions, entities, discovery
  rules, and relationships. It writes resources of the same kind in parallel. If a resource kind fails, the build does not
  start the next kind.
- The build runs deletes in reverse order. It runs deletes only after every write succeeds. A failed delete stops the
  remaining deletes. This prevents a delete after a failed write.
- The result contains `succeeded` and `errors` lists. `succeeded` contains `{kind, name, action}`. `action` is `Created`,
  `Updated`, `Deleted`, or `Unchanged`. The build reports `Unchanged` when the live resource matches the manifest. It also
  reports `Unchanged` when the resource to delete is absent. It does not write or delete the resource in either case.
- `errors` contains `{kind, name, message}`. The message is the CloudHealth API message when the API rejects a resource.
  If the build does not try a resource, the message identifies the dependency that blocked it. Run the same manifest
  again to finish the remaining work.

| Status | Meaning |
| --- | --- |
| 200 | The `succeeded` list contains every resource. |
| 207 | The build changes at least one resource, and `errors` is not empty. |
| 400 | The build changes no resource, and `errors` is not empty. |
