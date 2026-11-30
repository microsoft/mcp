# Azure Monitor Health Models

Four commands work with health models. `healthmodels list` and `healthmodels get` read the model as an Azure resource.
They return properties such as its name, resource group, location, provisioning state, and overall health.
`healthmodels inspect` reads the model's contents, including its entities, signals, dependency graph, and history.
`healthmodels build` creates, updates, and deletes CloudHealth resources from a manifest. The manifest uses the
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

To list every entity that is not healthy and include its signal groups:

```bash
azmcp monitor healthmodels inspect --subscription <subscription> --resource-group <resource-group> \
  --health-model shop --where-health NotHealthy --include Signals
```

To find why the model is degraded, use `--walk Causes`. The walk starts at the root entity, which has the same name as
the model. It follows the children that drive the current state. It follows Degraded or Unhealthy children when they
are not suppressed. For a `BestOf` rollup, it follows them only when no sibling is healthier. It follows Unknown
children only when the rollup counts them. That includes an Unknown parent, or a `MinHealthy` or `MaxNotHealthy` rollup
with `ignoreUnknown: false`:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals
```

To find what depends on an entity and read its health history since a date:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --entity db --walk Dependents
azmcp monitor healthmodels inspect ... --health-model shop --entity db --include History --start-at 2026-10-25T00:00:00Z
```

To read the model as it existed at an instant, including its entities, relationships, and history windows that end at
that time:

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
| `--entity` | Select the entity to read or the entity that starts a walk. Without this option, a walk starts at the root entity. |
| `--where-health` | `Healthy`, `Degraded`, `Unhealthy`, `Unknown`, `NotHealthy` (any of the last three) |
| `--walk` | `Causes` (down through the children that drive each state), `Dependencies` (everything below), `Dependents` (everything above) |
| `--include` | `Signals`, `History`, `SignalHistory` (needs `--entity`), `Annotations` |
| `--start-at`, `--end-at` | Set the API's `startAt` and `endAt` values for history, signal history, and annotations. When only an end is provided, the start is one day earlier. |
| `--timestamp` | Set the API's `timestamp`. Read entities and relationships as they existed at this instant. |
| `--top`, `--cursor` | Page size (default 50, at most 500) and the result's `nextCursor` for the next page |

## Results and limits

- `total` counts all entities that match the selection. `nextCursor` is set while more remain. Entities that change
  between calls can move between pages.
- Up to 5,000 entities, relationships and signal definitions are listed. `truncated` is true when a model has more.
- The command runs at most 8 Azure requests concurrently.
- History, signal history and annotations are the API's first page. Their `nextMarker` is set when more results exist.
- If a read fails for one entity, its error appears in `errors`. Authentication and authorization failures stop the
  command.
- The command uses read-only POST operations for history, signal history and annotations.

## Build a model

`azmcp monitor healthmodels build` creates, updates, and deletes the resources of one health model from a JSON manifest.
The manifest contains CloudHealth API objects. The command calls only the CloudHealth API.

```bash
azmcp monitor healthmodels build --subscription <subscription> --resource-group <resource-group> \
    --health-model <health-model-name> --manifest '<manifest-json>'
```

### Manifest

Every section is optional. Resource bodies have the shape that `inspect` returns.

| Section | Holds |
| --- | --- |
| `healthModel` | `{location, tags, identity}` of the model itself |
| `authenticationSettings`, `signalDefinitions`, `entities`, `relationships`, `discoveryRules` | `[{name, properties}]` |
| `delete` | `{<section>: [names]}` for any of the five sections above. The model itself is not deleted. |

- Each resource merges into the live resource with the same name. The build creates it when no live resource exists.
  Properties merge individually. A `null` value removes a property. An array replaces the live array, so remove a signal
  by sending the entity's `signals` array without that signal.
- Deleting an entity also deletes the relationships that join it. The CloudHealth API performs this cascade. Deleting a
  resource that is already gone does nothing. A delete fails when the model itself does not exist. This prevents a
  mistyped model name from appearing to be a completed delete.
- A field that the API cannot store is rejected by name before any write starts. The build drops fields that only the
  service sets, such as `id`, `systemData`, `provisioningState`, and `healthState`. A resource from `inspect` can
  therefore be sent back without removing those fields first.
- The build does not repeat the API's validation rules. The CloudHealth API decides whether names, lengths, values, and
  references are valid. When the API rejects a resource, the resource's error contains the API's message. The complete
  rules are in the [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
- A manifest can contain at most 1,000,000 characters and 1,000 named resources.
- The build runs at most 8 Azure requests concurrently.

### Create a model

```json
{
  "healthModel": { "location": "swedencentral", "identity": { "type": "SystemAssigned" } },
  "authenticationSettings": [ { "name": "auth-system", "properties": { "authenticationKind": "ManagedIdentity", "managedIdentityName": "SystemAssigned" } } ],
  "entities": [ { "name": "shop", "properties": { "displayName": "Shop" } }, { "name": "api", "properties": { "displayName": "API" } } ],
  "relationships": [ { "name": "shop-api", "properties": { "parentEntityName": "shop", "childEntityName": "api" } } ]
}
```

The root entity is named like the health model.

### Change one property

```json
{ "entities": [ { "name": "api", "properties": { "displayName": "Checkout API" } } ] }
```

Only the named property changes. To change a signal, send the entity's complete `signals` array with the change made.

### Delete

```json
{ "delete": { "entities": ["worker"], "relationships": ["shop-old"] } }
```

### Order and result

- The build writes kinds in this order: model, authentication settings, signal definitions, entities, discovery rules,
  and relationships. It writes resources of the same kind in parallel. If any resource of a kind fails, the build stops
  before the next kind.
- Deletes run in reverse order and only when every write succeeds. A failed delete stops the remaining deletes. This
  prevents a delete from running after a failed write.
- The result contains `succeeded` and `errors` lists. `succeeded` contains `{kind, name, action}`. `action` is `Created`,
  `Updated`, `Deleted`, or `Unchanged`. `Unchanged` means that the live resource already matches the manifest or that a
  resource selected for deletion is already gone. No write occurs in either case.
- `errors` contains `{kind, name, message}`. The message is the CloudHealth API's message when the API rejects a resource.
  If the build did not try a resource, the message names the dependency that blocked it. Running the same manifest again
  finishes the remaining work.

| Status | Meaning |
| --- | --- |
| 200 | Every resource is in `succeeded`. |
| 207 | At least one resource changed, and `errors` is not empty. |
| 400 | Nothing changed, and `errors` is not empty. |
