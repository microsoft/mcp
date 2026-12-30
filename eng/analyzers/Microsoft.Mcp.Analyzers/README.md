<!-- cspell:ignore netstandard -->
# JSON context analyzers

Projects with the `EnableJsonContextAnalyzers` MSBuild property set to `true`
receive `Microsoft.Mcp.Analyzers` as a compiler analyzer, not a runtime
dependency, with all seven rules enabled as warnings. Production `src` projects
under `core`, `tools`, and `servers` default to `true`; test, perf, stress, and
all other projects default to `false`. The analyzer targets `netstandard2.0`.

## Rules

All rules are **disabled by default** in the analyzer. `EnableJsonContextAnalyzers`
imports `JsonContextRules.globalconfig`, which enables all seven rules. Once a
rule is enabled as a warning, the
repository's `TreatWarningsAsErrors` makes unsuppressed violations build
failures. Each diagnostic includes a rule-specific description and a help link
to this guide.

| ID | Requirement |
| --- | --- |
| MSMCPJSON001 | Declare `JsonSourceGenerationOptions` with `CamelCase` naming and `WhenWritingNull` omission. |
| MSMCPJSON002 | Use at most one distinct `JsonSerializerContext` subclass per assembly. An assembly without a context is allowed. |
| MSMCPJSON003 | Match the hand-authored context filename to its class name. |
| MSMCPJSON004 | Sort `JsonSerializable` registrations by ordinal resolved type name. |
| MSMCPJSON005 | Remove a `JsonPropertyName` that repeats the property's camel-case name, except on names containing consecutive uppercase characters. |
| MSMCPJSON006 | Remove `JsonIgnore(Condition = Never)` on non-nullable value properties when it does not override other ignore settings. |
| MSMCPJSON007 | Remove property-level `JsonIgnore(Condition = WhenWritingNull)` that repeats every applicable context's default. |

## Default enablement

`Directory.Build.targets` enables the rules for every production `src` project
under `core`, `tools`, and `servers`; no project file setting is needed. To opt
a project out, set the property to `false` in its project file:

```xml
<PropertyGroup>
  <EnableJsonContextAnalyzers>false</EnableJsonContextAnalyzers>
</PropertyGroup>
```

Projects with the property set to `false`, and projects outside the default
scope that leave it unset, load no analyzer and report no `MSMCPJSON`
diagnostics.

`JsonContextRules.globalconfig` is a global analyzer config, so a nearer
`.editorconfig` can still override an individual rule's severity when an area
needs a temporary exception. Prefer fixing violations or using the inline
suppressions described below.

## Analysis boundaries

Sorting uses names including containing types and generic arguments, without
namespaces or nullable-reference annotations; built-in types use C# keywords.
Aliases and namespace qualification do not affect order. Duplicate registrations
are permitted. Partial declarations count as one context; split attribute lists
are ordered by filename and source position. Generated declarations are excluded.

The analyzer follows source-defined property graphs in the owning assembly,
including nested/inherited models, arrays, generic collections, nullable wrappers,
explicit `JsonDerivedType` registrations, and models reachable through included
fields. Field attributes themselves are not diagnosed. Shared properties are reported once,
with all applicable contexts considered. Cycles are handled. Hidden base
properties with ambiguous hiding and their reachable graphs, ignored properties,
indexers, static properties, extension data, and custom-converter-controlled
contracts are excluded. Inherited interface properties and distinct constructed
generic models are traversed.
Repeated generic definitions are followed when their construction gets strictly
smaller; potentially expanding graphs conservatively disable property rules for
the assembly because complete ownership cannot be established.
Non-empty context converter lists conservatively disable property rules for the
affected graph; converter behavior is not inferred. Dictionary values, not keys,
are followed as serialized property graphs.
MSMCPJSON006 does not diagnose reference types, dynamic properties, nullable
value types, or type parameters. MSMCPJSON005 preserves explicit names on
properties such as `URLValue`, `ETag`, and `MaskedITN`, where acronym casing can
be ambiguous.

The analyzer does **not** require registrations to contain only top-level result
types. It cannot prove runtime serializer-option mutations, dynamically discovered
polymorphic types, converter behavior, or contracts owned by referenced assemblies.
It checks source-generation declarations, not every runtime serialization call.
Non-nullable reference annotations describe the intended contract, not a guarantee
that a reference can never be null at runtime.

## Existing-violation suppressions

Intentional exceptions use scoped `#pragma warning disable` and
`#pragma warning restore` directives at the affected declaration. Other
violations may appear in the inventory even when the rules are disabled for
their tool or server area.

Keep each pragma scoped to the affected declaration and rule, and remove both
directives when a migration resolves the violation. This leaves diagnostics
elsewhere and other rules enabled. For intentional API/request-contract differences
(for example an auxiliary request context), document the reason next to the pragma.
Context-count exceptions may need suppression on each context reported by MSMCPJSON002.
Never change an external API's JSON shape solely to satisfy a convention.

## Inventory

The inventory executable loads the root solution's core, tool, and server
production projects through `MSBuildWorkspace` and explicitly enables all seven
rules for an adoption audit, including diagnostics suppressed by pragmas.
Projects that opt out with `EnableJsonContextAnalyzers=false` are still audited.
Restore first. It writes per-context
counts, active and suppressed totals, totals by rule, and workspace failures.
An active inventory diagnostic fails the build of any project with the rules
enabled, which is the default for production projects.
Model diagnostics shared by contexts appear in each context's row but count once
in the total.

```powershell
dotnet restore Microsoft.Mcp.slnx -m:2
dotnet build eng\analyzers\Microsoft.Mcp.Analyzers\inventory -m:2
dotnet run --no-build --project eng\analyzers\Microsoft.Mcp.Analyzers\inventory -- `
    "$PWD" "$env:TEMP\json-context-inventory.md"
```

`--fix` applies semantic source fixes for unsuppressed MSMCPJSON003, MSMCPJSON004,
MSMCPJSON005, and MSMCPJSON007 diagnostics, preserving surrounding formatting and UTF-8 BOMs.
It refuses to sort registrations split across files or with comments or directives
attached to their attribute lists, and refuses to remove attributes with embedded
comments or directives; fix those manually.
Review the report and source changes together; a nonzero inventory exit code
means workspace failures make the report incomplete. The inventory does not
replace compiler builds or run source generators.

## Tests

```powershell
dotnet build eng\analyzers\Microsoft.Mcp.Analyzers\tests -m:2
Push-Location eng\analyzers\Microsoft.Mcp.Analyzers\tests
dotnet test --no-build -- --filter-class '*JsonContextAnalyzerTests'
Pop-Location
```

Tests use real Roslyn compilations and platform JSON attributes, including
disabled defaults, individual rule opt-in, suppression, and source-fix behavior.
Behavior and source-fix tests explicitly enable the rules they exercise.
IDE code-fix providers are not included.
