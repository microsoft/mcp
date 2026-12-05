<!-- cspell:ignore netstandard -->
# JSON context analyzers

Production projects under `tools` and `servers` receive `Microsoft.Mcp.Analyzers`
as a compiler analyzer, not a runtime dependency. Test, performance, core, and
engineering projects are excluded. The analyzer targets `netstandard2.0`.

## Rules

All rules default to **Warning**; the repository's `TreatWarningsAsErrors` makes
new, unsuppressed violations build failures.

| ID | Requirement |
| --- | --- |
| MCPJSON001 | Declare `JsonSourceGenerationOptions` with `CamelCase` naming and `WhenWritingNull` omission. |
| MCPJSON002 | Use at most one distinct `JsonSerializerContext` subclass per assembly. An assembly without a context is allowed. |
| MCPJSON003 | Match the hand-authored context filename to its class name. |
| MCPJSON004 | Sort `JsonSerializable` registrations by ordinal resolved type name. |
| MCPJSON005 | Remove a `JsonPropertyName` that repeats the property's camel-case name. |
| MCPJSON006 | Remove `JsonIgnore(Condition = Never)` on provably non-nullable properties when it does not override other ignore settings. |
| MCPJSON007 | Remove property-level `JsonIgnore(Condition = WhenWritingNull)` that repeats every applicable context's default. |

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
properties, ignored properties, indexers, static properties, extension data, and
custom-converter-controlled contracts are excluded. Distinct constructed generic
models are traversed separately. Infinitely expanding recursive generic graphs
conservatively disable property rules for the assembly because complete ownership
cannot be established.
Non-empty context converter lists conservatively disable property rules for the
affected graph; converter behavior is not inferred. Dictionary values, not keys,
are followed as serialized property graphs.
Unknown reference nullability, dynamic properties, and `MaybeNull` references
are not treated as non-nullable.

The analyzer does **not** require registrations to contain only top-level result
types. It cannot prove runtime serializer-option mutations, dynamically discovered
polymorphic types, converter behavior, or contracts owned by referenced assemblies.
It checks source-generation declarations, not every runtime serialization call.
Non-nullable reference annotations describe the intended contract, not a guarantee
that a reference can never be null at runtime.

## Existing-violation baseline

`baselines/<project-name>.cs` contains assembly-level `SuppressMessage` entries
for existing diagnostic IDs and exact context/property symbols. Build integration
includes only the corresponding project's file. These files deliberately leave
existing MCPJSON001, MCPJSON002, and MCPJSON006 exceptions in place while
independent migrations are underway. Existing MCPJSON003, MCPJSON004, MCPJSON005,
and MCPJSON007 issues are fixed rather than suppressed.

Remove the corresponding entries as each migration resolves violations. Baselines
are **per-symbol/per-rule**, not source fingerprints: another violation of the same
rule on an already-suppressed symbol remains suppressed until its entry is removed.
For positional record properties, suppression targets the containing record type:
Roslyn associates the attribute's source location with the constructor parameter,
so a synthesized-property target does not suppress the compiler diagnostic.
New symbols and other diagnostic IDs remain enforced. Do not regenerate baselines
merely to accept new violations.

To inspect a project's current violations without its baseline:

```powershell
dotnet build tools\Azure.Mcp.Tools.Storage\src -m:2 -p:UseJsonContextBaseline=false
```

For intentional API/request-contract differences (for example an auxiliary
request context), use a justified `SuppressMessage` attribute, a local
`#pragma warning disable MCPJSON001` / `restore`, or a narrowly scoped
`.editorconfig` severity override. Context-count exceptions may need suppression
on each context reported by MCPJSON002. Never change an external API's JSON shape
solely to satisfy a convention.

## Inventory

The inventory executable loads the root solution's production projects through
`MSBuildWorkspace` and runs the same semantic analyzer, excluding baselines.
Restore first. It writes per-context counts, totals by rule, and workspace failures.
Model diagnostics shared by contexts appear in each context's row but count once
in the total.

```powershell
dotnet restore Microsoft.Mcp.slnx -m:2
dotnet build eng\analyzers\Microsoft.Mcp.Analyzers\inventory -m:2
dotnet run --no-build --project eng\analyzers\Microsoft.Mcp.Analyzers\inventory -- `
    "$PWD" "$env:TEMP\json-context-inventory.md"
```

Only an intentional initial baseline refresh should add `--write-baseline`;
this only records MCPJSON001, MCPJSON002, and MCPJSON006.
`--fix` instead applies semantic source fixes for MCPJSON003, MCPJSON004,
MCPJSON005, and MCPJSON007, preserving surrounding formatting and UTF-8 BOMs.
It refuses to sort registrations split across files; fix those manually.
Review the report and generated entries together; a nonzero inventory exit code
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
suppression and source-fix behavior. IDE code-fix providers are not included.
