<!-- Copyright (c) Microsoft Corporation.
<!-- Licensed under the MIT License. -->

# Implementing a New Command in Azure MCP

This document is the authoritative guide for adding new commands ("toolset commands") to Azure MCP. Follow it exactly to ensure consistency, testability, AOT safety, and predictable user experience.

## Toolset Pattern: Organizing code by toolset

All new Azure services and their commands should use the Toolset pattern:

- **Toolset code** goes in `tools/Azure.Mcp.Tools.{Toolset}/src` (e.g., `tools/Azure.Mcp.Tools.Storage/src`)
- **Tests** go in `tools/Azure.Mcp.Tools.{Toolset}/tests` (e.g., `tools/Azure.Mcp.Tools.Storage/tests`)

This keeps all code, options, models, JSON serialization contexts, and tests for a toolset together. See `tools/Azure.Mcp.Tools.Storage` for a reference implementation.

## ⚠️ Test Infrastructure Requirements

**CRITICAL DECISION POINT**: Does your command interact with Azure resources?

### **Azure Service Commands (REQUIRE Test Infrastructure and Live Tests)**
If your command interacts with Azure resources (storage accounts, databases, VMs, etc.):
- ✅ **MUST create** `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep`
- ✅ **MUST create** `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources-post.ps1` (required even if basic template)
- ✅ **MUST include** RBAC role assignments for test application
- ✅ **MUST validate** with `az bicep build --file tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep`
- ✅ **MUST test deployment** with `./eng/scripts/Deploy-TestResources.ps1 -Paths '{Toolset}'`
- ✅ **MUST include** live tests in `Azure.Mcp.Tools.{Toolset}/tests/`
- ✅ **MUST record** live tests for playback using `RecordedCommandTestsBase` (see [`/docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md))

### **Non-Azure Commands (No Test Infrastructure Needed)**
If your command is a wrapper/utility (CLI tools, best practices, documentation):
- ❌ **Skip** Bicep template creation
- ❌ **Skip** live test infrastructure
- ✅ **Focus on** unit tests and mock-based testing

**Examples of each type**:
- **Azure Service Commands**: ACR Registry List, SQL Database List, Storage Account Get
- **Non-Azure Commands**: Azure CLI wrapper, Best Practices guidance, Documentation tools

## System-level host access

Tool-time code, including service clients and helpers, must inject the centrally registered host interfaces from `Microsoft.Mcp.Core.Services.Host`:

| Interface | Use for |
|-----------|---------|
| `IFileSystem` | File and directory operations, file streams, filesystem metadata, and temporary or working directories. |
| `IEnvironmentVariables` | Environment variables and special-folder paths (`GetSpecialEnvironmentPath`). |
| `IProcessService` | Starting a configured `Process`. Prefer the existing `IExternalProcessService` when output capture, timeouts, and cancellation are needed; it uses the same process guard. |

CLI and stdio permit host access. HTTP rejects these operations with `HostAccessDeniedException`, including existence checks and executable availability probes. Standard command error handling maps policy denials to 403; do not turn them into missing data or success. Resolve inline inputs without probing local files. Use `IsAccessAllowed` on the filesystem or environment service only to select an explicitly documented host-independent behavior.

Do not instantiate the concrete adapters, re-register them in toolsets, or use static host helpers as a bypass. Shared server initialization calls `AddHostServices()`; standalone test service providers can call it too. Inject substitutes in unit tests and verify both local behavior and HTTP denial, including inline-only remote alternatives where supported.

Production builds enforce this boundary with `Microsoft.CodeAnalysis.BannedApiAnalyzers` and `eng/BannedSymbols.txt`; direct host API usage produces error `RS0030`. Keep pure path manipulation and stream-based readers/writers usable. Server-startup configuration, authentication, logging, telemetry initialization, and external-server discovery remain outside the tool boundary. Only guarded adapters and these host-infrastructure operations may have narrowly scoped, justified `SuppressMessage` exceptions. Do not suppress the diagnostic in tools or disable it project-wide.

## Secure Resource Provisioning Defaults

Tools that create or create-or-update Azure resources must produce a secure configuration when the caller omits security-related options. Do not rely on an Azure service's current defaults. Explicitly set every supported security property in the typed SDK request model so a service-side default change cannot make the tool less secure.

- Disable public network access, public endpoints or IPs, and anonymous access by default where the service supports it. Do not add public connectivity merely to make a newly created resource immediately reachable.
- Require encrypted transport by default: enable HTTPS-only access, disable non-TLS endpoints or ports, and set the minimum TLS version to the service's current secure recommendation (at least TLS 1.2). A weaker transport setting requires an explicit opt-in.
- Prefer Managed Identity and RBAC for authentication. Enable a system-assigned identity or accept a user-assigned identity where supported, and disable local or key-based authentication when possible. For service-to-service access, do not make connection strings, account keys, or API keys the default path.
- For create-or-update operations, omitted security options must never weaken an existing resource. Apply secure defaults when creating a resource; when updating one, preserve its current security settings unless the caller explicitly requests a supported downgrade.

A tool may expose a less secure behavior for a legitimate compatibility or development scenario, but only as a deliberate caller choice:

- Use a narrowly scoped option whose name states the behavior, such as `--allow-public-network-access`, `--allow-http`, `--minimum-tls-version`, or `--enable-local-auth`. Avoid ambiguous options such as `--secure false`.
- Keep the secure behavior as the effective default when the option is omitted. Never infer consent to a downgrade from another option, selected SKU, or pre-existing dependency.
- State the secure default and the security consequence in the `[Option]` description and command documentation. Validate allowed values and incompatible combinations before sending the request.
- Do not accept, log, persist, or return connection strings or keys merely because local authentication was enabled. Follow the existing secret-handling requirements for any command that must handle them.

Add tests proving that an invocation without security options sends or creates the secure configuration. Add focused tests for each downgrade option and for create-or-update omission behavior; use a recorded live test to verify the resulting Azure resource state when practical.

## Command Architecture

### Command Design Principles

1. **Command Interface**
   - `IBaseCommand` serves as the root interface with core command capabilities:
     - `Name`: Command name for CLI display
     - `Description`: Detailed command description
     - `Title`: Human-readable command title
     - `Metadata`: Behavioral characteristics of the command
     - `GetCommand()`: Retrieves System.CommandLine command definition
     - `ExecuteAsync()`: Executes command logic
     - `Validate()`: Validates command inputs

2. **Command Hierarchy**
    New subscription commands use the two-generic hierarchy:
     ```
     IBaseCommand
     └── BaseCommand<TOptions, TResult>
         └── AuthenticatedCommand<TOptions, TResult>
             └── SubscriptionCommand<TOptions, TResult>
                 └── Resource-specific command
     ```

   IMPORTANT:
   - Commands use primary constructors with ILogger and service interface injection
   - Classes are always sealed unless explicitly intended for inheritance
   - Commands inheriting from `SubscriptionCommand` must handle subscription parameters
   - Add service-specific base commands only for shared behavior; keep options flat and use interfaces for shared option access
   - Set behavioral characteristics using `[CommandMetadata]`

3. **Command Pattern**
    Commands follow the Model-Context-Protocol (MCP) pattern with this execution naming convention:
   ```
   azmcp <azure service> <resource> <operation>
   ```
   Example: `azmcp storage container get`

   Where:
   - `azure service`: Azure service name (lowercase, e.g., storage, cosmos, kusto)
   - `resource`: Resource type (singular noun, lowercase)
   - `operation`: Action to perform (verb, lowercase)

   Each command is:
   - In code, to avoid ambiguity between service classes and Azure services, we refer to Azure services as Toolsets
   - Registered in the `RegisterCommands` method of its toolset's `tools/Azure.Mcp.Tools.{Toolset}/src/{Toolset}Setup.cs` file
   - Organized in a hierarchy of command groups
   - Documented with a title, description, and examples
   - Validated before execution
   - Returns a standardized response format

   **IMPORTANT**: Command group names use concatenated names or dash separated names. Do not use underscores:
   - ✅ Good: `new CommandGroup("entraadmin", "Entra admin operations")`
   - ✅ Good: `new CommandGroup("resourcegroup", "Resource group operations")`
   - ✅ Good:`new CommandGroup("entra-admin", "Entra admin operations")`
   - ❌ Bad: `new CommandGroup("entra_admin", "Entra admin operations")`

   **AVOID ANTI-PATTERNS**: When designing commands, keep resource names separated from operation names. Use proper command group hierarchy:
   - ✅ Good: `azmcp postgres server param set` (command groups: server → param, operation: set)
   - ❌ Bad: `azmcp postgres server setparam` (mixed operation `setparam` at same level as resource operations)
   - ✅ Good: `azmcp storage blob upload permission set`
   - ❌ Bad: `azmcp storage blobupload`

   This pattern improves discoverability, maintains consistency, and allows for better grouping of related operations.

### Required Files

Every new command (whether purely computational or Azure-resource backed) requires the following elements:

1. Flat options class with `[Option]` attributes: `tools/Azure.Mcp.Tools.{Toolset}/src/Options/{Resource}/{Resource}{Operation}Options.cs`
2. Command class: `tools/Azure.Mcp.Tools.{Toolset}/src/Commands/{Resource}/{Resource}{Operation}Command.cs`
3. Service interface: `tools/Azure.Mcp.Tools.{Toolset}/src/Services/I{ServiceName}Service.cs`
4. Service implementation: `tools/Azure.Mcp.Tools.{Toolset}/src/Services/{ServiceName}Service.cs`
    - Most toolsets have one primary service; some may have multiple where domain boundaries justify separation
5. Source-generated JSON context with the result type
6. Unit test: `tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests/{Resource}/{Resource}{Operation}CommandTests.cs`
7. Recorded live test and `assets.json` beside the test project (for Azure service commands)
8. Command registration in RegisterCommands(): `tools/Azure.Mcp.Tools.{Toolset}/src/{Toolset}Setup.cs`
9. Toolset registration in RegisterAreas(): `servers/Azure.Mcp.Server/src/Program.cs` (for new toolsets)
10. **Live test infrastructure** (for Azure service commands):
   - Bicep template: `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep`
   - Post-deployment script: `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources-post.ps1` (required, even if basic template)

### File and Class Naming Convention

Primary pattern: **{Resource}{SubResource?}{Operation}Command**

Where:
- Resource = top-level domain entity (e.g., `Server`, `Database`, `FileSystem`)
- SubResource (optional) = nested concept (e.g., `Config`, `Param`, `SubnetSize`)
- Operation = action or computed intent (e.g., `List`, `Get`, `Set`, `Recommend`, `Calculate`, `SubnetSize`)

Acceptable Operation Forms:
- Standard verbs (`List`, `Get`, `Set`, `Show`, `Delete`)
- Domain-calculation nouns treated as operations when producing computed output (e.g., `SubnetSize` in `FileSystemSubnetSizeCommand` producing required size calculation)

Examples:
- ✅ `ServerListCommand`
- ✅ `ServerConfigGetCommand`
- ✅ `ServerParamSetCommand`
- ✅ `TableSchemaGetCommand`
- ✅ `DatabaseListCommand`
- ✅ `FileSystemSubnetSizeCommand` (computational operation on a resource)

Avoid:
- ❌ `GetConfigCommand` (missing resource)
- ❌ `ListServerCommand` (verb precedes resource)
- ❌ `FileSystemRequiredSubnetSizeCommand` (overly verbose – prefer concise subresource `SubnetSize`)

Apply pattern consistently to:
- Command classes & filenames: `FileSystemListCommand.cs`
- Options classes: `FileSystemListOptions.cs`
- Unit test classes: `FileSystemListCommandTests.cs`

Rationale:
- Predictable discovery in IDE
- Natural grouping by resource
- Supports both CRUD and compute-style operations

**IMPORTANT**: If implementing a new toolset, you must also ensure:
- Required packages are added to `Directory.Packages.props` first
- Models, any shared base commands, and options follow the established patterns
- JSON serialization context includes all new model types
- Service registration in the toolset setup ConfigureServices method
- **Live test infrastructure**: Add Bicep template to `tools/Azure.Mcp.Tools.{Toolset}/tests`
- **Test resource deployment**: Ensure resources are properly configured with RBAC for test application
- **Resource naming**: Follow consistent naming patterns - many services use just `baseName`, while others may need suffixes for disambiguation (e.g., `{baseName}-suffix`)
- **Solution file integration**: Add new projects to `Microsoft.Mcp.slnx` and `Azure.Mcp.Server.slnx`
- **Program.cs registration**: Register the new toolset in `Program.cs` `RegisterAreas()` method in alphabetical order (see `Program.cs` `IAreaSetup[] RegisterAreas()`)

## Implementation Guidelines

### 1. Azure Resource Manager Integration

When creating commands that interact with Azure services, you'll need to:

**Package Management:**

For **Resource Read Operations**:
- No additional packages required - `Azure.ResourceManager.ResourceGraph` is already included in the core project
- Include toolset-specific packages only for specialized ARM read operations that go beyond standard Resource queries.
    - Example: `<PackageReference Include="Azure.ResourceManager.Sql" />`

For **Resource Write Operations**:
- Add the appropriate Azure Resource Manager package to `Directory.Packages.props`
  - Example: `<PackageVersion Include="Azure.ResourceManager.Sql" Version="1.3.0" />`
- Add the package reference in `Azure.Mcp.Tools.{Toolset}.csproj`
  - Example: `<PackageReference Include="Azure.ResourceManager.Sql" />`
- **Version Consistency**: Ensure the package version in `Directory.Packages.props` matches across all projects
- **Build Order**: Add the package to `Directory.Packages.props` first, then reference it in project files to avoid build errors

**Service Base Class Selection:**
Choose the appropriate base class for your service based on the operations needed:

1. **For Azure Resource Read Operations** (recommended for resource management operations):
   - Inherit from `BaseAzureResourceService` for services that need to query Azure Resource Graph
   - Automatically provides `ExecuteResourceQueryAsync<T>()` and `ExecuteSingleResourceQueryAsync<T>()` methods
   - Handles subscription resolution, tenant lookup, and Resource Graph query execution
   - Example:
   ```csharp
   public class MyService(IAzureService azureService)
       : BaseAzureResourceService(azureService), IMyService
   {
       public async Task<ResourceQueryResults<MyResource>> ListResourcesAsync(
           string resourceGroup,
           string subscription,
           string? tenant = null,
           CancellationToken cancellationToken)
       {
           return await ExecuteResourceQueryAsync(
               "Microsoft.MyService/resources",
               resourceGroup,
               subscription,
               null,
               ConvertToMyResourceModel,
               tenant: tenant,
               cancellationToken: cancellationToken);
       }

       public async Task<MyResource?> GetResourceAsync(
           string resourceName,
           string resourceGroup,
           string subscription,
           string? tenant = null,
           CancellationToken cancellationToken)
       {
           return await ExecuteSingleResourceQueryAsync(
               "Microsoft.MyService/resources",
               resourceGroup,
               subscription,
               null,
               ConvertToMyResourceModel,
               additionalFilter: $"name =~ '{EscapeKqlString(resourceName)}'",
               tenant: tenant,
               cancellationToken: cancellationToken);
       }

       private static MyResource ConvertToMyResourceModel(JsonElement item)
       {
           var data = MyResourceData.FromJson(item);
           return new MyResource(
               Name: data.ResourceName,
               Id: data.ResourceId,
               // Map other properties...
           );
       }
   }
   ```

2. **For Azure Resource Write Operations**:
   - Inherit from `BaseAzureService` for services that use ARM clients directly
   - Use when you need direct ARM resource manipulation (create, update, delete)
   - Example:
   ```csharp
   public class MyService(IAzureService azureService)
       : BaseAzureService(azureService), IMyService
   {
       public async Task<MyResource> CreateResourceAsync(
           string subscription,
           string? tenant = null,
           CancellationToken cancellationToken)
       {
           var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
           // Use subscriptionResource for Azure Resource write operations
       }
   }
   ```

**API Pattern Discovery:**
- Study existing services (e.g., Sql, Postgres, Redis) to understand resource access patterns
- Use resource collections correctly
   - ✅ Good: `.GetSqlServers().GetAsync(serverName, cancellationToken: cancellationToken)`
   - ❌ Bad: `.GetSqlServerAsync(serverName, cancellationToken)`
- Check Azure SDK documentation for correct method signatures and property names

**CRITICAL: Verify SDK Property Names Before Implementation**

Azure SDK property names frequently differ from documentation or expected names. Always verify actual property names:

1. **Use IntelliSense First**: Let the IDE show you what's actually available
2. **Inspect Assemblies When Needed**: If you get compilation errors about missing properties:
   ```powershell
   # Find the SDK assembly
   $dll = Get-ChildItem -Path "c:\mcp" -Recurse -Filter "Azure.ResourceManager.*.dll" | Select-Object -First 1 -ExpandProperty FullName

   # Load and inspect types
   Add-Type -Path $dll
   [Azure.ResourceManager.Compute.Models.VirtualMachineExtensionInstanceView].GetProperties() | Select-Object Name, PropertyType
   ```

3. **Common Property Name Patterns**:
   - Extension types: `VirtualMachineExtensionInstanceViewType` (not `TypeHandlerType` or `TypePropertiesType`)
   - Time properties: Often use `StartOn`/`LastActionOn` (not `StartTime`/`LastActionTime`)
   - Date properties: May use `CreatedOn` (not `CreationDate` or `CreateDate`)
   - Location: Usually `Location.Name` or `Location.ToString()` (Location is an object, not a string)

4. **Properties That May Not Exist**:
   - `RollingUpgradePolicy.Mode` - Mode is on parent VMSS upgrade policy, not in rolling upgrade status
   - Nested policy properties may be at different hierarchy levels than documentation suggests
   - Some properties shown in REST API may not exist in .NET SDK models

5. **When Properties Don't Exist**:
   - Set values to `null` if the property truly doesn't exist in the data model
   - Don't try to derive missing data from other sources unless explicitly required
   - Document why a property is set to null in comments

**Common Azure Resource Read Operation Patterns:**
```csharp
// Resource Graph pattern (via BaseAzureResourceService)
var resources = await ExecuteResourceQueryAsync(
    "Microsoft.Sql/servers/databases",
    resourceGroup,
    subscription,
    null,
    ConvertToSqlDatabaseModel,
    additionalFilter: $"name =~ '{EscapeKqlString(databaseName)}'",
    tenant: tenant,
    cancellationToken: cancellationToken);

// Direct ARM client pattern - CRITICAL: Use GetResourceGroupAsync with await
var rgResource = await subscriptionResource.GetResourceGroupAsync(resourceGroup, cancellationToken);
var resource = await rgResource.Value.GetVirtualMachines().GetAsync(vmName, cancellationToken: cancellationToken);

// ❌ WRONG: This causes compilation errors
var resource = await subscriptionResource
    .GetResourceGroup(resourceGroup, cancellationToken)  // Missing Async and await
    .Value
    .GetVirtualMachines()
    .GetAsync(vmName, cancellationToken: cancellationToken);
```

**Property Access Issues:**
- Azure SDK property names may differ from expected names (e.g., `CreatedOn` not `CreationDate`)
- Check actual property availability using IntelliSense or SDK documentation
- Some properties are objects that need `.ToString()` conversion (e.g., `Location.ToString()`)
- Be aware of nullable properties and use appropriate null checks

**Dictionary Type Casting for Tags:**
Azure SDK often returns `IDictionary<string, string>` for Tags, but models expect `IReadOnlyDictionary<string, string>`:
```csharp
// ✅ Correct: Cast to IReadOnlyDictionary
Tags: data.Tags as IReadOnlyDictionary<string, string>

// ❌ Wrong: Direct assignment causes compilation error
Tags: data.Tags  // Error CS1503: cannot convert from IDictionary to IReadOnlyDictionary
```

**Compilation Error Resolution:**
- When you see `cannot convert from 'System.Threading.CancellationToken' to 'string'`, check method parameter order
- For `'SqlDatabaseData' does not contain a definition for 'X'`, verify property names in the actual SDK types
- Use existing service implementations as reference for correct property access patterns

**Specialized Resource Collection Patterns:**
Some Azure resources require specific collection access patterns:

```csharp
// ✅ Correct: Rolling upgrade status for VMSS
var upgradeStatus = await vmssResource.Value
    .GetVirtualMachineScaleSetRollingUpgrade()  // Get the collection
    .GetAsync(cancellationToken);  // Then get the latest

// ❌ Wrong: Method doesn't exist
var upgradeStatus = await vmssResource.Value
    .GetLatestVirtualMachineScaleSetRollingUpgradeAsync(cancellationToken);

// ✅ Correct: VMSS instances
var vms = await vmssResource.Value.GetVirtualMachineScaleSetVms().GetAllAsync(cancellationToken: cancellationToken);

// Pattern: Get{ResourceType}() returns collection, then .GetAsync(ResourceName, CancellationToken) or .GetAllAsync(CancellationToken)
```

### 2. Sovereign Cloud Support

All services **must** support sovereign clouds by default. Never hardcode cloud-specific endpoints.

#### Preferred: ARM-Managed Endpoints

When using `BaseAzureResourceService` or `CreateArmClientWithApiVersionAsync`, endpoints are configured automatically via `CloudConfiguration.ArmEnvironment`. No additional work is required:

```csharp
// Resource Graph queries and ARM write operations use the correct cloud endpoint automatically.
// Inheriting from BaseAzureResourceService is sufficient — no endpoint configuration needed.
public class MyService(IAzureService azureService)
    : BaseAzureResourceService(azureService), IMyService
{
    public async Task<ResourceQueryResults<MyResource>> ListResourcesAsync(
        string resourceGroup,
        string subscription,
        string? tenant = null,
        CancellationToken cancellationToken)
    {
        return await ExecuteResourceQueryAsync(
            "Microsoft.MyService/resources",
            resourceGroup,
            subscription,
            null,
            ConvertToModel,
            tenant: tenant,
            cancellationToken: cancellationToken);
    }
}
```

#### When Service-Specific Data Plane Endpoints Are Required

Some Azure services use data plane SDKs that require an explicit endpoint URL (e.g., Blob Storage, Table Storage, Cosmos DB, Azure Search). In these cases, **never hardcode the endpoint**. Instead, resolve it from `IAzureService.CloudConfiguration.CloudType` using a switch expression:

1. Ensure `IAzureService` is available in the service (it is already a dependency when inheriting from `BaseAzureService` or `BaseAzureResourceService`).
2. Add a private method that switches on `CloudType` and returns the cloud-correct URL.

```csharp
public class MyService(IAzureService azureService)
    : BaseAzureResourceService(azureService), IMyService
{
    private async Task<MyDataPlaneClient> CreateDataPlaneClientAsync(
        string resourceName,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = GetResourceEndpoint(resourceName);
        var options = AddDefaultPolicies(new MyClientOptions());
        options.Transport = new HttpClientTransport(AzureService.GetClient());
        return new MyDataPlaneClient(
            new Uri(endpoint),
            await GetCredential(tenant, cancellationToken),
            options);
    }

    private string GetResourceEndpoint(string resourceName)
    {
        return AzureService.CloudConfiguration.CloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud =>
                $"https://{resourceName}.service.core.windows.net",
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud =>
                $"https://{resourceName}.service.core.chinacloudapi.cn",
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud =>
                $"https://{resourceName}.service.core.usgovcloudapi.net",
            _ => $"https://{resourceName}.service.core.windows.net"
        };
    }
}
```

#### Rules Summary

| Scenario | Requirement |
|----------|-------------|
| Resource Graph or ARM operations (via `BaseAzureResourceService`) | ✅ Cloud-aware automatically — no extra steps |
| ARM write operations (via `CreateArmClientWithApiVersionAsync`) | ✅ Cloud-aware automatically — no extra steps |
| Data plane SDK requiring an explicit URL | ✅ Use `_azureService.CloudConfiguration.CloudType` switch |
| Any hardcoded `*.windows.net`, `*.azure.com`, `*.chinacloudapi.cn`, etc. | ❌ **Not allowed** — always use the switch pattern |

**Reference implementations**: `StorageService` (blob and table endpoints), `CosmosService`, `SearchService`, and `ConfidentialLedgerService`.

#### Anti-Patterns to Avoid

```csharp
// ❌ Hardcoded public-cloud endpoint
var client = new BlobServiceClient(
    new($"https://{account}.blob.core.windows.net"), credential, options);

// ❌ Hardcoded connection string
var connectionString = $"AccountEndpoint=https://{server}.documents.azure.com:443/;...";

// ✅ Cloud-aware endpoint via switch expression
var endpoint = GetBlobEndpoint(account);  // private helper using CloudType switch
var client = new BlobServiceClient(new(endpoint), credential, options);
```

### 3. Options Class

Options classes are flat POCOs with `[Option]` attributes. Registration and binding are handled automatically by `OptionBinder` — no manual `RegisterOptions` or `BindOptions` overrides needed.

```csharp
public class {Resource}{Operation}Options : ISubscriptionOption
{
    [Option(Description = "Description of the required option.")]
    public required string RequiredOption { get; set; }

    [Option(Description = "Description of the optional option.")]
    public string? OptionalOption { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
```

IMPORTANT:
- Options classes are **flat** — no inheritance hierarchy. Implement `ISubscriptionOption` if the command needs subscription support.
- `OptionBinder` registers and binds public writable properties marked with `[Option]` or `[OptionContainer<TContainer>]`. Unattributed properties are ignored.
- The `required` keyword marks an option as required by the CLI binder. Nullability does not make an option required: use nullable types for optional reference or value options, or an appropriate default for optional non-nullable value types.
- Only define properties that correspond to actually exposed CLI options for that specific command.
- Use consistent parameter names across services:
  - **CRITICAL**: Always use `subscription` (never `subscriptionId`) for subscription parameters - this allows the parameter to accept both subscription IDs and subscription names, which are resolved internally by `ISubscriptionResolver`
  - Use `resourceGroup` instead of `resourceGroupName`
  - Use constants on `OptionDescriptions` for commonly defined options
  - Create a similar constants class ,e.g. `KeyVaultOptionDescriptions` in the tools project if options appear on multiple commands
  - Use singular nouns for resource names (e.g., `server` not `serverName`)
  - **Remove unnecessary "-name" suffixes**: Use `--account` instead of `--account-name`, `--container` instead of `--container-name`, etc. Only keep "-name" when it provides necessary disambiguation (e.g., `--subscription-name` to distinguish from global `--subscription`)
  - Keep parameter names consistent with Azure SDK parameters when possible
  - If services share similar operations (e.g., ListDatabases), use the same parameter order and names

### Option Attribute Conventions

The `[Option]` attribute drives automatic option registration and binding via `OptionBinder`:

**Key Principles:**
- Options classes are **flat POCOs** — no class inheritance. Each command has its own options class.
- `OptionBinder` registers and binds public writable properties marked with `[Option]` or `[OptionContainer<TContainer>]`; unattributed properties are ignored.
- **Required vs optional** is driven by the `required` keyword (`RequiredMemberAttribute`), not nullability. Use `required` when callers must supply the option; use nullable types for optional values when omission must be distinguishable from a default.
- **No shared state**: Each command gets its own options instance per request — thread-safe by design.
- **Implement `ISubscriptionOption`** if the command needs optional `string? Subscription`. This enables post-processing by `SubscriptionCommand` and `ISubscriptionResolver`. Note: `ISubscriptionOption` only provides `Subscription` — add a separate `Tenant` property if the command accepts `--tenant`.
- **Implement additional option interfaces** (e.g., `IStorageAccountOption`) only when base command classes need type-safe access to specific properties for shared behavior like validation.
- **Validation** is done via `ValidateOptions(TOptions, ValidationResult)` override in the command class — not via `Command.Validators.Add`.
- **Telemetry-safe validation errors** must use `validationResult.AddError(message, telemetrySafeMessage)`. Never add or modify errors through the `ValidationResult.Errors` property; direct collection changes bypass telemetry-safe error tracking. See [Telemetry-safe validation errors](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#telemetry-safe-validation-errors).
- **No manual registration or binding**: Remove all `RegisterOptions`/`BindOptions` overrides. If you find yourself writing these, you're using the old pattern.

**Conventions:**
- **Name**: Derived automatically from the property name in kebab-case (e.g., `LocalFilePath` → `--local-file-path`). Specify `Name` only when the convention doesn't produce the desired name (e.g., `[Option(Name = "foobar", Description = "...")]` on `FooBar` gives `--foobar` instead of `--foo-bar`).
- **Required**: Driven by the `required` keyword (`RequiredMemberAttribute`). Use `required` on required options; use nullable types (`?`) for optional options.
- **Description**: Always required, passed using attribute properties: `[Option(Description = "description")]`.
- **Shared descriptions**: Use constants from `OptionDescriptions` (e.g., `OptionDescriptions.Subscription`, `OptionDescriptions.Tenant`).
- **Nested objects**: Use `[OptionContainer<TContainer>(Prefix = "prefix")]` on a property of a complex type. Its attributed child properties become `--prefix-child-name`. Example: a container with prefix `hello` and an attributed child named `World` produces `--hello-world`.
- **Property ordering**: List command-specific options first, then sink common/infrastructure options to the bottom in this order: `ResourceGroup`, `Subscription`, `Tenant`, `AuthMethod`. This keeps the most relevant options visible at a glance.

### Usage Patterns

**Pattern 1: Standard command with required and optional options**

The most common pattern — a command that needs some required parameters and some optional ones:

```csharp
public class {Resource}{Operation}Options : ISubscriptionOption
{
    [Option(Description = "The name of the Azure Storage account.")]
    public required string Account { get; set; }

    [Option(Description = "The name of the container within the storage account.")]
    public required string Container { get; set; }

    [Option(Description = "Optional filter expression.")]
    public string? Filter { get; set; }

    [Option(Description = OptionDescriptions.ResourceGroup)]
    public string? ResourceGroup { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
```

**Pattern 2: Command with mutually exclusive options**

When options are mutually exclusive, make them both optional in the POCO and validate in the command via `ValidateOptions`:

```csharp
public class MyCommandOptions : ISubscriptionOption
{
    [Option(Description = "First exclusive option.")]
    public string? EitherThis { get; set; }

    [Option(Description = "Second exclusive option.")]
    public string? OrThat { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}

// In the command class:
public override void ValidateOptions(MyCommandOptions options, ValidationResult validationResult)
{
    base.ValidateOptions(options, validationResult);

    var hasEitherThis = !string.IsNullOrWhiteSpace(options.EitherThis);
    var hasOrThat = !string.IsNullOrWhiteSpace(options.OrThat);

    if (!hasEitherThis && !hasOrThat)
    {
        const string message = "Either --either-this or --or-that must be provided.";
        validationResult.AddError(message, message);
    }

    if (hasEitherThis && hasOrThat)
    {
        const string message = "Cannot specify both --either-this and --or-that. Use only one.";
        validationResult.AddError(message, message);
    }
}
```

**Pattern 3: Command with enum/constrained options**

For options with a fixed set of valid values:

```csharp
public class MyCommandOptions : ISubscriptionOption
{
    [Option(Description = "The output format.")]
    public required string Format { get; set; }  // Validated in ValidateOptions

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}

// In the command class:
public override void ValidateOptions(MyCommandOptions options, ValidationResult validationResult)
{
    base.ValidateOptions(options, validationResult);

    if (!new[] { "json", "table", "csv" }.Contains(options.Format, StringComparer.OrdinalIgnoreCase))
    {
        const string message = "--format must be one of: json, table, csv.";
        validationResult.AddError(message, message);
    }
}
```

#### Telemetry-safe validation errors

Always use `ValidationResult.AddError(message, telemetrySafeMessage)` for every validation error, including static messages and shared base-command validation. A static caller message without tool parameter values is telemetry-safe and can be used for both arguments. Fixed option names and allowed values are fine:

```csharp
const string message = "--format must be one of: json, table, or csv.";
validationResult.AddError(message, message);
```

If an existing caller message includes any tool parameter value, use a separate static telemetry message instead. Any parameter can contain sensitive data, even if it is normally considered non-sensitive:

```csharp
validationResult.AddError(callerMessage, "Invalid format option.");
```

The first message is returned to the caller unchanged; only the second is used for failure telemetry. The telemetry message must be static and non-empty. Never include option values, resource identifiers, secrets, or exception text in it. Caller messages must not expose secrets either.

Do not use the `Errors` property to add, replace, remove, or reorder errors, even when the caller message is static. Direct collection changes bypass the tracked caller/telemetry message pairs. If any error is untracked or the collection no longer matches those pairs, `TelemetrySafeMessage` falls back to `"Invalid options."` for the entire validation result, losing the specific telemetry-safe failure reasons. This also applies if a base validator adds an untracked error. Existing direct writes remain compatible with caller-facing validation, but must not be copied into new code.

Test custom validation by asserting both the caller-facing errors and `TelemetrySafeMessage`, including that supplied values do not appear in telemetry.

**Pattern 4: Options with interface constraints for shared base command behavior**

When base commands need type-safe access to specific options, define small interfaces:

```csharp
public interface IStorageAccountOption
{
    string Account { get; }
}

public interface IContainerOption : IStorageAccountOption
{
    string Container { get; }
}
```

The concrete options class implements these interfaces while remaining flat:

```csharp
public class BlobUploadOptions : ISubscriptionOption, IContainerOption
{
    [Option(Description = "The name of the Azure Storage account.")]
    public required string Account { get; set; }

    [Option(Description = "The name of the container within the storage account.")]
    public required string Container { get; set; }

    [Option(Description = "The blob name/path within the container.")]
    public required string Blob { get; set; }

    [Option(Description = "The local file path to read content from.")]
    public required string LocalFilePath { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
```

**Pattern 5: Options for list/query commands with optional filtering**

Commands that list resources with optional narrowing:

```csharp
public class StorageAccountListOptions : ISubscriptionOption
{
    [Option(Description = OptionDescriptions.ResourceGroup)]
    public string? ResourceGroup { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}
```

**Key Benefits:**
- **Flat and readable**: All options visible in one file — no hunting through a class hierarchy
- **Composable**: Options can implement multiple interfaces without rigid single-inheritance trees
- **Automatic**: `OptionBinder` handles registration and binding — no manual `RegisterOptions`/`BindOptions`
- **Type-safe**: `required` keyword enforces required options at compile time; `OptionBinder` validates presence at runtime
- **Consistent**: Same pattern as `SubscriptionCommand` using `ISubscriptionOption`
- **Per-command accuracy**: Each options class declares exactly what that command needs — nullability reflects actual usage, not shared base class compromises

### 4. Command Class

All `CommandMetadata` properties are required. Choose `OperationPlane` to match the APIs the tool acts against.

**CRITICAL: Using Statements**
Ensure all necessary using statements are included:

```csharp
using System.Net;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Core.Commands.Subscription;       // REQUIRED: For SubscriptionCommand<TOptions, TResult>
using Azure.Mcp.Core.Services.Azure.Subscription;  // REQUIRED: For ISubscriptionResolver
using Azure.Mcp.Tools.{Toolset}.Models;
using Azure.Mcp.Tools.{Toolset}.Options;           // REQUIRED: For options classes
using Azure.Mcp.Tools.{Toolset}.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

[CommandMetadata(
    Id = "<GUID>",
    Name = "operation",
    Title = "Human Readable Title",
    Description = """
        Detailed description of what the command does.
        Returns description of return format.
          Required options:
        - list required options
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,    // Set to true for tools that modify resources
    OpenWorld = true,       // Set to false for tools whose domain of interaction is closed and well-defined
    Idempotent = true,      // Set to false for tools that are not idempotent
    ReadOnly = true,        // Set to false for tools that modify resources
    Secret = false,         // Set to true for tools that may return sensitive information
    LocalRequired = false)] // Set to true for tools requiring local execution/resources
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

    // No RegisterOptions or BindOptions overrides needed — OptionBinder handles this via [Option] attributes

    // Optional: Override ValidateOptions for custom validation beyond required/optional checks
    public override void ValidateOptions({Resource}{Operation}Options options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);  // checks --subscription
        // Add custom validation if needed
    }

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, {Resource}{Operation}Options options, CancellationToken cancellationToken)
    {
        // Options are already bound and validated — just use them directly
        try
        {
            context.Activity?.WithSubscriptionTag(options);

            // Call service operation(s) with required parameters
            var results = await _service.{Operation}(
                options.RequiredOption,   // Required options are non-nullable (no ! needed)
                options.OptionalOption,   // Optional options are nullable
                options.Subscription!,   // From ISubscriptionOption (resolved by ISubscriptionResolver)
                cancellationToken);      // Passed in ExecuteAsync

            // Set results if any were returned
            // For enumerable returns, coalesce null into an empty enumerable.
            SetResult(context, new(results ?? []));
        }
        catch (Exception ex)
        {
            // Log error with all relevant context
            _logger.LogError(ex, "Error in {Operation}. Required: {Required}, Optional: {Optional}",
                Name, options.RequiredOption, options.OptionalOption);
            HandleException(context, ex);
        }

        return context.Response;
    }

    // Implementation-specific error handling, only implement if this differs from base class behavior
    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            "Resource not found. Verify the resource exists and you have access.",
        Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            $"Authorization failed accessing the resource. Details: {reqEx.Message}",
        Azure.RequestFailedException reqEx => reqEx.Message,
        _ => base.GetErrorMessage(ex)
    };

    // Implementation-specific status code retrieval, only implement if this differs from base class behavior
    protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
    {
        Azure.RequestFailedException reqEx => (HttpStatusCode)reqEx.Status,
        _ => base.GetStatusCode(ex)
    };

    // Strongly-typed result records
    public record {Resource}{Operation}CommandResult(List<ResultType> Results);
}
```

Key differences from the old pattern:
- **Base class**: `SubscriptionCommand<TOptions, TResult>` (two generics) instead of `Base{Toolset}Command<TOptions>`
- **Constructor**: Inject `ISubscriptionResolver` and pass to base
- **No `RegisterOptions`/`BindOptions`**: `OptionBinder` handles this automatically via `[Option]` attributes
- **`ExecuteAsync` signature**: Takes `TOptions` directly instead of `ParseResult` — options are pre-bound and pre-validated
- **No `Validate()` call**: Validation is handled before `ExecuteAsync` is called. Use `ValidateOptions` override for custom validation.
- **Structured output**: Override `ResultTypeInfo` with the source-generated type for `TResult` and use `SetResult` for success. When the server's `--structured-output-mode` enables structured output, the same type supplies `outputSchema` and `structuredContent`; see [`docs/output-schema-migration.md`](https://github.com/microsoft/mcp/blob/main/docs/output-schema-migration.md).

### Tool ID

The `Id` is a unique GUID given to each tool that can be used to uniquely identify it from every other tool.

### ToolMetadata Properties

The `ToolMetadata` class provides behavioral characteristics that help MCP clients understand how commands operate. Set these properties carefully based on your command's actual behavior:

#### OpenWorld Property
- **`true`**: Command may interact with an "open world" of external entities where the domain is unpredictable or dynamic
- **`false`**: Command's domain of interaction is closed and well-defined

**Important:** Most Azure resource commands use `OpenWorld = false` because they operate within the well-defined domain of Azure Resource Manager APIs, even though the specific resources may vary. Only use `OpenWorld = true` for commands that interact with truly unpredictable external systems.

**Examples:**
- **Closed World (`false`)**: Azure resource queries (storage accounts, databases, VMs), schema definitions, best practices guides, static documentation - these all operate within well-defined APIs and return structured data
- **Open World (`true`)**: Commands that interact with unpredictable external systems or unstructured data sources outside of Azure's control

```csharp
// Closed world - Most Azure commands
OpenWorld = false,   // Storage account get, database queries, resource discovery, Bicep schemas, best practices

// Open world - Truly unpredictable domains (rare)
OpenWorld = true,    // External web scraping, unstructured data sources, unpredictable third-party systems
```

#### Destructive Property
- **`true`**: Command may delete, modify, or destructively alter resources in a way that could cause data loss or irreversible changes
- **`false`**: Command is safe and will not cause destructive changes to resources

**Examples:**
- **Destructive (`true`)**: Commands that delete resources, modify configurations, reset passwords, purge data, or perform destructive operations
- **Non-Destructive (`false`)**: Commands that only read data, list resources, show configurations, or perform safe operations

```csharp
// Destructive operations
Destructive = true,     // Delete database, reset keys, purge storage, modify critical settings

// Safe operations
Destructive = false,    // List resources, show configuration, query data, get status
```

#### Idempotent Property
- **`true`**: Command can be safely executed multiple times with the same parameters and will produce the same result without unintended side effects
- **`false`**: Command may produce different results or side effects when executed multiple times

**Examples:**
- **Idempotent (`true`)**: Commands that set configurations to specific values, create resources with fixed names (when "already exists" is handled gracefully), or perform operations that converge to a desired state
- **Non-Idempotent (`false`)**: Commands that create resources with generated names, append data, increment counters, or perform operations that accumulate effects

```csharp
// Idempotent operations
Idempotent = true,      // Set configuration value, create named resource (with proper handling), list resources

// Non-idempotent operations
Idempotent = false,     // Generate new keys, create resources with auto-generated names, append logs
```

#### ReadOnly Property
- **`true`**: Command only reads or queries data without making any modifications to resources or state
- **`false`**: Command may modify, create, update, or delete resources or change system state

**Examples:**
- **Read-Only (`true`)**: Commands that list resources, show configurations, query databases, get status information, or retrieve data
- **Not Read-Only (`false`)**: Commands that create, update, delete resources, modify settings, or change any system state

```csharp
// Read-only operations
ReadOnly = true,        // List accounts, show database schema, query data, get resource properties

// Write operations
ReadOnly = false,       // Create resources, update configurations, delete items, modify settings
```

#### Secret Property
- **`true`**: Command may return sensitive information such as credentials, keys, connection strings, or other confidential data that should be handled with care
- **`false`**: Command returns non-sensitive information that is safe to log or display

**Examples:**
- **Secret (`true`)**: Commands that retrieve access keys, connection strings, passwords, certificates, or other credentials
- **Non-Secret (`false`)**: Commands that return public information, resource lists, configurations without sensitive data, or status information

```csharp
// Commands returning sensitive data
Secret = true,          // Get storage account keys, show connection strings, retrieve certificates

// Commands returning public data
Secret = false,         // List public resources, show non-sensitive configuration, get resource status
```

#### LocalRequired Property
- **`true`**: Command requires local execution environment, local resources, or tools that must be installed on the client machine
- **`false`**: Command can execute remotely and only requires network access to Azure services

**Examples:**
- **Local Required (`true`)**: Commands that use local tools (Azure CLI, Docker, npm), access local files, or require specific local environment setup
- **Remote Capable (`false`)**: Commands that only make API calls to Azure services and can run in any environment with network access

```csharp
// Commands requiring local resources
LocalRequired = true,   // Azure CLI wrappers, local file operations, tools requiring local installation

// Pure cloud API commands
LocalRequired = false,  // Azure Resource Manager API calls, cloud service queries, remote operations
```

Guidelines:
- Commands returning array payloads return an empty array (`[]`) if the service returned a null or empty array.
- Fully declare `ToolMetadata` properties even if they are using the default value.
- Only override `GetErrorMessage` and `GetStatusCode` if the logic differs from the base class definition.

### 5. Service Interface and Implementation

Each toolset has its own service interface that defines the methods that commands will call. The interface will have an implementation that contains the actual logic.

```csharp
public interface I<Toolset>Service
{
    ...
}
```

```csharp
public class <Toolset>Service(IAzureService azureService, ICacheService cacheService) : BaseAzureService(azureService), I<Toolset>Service
{
   ...
}
```

### Method Signature Consistency

All interface methods should follow consistent formatting with proper line breaks and parameter alignment. All async methods must include a `CancellationToken` parameter as the final method argument:

```csharp
// Correct formatting - parameters aligned with line breaks
Task<List<string>> GetStorageAccounts(
    string subscription,
    string? tenant = null,
    CancellationToken cancellationToken = default);

// Incorrect formatting - all parameters on single line
Task<List<string>> GetStorageAccounts(string subscription, string? tenant = null, CancellationToken cancellationToken = default);

// Incorrect - missing CancellationToken parameter
Task<List<string>> GetStorageAccounts(
    string subscription,
    string? tenant = null);
```

**Formatting Rules:**
- Parameters indented and aligned
- Add blank lines between method declarations for visual separation
- Maintain consistent indentation across all methods in the interface

#### CancellationToken Requirements

**All async methods must include a `CancellationToken` parameter as the final method argument.** This ensures that operations can be cancelled properly and is enforced by the [CA2016 analyzer](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2016).

**Service Interface Requirements:**
```csharp
public interface IMyService
{
    Task<List<MyResource>> ListResourcesAsync(
        string subscription,
        CancellationToken cancellationToken);

    Task<MyResource?> GetResourceAsync(
        string resourceName,
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default);
}
```

**Service Implementation Requirements:**
- Pass the `CancellationToken` parameter to all async method calls
- Use `cancellationToken: cancellationToken` when calling Azure SDK methods
- Use `.WithCancellation(cancellationToken)` when iterating over async enumerables with `await foreach`
- Always include `CancellationToken cancellationToken` as the final parameter (only use a default value if and only if other parameters have default values)
- Force callers to explicitly provide a CancellationToken
- Never pass `CancellationToken.None` or `default` as a value to a `CancellationToken` method parameter

**Example - Async Enumerable Pattern:**
```csharp
// ✅ Correct: Use .WithCancellation() for async enumerables
var subscription = _armClient.GetSubscriptionResource(new($"/subscriptions/{_subscriptionId}"));
await foreach (var resourceGroup in subscription.GetResourceGroups().WithCancellation(cancellationToken))
{
    return resourceGroup.Data.Name;
}

// ❌ Wrong: Missing .WithCancellation()
var subscription = _armClient.GetSubscriptionResource(new($"/subscriptions/{_subscriptionId}"));
await foreach (var resourceGroup in subscription.GetResourceGroups())
{
    return resourceGroup.Data.Name;
}
```

**Unit Testing Requirements:**
- **Mock setup**: Use `Arg.Any<CancellationToken>()` for CancellationToken parameters in mock setups
- **Product code invocation**: Use `TestContext.Current.CancellationToken` when invoking product code from unit tests
- Never pass `CancellationToken.None` or `default` as a value to a `CancellationToken` method parameter

Example:
```csharp
// Mock setup in unit tests
Service.GetResourceAsync(
    Arg.Any<string>(),
    Arg.Any<string>(),
    Arg.Any<string>(),
    Arg.Any<string?>(),
    Arg.Any<CancellationToken>())
    .Returns(mockResource);

// Invoking product code in unit tests
var result = await Service.GetResourceAsync(
    "test-resource",
    "test-subscription",
    "test-rg",
    null,
    TestContext.Current.CancellationToken);
```

### Long-running operations

Long-running operations (at this time) don't offer the ability to configure polling intervals, and even if they were
able to there is a limit on how small of a polling interval can be used. Due to this, to prevent long-running operations
with a significant number of polls from wasting CPU time waiting during testing, all long-running operations should use
a two call pattern. The first call is the service method starting the polling operation, that should pass
`WaitUntil.Started` to simply begin the operation. Then waiting for completion should call
`BaseAzureService.WaitForLroCompletionAsync` to wait for completion in a way that testing can ignore the polling
interval to prevent CPU wait loops that aren't necessary when playback testing.

```csharp
var lroOperation = Service.LroAsync(WaitUntil.Started, cancellationToken);
await WaitForLroCompletionAsync(lroOperation, cancellationToken);
```

### 6. Base Service Command Classes

Each toolset may have base command classes that provide shared behavior (validation, error handling, etc.) across related commands. In the new two-generic pattern, these use **interface constraints** on `TOptions` instead of options class inheritance.

**If a base command class only existed to add `RegisterOptions`/`BindOptions`**, remove it entirely. The concrete command directly extends `SubscriptionCommand<TOptions, TResult>`.

**If a base command class provides real shared behavior** (validation, error handling, etc.), keep it and use the interface constraint pattern:

```csharp
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Tools.{Toolset}.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;

namespace Azure.Mcp.Tools.{Toolset}.Commands;

// Option interfaces for shared concerns
public interface I{Toolset}AccountOption
{
    string Account { get; }
}

public interface I{Resource}Option : I{Toolset}AccountOption
{
    string {Resource}Name { get; }
}

// Base command with interface constraint — provides shared behavior
public abstract class Base{Toolset}Command<
    [DynamicallyAccessedMembers(TrimAnnotations.CommandAnnotations)] TOptions, TResult>(
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<TOptions, TResult>(subscriptionResolver)
    where TOptions : class, ISubscriptionOption, I{Toolset}AccountOption
{
    // Shared validation using options.Account with type safety
    public override void ValidateOptions(TOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        // Shared validation logic using options.Account
    }
}

// Deeper layer with additional interface constraint
public abstract class Base{Resource}Command<
    [DynamicallyAccessedMembers(TrimAnnotations.CommandAnnotations)] TOptions, TResult>(
    ISubscriptionResolver subscriptionResolver)
    : Base{Toolset}Command<TOptions, TResult>(subscriptionResolver)
    where TOptions : class, ISubscriptionOption, I{Resource}Option
{
    public override void ValidateOptions(TOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        // Shared resource-level validation using options.{Resource}Name
    }
}

// Service implementation example with subscription resolution
public class {Toolset}Service(IAzureService azureService)
    : BaseAzureService(azureService), I{Toolset}Service
{
    public async Task<{Resource}> GetResourceAsync(
        string subscription,
        string resourceGroup,
        string resourceName,
        string? tenant = null,
        CancellationToken cancellationToken)
    {
        // Always use Azure service for resolution
        var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);

        var resourceGroupResource = await subscriptionResource
            .GetResourceGroupAsync(resourceGroup, cancellationToken);
        // Continue with resource access...
    }
}
```

Key differences from the old pattern:
- **Two-generic base classes**: `Base{Toolset}Command<TOptions, TResult>` instead of `Base{Toolset}Command<TOptions>`
- **Interface constraints**: `where TOptions : class, ISubscriptionOption, I{Toolset}AccountOption` instead of `where TOptions : Base{Toolset}Options, new()`
- **No `RegisterOptions`/`BindOptions`**: Shared behavior is expressed through `ValidateOptions` overrides
- **Constructor injects `ISubscriptionResolver`**: Passed to the base `SubscriptionCommand`
- **Options stay flat**: Concrete options implement interfaces but don't use class inheritance

### 7. Unit Tests

Unit tests follow a standardized pattern that tests initialization, validation, and execution.

**IMPORTANT**: Tests for commands that extend `SubscriptionCommand<TOptions, TResult>` must inherit from `SubscriptionCommandUnitTestsBase<TCommand, TService>` instead of `CommandUnitTestsBase`. This base class automatically registers a mock `ISubscriptionResolver` in DI.

> **Without `SubscriptionCommandUnitTestsBase`**, DI will fail at runtime with "Unable to resolve service for type `ISubscriptionResolver`".

> **Prefer string args over constructing options directly.** Using `ExecuteCommandAsync("--account", ...)` tests the full pipeline: `[Option]` attribute registration, `OptionBinder` parsing, and `SubscriptionResolver` post-processing.

```csharp
public class {Resource}{Operation}CommandTests : SubscriptionCommandUnitTestsBase<{Resource}{Operation}Command, I{Toolset}Service>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        var command = Command.GetCommand();
        Assert.Equal("operation", command.Name);
        Assert.NotNull(command.Description);
        Assert.NotEmpty(command.Description);
    }

    [Theory]
    [InlineData("--required value", true)]
    [InlineData("--optional-param value --required value", true)]
    [InlineData("", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        if (shouldSucceed)
        {
            Service.{Operation}(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
                .Returns([]);
        }

        // Act
        var response = await ExecuteCommandAsync(args);

        // Assert
        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (shouldSucceed)
        {
            Assert.NotNull(response.Results);
            Assert.Equal("Success", response.Message);
        }
        else
        {
            Assert.Contains("required", response.Message.ToLower());
        }
    }

    [Fact]
    public async Task ExecuteAsync_DeserializationValidation()
    {
        // Arrange
        Service.{Operation}(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync({argsArray});

        // Assert
        var result = ValidateAndDeserializeResponse(
            response,
            {Toolset}JsonContext.Default.{Operation}CommandResult,
            expectedStatus: HttpStatusCode.OK); // expectedStatus defaults to OK, omit if expecting OK.

        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        Service.{Operation}(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync("--required", "value");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }
}
```

Guidelines:
- Use `{Toolset}JsonContext.Default.{Operation}CommandResult` when deserializing JSON to a response result model. Do not define custom models for serialization.
   - ✅ Good: `JsonSerializer.Deserialize(json, {Toolset}JsonContext.Default.{Operation}CommandResult)`
   - ❌ Bad: `JsonSerializer.Deserialize<TestModel>(json)`
- When using argument matchers for a specific value use `Arg.Is(<Value>)` or use the value directly as it is cleaner than `Arg.Is<T>(Predicate<T>)`.
   - ✅ Good: `_service.{Operation}(Arg.Is(value)).Returns(return)`
   - ✅ Good: `_service.{Operation}(value).Returns(return)`
   - ❌ Bad: `_service.{Operation}(Arg.Is<T>(t => t == value)).Returns(return)`
- CancellationToken in mocks: Always use `Arg.Any<CancellationToken>()` for CancellationToken parameters when setting up mocks
- CancellationToken in product code invocation: When invoking real product code objects in unit tests, use `TestContext.Current.CancellationToken` for the CancellationToken parameter
- If any test mutates environment variables, to prevent conflicts between tests, the test project must:
  - Reference project `$(RepoRoot)core\Azure.Mcp.Core\tests\Azure.Mcp.Tests\Azure.Mcp.Tests.csproj`
  - Include an `AssemblyAttributes.cs` file with the following contents :
    ```csharp
    [assembly: Azure.Mcp.Tests.Helpers.ClearEnvironmentVariablesBeforeTest]
    [assembly: Xunit.CollectionBehavior(Xunit.CollectionBehavior.CollectionPerAssembly)]
    ```

### 8. Live Tests

Live tests **must** inherit from `RecordedCommandTestsBase` and use test fixtures. All live tests are required to be recorded for playback. See [`/docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md) for the full recording workflow.

```csharp
public class {Toolset}CommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    [Fact]
    public async Task Should_{Operation}_{Resource}()
    {
        var result = await CallToolAsync(
            "{toolset}_{resource}_{operation}",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var items = result.AssertProperty("items");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }
}
```

Guidelines:
- Supply MCP option values in the parameter dictionary, not as a CLI argument string. Adapt the result assertions to the actual tool response.
- In every test of a `LocalRequired = true` tool, call `AssertLocalToolIsUnavailableInHttpMode(toolName)` and return early when it returns `true`.
- Create `assets.json` beside the live test project if needed, use `IHttpClientFactory.CreateClient()` for service HTTP clients, set `.testsettings.json` to `Record`, inspect recordings, verify in `Playback`, then push them as described in [`docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md).
- When validating JSON for an expected property use `JsonElement.AssertProperty`.
- When validating JSON for a conditional property use `JsonElement.TryGetProperty` in an if-clause.

### 9. Command Registration

```csharp
private CommandGroup RegisterCommands(IServiceProvider serviceProvider)
{
    var service = new CommandGroup("{Toolset}", "{Toolset} operations description");

    var resource = new CommandGroup("{resource}", "{Resource} operations description");
    service.AddSubGroup(resource);

    resource.AddCommand<{Resource}{Operation}Command>(serviceProvider);

    return service;
}
```

**IMPORTANT**: Use lowercase concatenated or dash-separated names. Command group names cannot contain underscores.
- ✅ Good: `"entraadmin"`, `"resourcegroup"`, `"storageaccount"`, `"entra-admin"`
- ❌ Bad: `"entra_admin"`, `"resource_group"`, `"storage_account"`

### 10. Toolset Registration
```csharp
private static IToolsetSetup[] RegisterAreas()
{
    return [
        // Register core toolsets
        new Azure.Mcp.Tools.AzureBestPractices.AzureBestPracticesSetup(),
        new Azure.Mcp.Tools.Extension.ExtensionSetup(),

        // Register Azure service toolsets
        new Azure.Mcp.Tools.{Toolset}.{Toolset}Setup(),
        new Azure.Mcp.Tools.Storage.StorageSetup(),
    ];
}
```

The area/toolset list in `RegisterAreas()` must remain alphabetically sorted (excluding the fixed conditional AOT exclusion block guarded by `#if !BUILD_NATIVE`).

### 11. JSON Serialization Context

All models and command result record types returned in `Response.Results` must be registered in a source-generated JSON context for AOT safety and performance.

Create (or update) a `{Toolset}JsonContext` file (common location: `src/Commands/{Toolset}JsonContext.cs` or within `Commands` folder) containing:

```csharp
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.{Toolset}.Commands.{Resource};
using Azure.Mcp.Tools.{Toolset}.Models;

[JsonSerializable(typeof({Resource}{Operation}Command.{Resource}{Operation}CommandResult))]
[JsonSerializable(typeof(YourModelType))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
internal partial class {Toolset}JsonContext : JsonSerializerContext;
```

Usage inside a command when assigning results:

```csharp
public override JsonTypeInfo<{Resource}{Operation}CommandResult>? ResultTypeInfo =>
    {Toolset}JsonContext.Default.{Resource}{Operation}CommandResult;

// In ExecuteAsync, after obtaining results:
SetResult(context, new(results));
```

Guidelines:
- Only include types actually serialized as top-level result payloads
- Keep attribute list minimal but complete
- Use one context per toolset (preferred) unless size forces logical grouping
- Ensure filename matches class for navigation (`{Toolset}JsonContext.cs`)
- Keep `JsonSerializable` sorted based on the `typeof` model name.

## Error Handling

Commands in Azure MCP follow a standardized error handling approach using the base `HandleException` method inherited from `BaseCommand`. Here are the key aspects:

### 1. Status Code Mapping
The base implementation returns InternalServerError for all exceptions by default:
```csharp
protected virtual HttpStatusCode GetStatusCode(Exception ex) => HttpStatusCode.InternalServerError;
```

Commands should override this to provide appropriate status codes:
```csharp
protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
{
    Azure.RequestFailedException reqEx => (HttpStatusCode)reqEx.Status,  // Use Azure-reported status
    Azure.Identity.AuthenticationFailedException => HttpStatusCode.Unauthorized,   // Unauthorized
    ValidationException => HttpStatusCode.BadRequest,    // Bad request
    _ => base.GetStatusCode(ex) // Fall back to InternalServerError
};
```

### 2. Error Message Formatting
The base implementation returns the exception message:
```csharp
protected virtual string GetErrorMessage(Exception ex) => ex.Message;
```

Commands should override this to provide user-actionable messages:
```csharp
protected override string GetErrorMessage(Exception ex) => ex switch
{
    Azure.Identity.AuthenticationFailedException authEx =>
        $"Authentication failed. Please run 'az login' to sign in. Details: {authEx.Message}",
    Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
        "Resource not found. Verify the resource name and that you have access.",
    Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
        $"Access denied. Ensure you have appropriate RBAC permissions. Details: {reqEx.Message}",
    Azure.RequestFailedException reqEx => reqEx.Message,
    _ => base.GetErrorMessage(ex)
};
```

### 3. Response Format
The base `HandleException` method in BaseCommand handles the response formatting:
```csharp
protected virtual void HandleException(CommandContext context, Exception ex)
{
    context.Activity?.SetStatus(ActivityStatusCode.Error);

    var response = context.Response;
    var result = new ExceptionResult(
        Message: ex.Message,
        StackTrace: ex.StackTrace,
        Type: ex.GetType().Name);

    response.Status = GetStatusCode(ex);
    response.Message = GetErrorMessage(ex) + ". To mitigate this issue, please refer to the troubleshooting guidelines here at https://aka.ms/azmcp/troubleshooting.";
    response.Results = ResponseResult.Create(result, JsonSourceGenerationContext.Default.ExceptionResult);
}
```

Commands should call `HandleException(context, ex)` in their catch blocks.

### 4. Service-Specific Errors
Commands should override error handlers to add service-specific mappings:
```csharp
protected override string GetErrorMessage(Exception ex) => ex switch
{
    // Add service-specific cases
    ResourceNotFoundException =>
        "Resource not found. Verify name and permissions.",
    ServiceQuotaExceededException =>
        "Service quota exceeded. Request quota increase.",
    _ => base.GetErrorMessage(ex) // Fall back to base implementation
};
```

### 5. Error Context Logging
Always log errors with relevant context information:
```csharp
catch (Exception ex)
{
    _logger.LogError(ex, "Error in {Operation}. Subscription: {Subscription}", Name, options.Subscription);
    HandleException(context, ex);
}
```

**DO NOT** log `{@Options}` as this may log sensitive information. Only log parameters that are known to be safe.

### 6. Common Error Scenarios to Handle

1. **Authentication/Authorization**
   - Azure credential expiry
   - Missing RBAC permissions
   - Invalid connection strings

2. **Validation**
   - Missing required parameters
   - Invalid parameter formats
   - Conflicting options

3. **Resource State**
   - Resource not found
   - Resource locked/in use
   - Invalid resource state

4. **Service Limits**
   - Throttling/rate limits
   - Quota exceeded
   - Service capacity

5. **Network/Connectivity**
   - Service unavailable
   - Request timeouts
   - Network failures

## Testing Requirements

### Unit Tests
Core test cases for every command:
```csharp
[Theory]
[InlineData("", false, "Missing required options")]  // Validation
[InlineData("--param invalid", false, "Invalid format")] // Input format
[InlineData("--param value", true, null)]  // Success case
public async Task ExecuteAsync_ValidatesInput(
    string args, bool shouldSucceed, string expectedError)
{
    var response = await ExecuteCommandAsync(args);
    Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
    if (!shouldSucceed)
        Assert.Contains(expectedError, response.Message);
}

[Fact]
public async Task ExecuteAsync_HandlesServiceError()
{
    // Arrange
    Service.Operation().ThrowsAsync(new ServiceException("Test error"));

    // Act
    var response = await ExecuteCommandAsync("--param", "value");

    // Assert
    Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
    Assert.Contains("Test error", response.Message);
    Assert.Contains("troubleshooting", response.Message);
}
```

**Running Tests Efficiently:**
When developing new commands, run only your specific tests to save time:
```bash
# Run all tests from the test project directory:
pushd ./tools/Azure.Mcp.Tools.YourToolset/tests/Azure.Mcp.Tools.YourToolset.Tests

# Run only tests for your specific command class
dotnet test --filter "FullyQualifiedName~YourCommandNameTests" --verbosity normal

# Example: Run only SQL AD Admin tests
dotnet test --filter "FullyQualifiedName~EntraAdminListCommandTests" --verbosity normal

# Run all tests for a specific toolset
dotnet test --verbosity normal
```

### Live Tests

Azure service commands requiring test resource deployment must add a bicep template, `tests/test-resources.bicep`, to their toolset directory. Additionally, all Azure service commands must include a `test-resources-post.ps1` file in the same directory, even if it contains only the basic template without custom logic. See `/tools/Azure.Mcp.Tools.Storage/tests/test-resources.bicep` and `/tools/Azure.Mcp.Tools.Storage/tests/test-resources-post.ps1` for canonical examples.

All live tests **must** be recorded for playback using `RecordedCommandTestsBase`. See [`/docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md) for the full recording workflow, sanitizer configuration, and migration guide.

Tools marked `LocalRequired = true` are not exposed by the remote HTTP server. In every test for such a tool in a class extending `RecordedCommandTestsBase`, call the inherited helper before exercising the tool and return early when it reports HTTP mode:

```csharp
if (await AssertLocalToolIsUnavailableInHttpMode("{toolset}_{resource}_{operation}"))
{
    return;
}
```

The helper asserts that the tool is unavailable in HTTP mode. Use it instead of repeating environment detection and unavailable-tool assertions in each toolset.

#### Live Test Resource Infrastructure

**1. Create Toolset Bicep Template (`/tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep`)**

Follow this pattern for your toolset's infrastructure:

```bicep
targetScope = 'resourceGroup'

@minLength(3)
@maxLength(17)  // Adjust based on service naming limits
@description('The base resource name. Service names have specific length restrictions.')
param baseName string = resourceGroup().name

@description('The client OID to grant access to test resources.')
param testApplicationOid string = deployer().objectId

// The test infrastructure will only provide baseName and testApplicationOid.
// Any additional parameters are for local deployments only and require default values.

@description('The location of the resource. By default, this is the same as the resource group.')
param location string = resourceGroup().location

// Main service resource
resource serviceResource 'Microsoft.{Provider}/{resourceType}@{apiVersion}' = {
  name: baseName
  location: location
  properties: {
    // Service-specific properties
  }

  // Child resources (databases, containers, etc.)
  resource testResource 'childResourceType@{apiVersion}' = {
    name: 'test{resource}'
    properties: {
      // Test resource properties
    }
  }
}

// Role assignment for test application
resource serviceRoleDefinition 'Microsoft.Authorization/roleDefinitions@2018-01-01-preview' existing = {
  scope: subscription()
  // Use appropriate built-in role for your service
  // See https://learn.microsoft.com/azure/role-based-access-control/built-in-roles
  name: '{role-guid}'
}

resource appServiceRoleAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceRoleDefinition.id, testApplicationOid, serviceResource.id)
  scope: serviceResource
  properties: {
    principalId: testApplicationOid
    roleDefinitionId: serviceRoleDefinition.id
    description: '{Role Name} for testApplicationOid'
  }
}

// Outputs for test consumption
output serviceResourceName string = serviceResource.name
output testResourceName string = serviceResource::testResource.name
// Add other outputs as needed for tests
```

**Key Bicep Template Requirements:**
- Use `baseName` parameter with appropriate length restrictions
- Include `testApplicationOid` for RBAC assignments
- Deploy test resources (databases, containers, etc.) needed for integration tests
- Assign appropriate built-in roles to the test application
- Output resource names and identifiers for test consumption

**Cost and Resource Considerations:**
- Use minimal SKUs (Basic, Standard S0, etc.) for cost efficiency
- Deploy only resources needed for command testing
- Consider using shared resources where possible
- Set appropriate retention policies and limits
- Use resource naming that clearly identifies test purposes

**Common Resource Naming Patterns:**
- Deployments are on a per-toolset basis. Name collisions should not occur across toolset templates.
- Main service: `baseName` (most common, e.g., `mcp12345`) or `{baseName}{suffix}` if disambiguation needed
- Child resources: `test{resource}` (e.g., `testdb`, `testcontainer`)
- Follow Azure naming conventions and length limits
- Ensure names are unique within resource group scope
- Check existing `test-resources.bicep` files for consistent patterns

**2. Required: Post-Deployment Script (`tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources-post.ps1`)**

All Azure service commands must include this script, even if it contains only the basic template. Create with the standard template and add custom setup logic if needed:

```powershell
#!/usr/bin/env pwsh

# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.

#Requires -Version 6.0
#Requires -PSEdition Core

[CmdletBinding()]
param (
    [Parameter(Mandatory)]
    [hashtable] $DeploymentOutputs,

    [Parameter(Mandatory)]
    [hashtable] $AdditionalParameters
)

Write-Host "Running {Toolset} post-deployment setup..."

try {
    # Extract outputs from deployment
    $serviceName = $DeploymentOutputs['{Toolset}']['serviceResourceName']['value']
    $resourceGroup = $AdditionalParameters['ResourceGroupName']

    # Perform additional setup (e.g., create sample data, configure settings)
    Write-Host "Setting up test data for $serviceName..."

    # Example: Run Azure CLI commands for additional setup
    # az {service} {operation} --name $serviceName --resource-group $resourceGroup

    Write-Host "{Toolset} post-deployment setup completed successfully."
}
catch {
    Write-Error "Failed to complete {Toolset} post-deployment setup: $_"
    throw
}
```

**3. Update Live Tests to Use Deployed Resources**

Integration tests should use the deployed infrastructure:

```csharp
public class {Toolset}CommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    [Fact]
    public async Task Should_Get{Resource}_Successfully()
    {
        // Use the deployed test resources
        var serviceName = Settings.ResourceBaseName;
        var resourceName = "test{resource}";

        var result = await CallToolAsync(
            "{toolset}_{resource}_show",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "service-name", serviceName },
                { "resource-name", resourceName }
            });

        // Verify successful response
        var resource = result.AssertProperty("{resource}");
        Assert.Equal(JsonValueKind.Object, resource.ValueKind);

        // Verify resource properties
        resource.AssertProperty("name");
    }
}
```

Recorded values may be sanitized during playback; assert stable structure or use the recording helpers when exact values are needed.

**4. Deploy and Test Resources**

Use the deployment script with your toolset:

```powershell
# Deploy test resources for your toolset
./eng/scripts/Deploy-TestResources.ps1 -Paths "{Toolset}"

# Set TestMode to "Record" in the test project's .testsettings.json, then run:
dotnet test tools/Azure.Mcp.Tools.{Toolset}/tests/Azure.Mcp.Tools.{Toolset}.Tests --filter "TestType=Live"
```

Inspect the recording, switch `TestMode` to `Playback`, rerun the tests, and push the verified recordings using the workflow in [`docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md). Cover supported authentication methods and invalid inputs where applicable; unit tests can validate errors without Azure resources.

`RecordedCommandTestsBase` implements `IAsyncLifetime`. If your test overrides `InitializeAsync` or `DisposeAsync`, call the corresponding base method:
```cs
public class MyCommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
    }
}
```

The base async teardown stops recording or playback and writes diagnostics for failing tests. Calling only `base.Dispose()` does not perform that teardown.

## Code Quality and Unused Using Statements

### Preventing Unused Using Statements

Unused `using` statements are a common issue that clutters code and can lead to unnecessary dependencies. Here are strategies to prevent and detect them:

#### 1. **Use Minimal Using Statements When Creating Files**

When creating new C# files, start with only the using statements you actually need:

```csharp
// Start minimal - only add what you actually use
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;

// Add more using statements as you implement the code
// Don't copy-paste using blocks from other files
```

#### 2. **Leverage ImplicitUsings**

The project already has `<ImplicitUsings>enable</ImplicitUsings>` in `Directory.Build.props`, which automatically includes common using statements for .NET 9:

**Implicit Using Statements (automatically included):**
- `using System;`
- `using System.Collections.Generic;`
- `using System.IO;`
- `using System.Linq;`
- `using System.Net.Http;`
- `using System.Threading;`
- `using System.Threading.Tasks;`

**Don't manually add these - they're already included!**

#### 3. **Detection and Cleanup Commands**

Use these commands to detect and remove unused using statements:

```powershell
# Format specific toolset files (recommended during development)
dotnet format --include="tools/Azure.Mcp.Tools.{Toolset}/**/*.cs" --verbosity normal

# Format entire solution (use sparingly - takes longer)
dotnet format ./Microsoft.Mcp.slnx --verbosity normal

# Check for analyzer warnings including unused usings
dotnet build --verbosity normal | Select-String "warning"
```

#### 4. **Common Unused Using Patterns to Avoid**

✅ **Start minimal and add as needed:**
```csharp
// Only what's actually used in this file
using Azure.Mcp.Tools.Acr.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Models.Command;
```

✅ **Add using statements for better readability:**
```csharp
using Azure.ResourceManager.ContainerRegistry.Models;

// Clean and readable - even if used only once
public ContainerRegistryResource Resource { get; set; }

// This is much better than:
// public Azure.ResourceManager.ContainerRegistry.Models.ContainerRegistryResource Resource { get; set; }
```

❌ **Don't copy using blocks from other files:**
```csharp
// Copied from another file but not all are needed
using Azure.Mcp.Tools.Acr.Commands;         // ← May not be needed
using Azure.Mcp.Tools.Acr.Options;          // ← May not be needed
using Azure.Mcp.Tools.Acr.Options.Registry; // ← May not be needed
using Azure.Mcp.Tools.Acr.Services;
// ... 15 more using statements
```

#### 6. **Integration with Build Process**

The project checklist already includes cleaning up unused using statements:

- [ ] **Remove unnecessary using statements from all C# files** (use IDE cleanup or `dotnet format`)

**Make this part of your development workflow:**
1. Write code with minimal using statements
2. Add using statements only as you need them
3. Run `dotnet format --include="tools/Azure.Mcp.Tools.{Toolset}/**/*.cs"` before committing
4. Use IDE features to clean up automatically

### Build Verification and AOT Compatibility

After implementing your commands, verify that your implementation works correctly with both regular builds and AOT (Ahead-of-Time) compilation:

**1. Regular Build Verification:**
```powershell
# Build the solution
dotnet build

# Run specific tests
dotnet test --filter "FullyQualifiedName~YourCommandTests"
```

**2. AOT Compilation Verification:**

AOT (Ahead-of-Time) compilation is required for all new toolsets to ensure compatibility with native builds:

```powershell
# Test AOT compatibility - this is REQUIRED for all new toolsets
./eng/scripts/Build-Local.ps1 -IncludeNative
```

**Expected Outcome**: If your toolset is properly implemented, the build should succeed. However, if AOT compilation fails (which is very likely for new toolsets), follow these steps:
**3. AOT Compilation Issue Resolution:**

When AOT compilation fails for your new toolset, you need to exclude it from native builds:

**Step 1: Move toolset setup under BuildNative condition in Program.cs**
```csharp
// Find your toolset setup call in Program.cs
// Move it inside the #if !BUILD_NATIVE block

#if !BUILD_NATIVE
    // ... other toolset setups ...
    builder.Services.Add{YourToolset}Setup();  // ← Move this line here
#endif
```

**Step 2: Add ProjectReference-Remove condition in Azure.Mcp.Server.csproj**
```xml
<!-- Add this to servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj -->
<ItemGroup Condition="'$(BuildNative)' == 'true'">
  <ProjectReference Remove="..\..\tools\Azure.Mcp.Tools.{Toolset}\src\Azure.Mcp.Tools.{Toolset}.csproj" />
</ItemGroup>
```

**Step 3: Verify the fix**
```powershell
# Test that AOT compilation now succeeds
./eng/scripts/Build-Local.ps1 -IncludeNative

# Verify regular build still works
dotnet build
```

**Why AOT Compilation Often Fails:**
- Azure SDK libraries may not be fully AOT-compatible
- Reflection-based operations in service implementations
- Third-party dependencies that don't support AOT
- Dynamic JSON serialization without source generators

**Important**: This is a common and expected issue for new Azure service toolsets. The exclusion pattern is the standard solution and doesn't impact regular builds or functionality.

## Common Implementation Issues and Solutions

### Service Method Design

**Issue: Inconsistent method signatures across services**
- **Solution**: Follow established patterns for method signatures with proper parameter alignment
- **Pattern**:
```csharp
// Correct - parameters aligned with line breaks
Task<List<ResourceModel>> GetResources(
    string subscription,
    string? resourceGroup = null,
    string? tenant = null,
    CancellationToken cancellationToken = default);
```

**Issue: Wrong subscription resolution pattern**
- **Solution**: Always use `IAzureService.GetSubscription()` instead of manual ARM client creation
- **Pattern**:
```csharp
// Correct pattern
var subscriptionResource = await _azureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
```

### Command Option Patterns

**Issue: Using readonly option fields or manual RegisterOptions/BindOptions**
- **Problem**: Commands define readonly `Option<T>` fields, manual `RegisterOptions`/`BindOptions` overrides, or use the old one-generic `BaseCommand<TOptions>` pattern.
- **Solution**: Use flat options POCOs with `[Option]` attributes and the two-generic `SubscriptionCommand<TOptions, TResult>` base class. `OptionBinder` handles registration and binding automatically.
- **Pattern**:
```csharp
// Options are a flat POCO with [Option] attributes
public class MyOptions : ISubscriptionOption
{
    [Option(Description = "The resource group name.")]
    public required string ResourceGroup { get; set; }

    [Option(Description = "The service-specific option.")]
    public string? ServiceOption { get; set; }

    [Option(Description = OptionDescriptions.Subscription)]
    public string? Subscription { get; set; }

    [Option(Description = OptionDescriptions.Tenant)]
    public string? Tenant { get; set; }
}

// Command uses two-generic base class — no RegisterOptions/BindOptions needed
public sealed class MyCommand(ILogger<MyCommand> logger, IMyService service, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<MyOptions, MyCommand.MyResult>(subscriptionResolver)
{
    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, MyOptions options, CancellationToken cancellationToken)
    {
        // options are pre-bound and validated — use directly
        var result = await service.DoWork(options.ResourceGroup, options.ServiceOption, cancellationToken);
        // ...
    }

    internal record MyResult(string Value);
}
```

### Error Handling Patterns

**Issue: Generic error handling without service-specific context**
- **Solution**: Override base error handling methods for better user experience
- **Pattern**:
```csharp
protected override string GetErrorMessage(Exception ex) => ex switch
{
    Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
        "Resource not found. Verify the resource exists and you have access.",
    Azure.RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
        $"Authorization failed. Details: {reqEx.Message}",
    _ => base.GetErrorMessage(ex)
};
```

**Issue: Missing HandleException call**
- **Solution**: Always call `HandleException(context, ex)` in command catch blocks
- **Pattern**:
```csharp
catch (Exception ex)
{
    _logger.LogError(ex, "Error in {Operation}", Name);
    HandleException(context, ex);
}
```

## Best Practices

1. Command Structure:
   - Make command classes sealed
   - Use primary constructors
   - Follow exact namespace hierarchy
   - Use flat options POCOs with `[Option]` attributes — no `RegisterOptions`/`BindOptions` overrides
   - Extend `SubscriptionCommand<TOptions, TResult>` (two-generic pattern)
   - Inject `ISubscriptionResolver` in the constructor
   - Handle all exceptions
   - Include CancellationToken parameter as final argument in all async methods

2. Error Handling:
   - Return HttpStatusCode.BadRequest for validation errors
   - Return HttpStatusCode.Unauthorized for authentication failures
   - Return HttpStatusCode.InternalServerError for unexpected errors
   - Return service-specific status codes from RequestFailedException
   - Add troubleshooting URL to error messages
   - Log errors with context information
   - Override GetErrorMessage and GetStatusCode for custom error handling

3. Response Format:
   - Always set Results property for success
   - Set Status and Message for errors
   - Use consistent JSON property names
   - Follow existing response patterns

4. Documentation:
   - Clear command description without repeating the service name (e.g., use "List and manage clusters" instead of "AKS operations - List and manage AKS clusters")
   - List all required options
   - Describe return format
   - Include examples in description
   - **Maintain alphabetical sorting in e2eTestPrompts.md**: Insert new test prompts in correct alphabetical position by Tool Name within each service section

5. Tool Description Quality Validation:
    - Test your command descriptions for quality using the validation tool located at `eng/tools/ToolDescriptionEvaluator` before submitting:

      - **Single prompt validation** (test one description against one prompt):

        ```bash
        dotnet run -- --validate --tool-description "Your command description here" --prompt "typical user request"
        ```

      - **Multiple prompt validation** (test one description against multiple prompts):

        ```bash
        dotnet run -- --validate \
        --tool-description "Lists all storage accounts in a subscription" \
        --prompt "show me my storage accounts" \
        --prompt "list storage accounts" \
        --prompt "what storage do I have"
        ```

      - **Custom tools and prompts files** (use your own files for comprehensive testing):

        ```bash
        # Prompts:
        # Use markdown format (same as servers/Azure.Mcp.Server/docs/e2eTestPrompts.md):
        dotnet run -- --prompts-file my-prompts.md

        # Use JSON format:
        dotnet run -- --prompts-file my-prompts.json

        # Tools:
        # Use JSON format (same as eng/tools/ToolDescriptionEvaluator/tools.json):
        dotnet run -- --tools-file my-tools.json

        # Combine both:
        # Use custom tools and prompts files together:
        dotnet run -- --tools-file my-tools.json --prompts-file my-prompts.md
        ```

    - Quality assessment guidelines:

      - Aim for your description to rank in the top 3 results (GOOD or EXCELLENT rating)
      - Test with multiple different prompts that users might use
      - Consider common synonyms and alternative phrasings in your descriptions
      - If validation shows POOR results or a confidence score of < 0.4, refine your description and test again

    - Custom prompts file formats:
      - **Markdown format**: Use same table format as `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`:

        ```markdown
        | Tool Name | Test Prompt |
        |:----------|:----------|
        | azmcp-your-command | Your test prompt |
        | azmcp-your-command | Another test prompt |
        ```

      - **JSON format**: Tool name as key, array of prompts as value:

        ```json
        {
            "azmcp-your-command": [
            "Your test prompt",
            "Another test prompt"
            ]
        }
        ```

    - Custom tools file format:
      - Use the JSON format returned by calling the server command `azmcp-tools-list` or found in `eng/tools/ToolDescriptionEvaluator/tools.json`.

6. Live Test Infrastructure:
   - Use minimal resource configurations for cost efficiency
   - Follow naming conventions: `baseName` (most common) or `{baseName}-{Toolset}` if needed
   - Include proper RBAC assignments for test application
   - Output all necessary identifiers for test consumption
   - Use appropriate Azure service API versions
   - Consider resource location constraints and availability

## Common Pitfalls to Avoid

1. Do not:
   - **CRITICAL**: Use `subscriptionId` as parameter name - Always use `subscription` to support both IDs and names
   - **CRITICAL**: Use the old one-generic `BaseCommand<TOptions>` pattern - Use two-generic `SubscriptionCommand<TOptions, TResult>` with `[Option]` attributes
   - **CRITICAL**: Define manual `RegisterOptions`/`BindOptions` overrides - Use `[Option]` attributes on a flat options POCO; `OptionBinder` handles this automatically
   - **CRITICAL**: Use options class inheritance hierarchies - Options classes should be flat POCOs implementing `ISubscriptionOption`
   - **CRITICAL**: Skip live test infrastructure for Azure service commands - Create `test-resources.bicep` template early in development
   - **CRITICAL**: Use `CommandUnitTestsBase` for subscription commands - Use `SubscriptionCommandUnitTestsBase` to register `ISubscriptionResolver`
   - Use readonly option fields in commands
   - Skip base.Dispose() call
   - Use hardcoded option strings
   - Return different response formats
   - Leave command unregistered
   - Skip error handling
   - Miss required tests
   - Deploy overly expensive test resources
   - Forget to assign RBAC permissions to test application
   - Hard-code resource names in live tests
   - Use dashes in command group names

2. Always:
   - **For options**: Use flat POCOs with `[Option]` attributes implementing `ISubscriptionOption`
   - **For commands**: Extend `SubscriptionCommand<TOptions, TResult>` and inject `ISubscriptionResolver`
   - **For `ExecuteAsync`**: Use the `(CommandContext, TOptions, CancellationToken)` signature — options are pre-bound
   - **For validation**: Override `ValidateOptions(TOptions, ValidationResult)` for custom validation
   - **For tests**: Inherit from `SubscriptionCommandUnitTestsBase<TCommand, TService>`
   - **For Azure service commands**: Create test infrastructure (`test-resources.bicep`) before implementing live tests
   - Follow exact file structure
   - Add both unit and integration tests
   - Register in toolset setup RegisterCommands method
   - Handle all error cases
   - Use primary constructors
   - Make command classes sealed
   - Include live test infrastructure for Azure services
   - Use consistent resource naming patterns (check existing `test-resources.bicep` files)
   - Output resource identifiers from Bicep templates
   - Use concatenated all lowercase names for command groups (no dashes)

### Troubleshooting Common Issues

### Project Setup and Integration Issues

**Issue: Missing package references cause compilation errors**
- **Cause**: Azure Resource Manager package not added to `Directory.Packages.props` before being referenced
- **Solution**: Add package version to `Directory.Packages.props` first, then reference in project files
- **Fix**:
  1. Add `<PackageVersion Include="Azure.ResourceManager.{Service}" Version="{version}" />` to `Directory.Packages.props`
  2. Add `<PackageReference Include="Azure.ResourceManager.{Service}" />` to project file
- **Prevention**: Follow the two-step package addition process documented in Implementation Guidelines

**Issue: Missing live test infrastructure for Azure service commands**
- **Cause**: Forgetting to create `test-resources.bicep` template during development
- **Solution**: Create Bicep template early in development process, not as an afterthought
- **Fix**: Create `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep` following established patterns
- **Prevention**: Check "Test Infrastructure Requirements" section at top of this document before starting implementation
- **Validation**: Run `az bicep build --file tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep` to validate template

**Issue: Pipeline fails with "SelfContainedPostScript is not supported if there is no test-resources-post.ps1"**
- **Cause**: Missing required `test-resources-post.ps1` file for Azure service commands
- **Solution**: Create the post-deployment script file, even if it contains only the basic template
- **Fix**: Create `tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources-post.ps1` using the standard template from existing toolsets
- **Prevention**: All Azure service commands must include this file - it's required by the test infrastructure
- **Note**: The file is mandatory even if no custom post-deployment logic is needed

**Issue: Test project compilation errors with missing imports**
- **Cause**: Missing using statements for test frameworks and core libraries
- **Solution**: Add required imports for test projects:
  - `using System.Text.Json;` for JSON serialization
  - `using Xunit;` for test framework
  - `using NSubstitute;` for mocking
  - `using Azure.Mcp.Tests;` for test base classes
- **Fix**: Review test project template and ensure all necessary imports are included
- **Prevention**: Use existing test projects as templates for import statements

### Azure Resource Manager Compilation Errors

**Issue: Subscription not properly resolved**
- **Cause**: Using direct ARM client creation instead of subscription service
- **Solution**: Always inject and use `IAzureService.GetSubscription()`
- **Fix**: Replace manual subscription resource creation with service call
- **Pattern**:
```csharp
// Correct - use service
var subscriptionResource = await _azureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);

// Wrong - manual creation
var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
var subscriptionResource = armClient.GetSubscriptionResource(new ResourceIdentifier($"/subscriptions/{subscription}"));
```

**Issue: `cannot convert from 'System.Threading.CancellationToken' to 'string'`**
- **Cause**: Wrong parameter order in resource manager method calls
- **Solution**: Check method signatures; many Azure SDK methods don't take CancellationToken as second parameter
- **Fix**: Use `.GetAsync(resourceName, cancellationToken: cancellationToken)` instead of `.GetAsync(resourceName, cancellationToken)`

**Issue: `'SqlDatabaseData' does not contain a definition for 'CreationDate'`**
- **Cause**: Property names in Azure SDK differ from expected/documented names
- **Solution**: Use IntelliSense to explore actual property names
- **Common fixes**:
  - `CreationDate` → `CreatedOn`
  - `EarliestRestoreDate` → `EarliestRestoreOn`
  - `Edition` → `CurrentSku?.Name`

**Issue: `Operator '?' cannot be applied to operand of type 'AzureLocation'`**
- **Cause**: Some Azure SDK types are structs, not nullable reference types
- **Solution**: Convert to string: `Location.ToString()` instead of `Location?.Name`

**Issue: Wrong resource access pattern**
- **Problem**: Using `.GetSqlServerAsync(name, cancellationToken)`
- **Solution**: Use resource collections: `GetSqlServers().GetAsync(name, cancellationToken: cancellationToken)`
- **Pattern**: Always access through collections, not direct async methods

### Live Test Infrastructure Issues

**Issue: Bicep template validation fails**
- **Cause**: Invalid parameter constraints, missing required properties, or API version issues
- **Solution**: Use `az bicep build --file tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep` to validate template
- **Fix**: Check Azure Resource Manager template reference for correct syntax and required properties

**Issue: Live tests fail with "Resource not found"**
- **Cause**: Test resources not deployed or wrong naming pattern used
- **Solution**: Verify resource deployment and naming in Azure portal
- **Fix**: Ensure live tests use `Settings.ResourceBaseName` pattern for resource names (or appropriate service-specific pattern)

**Issue: Permission denied errors in live tests**
- **Cause**: Missing or incorrect RBAC assignments in Bicep template
- **Solution**: Verify role assignment scope and principal ID
- **Fix**: Check that `testApplicationOid` is correctly passed and role definition GUID is valid

**Issue: Deployment fails with template validation errors**
- **Cause**: Parameter constraints, resource naming conflicts, or invalid configurations
- **Solution**:
  - Review deployment logs and error messages
  - Re-run `./eng/scripts/Deploy-TestResources.ps1 -Paths {Toolset}` and inspect the deployment output and Azure deployment logs.

### Live Test Project Configuration Issues

**Issue: Live tests fail with "MCP server process exited unexpectedly" and "azmcp.exe not found"**
- **Cause**: Incorrect project configuration in `Azure.Mcp.Tools.{Toolset}.Tests.csproj`
- **Common Problem**: Referencing the toolset project (`Azure.Mcp.Tools.{Toolset}`) instead of the CLI project
- **Solution**: Live test projects must reference `Azure.Mcp.Server.csproj` and include specific project properties
- **Required Configuration**:
  ```xml
  <Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
      <IsPackable>false</IsPackable>
      <IsTestProject>true</IsTestProject>
      <OutputType>Exe</OutputType>
    </PropertyGroup>

    <ItemGroup>
      <ProjectReference Include="..\..\Azure.Mcp.Tools.{Toolset}\src\Azure.Mcp.Tools.{Toolset}.csproj" />
      <ProjectReference Include="..\..\..\..\servers\Azure.Mcp.Server\src\Azure.Mcp.Server.csproj" />
    </ItemGroup>
  </Project>
  ```
- **Key Requirements**:
  - `OutputType=Exe` - Required for live test execution
  - `IsTestProject=true` - Marks as test project
  - Reference to `Azure.Mcp.Server.csproj` - Provides the executable for MCP server
  - Reference to toolset project - Provides the commands to test
- **Common fixes**:
  - Adjust `@minLength`/`@maxLength` for service naming limits
  - Ensure unique resource names within scope
  - Use supported API versions for resource types
  - Verify location support for specific resource types

**Issue: High deployment costs during testing**
- **Cause**: Using expensive SKUs or resource configurations
- **Solution**: Use minimal configurations for test resources
- **Best practices**:
  - SQL: Use Basic tier with small capacity
  - Storage: Use Standard LRS with minimal replication
  - Cosmos: Use serverless or minimal RU/s allocation
  - Always specify cost-effective options in Bicep templates

### Service Implementation Issues

**Issue: JSON Serialization Context missing new types**
- **Cause**: New model classes not included in `{Toolset}JsonContext` causing serialization failures
- **Solution**: Add all new model types to the JSON serialization context
- **Fix**: Update `{Toolset}JsonContext.cs` to include `[JsonSerializable(typeof(NewModelType))]` attributes
- **Prevention**: Always update JSON context when adding new model classes

**Issue: Toolset not registered in Program.cs**
- **Cause**: New toolset setup not added to `RegisterAreas()` method in `Program.cs`
- **Solution**: Add toolset registration to the array in alphabetical order
- **Fix**: Add `new Azure.Mcp.Tools.{Toolset}.{Toolset}Setup(),` to the `RegisterAreas()` return array
- **Prevention**: Follow the complete toolset setup checklist including Program.cs registration

**Issue: HandleException parameter mismatch**
- **Cause**: Confusion about the correct HandleException signature
- **Solution**: Always use `HandleException(context, ex)` - this is the correct signature in BaseCommand
- **Fix**: The method signature is `HandleException(CommandContext context, Exception ex)`, not `HandleException(context.Response, ex)`

**Issue: Missing AddSubscriptionInformation**
- **Cause**: Subscription commands need telemetry context
- **Solution**: Add `context.Activity?.WithSubscriptionTag(options);` or use `AddSubscriptionInformation(context.Activity, options);`

**Issue: Service not registered in DI**
- **Cause**: Forgot to register service in toolset setup
- **Solution**: Add `services.AddSingleton<IServiceInterface, ServiceImplementation>();` in ConfigureServices

### Base Command Class Issues

**Issue: Wrong logger type in base command constructor**
- **Example**: `ILogger<BaseSqlCommand<TOptions>>` in `BaseDatabaseCommand`
- **Solution**: Use correct generic type: `ILogger<BaseDatabaseCommand<TOptions>>`

**Issue: Missing using statements for TrimAnnotations**
- **Solution**: Add `using Microsoft.Mcp.Core.Commands;` for `TrimAnnotations.CommandAnnotations`

### AOT Compilation Issues

**Issue: AOT compilation fails with runtime dependencies**
- **Cause**: Some Azure SDK packages or dependencies are not AOT (Ahead-of-Time) compilation compatible
- **Symptoms**: Build errors when running `./eng/scripts/Build-Local.ps1 -IncludeNative`
- **Solution**: Exclude non-AOT safe projects and packages for native builds
- **Fix Steps**:
  1. **Move toolset setup under conditional compilation** in `servers/Azure.Mcp.Server/src/Program.cs`:
     ```csharp
     #if !BUILD_NATIVE
         new Azure.Mcp.Tools.{Toolset}.{Toolset}Setup(),
     #endif
     ```
  2. **Add conditional project exclusion** in `servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj`:
     ```xml
     <ItemGroup Condition="'$(BuildNative)' == 'true'">
       <ProjectReference Remove="..\..\..\tools\Azure.Mcp.Tools.{Toolset}\src\Azure.Mcp.Tools.{Toolset}.csproj" />
     </ItemGroup>
     ```
  3. **Remove problematic package references** when building native (if applicable):
     ```xml
     <ItemGroup Condition="'$(BuildNative)' == 'true'">
       <PackageReference Remove="ProblematicPackage" />
     </ItemGroup>
     ```
- **Examples**: See Cosmos, Monitor, Postgres, Search, VirtualDesktop, and BicepSchema toolsets in Program.cs and Azure.Mcp.Server.csproj
-**Prevention**: Test AOT compilation early in development using `./eng/scripts/Build-Local.ps1 -IncludeNative`
-**Note**: Toolsets excluded from AOT builds are still available in regular builds and deployments

## Remote MCP Server Considerations

When implementing commands for Azure MCP, consider how they will behave in **remote HTTP mode** with multiple concurrent users. Remote MCP servers support both **stdio** (local) and **HTTP** (remote) transports with different authentication models.

### Authentication Strategies

Azure MCP Server supports two outgoing authentication strategies when running in remote HTTP mode:

#### 1. On-Behalf-Of (OBO) Flow

**Use when:** Per-user authorization required, multi-tenant scenarios, audit trail with individual user identities

**How it works:**
- Client authenticates user with Entra ID and sends bearer token
- MCP server validates incoming token
- Server exchanges user's token for downstream Azure service tokens
- Each Azure API call uses user's identity and permissions

**Command Implementation Impact:**
```csharp
// No changes needed in command code!
// Authentication provider automatically handles OBO token acquisition
var credential = await _tokenCredentialProvider.GetTokenCredentialAsync(tenant, cancellationToken);

// This credential will use OBO flow when configured
// User's RBAC permissions enforced on Azure resources
```

**Testing Considerations:**
- Ensure test users have appropriate RBAC permissions on Azure resources
- Test with multiple users having different permission levels
- Verify audit logs show correct user identity

#### 2. Hosting Environment Identity

**Use when:** Simplified deployment, service-level permissions sufficient, single-tenant scenarios

**How it works:**
- MCP server uses its own identity (Managed Identity, Service Principal, etc.)
- All downstream Azure calls use server's credentials
- Behaves like `DefaultAzureCredential` in local stdio mode

**Command Implementation Impact:**
```csharp
// No changes needed in command code!
// Authentication provider automatically uses server's identity
var credential = await _tokenCredentialProvider.GetTokenCredentialAsync(tenant, cancellationToken);

// This credential will use server's Managed Identity when configured
// Server's RBAC permissions apply to all users
```

**Testing Considerations:**
- Grant server identity (Managed Identity or test user) necessary RBAC permissions
- All users share same permission level in this mode

### Transport-Agnostic Command Design

Commands should be **transport-agnostic** - they work identically in stdio and HTTP modes:

**Good:**
```csharp
public sealed class StorageAccountGetCommand(
    IStorageService storageService,
    ILogger<StorageAccountGetCommand> logger,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<StorageAccountGetOptions, StorageAccountGetCommand.StorageAccountGetResult>(subscriptionResolver)
{
    private readonly IStorageService _storageService = storageService;
    private readonly ILogger<StorageAccountGetCommand> _logger = logger;

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        StorageAccountGetOptions options,
        CancellationToken cancellationToken)
    {
        // Authentication provider handles both stdio and HTTP scenarios
        var accounts = await _storageService.GetStorageAccountsAsync(
            options.Subscription!,
            options.ResourceGroup,
            cancellationToken);

        // Standard response format works for all transports
        context.Response.Results = ResponseResult.Create(
            new(accounts ?? []),
            StorageJsonContext.Default.CommandResult);

        return context.Response;
    }

    internal record StorageAccountGetResult(List<StorageAccount> Accounts);
}
```

**Bad:**
```csharp
// ❌ Don't check environment or make transport-specific decisions
public override async Task<CommandResponse> ExecuteAsync(...)
{
    // ❌ Don't do this - defeats purpose of abstraction
    if (Environment.GetEnvironmentVariable("ASPNETCORE_URLS") != null)
    {
        // Different behavior for HTTP mode
    }

    // ❌ Don't access HttpContext directly in commands
    var httpContext = _httpContextAccessor.HttpContext;
    if (httpContext != null)
    {
        // ❌ Don't branch on HTTP vs stdio
    }
}
```

### Service Layer Best Practices

When implementing services that call Azure, use `IAzureTokenCredentialProvider`:

```csharp
public class StorageService(
    IAzureService azureService,
    ILogger<StorageService> logger)
    : BaseAzureService(azureService), IStorageService
{
    private readonly ILogger<StorageService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task<List<StorageAccount>> GetStorageAccountsAsync(
        string subscription,
        string? resourceGroup,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        // ✅ Use base class methods that handle authentication and ARM client creation
        var armClient = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);

        // ✅ CreateArmClientAsync automatically uses appropriate auth strategy:
        // - OBO flow in remote HTTP mode with --outgoing-auth-strategy UseOnBehalfOf
        // - Server identity in remote HTTP mode with --outgoing-auth-strategy UseHostingEnvironmentIdentity
        // - Local identity in stdio mode (Azure CLI, VS Code, etc.)

        // ... Azure SDK calls
    }
}
```

### Multi-User and Concurrency

Remote HTTP mode supports **multiple concurrent users**:

**Thread Safety:**
- All commands must be **stateless** and **thread-safe**
- Don't store per-request state in command instance fields
- Use constructor injection for singleton services only
- Per-request data flows through `CommandContext` and options

**Good:**
```csharp
public sealed class SqlDatabaseListCommand(
    ISqlService sqlService,
    ILogger<SqlDatabaseListCommand> logger,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<SqlDatabaseListOptions, SqlDatabaseListCommand.SqlDatabaseListResult>(subscriptionResolver)
{
    private readonly ISqlService _sqlService = sqlService;  // ✅ Singleton service, thread-safe
    private readonly ILogger<SqlDatabaseListCommand> _logger = logger;

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        SqlDatabaseListOptions options,
        CancellationToken cancellationToken)
    {
        // ✅ Options are pre-bound per-request, no shared state
        // ✅ Service calls are async and don't store request state
        var databases = await _sqlService.ListDatabasesAsync(
            options.Subscription!,
            options.ResourceGroup,
            options.Server,
            cancellationToken: cancellationToken);

        return context.Response;
    }

    internal record SqlDatabaseListResult(List<SqlDatabase> Databases);
}
```

**Bad:**
```csharp
public sealed class BadCommand(ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<BadCommandOptions, BadCommand.BadResult>(subscriptionResolver)
{
    // ❌ Don't store per-request state in command fields
    private CommandContext? _currentContext;
    private BadCommandOptions? _currentOptions;

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        BadCommandOptions options,
        CancellationToken cancellationToken)
    {
        // ❌ Race condition with multiple concurrent requests
        _currentContext = context;
        _currentOptions = options;

        // ❌ Another request might overwrite these before we use them
        await Task.Delay(100);
        return _currentContext.Response;
    }

    internal record BadResult(string Value);
}
```

### Tenant Context Handling

Some commands need tenant ID for Azure calls. Handle this correctly for both modes:

```csharp
public async Task<List<Resource>> GetResourcesAsync(
    string subscription,
    string? tenant,
    CancellationToken cancellationToken)
{
    // ✅ IAzureService handles tenant resolution for all modes
    // - In On Behalf Of mode: Validates tenant matches user's token
    // - In hosting environment mode: Uses provided tenant or default
    // - In stdio mode: Uses Azure CLI/VS Code default tenant

    var credential = await GetCredential(tenant, cancellationToken);

    // ✅ If tenant is null, service will use default tenant
    // ✅ If tenant is provided, service validates it's accessible

    var armClient = new ArmClient(credential);
    // ... rest of implementation
}
```

### Error Handling for Remote Scenarios

Add appropriate error messages for remote HTTP scenarios:

```csharp
protected override string GetErrorMessage(Exception ex) => ex switch
{
    RequestFailedException reqEx when reqEx.Status == 401 =>
        "Authentication failed. In remote mode, ensure your token has the required " +
        "Mcp.Tools.ReadWrite scope and sufficient RBAC permissions on Azure resources.",

    RequestFailedException reqEx when reqEx.Status == 403 =>
        "Authorization failed. Your user account lacks the required RBAC permissions. " +
        "In remote mode with On Behalf Of flow, permissions come from the authenticated user's identity. Learn more at https://learn.microsoft.com/entra/identity-platform/v2-oauth2-on-behalf-of-flow",

    InvalidOperationException invEx when invEx.Message.Contains("tenant") =>
        "Tenant mismatch. In remote OBO mode, the requested tenant must match your " +
        "authenticated user's tenant ID.",

    _ => base.GetErrorMessage(ex)
};
```

### Testing Commands for Remote Mode

When writing tests, consider both transport modes:

**Unit Tests** (Always Required):
- Mock all external dependencies
- Test command logic in isolation
- No Azure resources required
- Fast execution

**Live Tests** (Required for Azure Service Commands):
- Test against real Azure resources
- Verify Azure SDK integration
- Validate RBAC permissions
- Test both stdio and HTTP modes

**Example Live Test Setup:**
```csharp
// Live tests should work in both modes by using appropriate credentials
public class StorageCommandLiveTests : IAsyncLifetime
{
    private readonly TestSettings _settings;

    public async Task InitializeAsync()
    {
        _settings = TestSettings.Load();

        // Test infrastructure supports both modes:
        // - Stdio mode: Uses Azure CLI/VS Code credentials
        // - HTTP mode: Can simulate OBO or hosting environment identity
    }

    [Fact]
    public async Task ListStorageAccounts_ReturnsAccounts()
    {
        // Test works identically in both stdio and HTTP modes
        var result = await CallToolAsync(
            "azmcp_storage_account_list",
            new { subscription = _settings.SubscriptionId });

        Assert.NotNull(result);
    }
}
```

### Documentation Requirements for Remote Mode

When documenting new commands, include remote mode considerations:

**In azmcp-commands.md:**
```markdown
## azmcp storage account list

Lists storage accounts in a subscription.

### Permissions

**Stdio Mode:**
- Requires authenticated Azure identity (Azure CLI, VS Code, Managed Identity)
- Uses your local RBAC permissions

**Remote HTTP Mode (OBO):**
- Requires authenticated user with `Mcp.Tools.ReadWrite` scope
- Uses authenticated user's RBAC permissions
- Audit logs show individual user identity

**Remote HTTP Mode (Hosting Environment):**
- Requires authenticated user with `Mcp.Tools.ReadWrite` scope
- Uses MCP server's Managed Identity RBAC permissions
- All users share server's permission level
```

## Consolidated Mode Requirements

Every new command needs to be added to the consolidated mode. Here are the instructions on how to do it:
- `servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json` is where the tool grouping definition is stored for consolidated mode.
- Add the new commands to the one with the best matching category and exact matching toolMetadata. Update existing consolidated tool descriptions where newly mapped tools are added. If you can't find one, suggest a new consolidated tool.
- Update `servers/Azure.Mcp.Server/README.md` with at least one representative prompt for the new command and update the supported-service description when the command adds a new resource or capability.
- Use the following command to find out the correct tool name for your new tool
    ```
    cd servers/Azure.Mcp.Server/src/bin/Debug/net10.0
    ./azmcp[.exe] tools list --name --namespace <tool_area>
    ```

## Checklist

Before submitting:

### Core Implementation
- [ ] Options class is a flat POCO with `[Option]` attributes and `required` on required options
- [ ] Command class implements all required members
- [ ] Command uses the two-generic base and automatic option binding
- [ ] Service interface and implementation complete
- [ ] All async methods include CancellationToken parameter as final argument, and rules for using CancellationToken are followed in unit tests when setting up mocks or calling product code.
- [ ] Unit tests cover all paths
- [ ] Integration tests added
- [ ] Command registered in toolset setup RegisterCommands method
- [ ] Follows file structure exactly
- [ ] Error handling implemented
- [ ] Validation errors use `ValidationResult.AddError` with static telemetry-safe messages; no direct mutations through `Errors`
- [ ] Result type is registered in the JSON context, exposed via `ResultTypeInfo`, and used with `SetResult`
- [ ] New tools have been mapped in `servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json`, and the consolidated tool description reflects the new capability
- [ ] `servers/Azure.Mcp.Server/README.md` includes a representative prompt and an updated supported-service description when applicable
- [ ] `servers/Azure.Mcp.Server/docs/azmcp-commands.md` documents the command
- [ ] `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md` includes command prompts

### **CRITICAL: Live Test Infrastructure (Required for Azure Service Commands)**

**⚠️ MANDATORY for any command that interacts with Azure resources:**

- [ ] **Live test infrastructure created** (`test-resources.bicep` template in `tools/Azure.Mcp.Tools.{Toolset}/tests`)
- [ ] **Post-deployment script created** (`test-resources-post.ps1` in `tools/Azure.Mcp.Tools.{Toolset}/tests` - required even if basic template)
- [ ] **Bicep template validated** with `az bicep build --file tools/Azure.Mcp.Tools.{Toolset}/tests/test-resources.bicep`
- [ ] **Live test resource template tested** with `./eng/scripts/Deploy-TestResources.ps1 -Paths {Toolset}`
- [ ] **RBAC permissions configured** for test application in Bicep template (use appropriate built-in roles)
- [ ] **Live test project configuration correct**:
  - [ ] References `Azure.Mcp.Server.csproj` (not just the toolset project)
  - [ ] Includes `OutputType=Exe` property
  - [ ] Includes `IsTestProject=true` property
- [ ] **Live tests use deployed resources** via `Settings.ResourceBaseName` pattern
- [ ] **Resource outputs defined** in Bicep template for test consumption
- [ ] **Cost optimization verified** (use Basic/Standard SKUs, minimal configurations)

**This section is ONLY needed if your command interacts with Azure resources (e.g., Storage, KeyVault).**

### Package and Project Setup
- [ ] Azure Resource Manager package added to both `Directory.Packages.props` and `Azure.Mcp.Tools.{Toolset}.csproj`
- [ ] **Package version consistency**: Same version used in both `Directory.Packages.props` and project references
- [ ] **Solution file integration**: Projects added to `Microsoft.Mcp.slnx` and `Azure.Mcp.Server.slnx`
- [ ] **Toolset registration**: Added to `Program.cs` `RegisterAreas()` method in alphabetical order
- [ ] JSON serialization context includes all new model types

### Build and Code Quality
- [ ] No compiler warnings
- [ ] Tests pass (run specific tests: `dotnet test --filter "FullyQualifiedName~YourCommandTests"`)
- [ ] Build succeeds with `dotnet build`
- [ ] Code formatting applied with `dotnet format`
- [ ] Spelling check passes with `.\eng\common\spelling\Invoke-Cspell.ps1`
- [ ] **AOT compilation verified** with `./eng/scripts/Build-Local.ps1 -IncludeNative`
- [ ] **Clean up unused using statements**: Run `dotnet format --include="tools/Azure.Mcp.Tools.{Toolset}/**/*.cs"` to remove unnecessary imports and ensure consistent formatting
- [ ] Fix formatting issues with `dotnet format ./Microsoft.Mcp.slnx` and ensure no warnings

### Azure SDK Integration
- [ ] All Azure SDK property names verified and correct
- [ ] Resource access patterns use collections (e.g., `.GetSqlServers().GetAsync()`)
- [ ] Use cancellation token when using async methods (e.g., `GetAsync(serverName, cancellationToken: cancellationToken)`)
- [ ] Subscription resolution uses `IAzureService.GetSubscription()`
- [ ] Service constructor includes `IAzureService` injection for Azure resources

### Secure Resource Creation (Required for Create and Create-or-Update Commands)
- [ ] Requests explicitly set supported secure defaults: public access disabled, HTTPS and strong TLS required, and Managed Identity/RBAC preferred over local keys
- [ ] Any less secure behavior requires a narrowly named, documented opt-in option; the secure behavior remains effective when the option is omitted
- [ ] Omitting security options during create-or-update preserves or strengthens an existing resource instead of weakening it
- [ ] Tests verify the no-option secure configuration, each supported downgrade option, and create-or-update omission behavior

### Documentation Requirements

**REQUIRED**: All new commands must update the following documentation files:

- [ ] **Changelog Entry**: Create a new changelog entry YAML file manually or by using the `./eng/scripts/New-ChangelogEntry.ps1` script/. See `docs/changelog-entries.md` for details.
- [ ] **servers/Azure.Mcp.Server/docs/azmcp-commands.md**: Add command documentation with description, syntax, parameters, and examples
- [ ] **Run metadata update script**: Execute `.\eng\scripts\Update-AzCommandsMetadata.ps1` to update tool metadata in azmcp-commands.md (required for CI validation)
- [ ] **README.md**: Update the supported services table and add example prompts demonstrating the new command(s) in the appropriate toolset section
- [ ] **eng/vscode/README.md**: Update the VSIX README with new service toolset (if applicable) and add sample prompts to showcase new command capabilities
- [ ] **servers/Azure.Mcp.Server/docs/e2eTestPrompts.md**: Add test prompts for end-to-end validation of the new command(s)
- [ ] **.github/CODEOWNERS**: Add new toolset to CODEOWNERS file for proper ownership and review assignments

**Documentation Standards**:
- Use consistent command paths in all documentation (e.g., `azmcp sql db show`, not `azmcp sql database show`)
- **Always run `.\eng\scripts\Update-AzCommandsMetadata.ps1`** after updating azmcp-commands.md to ensure tool metadata is synchronized (CI will fail if this step is skipped)
- Organize example prompts by service in README.md under service-specific sections (e.g., `### 🗄️ Azure SQL Database`)
- Place new commands in the appropriate toolset section, or create a new toolset section if needed
- Provide clear, actionable examples that users can run with placeholder values
- Include parameter descriptions and required vs optional indicators in azmcp-commands.md
- Keep CHANGELOG.md entries concise but descriptive of the capability added
- Add test prompts to e2eTestPrompts.md following the established naming convention and provide multiple prompt variations
- **eng/vscode/README.md Updates**: When adding new services or commands, update the VSIX README to maintain accurate service coverage and compelling sample prompts for marketplace visibility
- **IMPORTANT**: Maintain alphabetical sorting in e2eTestPrompts.md:
  - Service sections must be in alphabetical order by service name
  - Tool Names within each table must be sorted alphabetically
  - When adding new tools, insert them in the correct alphabetical position to maintain sort order

## Add ne
