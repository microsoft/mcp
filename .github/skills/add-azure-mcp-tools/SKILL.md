---
name: add-azure-mcp-tools
description: 'Add a new tool/command to any Azure MCP toolset. Full lifecycle from scaffolding through PR submission. USE WHEN: add new command, create tool, new MCP tool, scaffold command, implement operation, add azure service tool, create new toolset.'
argument-hint: 'Describe the new tool (e.g., "add storage container delete command" or "create new KeyVault toolset with secret get command")'
---

# Add a New Tool to Azure MCP

## Purpose

Step-by-step workflow for adding a new command to any Azure MCP toolset. Each phase has an explicit **gate** — do not proceed until the gate passes.

For deep-dive patterns, threat details, and troubleshooting, see the [new-command guide](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md).

> **Terminology note:** In this repo, _tool_ refers to the MCP-exposed capability and _command_ refers to the underlying C# command class implementation. Both terms appear in the codebase and docs.

## Workflow & Scope Decisions

1. **New toolset vs. existing:**
   - **Adding to an existing toolset?** → Skip to [Phase 1](#phase-1-implement-command).
   - **Creating a new toolset?** → Complete [Phase 0](#phase-0-new-toolset-setup-skip-if-adding-to-existing-toolset) first.
2. **Azure service vs. non-Azure command:**

| | Azure Service Commands | Non-Azure Commands |
|---|---|---|
| **Examples** | ACR Registry List, SQL Database List, Storage Account Get | CLI wrappers, Best Practices, Documentation tools |
| **test-resources.bicep** | ✅ Required | ❌ Skip |
| **test-resources-post.ps1** | ✅ Required (even if basic) | ❌ Skip |
| **RBAC role assignments** | ✅ Required | ❌ Skip |
| **Live tests** | ✅ Required (recorded) | ❌ Skip |
| **Unit tests** | ✅ Required | ✅ Required |

3. **Follow phases in order:** [Phase 0](#phase-0-new-toolset-setup-skip-if-adding-to-existing-toolset) → [Phase 1](#phase-1-implement-command) → [Phase 2](#phase-2-unit-tests) → [Phase 3](#phase-3-live-tests-azure-service-commands-only) → [Phase 4](#phase-4-documentation-and-registration) → [Phase 5](#phase-5-tool-description-evaluation) → [Phase 6](#phase-6-final-validation) → [Phase 7](#phase-7-pr-readiness-checklist).

## Security Invariants (Apply at Every Phase)

**All tool inputs are untrusted.** Each security requirement is applied inline in the phases below; keep these invariants in mind throughout:

- **Input validation:** Validate inputs in `ValidateOptions` against the target resource's exact [Azure naming rules](https://learn.microsoft.com/azure/azure-resource-manager/management/resource-name-rules) (deterministic checks first; never a generic blocklist). Always report errors via `validationResult.AddError(message, telemetrySafeMessage)`.
- **Safe logging & errors:** Log only individually named, known-safe fields (`options.Subscription`, `options.ResourceGroup`, `Name`) — never `{@Options}` or secrets. Return actionable, non-revealing errors without tokens, stack traces, or raw backend bodies.
- **Endpoint & URI safety:** Never concatenate unvalidated user input into URLs, queries, or commands. Validate Azure data-plane endpoints via `IAzureService.ValidateAzureServiceEndpoint` (or injected `IEndpointValidator`), known external hosts via `EndpointValidator.ValidateExternalUrl`, and arbitrary public targets via `ValidatePublicTargetUrl`. Use `ResourceIdentifier`/ARM collections for control-plane IDs.
- **Fail closed & transport-agnostic:** Require explicit context when tenant, subscription, or resource is ambiguous. Keep commands stateless, propagate `CancellationToken`, and never branch on transport or access `HttpContext`.
- **Secure provisioning defaults:** Create and create-or-update commands must enforce private access, HTTPS/TLS ≥ 1.2, and Managed Identity/RBAC by default, preserving security on update and requiring explicit opt-in options for any weaker setting.
- **AI-assisted code generation:** When prompting an AI assistant to generate command, service, or test code, include the [AI security prompt requirements](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#using-ai-to-generate-tool-code) and review every generated snippet against them and the [threat mitigations table](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#mcp-specific-threat-patterns).

---

## Phase 0: New Toolset Setup (skip if adding to existing toolset)

Create the toolset directory structure:

```
tools/Azure.Mcp.Tools.{Toolset}/
├── src/
│   ├── Azure.Mcp.Tools.{Toolset}.csproj
│   ├── {Toolset}Setup.cs
│   ├── Commands/
│   │   ├── {Resource}/
│   │   │   └── {Resource}{Operation}Command.cs
│   │   └── {Toolset}JsonContext.cs
│   ├── Options/
│   │   └── {Resource}/
│   │       └── {Resource}{Operation}Options.cs
│   ├── Services/
│   │   ├── I{Toolset}Service.cs
│   │   └── {Toolset}Service.cs
│   └── Models/
└── tests/
    ├── Azure.Mcp.Tools.{Toolset}.Tests/
    │   └── Azure.Mcp.Tools.{Toolset}.Tests.csproj
    ├── test-resources.bicep          (Azure service commands only)
    └── test-resources-post.ps1       (Azure service commands only)
```

Required setup steps:

1. Create `src/Azure.Mcp.Tools.{Toolset}.csproj` using the [Toolset Project Configuration](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#toolset-project-configuration) template (`IsAotCompatible`, `InternalsVisibleTo`, and the `Azure.Mcp.Core` reference). If additional Azure SDK packages are needed, add `<PackageVersion>` to `Directory.Packages.props` **first**, then `<PackageReference>` (without a version) to the `.csproj`.
2. Register the projects in solution files:
   ```powershell
   pwsh eng/scripts/Update-Solution.ps1 -All
   ```
3. Register the toolset in `servers/Azure.Mcp.Server/src/Program.cs` `RegisterAreas()` in **alphabetical order** (outside the `#if !BUILD_NATIVE` block — do not add new exclusions there).
4. Choose the command base class for Phase 1:
   - **Commands needing an Azure subscription** (most ARM/ARG tools) → inherit `SubscriptionCommand<TOptions, TResult>` and inject `ISubscriptionResolver`.
   - **Commands needing Azure authentication without `--subscription`** (e.g., data-plane tools using `--account` + `--tenant`) → inherit `AuthenticatedCommand<TOptions, TResult>`.
   - **Commands not needing Azure authentication** (CLI wrappers, documentation, best-practice advisors) → inherit `BaseCommand<TOptions, TResult>` directly.
   - Add an intermediate base command only when sharing real cross-command logic (validation/error handling).
5. Scaffold `{Toolset}Setup : IAreaSetup` (empty `ConfigureServices` and root `CommandGroup` in `RegisterCommands` initially; register services and commands in Phase 1e).
6. Configure `Azure.Mcp.Tools.{Toolset}.Tests.csproj` using the complete template in [Test Project Configuration](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#test-project-configuration) (`OutputType=Exe`, `HasUnitTests`/`HasLiveTests`, references to the toolset, `Azure.Mcp.Server`, and `Azure.Mcp.Tests`, plus the MTP/xUnit/NSubstitute/Coverlet packages).

**GATE:** `dotnet build servers/Azure.Mcp.Server/src` must pass.

---

## Phase 1: Implement Command

Create or update these files in order:

### 1a. Options Class

File: `src/Options/{Resource}/{Resource}{Operation}Options.cs`

```csharp
using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.{Toolset}.Options.{Resource};

public class {Resource}{Operation}Options : ISubscriptionOption
{
    [Option(Description = "Description of what this option does (e.g., 'The name of the resource').")]
    public string? MyOption { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public string? ResourceGroup { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
```

Rules:
- Keep options classes **flat POCOs** (no inheritance); implement `ISubscriptionOption` when subscription resolution is needed (`ISubscriptionOption` provides `Subscription` only — add `Tenant` separately if accepted).
- Decorate every bound property with `[Option(Description = "...")]` (`OptionBinder` auto-converts names to `--kebab-case`; specify `Name` only when default conversion is wrong) or `[OptionContainer<TContainer>(Prefix = "prefix")]` for nested objects. Unattributed properties are ignored; do not create a static `{Toolset}OptionDefinitions` class.
- Use `OptionDescriptions.X` for shared descriptions (`Subscription`, `Tenant`, `ResourceGroup`, `AuthMethod`, `Scope`), or a toolset `{Toolset}OptionDescriptions` constants class for options reused across commands.
- Use `required` for required options and nullable types (`?`) for optional options; non-nullable value types (e.g., `int`) default to `0` without `required`. Optional string options skip automatic blank-string rejection — reject supplied blank values in `ValidateOptions` when the contract requires it.
- Naming & order: use `subscription` (never `subscriptionId`), `resourceGroup` (never `resourceGroupName`), singular nouns (`server` not `serverName`, `--account` not `--account-name`), aligned with Azure SDK parameters and sibling commands. Order command-specific options first, then `ResourceGroup`, `Subscription`, `Tenant`, `AuthMethod`.
- **Cursor pagination (when exposing paged results):** Follow [`docs/tool-pagination.md`](https://github.com/microsoft/mcp/blob/main/docs/tool-pagination.md). Implement `ICursorOption` for `--cursor`, bind fixed arguments with `PaginationCursor`, return `nextCursor` when another page exists, document fixed vs. overridable arguments, and test continuation and completion.

See [Options and Validation](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#options-and-validation) for mutually exclusive, constrained, and interface-constrained patterns.

### 1b. Service Interface and Implementation

Files: `src/Services/I{Toolset}Service.cs` and `src/Services/{Toolset}Service.cs`

1. **Choose return types and base class:**
   - **Azure Resource Graph (ARG) queries** → inherit `BaseAzureResourceService` and return `Task<ResourceQueryResults<MyModel>>` (includes `AreResultsTruncated`).
   - **All other operations (direct ARM writes, data plane)** → inherit `BaseAzureService` and return `Task<List<MyDetail>>` or `Task<MyResultModel>`.
   - (`BaseAzureResourceService` extends `BaseAzureService` — choose it when you need ARG queries.)

```csharp
public interface I{Toolset}Service
{
    Task<ResourceQueryResults<MyModel>> GetResourcesAsync(
        string? myOption,
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
```

```csharp
public class {Toolset}Service(IAzureService azureService)
    : BaseAzureResourceService(azureService), I{Toolset}Service
{
    public async Task<ResourceQueryResults<MyModel>> GetResourcesAsync(
        string? myOption,
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        var additionalFilter = string.IsNullOrEmpty(myOption)
            ? null
            : $"name =~ '{EscapeKqlString(myOption)}'";

        return await ExecuteResourceQueryAsync(
            "Microsoft.{Provider}/{resourceType}",
            resourceGroup,
            subscription,
            ConvertToModel,
            additionalFilter: additionalFilter,
            tenant: tenant,
            cancellationToken: cancellationToken);
    }

    private static MyModel ConvertToModel(JsonElement item)
    {
        var data = MyModelData.FromJson(item)
            ?? throw new InvalidOperationException("Failed to deserialize resource data.");
        return new MyModel(
            Name: data.ResourceName,
            Id: data.ResourceId,
            Location: data.Location.ToString(),
            Tags: data.Tags as IReadOnlyDictionary<string, string>);
    }
}
```

2. **Credentials, signatures, `CancellationToken`, and SDK rules:**
   - Obtain Azure credentials only through `IAzureService` / `GetCredential(tenant, cancellationToken)` / `IAzureTokenCredentialProvider` — **never instantiate `DefaultAzureCredential` directly** (bypasses OBO and playback credentials).
   - Align parameters one per line with blank lines between methods; always place `CancellationToken` last (use `= default` only when other parameters have defaults, and pass it explicitly at call sites).
   - Propagate `CancellationToken` to all async calls and use `.WithCancellation(cancellationToken)` on `await foreach` — never pass `CancellationToken.None` or `default`.
   - Use `AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)` and `await subscriptionResource.GetResourceGroupAsync(resourceGroup, cancellationToken)`; access ARM resources through collections (e.g., `.GetSqlServers().GetAsync(name, cancellationToken: cancellationToken)`).
   - Verify actual Azure SDK property names via IntelliSense or assembly inspection before coding, cast `data.Tags as IReadOnlyDictionary<string, string>`, and use `Location.ToString()` (see [SDK Property Name Discovery](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#sdk-property-name-discovery)).
3. **Sovereign clouds & endpoint validation:**
   - ARM and ARG operations handle sovereign clouds automatically.
   - Data-plane SDKs requiring an explicit URL must switch on `AzureService.CloudConfiguration.CloudType` (fail closed on unsupported clouds; never hardcode `*.windows.net`, `*.azure.com`, etc.) and call `AzureService.ValidateAzureServiceEndpoint(endpoint, serviceType)` before credential acquisition or client creation. See [Sovereign Cloud Support](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#sovereign-cloud-support).
   - Without `IAzureService`, inject `IEndpointValidator` (register with `services.AddEndpointValidation()`). Use `EndpointValidator.ValidateExternalUrl(url, allowedHosts)` for known external hosts and `ValidatePublicTargetUrl(url)` for arbitrary public targets. Never construct a production validator or pass a namespace manually.
   - Control-plane ARM calls use `ResourceIdentifier` or ARM collection helpers — never string-interpolate IDs.
4. **Long-running operations (when applicable):**
   - Start with `await Service.LroAsync(WaitUntil.Started, cancellationToken)` and await `BaseAzureService.WaitForLroCompletionAsync(lroOperation, cancellationToken)` so playback tests skip polling delays.
5. **Secure resource provisioning defaults (for create / create-or-update):**
   - Explicitly set private network access, HTTPS-only + TLS ≥ 1.2, and Managed Identity/RBAC in the typed SDK request model, preserve existing security settings on update when options are omitted, and expose weaker settings only via explicit opt-in options. See [Secure Resource Provisioning Defaults](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#secure-resource-provisioning-defaults).
6. **HttpClient usage:**
   - Obtain HTTP clients via `IHttpClientFactory.CreateClient()` (or `AzureService.GetClient()`) so test-proxy recording and SSRF policies apply.

### 1c. Command Class

File: `src/Commands/{Resource}/{Resource}{Operation}Command.cs`

```csharp
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.{Toolset}.Models;
using Azure.Mcp.Tools.{Toolset}.Options.{Resource};
using Azure.Mcp.Tools.{Toolset}.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.{Toolset}.Commands.{Resource};

[CommandMetadata(
    Id = "<generate-new-guid>",
    Name = "operation",
    Title = "Human Readable Title",
    Description = """
        What this command does. Include required options and return format.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class {Resource}{Operation}Command(
    ILogger<{Resource}{Operation}Command> logger,
    I{Toolset}Service service,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<{Resource}{Operation}Options, {Resource}{Operation}Command.{Resource}{Operation}CommandResult>(subscriptionResolver)
{
    private readonly ILogger<{Resource}{Operation}Command> _logger = logger;
    private readonly I{Toolset}Service _service = service;

    public override JsonTypeInfo<{Resource}{Operation}CommandResult>? ResultTypeInfo =>
        {Toolset}JsonContext.Default.{Resource}{Operation}CommandResult;

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, {Resource}{Operation}Options options, CancellationToken cancellationToken)
    {
        try
        {
            var results = await _service.GetResourcesAsync(
                options.MyOption,
                options.Subscription!,
                options.ResourceGroup,
                options.Tenant,
                cancellationToken);

            SetResult(context,
                new {Resource}{Operation}CommandResult(results.Results ?? [], results.AreResultsTruncated));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in {Operation}. Subscription: {Subscription}",
                Name, options.Subscription);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public record {Resource}{Operation}CommandResult(List<MyModel> Items, bool AreResultsTruncated);
}
```

Rules:
- **Two-generic pattern:** Make the class `sealed` with a primary constructor; inherit `SubscriptionCommand<TOptions, TResult>`, `AuthenticatedCommand<TOptions, TResult>` (Azure auth without `--subscription`), or `BaseCommand<TOptions, TResult>` (no Azure auth). `ExecuteAsync` takes pre-bound `TOptions` — never `ParseResult`, `RegisterOptions()`, `BindOptions()`, or manual `Validate()`.
- **Metadata (`[CommandMetadata]`):** Generate a fresh literal GUID `Id`, classify `OperationPlane` (`Control`, `Data`, `Both`, or `NotApplicable` — ARM setup lookups do not make a data-plane tool `Both`), keep the full tool name ≤ 48 characters, write a clear `Description` (without repeating the service name redundantly; list required options and return format), and declare all behavioral properties. Cross-check against [CommandMetadata Properties and Validation](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#commandmetadata-properties-and-validation).
- **Structured output:** Declare the result record `public` inside the command, override `ResultTypeInfo`, and call `SetResult(context, ...)` for success (see [`docs/output-schema-migration.md`](https://github.com/microsoft/mcp/blob/main/docs/output-schema-migration.md)). Return `[]` for null/empty array payloads.
- **Stateless & transport-agnostic:** Never store per-request state in fields, inspect `HttpContext`, or branch on transport (`ASPNETCORE_URLS`). Pass `options.Tenant` through to services.
- **Logging & error handling:** Never log `{@Options}` or secret values; log only known-safe fields individually. Always call `HandleException(context, ex)` in `catch`. `BaseCommand` and `AuthenticatedCommand` already map standard HTTP/ARM/MSAL/OBO/timeout errors — override `GetErrorMessage`/`GetStatusCode` only for service-specific cases, and never remap `OnBehalfOfUserTokenRequiredException` away from 403. Because `_logger.LogError(ex, ...)` logs the exception chain and `BaseCommand.HandleException` serializes `ex.Message` into `response.Results`, replace exceptions whose message may contain tokens/secrets with a safe exception (without retaining the sensitive inner exception) *before* logging and calling `HandleException` (see [Error Handling](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#error-handling)).
- **Custom validation & telemetry safety:** Override `ValidateOptions` for resource-specific naming rules, mutual exclusivity, and allowed values (deterministic checks first). Add errors with `ValidationResult.AddError(message, telemetrySafeMessage)`; use `GetErrorMessage(separator)` to read joined caller-facing messages. Pass a static caller message as both arguments, otherwise use a separate static telemetry message without input values. See [Telemetry-Safe Validation Errors](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#telemetry-safe-validation-errors).

```csharp
public override void ValidateOptions({Resource}{Operation}Options options, ValidationResult validationResult)
{
    base.ValidateOptions(options, validationResult);

    if (options.MyOption is not null &&
        (options.MyOption.Length is < 3 or > 24 || !options.MyOption.All(static c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9'))))
    {
        const string message = "--my-option must be 3–24 lowercase alphanumeric characters.";
        validationResult.AddError(message, message);
    }
}
```

- **Intermediate base commands:** Add `Base{Toolset}Command<TOptions, TResult>` with interface constraints only for real shared validation/behavior (see [Intermediate Base Commands](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#intermediate-base-commands)).

### 1d. JSON Serialization Context

File: `src/Commands/{Toolset}JsonContext.cs`

Register `{Resource}{Operation}Command.{Resource}{Operation}CommandResult` (and any other type explicitly passed to `JsonSerializer` / `JsonTypeInfo`) in the toolset's single `JsonSerializerContext`, sorted by ordinal resolved type name, with `CamelCase` + `WhenWritingNull` defaults. The [JSON context analyzers](https://github.com/microsoft/mcp/blob/main/eng/analyzers/Microsoft.Mcp.Analyzers/README.md) (`MSMCPJSON001`–`MSMCPJSON007`) are on by default for production `src` projects under `core`, `tools`, and `servers`, so no project-file opt-in is needed. See [JSON Serialization Context](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#json-serialization-context) for the canonical template and analyzer rules.

### Optional response field selection

Use the shared `--select` option only when callers benefit from limiting response fields. The command must override `ResultTypeInfo` with its source-generated result metadata, and its options class must implement `ISelectOption`:

```csharp
using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

public class {Resource}{Operation}Options : ISubscriptionOption, ISelectOption
{
    // Other command options...

    [Option(Description = "Comma-separated list of response fields to include in the output. If not specified all fields will be included.")]
    public string? Select { get; set; }
}
```

`ISelectOption` defines the `Select` contract, not its `[Option]` metadata. Every implementing options class must add `[Option]` to the property; use the standard description above or provide tool-specific wording. Core appends the serialized response field names (including naming-policy and `JsonPropertyName` results) to that description.

For tools supporting `--select`, Core advertises selectable fields as optional in `outputSchema` so filtered structured results remain valid. Wrapper properties and nested-object requirements remain unchanged.

Selection is case-insensitive, trims whitespace around comma-separated names, and rejects empty selections, unknown names, and nested paths before the command executes. It filters top-level object fields; for a collection or a result object with one collection property, it filters each item while preserving the collection wrapper. Selected nested objects remain intact. Add unit tests for filtered fields, invalid names (and verify the service is not called), and the unchanged response when `--select` is omitted. See [`docs/output-schema-migration.md`](https://github.com/microsoft/mcp/blob/main/docs/output-schema-migration.md#optional-response-field-selection) for response-shape details.

For a result object with pagination metadata alongside the collection, override `SelectableCollectionProperty` with the serialized collection property name.

### 1e. Register Command

File: `src/{Toolset}Setup.cs`

```csharp
public class {Toolset}Setup : IAreaSetup
{
    public string Name => "{toolset}";

    public string Title => "Manage Azure {Toolset}";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<I{Toolset}Service, {Toolset}Service>();
        services.AddSingleton<{Resource}{Operation}Command>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var root = new CommandGroup(Name, "{Toolset} operations description.", Title);

        var resource = new CommandGroup("{resource}", "{Resource} operations description");
        root.AddSubGroup(resource);
        resource.AddCommand<{Resource}{Operation}Command>(serviceProvider);

        return root;
    }
}
```

Rules:
- Command group names must be concatenated lowercase or dash-separated (`"resourcegroup"`, `"entra-admin"`) — **never underscores**.
- Keep resource hierarchy separate from operations (`azmcp postgres server param set`, not `setparam`).
- If this is a new toolset, ensure it is registered alphabetically in `servers/Azure.Mcp.Server/src/Program.cs` `RegisterAreas()`.

**GATE:** `dotnet build tools/Azure.Mcp.Tools.{Toolset}/src` must pass with 0 errors and 0 warnings.

---

## Phase 2: Unit Tests

File: `tests/Azure.Mcp.Tools.{Toolset}.Tests/{Resource}/{Resource}{Operation}CommandTests.cs`

- **Base class:** Inherit `SubscriptionCommandUnitTestsBase<TCommand, TService>` for subscription commands, or `CommandUnitTestsBase<TCommand, TService>` for non-subscription commands (the wrong base breaks `ISubscriptionResolver` DI).
- **Invoke via CLI args:** Prefer `ExecuteCommandAsync("--my-option", "val", ...)` so option registration, `OptionBinder`, `ValidateOptions`, and `ISubscriptionResolver` are all exercised.
- **Mocks & tokens:** Use `Arg.Any<CancellationToken>()` in NSubstitute setups, `TestContext.Current.CancellationToken` when calling real code, and `Arg.Is(value)` or direct values (never `Arg.Is<T>(x => x == value)`). Never use `CancellationToken.None` or `default`.
- **Deserialization:** Always use `ValidateAndDeserializeResponse(response, {Toolset}JsonContext.Default.{Resource}{Operation}CommandResult)` — never custom test models.
- **Required test cases** (see [Unit Testing Patterns](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#unit-testing-patterns) for the full test template and `CommandUnitTestsBase` details):
  1. Constructor & metadata (`Name`, `Description`, relevant `Metadata` flags).
  2. Valid/invalid input binding, missing required options, option propagation to the service, and negative security cases (malformed names, invalid hosts/queries).
  3. Custom `ValidateOptions` assertions checking **both** caller messages via `GetErrorMessage(separator)` and `TelemetrySafeMessage` (pass `--subscription` for `SubscriptionCommand` tests so the base-class missing-subscription error is not added to the asserted messages, and verify supplied values do not leak into telemetry).
  4. For create / create-or-update commands: no-option secure defaults, each downgrade opt-in option, and create-or-update omission preserving existing security settings.
  5. Deserialization of result payloads using `{Toolset}JsonContext.Default.{Resource}{Operation}CommandResult`.
  6. Service errors (`InternalServerError`) and `RequestFailedException` (`NotFound`, `Forbidden`, etc.), asserting the full serialized response when sanitizing sensitive exceptions.

> Note: This repository uses **Microsoft.Testing.Platform** (`global.json`). Run targeted tests with `-- --filter-class`, not MSBuild `--filter`.

**GATE:** `dotnet test tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests -- --filter-class "*{Resource}{Operation}CommandTests"` must pass.

---

## Phase 3: Live Tests (Azure service commands only)

Skip this phase for non-Azure commands (CLI wrappers, best practices, documentation tools).

### 3a. Test Infrastructure

1. Create `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep` with minimal SKUs, `baseName`, `testApplicationOid`, and RBAC role assignments (see [Test Infrastructure Templates](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#test-infrastructure-templates)).
2. Create `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources-post.ps1` using the `New-TestSettings` template (required even if no extra setup is needed).
3. Validate template syntax:
   ```powershell
   az bicep build --file tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep
   ```

### 3b. Live Test Class

File: `tests/Azure.Mcp.Tools.{Toolset}.Tests/{Toolset}CommandTests.cs`

```csharp
public class {Toolset}CommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    [Fact]
    public async Task {Resource}{Operation}_ReturnsExpectedResult()
    {
        var result = await CallToolAsync(
            "{toolset}_{resource}_{operation}",
            new()
            {
                ["subscription"] = Settings.SubscriptionId,
                ["resource-group"] = Settings.ResourceGroupName,
                ["tenant"] = Settings.TenantId,
                ["my-option"] = Settings.ResourceBaseName,
            });

        var items = result.AssertProperty("items");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }
}
```

For **`LocalRequired = true` tools only**, add this guard at the start of every recorded test (do **not** add it to remote-capable `LocalRequired = false` tools, where it fails in HTTP mode):

```csharp
if (await AssertLocalToolIsUnavailableInHttpMode("{toolset}_{resource}_{operation}"))
{
    return;
}
```

Follow the lifecycle, sanitizer, and `RegisterOrRetrieveVariable` rules in [Recorded Test Lifecycle and Pitfalls](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#recorded-test-lifecycle-and-pitfalls). For create/update tools, verify the resulting secure resource state when practical; for OBO-sensitive tools, also test allowed and denied user RBAC permissions.

### 3c. Deploy, Record, Verify Playback, and Push

1. Create `assets.json` beside the live test `.csproj` if missing:
   ```json
   {
     "AssetsRepo": "Azure/azure-sdk-assets",
     "AssetsRepoPrefixPath": "",
     "TagPrefix": "Azure.Mcp.Tools.{Toolset}.Tests",
     "Tag": ""
   }
   ```
2. Deploy test resources (also generates `.testsettings.json` via `test-resources-post.ps1`):
   ```powershell
   ./eng/scripts/Deploy-TestResources.ps1 -Paths "{Toolset}"
   ```
3. Set `"TestMode": "Record"` in `.testsettings.json` and run live tests:
   ```powershell
   dotnet test tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests -- --filter-trait "TestType=Live"
   ```
4. Locate and inspect recordings (`./.proxy/Azure.Sdk.Tools.TestProxy.exe config locate -a ...`; omit `.exe` on Linux/macOS) for secrets or unsanitized values.
5. Set `"TestMode": "Playback"` in `.testsettings.json` and re-run the command above to confirm playback passes.
6. Push recordings and commit the updated `assets.json` (omit `.exe` on Linux/macOS):
   ```powershell
   ./.proxy/Azure.Sdk.Tools.TestProxy.exe push -a tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests/assets.json
   ```

See [`docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md) for the complete recording/playback workflow.

**GATE:** Live tests pass in both `Record` and `Playback` modes.

---

## Phase 4: Documentation and Registration

Build `servers/Azure.Mcp.Server/src` first so `azmcp` is up to date, then complete all applicable documentation and registry updates before evaluating tool descriptions:

1. **Command Reference (`servers/Azure.Mcp.Server/docs/azmcp-commands.md`):**
   - Add the command in alphabetical order within its service section using a `bash` code block with a `# Description` comment and `azmcp ...` invocation, documenting required vs. optional parameters and any special RBAC or pagination requirements:
     ````markdown
     ```bash
     # Brief description of what the command does
     azmcp {toolset} {resource} {operation} --subscription <subscription> \
                                            [--my-option <my-option>]
     ```
     ````
   - Regenerate metadata badges from the built server (inserts the `# ❌ Destructive | ✅ Idempotent | ...` line above `azmcp ...`; CI fails if skipped — run from `eng/scripts` or pass `-AzmcpPath` and `-DocsPath` explicitly):
     ```powershell
     pushd eng/scripts
     ./Update-AzCommandsMetadata.ps1
     popd
     ```
2. **Test Prompts (`servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`):**
   - Add 2–3 natural language prompts in alphabetical order (both service sections and tool names):
     ```markdown
     | {toolset}_{resource}_{operation} | Natural language prompt | none |
     ```
3. **Consolidated Tools (`servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json`):**
   - Add the new tool to a consolidated category whose `toolMetadata` **exactly matches** every `[CommandMetadata]` behavioral flag (`Destructive`, `Idempotent`, `OpenWorld`, `ReadOnly`, `Secret`, `LocalRequired`), or create a new category — Debug builds throw `InvalidOperationException` on mismatches or unmapped tools. Update the category description as needed, verify the exact registered tool name (omit `.exe` on Linux/macOS), and run `ConsolidatedToolDiscoveryStrategyTests`:
     ```powershell
     ./servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe tools list --name-only --namespace storage
     dotnet test servers/Azure.Mcp.Server/tests/Azure.Mcp.Server.Tests -- --filter-class "*ConsolidatedToolDiscoveryStrategyTests"
     ```
4. **Package README (`servers/Azure.Mcp.Server/README.md`):**
   - Add example prompts under **What can you do with the Azure MCP Server?** (grouped by service) and update **Complete List of Supported Azure Services** if adding a toolset. Validate with:
     ```powershell
     & "eng\scripts\Process-PackageReadMe.ps1" -Command "validate" -InputReadMePath "servers/Azure.Mcp.Server/README.md"
     ```
5. **Changelog Entry:**
   - Run `./eng/scripts/New-ChangelogEntry.ps1 -ChangelogPath servers/Azure.Mcp.Server/CHANGELOG.md` (or author manually per [`docs/changelog-entries.md`](https://github.com/microsoft/mcp/blob/main/docs/changelog-entries.md)).
6. **CODEOWNERS (new toolsets only — `.github/CODEOWNERS`):**
   - Add `/tools/Azure.Mcp.Tools.{Toolset}/ @your-team`.

**GATE:** `pushd eng/scripts; ./Update-AzCommandsMetadata.ps1; popd` succeeds.

---

## Phase 5: Tool Description Evaluation

Validate `[CommandMetadata].Description` against your Phase 4 prompts using **ToolDescriptionEvaluator** (see [`eng/tools/ToolDescriptionEvaluator/Quickstart.md`](https://github.com/microsoft/mcp/blob/main/eng/tools/ToolDescriptionEvaluator/Quickstart.md)).

### Prerequisites

```powershell
$env:AOAI_ENDPOINT = "https://<your-resource>.openai.azure.com/openai/deployments/<embeddings-deployment-name>/embeddings?api-version=<api-version>"
$env:TEXT_EMBEDDING_API_KEY = "your_api_key_here"
```

> Internal contributors: refer to **Before creating a pull request** in [mcp-getting-started](https://eng.ms/docs/products/azure-developer-experience/mcp/mcp-getting-started) for team credentials.

### Run Evaluation

**Option A — Single tool description (fastest while iterating):**

```powershell
dotnet run --project eng/tools/ToolDescriptionEvaluator/src -- --test-single-tool `
  --tool-description "Lists all user-assigned managed identities in a subscription" `
  --prompt "show me my managed identities" `
  --prompt "list managed identities in my subscription" `
  --prompt "what identities do I have"
```

**Option B — Full area against `e2eTestPrompts.md`:**

```powershell
pushd eng/tools/ToolDescriptionEvaluator
./scripts/Run-ToolDescriptionEvaluator.ps1 -Area "{Toolset}" -BuildAzureMcp
popd
```

Target: **Top 3 ranking** and confidence score **≥ 0.4** (`≥ 0.6` is excellent). If `< 0.4`, refine `[CommandMetadata].Description` with action verbs, specific Azure service/resource nouns, output fields, and common synonyms, then re-test.

**GATE:** Score ≥ 0.4 and top 3 ranking for all related prompts (record results in the PR description — required before PR merge for Azure MCP tools; if Azure OpenAI credentials are unavailable locally, manually verify specificity as a temporary local fallback and mark the PR checklist item pending).

---

## Phase 6: Final Validation

Run all checks in order after all code and documentation edits are complete:

```powershell
# 1. Build (0 warnings — TreatWarningsAsErrors=true)
dotnet build tools/Azure.Mcp.Tools.{Toolset}/src

# 2. Format & clean unused usings
dotnet format Microsoft.Mcp.slnx --verify-no-changes --exclude-diagnostics IL2026 IL3050 --include "tools/Azure.Mcp.Tools.{Toolset}/**"

# 3. Unit tests (no regressions)
dotnet test tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests -- --filter-not-trait "TestType=Live"

# 4. Spell check changed files
git diff origin/main --name-only | .\eng\common\spelling\Invoke-Cspell.ps1

# 5. Repo static checks (solution sync, 48-char tool name limit, unique GUID IDs)
./eng/scripts/Analyze-Code.ps1

# 6. Full local verification (C#, README/npx packages)
./eng/scripts/Build-Local.ps1 -VerifyNpx

# 7. Native AOT check
./eng/scripts/Build-Local.ps1 -IncludeNative
```

If Native AOT fails, follow [`docs/aot-compatibility.md`](https://github.com/microsoft/mcp/blob/main/docs/aot-compatibility.md) (do **not** modify the `#if !BUILD_NATIVE` block in `Program.cs` or exclude arbitrary external packages).

**GATE:** All applicable checks pass.

---

## Phase 7: PR Readiness Checklist

Verify applicable items before opening a PR (**one tool per PR**):

### Core & Scope
- [ ] Flat `[Option]` POCO (`ISubscriptionOption` when needed); two-generic command (`sealed`, primary constructor, `ResultTypeInfo` + `SetResult`, `HandleException`)
- [ ] `ValidateOptions` errors use static telemetry-safe messages without input values or exception text
- [ ] `CancellationToken` propagated as final parameter across all async methods and `.WithCancellation(...)`
- [ ] Credentials come only from `IAzureService`/`IAzureTokenCredentialProvider` (never direct `DefaultAzureCredential`); no per-request state, transport checks, or `HttpContext` usage
- [ ] Command & service registered as singletons in `{Toolset}Setup.cs`; `{Toolset}JsonContext` satisfies default `MSMCPJSON001`–`MSMCPJSON007` analyzer rules
- [ ] **New toolsets only:** packages in `Directory.Packages.props` + `.csproj`, complete test `.csproj` (including `Azure.Mcp.Tests` and MTP/xUnit packages), `Update-Solution.ps1 -All` run, alphabetical registration in `Program.cs` `RegisterAreas()`, `.github/CODEOWNERS` entry added

### Testing
- [ ] Unit tests inherit the right base class (`SubscriptionCommandUnitTestsBase` vs `CommandUnitTestsBase`), verify option propagation, validation + `TelemetrySafeMessage`, negative security cases, and use `{Toolset}JsonContext`
- [ ] **Azure service commands only:** `test-resources.bicep` + `test-resources-post.ps1` (calling `New-TestSettings`) exist and validate; `RecordedCommandTestsBase` tests pass in Playback (`AssertLocalToolIsUnavailableInHttpMode` for `LocalRequired = true`; verify OBO RBAC where applicable); recordings pushed and `assets.json` committed
- [ ] **Create / create-or-update commands only:** tests verify no-option secure defaults, each opt-in downgrade option, and create-or-update omission behavior

### Security & Documentation
- [ ] Resource-specific input validation, endpoint validation (`IAzureService`/`IEndpointValidator`), safe logging (no `{@Options}`), sanitized non-revealing errors (including `ExceptionResult`), and `Secret = true` wherever sensitive data may be returned
- [ ] **If AI generated any code:** prompt included [AI security requirements](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#using-ai-to-generate-tool-code) and output was reviewed
- [ ] `azmcp-commands.md` + `Update-AzCommandsMetadata.ps1`, `e2eTestPrompts.md` (alphabetical), `consolidated-tools.json` (exact `toolMetadata` match), `README.md`, and changelog entry (`-ChangelogPath`) updated
- [ ] Phase 5 (`ToolDescriptionEvaluator` ≥ 0.4, top 3) and Phase 6 (`build`, `format`, `test`, `cspell`, `Analyze-Code.ps1`, `Build-Local.ps1 -VerifyNpx`, `Build-Local.ps1 -IncludeNative`) all green
