# Azure Monitor Health Models

The toolset has four health model commands:

- `healthmodels list` and `healthmodels get` read the health model as an Azure resource. They return its name, resource
  group, location, provisioning state, and health state.
- `healthmodels inspect` reads the contents of the health model: entities, signals, the dependency graph, and history.
- `healthmodels build` creates, updates, and deletes the resources of a health model from a CloudHealth manifest. The
  manifest uses the object shapes that `inspect` returns.

## Inspect a model

`inspect` returns CloudHealth API objects without changes. It uses API version 2026-11-01. The fields are the same as in
the [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
Each selected entity becomes one item:

| Item field | Content |
|---|---|
| `entity` | The entity resource |
| `history` | The `getHistory` response, with `--include History` |
| `signalHistory` | One `getSignalHistory` response for each signal, with `--include SignalHistory` |
| `annotations` | The `getDataAnnotations` response, with `--include Annotations` |
| `path` | The entity names from the start of the walk to this entity. The tool adds this field. |
| `errors` | The reads that failed for this entity. The tool adds this field. |

With `--include Signals`, the result also contains `signalDefinitions`. It contains the definitions that the returned
signals use.

To list each entity that is not healthy, with its signal groups, run this command:

```bash
azmcp monitor healthmodels inspect --subscription <subscription> --resource-group <resource-group> \
  --health-model shop --where-health NotHealthy --include Signals
```

To find the cause of a degraded state, use `--walk Causes`. The walk starts at the root entity. The root entity has the
same name as the health model. The walk follows a Degraded or Unhealthy child that is not suppressed. For a `BestOf`
rollup, the walk follows the child only when no sibling is healthier. The walk follows an Unknown child only when the
rollup uses Unknown states: an Unknown parent, or a `MinHealthy` or `MaxNotHealthy` rollup with `ignoreUnknown: false`.

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals
```

To list the entities that depend on a target entity, run the first command. To get the history of the target entity
from a date, run the second command:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --entity db --walk Dependents
azmcp monitor healthmodels inspect ... --health-model shop --entity db --include History --start-at 2026-10-25T00:00:00Z
```

To read the health model as it was at a specified time, run this command. It returns the entities, relationships, and
history windows at that time:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals --timestamp 2026-10-30T12:00:00Z
```

## Fields

The entity payload contains these fields: name, display name, health state, impact, health objective, discovery rule,
provisioning state, tags, signal aggregation groups, and dependency rollup (`properties.signalGroups.dependencies`).
`--include Signals` adds the signal groups.

## Options

| Option | Values |
|---|---|
| `--entity` | The entity to read, or the entity where a walk starts. By default, a walk starts at the root entity. |
| `--where-health` | `Healthy`, `Degraded`, `Unhealthy`, `Unknown`, `NotHealthy` (one of the last three) |
| `--walk` | `Causes` (down through the children that cause each state), `Dependencies` (all entities below), `Dependents` (all entities above) |
| `--include` | `Signals`, `History`, `SignalHistory` (needs `--entity`), `Annotations` |
| `--start-at`, `--end-at` | The API `startAt` and `endAt` values for history, signal history, and annotations. If you give only an end value, the command sets the start to one day before the end. |
| `--timestamp` | The API `timestamp` value. The command reads entities and relationships as they were at this time. |
| `--top`, `--cursor` | The page size (default 50, maximum 500), and the `nextCursor` value of the result for the next page |

## Results and limits

- `total` counts all entities that match the selection. When more entities remain, the command sets `nextCursor`. An
  entity that changes between calls can move to a different page.
- The command lists a maximum of 5,000 entities, relationships, and signal definitions. When the health model has more
  resources, the command sets `truncated` to true.
- The command sends a maximum of 8 Azure requests at the same time.
- History, signal history, and annotations contain the first API page. When more results exist, the API page contains
  `nextMarker`.
- When a read fails for one entity, its error is in `errors`. An authentication or authorization failure stops the
  command.
- The command uses read-only POST operations to get history, signal history, and annotations.

## Build a model

`azmcp monitor healthmodels build` creates, updates, and deletes the resources of one health model from a CloudHealth
manifest. The manifest contains CloudHealth API objects. The command calls only the CloudHealth API.

```bash
azmcp monitor healthmodels build --subscription <subscription> --resource-group <resource-group> \
    --health-model <health-model-name> --manifest '<manifest-json>' [--location <location>]
```

### Create a health model

To create the health model, set `--location`. The command creates the health model with a system-assigned identity.
Then it writes the manifest resources into the new health model.

- Without `--location`, the health model must exist. A misspelled name cannot create a health model.
- When the health model exists, `--location` must be its region. The command does not change or delete an existing
  health model, its tags, or its identity.
- When the command creates the health model, the manifest cannot contain `delete`. A new health model has no resources
  to delete.

### Manifest

Every section is optional. Each resource has the shape that `inspect` returns.

| Section | Content |
| --- | --- |
| `authenticationSettings`, `signalDefinitions`, `entities`, `relationships`, `discoveryRules` | `[{name, properties}]` |
| `delete` | `{<section>: [names]}` for each section above |

- The command merges each named resource with the live resource. When no live resource exists, the command creates the
  resource.
- The command merges each property. A `null` value removes a property. An absent property does not change. An array
  replaces the live array. To remove a signal, send the complete `signals` array of the entity without that signal.
- The command ignores the fields that only the service sets, for example `id`, `systemData`, `provisioningState`, and
  `healthState`. You can use `inspect` output without changes.
- The CloudHealth API validates names, lengths, values, and references. When the API rejects a resource, the error of
  the resource contains the API message. For the complete rules, see the
  [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
- A manifest can contain a maximum of 1,000,000 characters and 1,000 named resources.
- The command sends a maximum of 8 Azure requests at the same time.

### Checks before the first write

The command uses the CloudHealth SDK model of each resource as the schema. The command has no property list of its
own. Before the first write, the command stops when it finds one of these mistakes:

- A property name that the API does not have, also with a `null` value. Property names are case-sensitive. For example,
  `DisplayName` is incorrect, and `displayName` is correct.
- A property in an incorrect location, for example `tags` at the root of an entity. Entity tags are in
  `properties.tags`.
- A required property without a value, for example `childEntityName` of a new relationship. For an update, the live
  resource supplies the required properties, so the manifest can contain only the changes.
- A value with an incorrect JSON type, for example a number for `displayName`.

The error message identifies the resource and the property path, for example
`entities/web: CloudHealth API 2026-11-01 does not support 'properties.DisplayName'`.

### Change one property

```json
{ "entities": [ { "name": "api", "properties": { "displayName": "Checkout API" } } ] }
```

The command changes only the named property. To change a signal, send the complete `signals` array of the entity with
the change.

### Create resources

```json
{
  "authenticationSettings": [ { "name": "auth-system", "properties": { "authenticationKind": "ManagedIdentity", "managedIdentityName": "SystemAssigned" } } ],
  "entities": [ { "name": "shop", "properties": { "displayName": "Shop" } }, { "name": "api", "properties": { "displayName": "API" } } ],
  "relationships": [ { "name": "shop-api", "properties": { "parentEntityName": "shop", "childEntityName": "api" } } ]
}
```

The root entity has the same name as the health model. The authentication setting uses the system-assigned identity of
the health model.

### Delete

```json
{ "delete": { "entities": ["worker"], "relationships": ["shop-old"] } }
```

When the command deletes an entity, the CloudHealth API also deletes the relationships of the entity. When the resource
to delete does not exist, the result shows `Unchanged`.

### Order and result

- The command writes the resource types in this order: health model, authentication settings, signal definitions,
  entities, discovery rules, and relationships. It writes the resources of one type in parallel. When a write fails, the
  command does not start the next type.
- The command deletes in the opposite order, and only after all writes are successful. When a delete fails, the command
  does not start the next type.
- The result contains the lists `succeeded` and `errors`. Each item in `succeeded` contains `{kind, name, action}`. The
  `action` is `Created`, `Updated`, `Deleted`, or `Unchanged`.
- `Unchanged` means that the live resource is the same as the manifest, or that the resource to delete does not exist.
  The command does not write or delete the resource.
- Each item in `errors` contains `{kind, name, message}`. The message is the CloudHealth API message. When the command
  does not try a resource, the message identifies the stage that failed.
- An authorization failure of one write is an error of that resource. The result still shows each resource that the
  command changed. To finish the work, correct the cause, then run the same command again.

| Status | Meaning |
| --- | --- |
| 200 | The `succeeded` list contains all resources. |
| 207 | The command changes at least one resource, and `errors` is not empty. |
| 400 | The manifest has a mistake, or the command changes no resource and `errors` is not empty. |
