<!-- cspell:ignore netstandard -->
# JSON context analyzers

Production projects under `tools` and `servers` receive `Microsoft.Mcp.Analyzers`
as a compiler analyzer, not a runtime dependency. Test, performance, core, and
engineering projects are excluded. The analyzer targets `netstandard2.0`.

## Rules

All rules are **disabled by default**. Each tool area opts into individual rules
as it migrates; this foundation does not enable any area automatically. Once a
rule is enabled as a warning, the repository's `TreatWarningsAsErrors` makes
unsuppressed violations build failures. Each diagnostic includes a rule-specific
description and a help link to this guide.

| ID | Requirement |
| --- | --- |
| MSMCPJSON001 | Declare `JsonSourceGenerationOptions` with `CamelCase` naming and `WhenWritingNull` omission. |
| MSMCPJSON002 | Use at most one distinct `JsonSerializerContext` subclass per assembly. An assembly without a context is allowed. |
| MSMCPJSON003 | Match the hand-authored context filename to its class name. |
| MSMCPJSON004 | Sort `JsonSerializable` registrations by ordinal resolved type name. |
| MSMCPJSON005 | Remove a `JsonPropertyName` that repeats the property's camel-case name, except on names containing consecutive uppercase characters. |
| MSMCPJSON006 | Remove `JsonIgnore(Condition = Never)` on non-nullable value properties when it does not override other ignore settings. |
| MSMCPJSON007 | Remove property-level `JsonIgnore(Condition = WhenWritingNull)` that repeats every applicable context's default. |

## Incremental adoption

Add an `.editorconfig` in the tool area's root, for example
`tools\Azure.Mcp.Tools.Storage\.editorconfig`, and list only the rules that area is
ready to enforce:

```ini
[*.cs]
dotnet_diagnostic.MSMCPJSON003.severity = warning
dotnet_diagnostic.MSMCPJSON004.severity = warning
```

This example enables filename and registration-order checks only in that area.
All other rules and areas remain disabled. Add further rule IDs as their
migrations are completed; use `none` to turn a previously enabled rule off.
Do not set `root = true` in the area's file: it must inherit the repository's
other formatting and analyzer settings.

Scope property rules (MSMCPJSON005 through MSMCPJSON007) to both context and model
files, not just the `Commands` directory, because diagnostics are reported at the
property attribute. Use explicit `dotnet_diagnostic.<ID>.severity` entries for
opt-in rather than a category-wide setting.

`EnableJsonContextAnalyzers` controls whether the compiler loads the analyzer,
not whether its rules are enabled. Its existing production default remains
`true` so area-level EditorConfig opt-in needs no project changes. Setting the
MSBuild property to `false` removes the analyzer entirely, even when rules are
enabled in EditorConfig.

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
properties, ignored properties, indexers, static properties, extension data, and
custom-converter-controlled contracts are excluded. Distinct constructed generic
models are traversed separately. Infinitely expanding recursive generic graphs
conservatively disable property rules for the assembly because complete ownership
cannot be established.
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

Existing MSMCPJSON001 and MSMCPJSON002 exceptions use scoped
`#pragma warning disable` and `#pragma warning restore` directives at the
affected context. Existing MSMCPJSON003 through MSMCPJSON005 and MSMCPJSON007
issues are fixed rather than suppressed. A narrowly scoped MSMCPJSON006
suppression preserves a `Never` override needed by a context in another
assembly; such contexts are outside the analyzer's view.

Keep each pragma scoped to the affected declaration and rule, and remove both
directives when a migration resolves the violation. This leaves diagnostics
elsewhere and other rules enabled. For intentional API/request-contract differences
(for example an auxiliary request context), document the reason next to the pragma.
Context-count exceptions may need suppression on each context reported by MSMCPJSON002.
Never change an external API's JSON shape solely to satisfy a convention.

## Inventory

The inventory executable loads the root solution's production projects through
`MSBuildWorkspace` and explicitly enables all seven rules for an adoption audit,
including diagnostics suppressed by pragmas. Disabled build defaults therefore
do not hide outstanding migration work. Restore first. It writes per-context
counts, active and suppressed totals, totals by rule, and workspace failures.
An active inventory diagnostic is not necessarily enabled in that area's build.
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
attached to their attribute lists; fix those manually.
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
