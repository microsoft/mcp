# Azure Monitor Health Models

Three commands read health models. `healthmodels list` and `healthmodels get` work on the model as an Azure resource:
its name, resource group, location, provisioning state, and overall health. `healthmodels inspect` reads what is
inside one model: its entities, their signals, the dependency graph, and history. `healthmodels build` creates and
changes what is inside one model, from the same objects `inspect` returns.

## Inspect a model

`inspect` returns CloudHealth API objects as the API returns them (api-version 2026-11-01), passed through unchanged,
so their fields match the [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
Each selected entity is one item:

| Item field | What it holds |
|---|---|
| `entity` | The entity resource |
| `history` | The `getHistory` response, with `--include History` |
| `signalHistory` | One `getSignalHistory` response per signal, with `--include SignalHistory` |
| `annotations` | The `getDataAnnotations` response, with `--include Annotations` |
| `path` | The entity names from a walk's start; the tool's own field |
| `errors` | Reads for this entity that failed; the tool's own field |

`signalDefinitions` next to the items holds the signal definitions the returned signals name, with `--include Signals`.

Every entity that is not healthy, with its signal groups:

```bash
azmcp monitor healthmodels inspect --subscription <subscription> --resource-group <resource-group> \
  --health-model shop --where-health NotHealthy --include Signals
```

Why the model is degraded: walk down from the root entity (named like the model) through the children that drive each
state: Degraded or Unhealthy and not suppressed (under a `BestOf` rollup, only when no sibling is healthier), and
Unknown only where the rollup counts Unknown children (an Unknown parent, or a `MinHealthy` or `MaxNotHealthy` rollup
with `ignoreUnknown: false`):

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals
```

What depends on an entity, and its health history since a date:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --entity db --walk Dependents
azmcp monitor healthmodels inspect ... --health-model shop --entity db --include History --start-at 2026-10-25T00:00:00Z
```

The model as it was at an instant: entities and relationships at that timestamp, and history windows that end there:

```bash
azmcp monitor healthmodels inspect ... --health-model shop --walk Causes --include Signals --timestamp 2026-10-30T12:00:00Z
```

## Fields

An entity keeps its name, display name, health state, impact, health objective, discovery rule,
provisioning state, tags, signal aggregation groups and dependency rollup (`properties.signalGroups.dependencies`);
`--include Signals` adds its signal groups.

## Options

| Option | Values |
|---|---|
| `--entity` | The entity to read or to start a walk from; a walk defaults to the root entity |
| `--where-health` | `Healthy`, `Degraded`, `Unhealthy`, `Unknown`, `NotHealthy` (any of the last three) |
| `--walk` | `Causes` (down through the children that drive each state), `Dependencies` (everything below), `Dependents` (everything above) |
| `--include` | `Signals`, `History`, `SignalHistory` (needs `--entity`), `Annotations` |
| `--start-at`, `--end-at` | The API's `startAt` and `endAt` for history, signal history and annotations; a given end starts a day earlier |
| `--timestamp` | The API's `timestamp`: read entities and relationships as they were at this instant |
| `--top`, `--cursor` | Page size (default 50, at most 500) and the result's `nextCursor` for the next page |

## Results and limits

- `total` is how many entities the selection matched; `nextCursor` is set while more remain. Entities that change
  between calls can move between pages.
- Up to 5,000 entities, relationships and signal definitions are listed; `truncated` says when a model has more. Up to 8 Azure requests
  run at a time.
- History, signal history and annotations are the API's first page; their `nextMarker` says when more exist.
- A failed read for one entity is named in its `errors`; authentication and authorization failures fail the command.
- History, signal history and annotations use read-only POST operations underneath.

## Build a model

`azmcp monitor healthmodels build` creates, changes and deletes the objects of one health model from a manifest of
CloudHealth API objects. It calls nothing but the CloudHealth API.

```bash
azmcp monitor healthmodels build --subscription <subscription> --resource-group <resource-group> \
    --health-model <health-model-name> --manifest '<manifest-json>' [--mode Apply] [--expected-plan <planId>]
```

### Manifest

Every section is optional. Objects have the shape `inspect` returns.

| Section | Holds |
| --- | --- |
| `healthModel` | `{location, tags, identity}` of the model itself |
| `authenticationSettings`, `signalDefinitions`, `entities`, `relationships`, `discoveryRules` | `[{name, properties}]` |
| `patches` | `[{kind, names, set, remove}]`: edits the objects of `kind` with exactly these `names` |
| `delete` | `{<section>: [names]}`, or `{healthModel: true}` for the model and everything in it |

- An object merges into the live one with the same name and is created when there is none. Objects merge by property, `null`
  removes a property, and an array whose objects all have a `name`, such as signals, merges by name.
- In a patch, `set` is `{"/json/pointer": value}` and `remove` is `["/json/pointer"]`. A pointer starts at the object, so
  most start with `/properties`. A segment that meets an array is the name of an element, or its position.
- Deleting an entity deletes the relationships that join it. Deleting what is already gone changes nothing, except in a model
  that does not exist: that is an error for any of its objects, so a mistyped model is not taken for a finished delete.
- An entity without `properties.canvasPosition` gets a position from its depth in the relationships. The layout never moves
  an entity that has a position.
- A field the API cannot store is refused by name. Fields only the service sets, such as `id`, `systemData`,
  `provisioningState` and `healthState`, are dropped, so an object read with `inspect` can be sent back as it is.
- Objects go to the API as written. What it accepts (name patterns, lengths, allowed values, what may refer to what) is
  defined in the [CloudHealth REST API](https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/2026-11-01/cloudhealth.json).
  The build does not repeat those rules: when the API refuses an object, its own error comes back on that item.
- Limits: 1,000,000 characters, 1,000 named objects, 10,000 edits (the names of a patch times its pointers) and 64 segments
  in a pointer, per manifest.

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
{ "entities": [ { "name": "api", "properties": { "signalGroups": { "azureResource": { "signals": [ { "name": "cpu", "evaluationRules": { "unhealthyRule": { "threshold": 90 } } } ] } } } } ] }
```

### Change many objects

```json
{ "patches": [ { "kind": "entities", "names": ["api", "web", "worker"],
    "set": { "/properties/signalGroups/azureResource/signals/cpu/evaluationRules/unhealthyRule/threshold": 90 } } ] }
```

### Delete

```json
{ "delete": { "entities": ["worker"], "relationships": ["shop-old"] } }
{ "patches": [ { "kind": "entities", "names": ["api"], "remove": ["/properties/signalGroups/azureResource/signals/cpu"] } ] }
```

### Preview, then apply

- Without `--mode Apply` a build is a preview. It writes nothing and returns the changes and a `planId`.
- The `planId` stands for the changes and the live values they replace. `--expected-plan <planId>` applies exactly that plan.
  When the health model or the manifest changed since the preview, the apply writes nothing and returns the plan as it is now.
  The `planId` of a model delete also stands for every object in the model, so one added or changed since the preview stops the apply.
- A plan whose changes are all low risk can be applied without a `planId`. High risk is a delete of anything but a
  relationship, and an update that removes a signal, a signal group, or a value inside one. Those items carry `risk: High`.
- An apply writes creates and updates first, the referenced before the referencing, then deletes. Independent objects are
  written side by side. A failed object skips only the objects that depend on it, and every delete: nothing is deleted
  after a write that did not succeed. Applying the same manifest again finishes the rest.

| `outcome` | Status | Wrote |
| --- | --- | --- |
| `Previewed`, `Applied` | 200 | nothing, everything |
| `PartiallyApplied` | 207 | everything but the items marked `Failed` and `Skipped` |
| `Failed` | 400 | nothing: the API refused every change that was tried |
| `Blocked` | 403 | nothing: the server's policy does not allow an item |
| `PlanRequired`, `PlanChanged` | 409 | nothing: apply again with the `planId` returned |

### Output

The counts by action and section are always returned. `--output` chooses what is listed besides.

| `--output` | Lists |
| --- | --- |
| `Compact` | every change, with the live and new value at each path. Default unless something was written |
| `ErrorsOnly` | what was blocked, failed or skipped. Default after an apply |
| `Summary` | nothing |
| `Full` | every object, unchanged ones too, with its CloudHealth API object |

Objects with the same outcome share one item, so one change to 27 entities is one item with 27 names.

### What the server allows

The server's owner sets `AZURE_MCP_HEALTHMODELS_BUILD_ALLOW` in the server's environment. No request can widen it.

| Value | Allows |
| --- | --- |
| unset | every operation on every section |
| `Create,Update` | no deletes |
| `Create,Update,Delete:relationships` | deletes of relationships only |

An entry is `Create`, `Update` or `Delete`, alone for every section or as `<operation>:<section>` for one. Deleting the model
needs `Delete` on every section, and deleting a discovery rule needs `Delete` on `entities` and `relationships` too, since it takes
what it discovered with it. A value with an entry that cannot be read allows nothing.
