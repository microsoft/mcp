# Azure MCP CLI Command Reference

> [!IMPORTANT]
> The Azure MCP Server has two modes: MCP Server mode and CLI mode.  When you start the MCP Server with `azmcp server start` that will expose an endpoint for MCP Client communication. The `azmcp` CLI also exposes all of the tools via a command line interface, i.e. `azmcp subscription list`.  In this document, "command" refers to CLI commands (e.g., `azmcp storage account list`), while "tool" refers to MCP server tools that can be invoked by MCP clients.

## Global Options

The following options are available for most commands:

| Option | Required | Default | Description |
|-----------|----------|---------|-------------|
| `--subscription` | No | Azure CLI profile default or `AZURE_SUBSCRIPTION_ID` env var | The Azure subscription GUID identifier or display name. If not specified, the Azure CLI profile default subscription or `AZURE_SUBSCRIPTION_ID` environment variable will be used. |
| `--tenant` | No | - | The Microsoft Entra ID tenant GUID identifier or display name. |
| `--learn` | No | false | Discover available sub-commands and their parameters without executing any Azure operation. Use on a command group to list commands in that group, or on a specific command to see its options. |

### Discovery with `--learn`

The `--learn` flag enables AI agents and users to progressively discover the Azure MCP CLI without starting an MCP server. It works at every level of the command hierarchy:

```bash
# List all commands available under the 'storage' namespace
azmcp storage --learn

# List all commands under 'storage account'
azmcp storage account --learn

# Show the options for a specific command without executing it
azmcp storage account list --learn
```

The output is a JSON `CommandResponse` containing a list of `CommandInfo` objects with the command name, description, full CLI path, and all supported options. This is equivalent to the `learn` parameter supported by the Azure MCP server tools in namespace mode.

### CLI Logging

In CLI mode, all `azmcp` commands write only JSON to **stdout**. Informational and diagnostic log messages are written to **stderr**. This means AI agents and tools consuming stdout receive clean JSON without log noise.

To see logs while running a CLI command:

```powershell
# Show logs in terminal alongside JSON output (PowerShell / bash)
azmcp storage account list --subscription <sub> 2>&1

# Capture JSON silently, discard logs (PowerShell)
$json = azmcp storage account list --subscription <sub> 2>$null

# Write logs to a file while JSON goes to stdout
azmcp storage account list --subscription <sub> 2>azmcp.log
```

## Available Commands

### Server Operations

The Azure MCP Server can be started in several different modes depending on how you want to expose the Azure tools:

#### Using azmcp locally vs in container images

The commands in this document assume you are running the **`azmcp` CLI locally**
for example as a .NET global tool. In that case the executable is called
`azmcp` and commands such as:

```bash
azmcp server start --mode namespace --transport=stdio
```

are valid.

When you run the **Azure MCP Server container image** `mcr.microsoft.com/azure-sdk/azure-mcp` (for example in Azure Container Apps),
the image already contains an entrypoint that starts the MCP server process.
The image does **not** support overriding the container command with `azmcp ...` directly, as the entrypoint is already configured to start the server.
- Do **not** override the container command / entrypoint with `azmcp ...` when
  deploying the image. Doing so will cause the container to fail to start.
- Leave the command / entrypoint blank in Azure Container Apps so the default
  image entrypoint is used.
- If you need to customize the startup command or add extra arguments, build
  your own image based on the Azure MCP Server and set the ENTRYPOINT and/or
  CMD values in your Dockerfile there. That way you control exactly how the
  server starts without replacing the upstream image entrypoint at runtime.

> [!NOTE]
> ENTRYPOINT defines the executable that always runs; CMD provides
> default arguments to that executable. Overriding the container command in
> many PaaS providers replaces the image's ENTRYPOINT/CMD behavior, which can
> break startup. The Azure MCP Server image ENTRYPOINT in the repository is:

```text
ENTRYPOINT ["./server-binary", "server", "start"]
```

Because the image sets a fixed entrypoint, passing a container command such
as `azmcp ...` will replace or conflict with that entrypoint. If you must
change startup behavior, create a small derived Dockerfile that modifies the
ENTRYPOINT/CMD as needed and deploy your custom image instead of overriding
the command in the PaaS UI.

For the exact Dockerfile used to build the image see:
https://github.com/microsoft/mcp/blob/main/Dockerfile

The remaining sections describe the different server modes that apply to both
the CLI and the container image entrypoint.

#### Default Mode (Namespace)

Exposes Azure tools grouped by service namespace. Each Azure service appears as a single namespace-level tool that routes to individual operations internally. This is the default mode to reduce tool count and prevent VS Code from hitting the 128 tool limit.

If a tool call specifies an unavailable `command`, the router can make one correction attempt using the supplied `intent` when the MCP client supports sampling. If it cannot resolve the command, it returns a tool error listing only the command names available to that tool under the current server configuration, without descriptions or parameter schemas. Select the command that best matches the current intent. To request the full command catalog without executing a command, set `learn=true` with an empty `intent`. An `intent` that is not blank can trigger sampling and execution even when `learn=true`. This behavior also applies to consolidated mode and external-server routing in these modes; CLI help is unchanged.

```bash
# Start MCP Server with namespace-level tools (default behavior)
azmcp server start \
    [--transport <transport>] \
    [--read-only]

# Explicitly specify namespace mode
azmcp server start \
    --mode namespace \
    [--transport <transport>] \
    [--read-only]
```

#### All Tools Mode

Exposes all Azure tools individually. Each Azure service operation appears as a separate MCP tool.

```bash
# Start MCP Server with all tools exposed individually
azmcp server start \
    --mode all \
    [--transport <transport>] \
    [--read-only]
```

#### Single Tool Mode

Exposes a single "azure" tool that handles internal routing across all Azure MCP tools.

```bash
# Start MCP Server with single azure tool
azmcp server start \
    --mode single \
    [--transport <transport>] \
    [--read-only]
```

#### Namespace Filtering

Exposes only tools for specific Azure service namespaces. Use multiple `--namespace` parameters to include multiple namespaces.

```bash
# Start MCP Server with only Storage tools
azmcp server start \
    --namespace storage \
    --mode all \
    [--transport <transport>] \
    [--read-only]

# Start MCP Server with Storage and Key Vault tools
azmcp server start \
    --namespace storage \
    --namespace keyvault \
    --mode all \
    [--transport <transport>] \
    [--read-only]
```

#### Specific Tool Filtering

Exposes only specific tools by name, providing the finest level of granularity. The `--namespace` and `--tool` options cannot be used together. Use multiple `--tool` parameters to include multiple tools. Using `--tool` automatically switches to `all` mode.

```bash
# Start MCP Server with default mode and only subscription and resource group tools
azmcp server start \
    --tool azmcp_subscription_list \
    --tool azmcp_group_list \
    [--transport <transport>] \
    [--read-only]

# Start MCP Server with all mode and essential storage management tools
azmcp server start \
    --mode all \
    --tool azmcp_storage_account_get \
    --tool azmcp_storage_account_create \
    --tool azmcp_storage_blob_get \
    [--transport <transport>] \
    [--read-only]
```

#### Structured Output Mode

Enables MCP protocol structured output (`outputSchema` and `structuredContent`) for compatible clients. Two sub-modes are available:

- `duplicated` — returns the complete result in both `content` and `structuredContent`
- `compact` — returns concise text in `content` and the complete result in `structuredContent`

Enable this only when the client has negotiated MCP protocol version `2025-06-18` or newer.

```bash
# Start MCP Server with structured output (duplicated mode - full content in both fields)
azmcp server start \
    --mode all \
    --structured-output-mode duplicated

# Start MCP Server with structured output (compact mode - concise content, full structuredContent)
azmcp server start \
    --mode all \
    --structured-output-mode compact
```

> For tool authors who want to emit `outputSchema` and `structuredContent` from their commands, see the [Output Schema Migration Guide](https://github.com/microsoft/mcp/blob/main/docs/output-schema-migration.md).

#### Consolidated Mode

Exposes carefully curated tools that group related Azure operations together based on common user workflows and tasks. This mode provides the optimal balance between discoverability and usability by organizing consolidated tools that combine multiple related operations.

Each consolidated tool groups operations that are commonly used together:
- **Resource management**: Groups operations by resource type and action (get, create, edit, delete)
- **Workflow-based**: Organizes tools around common tasks (deployment, monitoring, security)
- **Metadata-aligned**: Only groups commands with exactly the same toolMetadata values (destructive, idempotent, readOnly, etc.)

**Benefits:**
- **Better for AI agents**: Reduces decision complexity by presenting meaningful tool groupings
- **Optimized tool count**: Well under VS Code's 128-tool limit
- **Task-oriented**: Tools are named after user intents (e.g., `get_azure_databases_details`, `deploy_azure_resources_and_applications`)
- **Maintains functionality**: All individual commands are still accessible through the consolidated tools

```bash
# Start MCP Server with consolidated mode
azmcp server start \
    --mode consolidated \
    [--transport <transport>] \
    [--namespace <namespace>] \
    [--read-only]
```

**Configuration file location**: The consolidated tool definitions are maintained in `core/Azure.Mcp.Core/src/Areas/Server/Resources/consolidated-tools.json`. Each definition includes:
- Tool name and description optimized for AI agent selection
- List of mapped individual commands
- Matching toolMetadata (destructive, idempotent, readOnly, secret, etc.)

#### Namespace Mode (Default)

Collapses all tools within each namespace into a single tool (e.g., all storage operations become one "storage" tool with internal routing). This mode is particularly useful when working with MCP clients that have tool limits - for example, VS Code only supports a maximum of 128 tools across all registered MCP servers.

```bash
# Start MCP Server with service proxy tools
azmcp server start \
    --mode namespace \
    [--transport <transport>] \
    [--read-only]
```

#### Single Tool Proxy Mode

Exposes a single "azure" tool that handles internal routing across all Azure MCP tools.

```bash
# Start MCP Server with single Azure tool proxy
azmcp server start \
    --mode single \
    [--transport <transport>] \
    [--read-only]
```

> **Note:**
>
> - For namespace mode, replace `<namespace-name>` with available top level command groups. Run `azmcp -h` to review available namespaces. Examples include `storage`, `keyvault`, `cosmos`, `monitor`, etc.
> - The `--read-only` flag applies to all modes and filters the tool list to only contain tools that provide read-only operations.
> - Multiple `--namespace` parameters can be used together to expose tools for multiple specific namespaces.
> - The `--namespace` and `--mode` parameters can also be combined to provide a unique running mode based on the desired scenario.

#### Server Start Command Options

The `azmcp server start` command supports the following options:

| Option | Required | Default | Description |
|--------|----------|---------|-------------|
| `--transport` | No | `stdio` | Transport mechanism to use. Valid values: `stdio` (default, supported in all distributions) or `http` (supported only in the Docker image distribution and other builds with HTTP enabled; may not be available in local CLI builds). |
| `--mode` | No | `namespace` | Server mode: `namespace` (default), `consolidated`, `all`, or `single` |
| `--namespace` | No | All namespaces | Specific Azure service namespaces to expose (can be repeated). Works with all existing modes to filter tools. |
| `--tool` | No | All tools | Expose specific tools by name (e.g., 'azmcp_storage_account_get'). It automatically switches to `all` mode. It can't be used together with `--namespace`. |
| `--read-only` | No | `false` | Only expose read-only operations |
| `--debug` | No | `false` | Enable verbose debug logging to stderr |
| `--dangerously-disable-http-incoming-auth` | No | false | Dangerously disable HTTP incoming authentication |
| `--dangerously-disable-elicitation` | No | `false` | **⚠️ DANGEROUS**: Disable user consent prompts for sensitive operations |
| `--dangerously-disable-ssrf-protections-by-namespace` | No | None | **⚠️ DANGEROUS**: Disable endpoint SSRF validation for a tool namespace. Repeat the option for multiple namespaces, or specify `ALL` to disable it for every namespace. |
| `--outgoing-auth-strategy` | No | `NotSet` | Outgoing authentication strategy for service requests. Valid values: `NotSet`, `UseHostingEnvironmentIdentity`, `UseOnBehalfOf`. |
| `--dangerously-write-support-logs-to-dir` | No | - | **⚠️ DANGEROUS**: Enables detailed debug-level logging for support and troubleshooting. Specify a folder path where log files will be created with timestamp-based filenames. May include sensitive information in logs. |
| `--cloud` | No | `AzureCloud` | Azure cloud environment for authentication. Valid values: `AzureCloud` (default), `AzureChinaCloud`, `AzureUSGovernment`, or a custom authority host URL starting with `https://`. When a custom authority host URL is used, only the authentication authority host is changed; ARM and other service endpoints continue to use the Azure public cloud. |
| `--disable-caching` | No | `false` | Disable caching of resource responses, requiring repeated requests to fetch fresh data each time. |
| `--structured-output-mode` | No | Disabled | Enables `outputSchema` and `structuredContent` in `all`, `namespace`, `consolidated`, and `single` modes. `duplicated` retains the complete original `content`; `compact` returns concise `content`. Both return the complete structured result. Enable this only when the client supports these fields. |
| `--disable-proxy-tools` | No | `false` | Disable tools that are proxied from sources configured in `/Resources/registry.json`. |

> **⚠️ Security Warning for `--dangerously-disable-elicitation`:**
>
> This option disables user confirmations (elicitations) before running tools that read sensitive data. When enabled:
> - Tools that handle secrets, credentials, or sensitive data will execute without user confirmation
> - This removes an important security layer designed to prevent unauthorized access to sensitive information
> - Only use this option in trusted, automated environments where user interaction is not possible
> - Never use this option in production environments or when handling untrusted input
>
> **Example usage (use with caution):**
> ```bash
> # For automated scenarios only - bypasses security prompts
> azmcp server start --dangerously-disable-elicitation
> ```

> **⚠️ Security Warning for `--dangerously-disable-ssrf-protections-by-namespace`:**
>
> This option disables endpoint SSRF validation used by tools in the selected namespaces, including protocol, hostname allow-list, and private-network checks. When used:
> - Untrusted tool input may cause requests to attacker-controlled or internal endpoints
> - The values identify tool namespaces such as `acr` or `loadtesting`, not endpoint service types
> - Shared ARM SDK clients use the executing command's original setup namespace in every server mode, including consolidated and single-tool mode. Their ARM policy validates every send, including direct CLI and background sends through the shared pipeline. Missing contexts and unresolved namespaces cannot enable a bypass, including `ALL`.
> - Default and named factory HTTP clients use `AntiSSRFPolicy` with `ExternalOnlyLatest` to require HTTPS and block private/reserved DNS-to-IP destinations. Namespace overrides are checked on every send, including cached clients; missing or unresolved execution contexts remain protected even for `ALL`.
> - Factory-created HTTP clients do not automatically follow HTTP redirects, including during namespace overrides. The shared ARM domain policy does not cover raw ARM HTTP requests or SDK clients created outside the shared ARM helper, although factory-created transports still receive DNS/IP protection.
> - Repeat the option for multiple namespaces, or provide multiple space-delimited values (e.g. `--dangerously-disable-ssrf-protections-by-namespace acr loadtesting`)
> - The special value `ALL` disables these protections for every namespace
> - Only use this option temporarily in a fully trusted environment
>
> **Example usage (use with extreme caution):**
> ```bash
> azmcp server start \
>     --dangerously-disable-ssrf-protections-by-namespace acr \
>     --dangerously-disable-ssrf-protections-by-namespace loadtesting
> ```

> **Security warning for outgoing proxy configuration:**
>
> The server selects one explicit proxy in `ALL_PROXY`, `HTTPS_PROXY`, then `HTTP_PROXY`
> order and applies it to both HTTP and HTTPS requests. Requests actually routed through
> that proxy omit transport-level DNS/IP checks; requests excluded by `NO_PROXY` use the
> protected direct route and retain those checks. When none of those settings selects a proxy, `.NET`'s
> `HttpClient.DefaultProxy` supplies environment, operating-system, PAC, and bypass rules
> per destination. Requests routed through a system proxy or PAC rule omit transport DNS/IP
> checks, while destinations for which those rules select no proxy retain them. PAC files
> call this a `DIRECT` result. Debug recording proxies remain a handler-wide exception.
> System and PAC rules are evaluated once to select a transport and again by the selected
> proxy transport while connecting. If a dynamic configuration changes from proxy to direct
> between those evaluations, the direct connection remains on the proxy-designated transport
> and does not receive direct-route DNS/IP filtering. Use only trusted, stable proxy
> configurations with appropriate network restrictions whose routing decision does not change
> during a request. Endpoint validation remains active unless separately bypassed, including
> public-target checks of the original destination's IPs.

> **⚠️ Security Warning for `--dangerously-write-support-logs-to-dir`:**
>
> This option enables detailed debug-level logging that may include sensitive information such as request payloads and authentication details. When enabled:
> - Log files are created in the specified directory with timestamp-based filenames (e.g., `azmcp_20251202_143052.log`)
> - Logs may contain sensitive data that could be useful for support troubleshooting
> - Only use this option when specifically requested by support for diagnosing issues
> - Remove log files after troubleshooting is complete
>
> **Example usage:**
> ```bash
> # For support troubleshooting only
> azmcp server start --dangerously-write-support-logs-to-dir /path/to/logs
> ```

> **Note on `--outgoing-auth-strategy`:**
>
> This option controls how the server authenticates when making requests to downstream Azure services:
> - `NotSet` (default): A safe default is chosen based on other settings
> - `UseHostingEnvironmentIdentity`: Uses the hosting environment's identity (similar to `DefaultAzureCredential`). All outgoing requests use the same identity regardless of the incoming request's identity
> - `UseOnBehalfOf`: Exchanges the incoming request's access token for a new token valid for the downstream service. Only valid when the server is running with HTTP transport and incoming HTTP authentication enabled (i.e., `--transport http` without `--dangerously-disable-http-incoming-auth`)

> **Note on `--cloud`:**
>
> Use this option to target sovereign cloud environments:
> - `AzureCloud` (default): Azure public cloud
> - `AzureChinaCloud`: Azure China (operated by 21Vianet)
> - `AzureUSGovernment`: Azure US Government
> - Custom URL: A custom authority host URL starting with `https://`
>
> **Example usage:**
> ```bash
> # Connect to Azure US Government cloud
> azmcp server start --cloud AzureUSGovernment
> ```

#### Server Info

```bash
# Get information about the MCP server, which includes the server's name and version.
azmcp server info
```

### Azure Data Manager for Energy Operations

```bash
# Check authentication and connectivity for an ADME endpoint and data partition
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme health check --endpoint <endpoint> \
                         --data-partition <data-partition> \
                         [--tenant <tenant>] \
                         [--auth-app-id <application-id-or-app-id-uri>]

# Get a schema by its fully-qualified OSDU kind
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme schema get --endpoint <endpoint> \
                       --data-partition <data-partition> \
                       --kind <authority:source:entity-type:version> \
                       [--tenant <tenant>] \
                       [--auth-app-id <application-id-or-app-id-uri>]

# List schemas with optional identity, lifecycle, scope, version, and paging filters
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme schema list --endpoint <endpoint> \
                        --data-partition <data-partition> \
                        [--tenant <tenant>] \
                        [--auth-app-id <application-id-or-app-id-uri>] \
                        [--authority <authority>] \
                        [--source <source>] \
                        [--entity-type <entity-type>] \
                        [--status <PUBLISHED|DEVELOPMENT|OBSOLETE>] \
                        [--scope <SHARED|INTERNAL>] \
                        [--schema-version-major <major>] \
                        [--schema-version-minor <minor>] \
                        [--schema-version-patch <patch>] \
                        [--latest-version] \
                        [--offset <offset>] \
                        [--limit <limit>]

# Search OSDU records by kind and Lucene criteria; query pagination is the default
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme search --endpoint <endpoint> \
                  --data-partition <data-partition> \
                  --kind <authority:source:entity-type:version> [<kind>...] \
                  [--query <lucene-query>] \
                  [--limit <limit>] \
                  [--cursor-pagination-mode] \
                  [--search-after] \
                  [--cursor <cursor>] \
                  [--offset <offset>] \
                  [--returned-fields <path> [<path>...]] \
                  [--aggregate-by <path>] \
                  [--track-total-count] \
                  [--sort <json-object>] \
                  [--spatial-filter <json-object>] \
                  [--query-as-owner] \
                  [--excluded-fields <path> [<path>...]] \
                  [--highlighted-fields <path> [<path>...]] \
                  [--suggest-phrase <phrase>] \
                  [--tenant <tenant>] \
                  [--auth-app-id <application-id-or-app-id-uri>]

Use cursor pagination for point-in-time snapshots, bulk processing, or more than 10000 results.
Supplying `--cursor` or `--search-after` also selects it.
Cursor pagination cannot use `--offset` or `--aggregate-by`. Query pagination is the default and limits `--offset` plus `--limit` to 10000.
Cursor searches return `results.nextCursor`.
Pass `nextCursor` unchanged as `--cursor`. Keep the same endpoint, data partition, tenant, auth app ID, kinds, sort,
and `--search-after` setting. For snapshot paging, resend all original criteria. With `--search-after`, the service
may support per-page overrides such as `--limit` and `--returned-fields`.
`nextCursor` is omitted when the cursor-search result is empty or the service returns no continuation.
For ADME instances registered with a customer-specific resource application, use `--auth-app-id` to set the token audience. A GUID is interpreted as `<guid>/.default`; an `api://` or `https://` App ID URI is also accepted and has `/.default` appended when needed. This is independent of `--tenant`, which selects the tenant that issues the token.

# Fetch multiple records by fully-qualified OSDU record id
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme storage record fetch --endpoint <endpoint> \
                                  --data-partition <data-partition> \
                                  --ids <id> [<id>...] \
                                  [--attributes <path> [<path>...]] \
                                  [--frame-of-reference] \
                                  [--tenant <tenant>] \
                                  [--auth-app-id <application-id-or-app-id-uri>]

# Get the latest or a specific version of an OSDU record, optionally projecting attributes
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme storage record get --endpoint <endpoint> \
                                --data-partition <data-partition> \
                                --id <record-id> \
                                [--version <version>] \
                                [--attributes <path> [<path>...]] \
                                [--tenant <tenant>] \
                                [--auth-app-id <application-id-or-app-id-uri>]

# List record ids for a fully-qualified OSDU kind
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme storage record list --endpoint <endpoint> \
                                 --data-partition <data-partition> \
                                 --kind <authority:source:entity-type:version> \
                                 [--limit <limit>] \
                                 [--cursor <cursor>] \
                                 [--tenant <tenant>] \
                                 [--auth-app-id <application-id-or-app-id-uri>]

# The record listing returns results.nextCursor.
# Pass nextCursor unchanged as --cursor with the same endpoint, data partition, kind, tenant, and auth app ID.
# You may change --limit between pages. Omit --cursor for the first page and stop when nextCursor is absent.
# An empty record-ID page can still have a nextCursor.

# List all numeric versions of an OSDU record
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp adme storage record version list --endpoint <endpoint> \
                                         --data-partition <data-partition> \
                                         --id <record-id> \
                                         [--tenant <tenant>] \
                                         [--auth-app-id <application-id-or-app-id-uri>]
```

### Azure Advisor Operations

```bash
# List individual Azure Advisor recommendations and their affected-resource details.
# For global recommendation metadata/catalog lookups, including service-retirement metadata by tracking ID,
# use advisor metadata list instead; that command does not require a subscription.
# Supports filters for category, subcategory, impact, recommendation status such as New, Postponed,
# Dismissed, or Completed, recommendation type ID,
# affected resource, resource type, free text, tracking ID, retirement date, and scope.
# For status-filtered requests, use list to retrieve individual recommendations; use summary only
# for status counts or grouped analysis.
# Broad or unscoped top, critical, important, prioritized, priority, or equivalent prioritization
# intent that does not identify a specific recommendation type must use summary --group-by
# recommendation-type --prioritized true first. Requests that identify a specific recommendation type can use list
# directly with a one-value --recommendation-type-ids array and --prioritized true. For other requests for individual
# recommendations, use list directly with any supported filters; no prior summary call is required.
# Use summary for counts, totals, rankings, distributions, or grouped analysis, not aggregates of
# limited list results. After a summary, use list with --recommendation-type-ids to retrieve individual
# recommendations or affected resources for a selected group, preserving the applicable filters.
# For a selected recommendation type, list can also order the matching individual recommendations.
#
# Choose one or more subscriptions or a single Service Group scope. --resource-group applies only to subscriptions.
# For all accessible subscriptions, obtain their IDs using the existing subscription-list operation and pass
# --subscriptions; each call must stay within one tenant. For a specific Service Group, pass its name, ID,
# or full ARM resource ID with --service-group. The tool resolves that scope through tenant-wide ARG.
# Service Groups are not automatically enumerated.
# Names and IDs resolve among accessible direct children of the tenant-root Service Group.
# Matching is case-insensitive and exact; punctuation and internal spaces are preserved.
# If neither scope is supplied, the configured default subscription is used.
# Status defaults to New. --top defaults to 50 and is clamped to 1-100.
# --prioritized optionally orders matching records; --show-prioritization-signals optionally
# includes available signal details. Both default to false; signals require --prioritized true.
# Returns one page of recommendation records in ARM resource shape, a truncation indicator and, when available, a continuation token.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor recommendation list [--subscriptions <subscription1> [<subscription2> ...]] \
                                  [--resource-group <resource-group>] \
                                  [--service-group <service-group>] \
                                  [--prioritized <true|false>] \
                                  [--top <top>] \
                                  [--continuation-token <token>] \
                                  [--category <category>] \
                                  [--product-family <family>] \
                                  [--impact <impact>] \
                                  [--status <New|Postponed|Dismissed|Completed>] \
                                  [--recommendation-type-ids <guid1> [<guid2> ...]] \
                                  [--resource-types <resource-type1> [<resource-type2> ...]] \
                                  [--resource <resource>] \
                                  [--search <search>] \
                                  [--sub-category <sub-category>] \
                                  [--tracking-ids <tracking-id1> <tracking-id2> ...] \
                                  [--retirement-date <eq|lt|le|gt|ge>:<yyyy-MM-dd>] \
                                  [--show-prioritization-signals <true|false>] \
                                  [--minimum-savings <amount>]
```

#### Recommendation list behavior

| Setting | Behavior |
| --- | --- |
| `--prioritized false` or omitted | Cost/IdleResources uses unrounded lifecycle savings descending, then recommendation ID ascending; other workflows order by recommendation ID ascending for stable paging. |
| `--prioritized true` | Requires exactly one distinct value in `--recommendation-type-ids`. Use it directly when the request identifies a specific recommendation type, or for a selected type after cross-type prioritization with recommendation summary. The selected type's metadata category determines the instance metric. Non-Cost types order by `criticalityScore` descending, treating missing scores as zero. |
| Prioritized Cost drill-down | When the selected recommendation type's metadata category is Cost, ranks records by retail USD savings. Converts `savings.retail.dailyPotentialSavings` to an annual value by multiplying it by 12 and 30.4, with `extendedProperties.annualSavingsAmount` as fallback only outside Cost/IdleResources. Within Cost/IdleResources, uses structured yearly potential savings for open states or realized savings for Completed. The selected score is rounded to two decimals before ordering descending. Missing, invalid, or non-finite savings sort last; zero remains valid. |
| Ordering ties | Effective retirement date ascending (instance date with metadata fallback), unknown dates last, then case-insensitive resource name ascending, then recommendation ID ascending. |
| `--show-prioritization-signals true` | Requires `--prioritized true`; rejected if prioritized is false or omitted. Includes the original `properties.signalBreakdown` payload when available, preserving its backend-provided JSON shape; unavailable signals are omitted. Including signals does not change filtering or ordering. |
| Result limit | Returns one native ARG page of up to `top` records (default 50, maximum 100), without a KQL limit that would hide later pages. When present, pass `continuationToken` unchanged as `--continuation-token` with the same scope, tenant, filters, ordering and `top`. `areResultsTruncated` is true while another page exists or ARG reports incomplete results. A terminal truncated page without a token is still incomplete. |

List continuation is separate from display expansion and from the internal processing batches used by prevalidation.
Use separate calls and tokens for each type when requesting per-type detail; a multi-type list has one shared page size.
Stop on a repeated token or a failed page and report incomplete coverage. Pages read live data, not a point-in-time snapshot.
Summary totals are computed server-side; do not reconstruct them from a page of records.

- Specify either `--subscriptions` or `--service-group`, not both. `--service-group` accepts a display name, resource-name identifier, or full ARM resource ID. List, summary, and update reuse the same tenant-wide ARG resolution. Identifiers take precedence over matching display names; ambiguous display names require an explicit ID. Missing, inaccessible, or incomplete Service Group resolution never falls back to a subscription.
- List, summary, and prevalidation use only `--subscriptions` for one or more subscription names/IDs; values are de-duplicated. MCP callers pass an array, including for one subscription: `{"subscriptions":["sub-a"]}`. Omitted/null scope and empty MCP scope arrays preserve configured-default behavior. Invalid entries such as `[""]` are rejected. Failed all-accessible discovery must never be replaced with an empty array or omitted scope.
- List and summary use only `--recommendation-type-ids` and `--resource-types`, with OR semantics within each filter and one-element MCP arrays for a single value. Removed singular argument names are rejected, not aliases. Prevalidation, metadata get, and remediation get still take one singular `--recommendation-type-id`; metadata list retains its singular `--resource-type`. Update retains one scalar subscription scope and its existing single-ID/batch-ID contracts.
- Status defaults to `New`; both listing modes also support explicit `Postponed`, `Dismissed`, and `Completed`.
- With both `--category Cost` and `--sub-category IdleResources`, both listing modes sort by yearly potential savings for New, Postponed, and Dismissed, or realized savings for Completed. Normal listing uses full precision followed by recommendation ID; prioritized listing rounds its savings score to two decimals before the existing retirement-date, resource-name, and ID ties. Missing values sort last. Other workflows keep their existing ordering.
- Category, impact, resource type, subcategory, tracking IDs, and retirement-date filters require matching English recommendation metadata. Without these filters, records without matching metadata remain eligible.
- Resource type also requires a substring match in the instance resource ID. `--resource` searches that ID, while `--search` matches the original instance problem text before metadata enrichment. Prefer structured filters when they express the request.
- Tracking IDs and retirement-date filters can be combined. They imply `ServiceUpgradeAndRetirement`; an explicitly supplied subcategory must match it.
- Retirement-date filtering uses the metadata date, not the effective date used for ordering.
- Results are individual recommendation records, not distinct resources. Each record's `name` is its recommendation ID.
- `--prioritized` orders matching list records for an explicitly identified recommendation type, whether supplied directly by the user or selected from a prior summary. Broad or unscoped prioritization intent that does not identify a specific recommendation type must route to summary with `--group-by recommendation-type --prioritized true` first.
- `--minimum-savings` requires both Cost and IdleResources and keeps records whose structured annualized retail potential savings (daily potential savings × 12 × 30.4) meet or exceed the non-negative USD amount. Cost/IdleResources calculations never substitute legacy monetary fields for missing structured pricing; valid zero remains zero, not unavailable. Existing legacy fallback outside this scope is unchanged.
- Lifecycle details expose supported `lastUpdated` as **State last changed**, not a customer-specific/platform-specific change time or a resource deletion date. Resource deletion dates, when available, are separate savings/change-history evidence.
- `--product-family` filters list results and both normal and prioritized summaries using a case-insensitive exact match against metadata service family. Any non-empty family name is accepted; values are not limited to a fixed list. There is no resource-provider fallback: records with a missing metadata family do not match a family filter but remain eligible when it is omitted. Filtering happens before counts, savings totals, ranking, and `--top`.

```bash
# Prevalidate one Advisor Cost/IdleResources recommendation type before considering deletion.
# Uses current New recommendations, existing Advisor discovery and Azure Monitor metrics, and
# compiled ResourceInsights checks selected by resource type with a recommendation-type-ID guard.
# No deletion, script execution, or recommendation-state updates are performed.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor recommendation prevalidate --recommendation-type-id <guid> \
                                        [--subscriptions <subscription1> [<subscription2> ...]] \
                                        [--service-group <service-group>] \
                                        [--resource-group <resource-group>] \
                                        [--resources <resource-arm-id1> <resource-arm-id2> ...] \
                                        [--top <positive-count>] \
                                        [--minimum-unused-days <1-365>] \
                                        [--tenant <tenant>]
```

#### Recommendation prevalidation behavior

- `--recommendation-type-id` is required. Cost, IdleResources, and New are enforced internally, not additional inputs.
- Scope reuses list/summary behavior: one or more subscriptions, or one Service Group; never combine those scope families. Resource groups apply only to subscription scope.
- `--resources` selects exact full affected-resource ARM IDs only. Reuse IDs already present in prior list results. When only names are available, resolve them through recommendation list and ask the user to disambiguate before calling prevalidation; do not use name or substring matching here. Missing selections are returned as `unmatchedResources`.
- Omitting `--resources` validates the selected type across the scope. Discovery reuses the existing list query and actual ARG continuation tokens without list's normal 100-record cap. Processing uses batches of 25 distinct affected resources, not a 25-resource total limit. An optional positive `--top` caps resources after selection. `checkedResourceCount` and bucket counts report checked resources; `remainingResourceCount` reports the known unprocessed count after a requested limit, or is unavailable when discovery is incomplete. A requested subset or incomplete source query sets `areResultsTruncated` and never establishes complete-scope safety. With incomplete discovery, an unmatched ID means not found in the returned portion, not confirmed absent; no unknown remaining count is invented.
- Independent resource-type checks and activity signals run concurrently with a shared maximum of four ARM/ARG/Monitor read operations per invocation. ARM groups run independently, pages within each group remain sequential, and check results are merged in catalog order. Dependent deletion probes run only after detection checks. Cancellation propagates and unreadable gating evidence remains unverified.
- The single compiled catalog contains the 16 onboarded ResourceInsights definitions. Checks are selected by actual resource type, then guarded by recommendation type ID. Unsupported pairs require review; pending-onboarding definitions are not loaded.
- Rechecks current detection, effective resource/parent/resource-group/subscription management locks, visible dependencies, resource-specific risks, and minimum unused age. `--minimum-unused-days` defaults to 30. The latest declared ARM, Resource Graph, or Azure Monitor activity signal is used. Monitor requests align to UTC minute precision while still requiring complete numeric daily coverage. Missing telemetry is not zero usage, and insufficient history requires review. Recent activity never overrides an existing blocker.
- Returns `safe`, `needsReview`, and `blocked` resource arrays, every check's evidence, manual confirmations, bucket counts, known savings/cost totals and missing-value counts. Monetary amounts reuse Advisor's existing normalized values and are labeled Retail USD, not contractual savings. Resource amounts and bucket totals are rounded to two decimal places, with midpoint values rounded away from zero. Totals sum full-precision values before rounding; missing amounts remain unavailable, not zero.
- Only resources blocked by a failed scope/detection check are probed for a confirmed Delete event in Resource Graph's last 14 days of change history. Confirmed-deleted resources remain in `blocked`, with `resourceDeletedOn`, a no-action-needed `reason`, `canPostponeDismiss=false`, no outstanding manual confirmations, and a separate `deletedCount` in the bucket summary. Their explanation states automatic recommendation removal within 72 hours once Advisor refreshes. Missing, unreadable, malformed, or truncated deletion evidence never proves deletion or changes a bucket; the probe outcome is included in `checks`. A published savings timestamp alone is not confirmation of current deletion.
- `safe` means the automated checks passed at the evaluation time, not deletion authorization or completion of manual checks. Advisory CLI/PowerShell guidance is returned but never executed. Dependency scans cannot prove the absence of RBAC-hidden, external, data-plane, or recently changed consumers.
- The executing identity needs resource and Advisor read access, `Microsoft.Authorization/locks/read`, `Microsoft.Resources/changes/read` for change-history evidence, and Monitor metric read access where declared. OBO uses the caller's permissions; hosting-identity mode uses the server identity. Inaccessible gating evidence requires review rather than a pass.

```bash
# Update the customer-provided state of an Advisor recommendation in a subscription or service group.
# Use --subscription with an Azure subscription ID or name, use --service-group with a Service Group name, ID, or full ARM ID,
# or omit both to use the configured default subscription. Do not specify both. Supply exactly one of
# --recommendation-id (one stable recommendation ID) or --recommendation-ids (an explicit batch of distinct IDs).
# Do not use affected-resource ARM IDs or recommendation-type GUIDs as update IDs.
# A batch shares one scope, tenant, status, and date/reason, and uses one server destructive-consent request.
# Set the state to New, Postponed,
# Dismissed, or Completed. Postponed requires a future ISO 8601 date and time with a timezone offset. For Dismissed,
# an omitted reason or natural-language intent that cannot be mapped to a supported reason defaults to Other. New reactivates
# a postponed, dismissed, or completed recommendation. Security and platform-resolved recommendations cannot
# be updated. A single-ID request preserves the existing recommendation result with id, name, type, and properties.
# Batch requests return results with recommendationId, outcome (Succeeded, Failed, Unverified, NotAttempted),
# the updated recommendation when successful, and statusCode/error when available. They are not atomic:
# lost or malformed responses are Unverified, not confirmed failures;
# failures retain earlier successes and do not trigger retries. Cancellation stops further writes, retains
# completed results, and marks an interrupted write Unverified and remaining IDs NotAttempted.
# All-success batches return 200; mixed successes return 207; no-success batches return a failure status.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor recommendation update [--subscription <subscription>] \
                                    [--service-group <service-group>] \
                                    [--recommendation-id <recommendation-id>] \
                                    [--recommendation-ids <id1> <id2> ...] \
                                    --recommendation-status <New|Postponed|Dismissed|Completed> \
                                    [--postponed-until-date-time <date-time-with-offset>] \
                                    [--recommendation-dismiss-reason <ExcessiveCostInvestmentRequired|ImplementationStepsAreUnclear|IncompatibleWithTheCurrentConfiguration|RiskIsAcceptable|TooComplexOrImpracticalToImplement|AnAlternativeSolutionIsAlreadyInPlace|Other>] \
                                    [--tenant <tenant>]

# List Azure Advisor insights (aggregated KPIs such as idle resources and potential savings, zonal resiliency coverage,
# and service retirement impact) for a Service Group (--service-group, the name such as 'commerce'), a subscription
# (--subscription), or ALL accessible Service Groups and subscriptions when neither is given (no default subscription is applied). The two scopes are
# mutually exclusive. Service retirement
# insights exist for both scopes; other insights are Service Group only. Filter by --insight-name; results are capped by --top.
# Each insight returns name, domain, scope type and ID, last updated time, and KPIs with typed values (USD amounts carry a unit).
# If several tenants are accessible and no subscription is given, --tenant must be specified.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor insight list [--service-group <service-group>] \
                           [--subscription <subscription>] \
                           [--insight-name <insight-name>] \
                           [--top <1-500>] \
                           [--tenant <tenant>]

# Summarize Advisor recommendation counts, totals, rankings, and distributions in a subscription or service group,
# or rank recommendation types by priority with --prioritized true.
# Use --subscriptions with one or more Azure subscription IDs or names, or --service-group with a Service Group name, ID, or full ARM ID,
# or omit scope to use the configured default subscription. Do not combine subscription
# options with --service-group.
# --resource-group can only be used with subscription scope.
# Group by recommendation-type, category, impact, resource-type, status, sub-category, or retirement-date.
# --group-by defaults to category. All groupings except status include only active New recommendations unless
# a Cost + IdleResources --status or historical input is provided.
# Only Cost + IdleResources supports summary --status (New, Postponed, Dismissed, Completed),
# --minimum-savings, and historical inputs (--as-of, --from, --to). These combinations are validated;
# Cost without IdleResources is not sufficient. Historical inputs default to Completed. Without historical inputs,
# status grouping includes all lifecycle states and other summary and prioritized queries default to New.
# An explicit Cost/IdleResources status is applied consistently to both modes, including with a historical window.
# Elsewhere, status grouping keeps all states and other summaries keep New; explicit summary --status is rejected.
# Pre-existing list --status support across categories is unchanged.
# Recommendation-type groups return recommendation type ID GUID keys with English metadata labels. Resource-type groups use
# properties.impactedField with resource-ID extraction only as a fallback. Category, impact, subcategory, and
# retirement date come from recommendation-type metadata only; recommendations whose type has no English metadata are
# excluded from every summary.
# Retirement filters are one-sided: le:<end-date> includes overdue active recommendations and is not a bounded
# next-N window.
# --prioritized true (top recommendations, top actions, most critical, or what-should-I-fix-first requests) ranks
# recommendation types and defaults --top to 10. It ranks New recommendations by default,
# or Completed with Cost/IdleResources historical inputs; an explicit Cost/IdleResources --status overrides either default.
# Order: metadata priority score, retail USD savings (daily potential savings x 12 x 30.4, else the legacy annual
# amount outside Cost/IdleResources; realized savings for completed Cost/IdleResources recommendations), summed criticality score,
# earliest retirement date (missing last), and affected-resource count (fewest first for Cost, most first otherwise),
# then case-insensitive label and recommendation type ID ascending.
# Savings use full precision for ranking and are rounded to cents in the returned groups.
# For Cost + IdleResources, metadata priority still takes precedence over savings: yearly potential savings for
# New, Postponed, and Dismissed, or realized savings for Completed. Use --prioritized true for ranked
# opportunity discovery; normal recommendation-type groups retain record-count ordering for frequency questions.
# Cost type totals follow lifecycle-specific savings ordering independently of the selected grouping.
# Completed Cost IdleResources records do not contribute to yearly potential savings, including within mixed-state reports.
# Missing values sort last and are never treated as zero. Reserved instances keep only the three-year, seven-day
# lookback scenario. Each group returns its distinct affected-resource count, totalRecommendations is the sum of those
# counts (affected resources per type, not records), and each group carries a prioritizationSignals object
# (category, impact, subCategory, retirementDate, retirementWindow, annualSavings, resourceTypeCriticality,
# criticalService, effort, actionability, costImplication) used to explain the rank in plain business language.
# Drill into a type with advisor recommendation list --recommendation-type-ids <group-key> --prioritized true.
# Subscription values supplied with --subscriptions are de-duplicated
# and queried as one same-tenant subscription set. Use this array for one or more explicit subscriptions;
# cross-tenant subscription sets are not supported.
# Use --service-group for one explicitly supplied Service Group; it cannot be combined with subscription scope.
# The complete selected scope is queried together so ranking, distinct-resource counts, and savings aggregation
# are global, not independently computed per batch.
# --recommendation-type-ids and --resource-types accept one or more values with OR semantics.
# Their singular argument names are no longer supported for list and summary.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor recommendation summary [--subscriptions <subscription1> [<subscription2> ...]] \
                                     [--service-group <service-group>] \
                                     [--group-by <group-by>] \
                                     [--prioritized <true|false>] \
                                     [--category <Cost|HighAvailability|Security|Performance|OperationalExcellence>] \
                                     [--product-family <family>] \
                                     [--impact <High|Medium|Low>] \
                                     [--recommendation-type-ids <recommendation-type-id1> [<recommendation-type-id2> ...]] \
                                     [--resource-types <resource-type1> [<resource-type2> ...]] \
                                     [--resource <resource>] \
                                     [--search <search>] \
                                     [--sub-category <sub-category>] \
                                     [--retirement-date <eq|lt|le|gt|ge>:<yyyy-MM-dd>] \
                                     [--status <New|Postponed|Dismissed|Completed>] \
                                     [--minimum-savings <amount>] \
                                     [--as-of <utc-date-time>] \
                                     [--from <utc-date-time>] \
                                     [--to <utc-date-time>] \
                                     [--top <1-100>] \
                                     [--resource-group <resource-group>] \
                                     [--tenant <tenant>]

# For Cost summaries, --as-of evaluates Advisor savings formulas at the supplied UTC timestamp.
# --from and --to include completed recommendations whose resourceDeletedOn falls within the inclusive UTC window;
# open New, Postponed, and Dismissed recommendations remain available unless an explicit --status excludes them.
# When --to is omitted, --as-of supplies the window's upper bound. The start must not exceed the effective upper bound.
# With --category Cost --sub-category IdleResources, both normal and prioritized summaries return summary.cost with:
# - Retail USD currencyTotals for potential savings, accumulated waste, and realized savings.
# - pricingBasis = Retail on summary.cost and its typeTotals, identifying the source used for these calculations.
# - recommendationCount, billReducingOpportunityCount, zeroSavingsCount, and unavailablePricingCount.
# - typeTotals by recommendation type, statusTotals with lifecycle counts, and value-availability counts.
# - Supplied asOfUtc, fromUtc, and toUtc calculation timestamps.
# Cost totals always cover the complete filtered population, including types hidden by --top.
# Cost totals and groups come from the same paged query and filtered population.
# Normal summaries aggregate matching records; prioritized summaries reuse the existing per-resource aggregation.
# No separate latest-record Cost query or deduplication is applied.
# Unknown money remains absent rather than becoming zero. Records with no available savings measure
# remain included in counts and are identified by unavailablePricingCount. Potential savings apply to open recommendations;
# completed recommendations contribute realized savings instead. These are Advisor estimates, not billing history.
# Completed recommendations retain their published accumulated Cost without further accrual.
# An unfiltered Completed query includes records without deletion dates or pricing; explicit --from/--to
# windows select known deletion dates and do not represent every currently Completed resource.
# Prioritized groups expose scalar retail savings in USD.
# Ranking stays metadata priority first in every workflow, then savings highest first
# (realized savings for completed Cost/IdleResources recommendations), followed by the existing non-monetary tie-breakers.
# Currency names are not a ranking criterion. Calculated amounts use retail USD values only.
# Raw contractual savings and provider/billing currency metadata remain available in list resource details,
# but are not used for calculated totals, filters, or ranking.

# List the global, subscription-independent Azure Advisor recommendation metadata catalog (also called recommendation types)
# from Azure Resource Graph. Use it for metadata/catalog lookups, including service-retirement metadata by Service Health
# tracking ID, even when no subscription or active recommendation instance is specified. Use recommendation list for actual
# subscription-scoped recommendation records. Use metadata in greenfield environments with no generated recommendations,
# or filter by supported resource type during brownfield onboarding. Supports service-retirement filtering by tracking ID and retirement
# date expression. Service-retirement filters apply to the ServiceUpgradeAndRetirement subcategory; conflicting
# subcategory filters are rejected. Pages contain up to 1000 entries, ordered across the full query by
# impact (High, Medium, Low), display name and ID. Pass continuationToken back with unchanged filters and language.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor metadata list [--language <language>] \
                            [--continuation-token <token>] \
                            [--resource-type <resource-type>] \
                            [--impact <High|Medium|Low>] \
                            [--category <Cost|HighAvailability|Security|Performance|OperationalExcellence>] \
                            [--sub-category <sub-category>] \
                            [--tracking-id <tracking-id>] \
                            [--retirement-date <eq|lt|le|gt|ge>:<yyyy-MM-dd>]

# Get Azure Advisor metadata for a specific recommendation type id. Explains what an Advisor
# recommendation type means, including its display name, category, sub-category, impact,
# supported resource type, description, potential benefits, and a learn-more documentation
# link for the recommendation.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor metadata get --recommendation-type-id <recommendation-type-id> \
                           [--language <language>]

# Fix, resolve, or remediate a specific Azure Advisor recommendation type id. Use this whenever you are asked
# how to fix or how to resolve an Advisor recommendation. Returns its remediation package:
# step-by-step remediation steps plus ready-to-run artifacts, scripts, and deployment templates in ARM
# template, Bicep, Azure CLI, PowerShell, and terraform formats to remediate the issue. Also indicates
# remediation characteristics such as whether it is destructive, reversible, or grounded, along with its
# confidence, effort, and output type.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor remediation get --recommendation-type-id <recommendation-type-id>

# Get the current Azure Advisor status (On Track = no significant risks, Attention Needed = limited and manageable
# issues, At Risk = material risks, Critical = immediate action required, Unavailable = no active recommendations) and
# criticality tier (MissionCritical = Tier 0, BusinessCritical = Tier 1, BusinessOperational = Tier 2,
# Administrative = Tier 3, NotApplicable; Tier0-Tier3 and 0-3 are accepted aliases) of one Service Group
# (--service-group, the name such as 'commerce') or of ALL Service Groups when none is given. Filter by --criticality
# and --status, for example --criticality MissionCritical --status "Attention Needed" for mission-critical Service
# Groups that need attention; each page is capped by --top (default 50, maximum 500). Pass continuationToken
# back with unchanged tenant, filters and top to retrieve the next page. Each result returns the Service Group name and ID,
# criticality, status, status description, a description of where to focus, the goal when set, and last updated time.
# The response also includes statusCalculationExplanation once, explaining how the overall assessment is calculated.
# If several tenants are accessible, --tenant must be specified.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp advisor servicegroupintelligence get [--service-group <service-group>] \
                                           [--criticality <MissionCritical|BusinessCritical|BusinessOperational|Administrative|NotApplicable>] \
                                           [--status <"On Track"|"Attention Needed"|"At Risk"|Critical|Unavailable>] \
                                           [--top <1-500>] \
                                           [--continuation-token <token>] \
                                           [--tenant <tenant>]
```

### Azure AI Services Speech Operations

```bash
# Recognize speech from an audio file using Azure AI Services Speech
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech stt recognize --endpoint <endpoint> \
                           --file <file-path> \
                           [--language <language>] \
                           [--phrases <phrase-hints>] \
                           [--format <simple|detailed>] \
                           [--profanity <masked|removed|raw>]
```

#### Phrase Hints for Improved Accuracy

The `--phrases` parameter supports multiple ways to specify phrase hints that improve speech recognition accuracy:

**Multiple Arguments:**
```bash
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech stt recognize --endpoint <endpoint> --file audio.wav \
    --phrases "Azure" --phrases "cognitive services" --phrases "machine learning"
```

**Comma-Separated Values:**
```bash
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech stt recognize --endpoint <endpoint> --file audio.wav \
    --phrases "Azure, cognitive services, machine learning"
```

**Mixed Syntax:**
```bash
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech stt recognize --endpoint <endpoint> --file audio.wav \
    --phrases "Azure, cognitive services" --phrases "machine learning"
```

Use phrase hints when you expect specific terminology, technical terms, or domain-specific vocabulary in your audio content. This significantly improves recognition accuracy for specialized content.

```bash
# Synthesize speech from text and save to an audio file using Azure AI Services Speech
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech tts synthesize --endpoint <endpoint> \
                            --text <text-to-synthesize> \
                            --outputAudio <output-file-path> \
                            [--language <language>] \
                            [--voice <voice-name>] \
                            [--format <audio-format>] \
                            [--endpointId <custom-voice-endpoint-id>]
```

#### Text-to-Speech Parameters

| Parameter | Required | Description |
|-----------|----------|-------------|
| `--endpoint` | Yes | Azure AI Services endpoint URL (e.g., `https://your-service.cognitiveservices.azure.com/`) |
| `--text` | Yes | The text to convert to speech |
| `--outputAudio` | Yes | Path where the synthesized audio file will be saved (e.g., output.wav, speech.mp3) |
| `--language` | No | Speech synthesis language (default: en-US). Examples: es-ES, fr-FR, de-DE |
| `--voice` | No | Neural voice to use (e.g., en-US-JennyNeural, es-ES-ElviraNeural). If not specified, default voice for the language is used |
| `--format` | No | Output audio format (default: Riff24Khz16BitMonoPcm). Supported formats: Riff24Khz16BitMonoPcm, Audio16Khz32KBitRateMonoMp3, Audio24Khz96KBitRateMonoMp3, Ogg16Khz16BitMonoOpus, Raw16Khz16BitMonoPcm |
| `--endpointId` | No | Endpoint ID of a custom voice model for personalized speech synthesis |

#### Supported Audio Formats

The `--format` parameter accepts the following values:

- **WAV formats**: `Riff24Khz16BitMonoPcm` (default), `Riff16Khz16BitMonoPcm`, `Raw16Khz16BitMonoPcm`
- **MP3 formats**: `Audio16Khz32KBitRateMonoMp3`, `Audio24Khz96KBitRateMonoMp3`, `Audio48Khz192KBitRateMonoMp3`
- **OGG/Opus formats**: `Ogg16Khz16BitMonoOpus`, `Ogg24Khz16BitMonoOpus`

**Examples:**

```bash
# Basic text-to-speech synthesis
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech tts synthesize --endpoint https://myservice.cognitiveservices.azure.com/ \
    --text "Hello, welcome to Azure AI Services Speech" \
    --outputAudio welcome.wav

# Synthesize with specific language and voice
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech tts synthesize --endpoint https://myservice.cognitiveservices.azure.com/ \
    --text "Hola, bienvenido a los servicios de voz de Azure" \
    --outputAudio spanish-greeting.wav \
    --language es-ES \
    --voice es-ES-ElviraNeural

# Generate MP3 output with high quality
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech tts synthesize --endpoint https://myservice.cognitiveservices.azure.com/ \
    --text "This is a high quality audio output" \
    --outputAudio output.mp3 \
    --format Audio48Khz192KBitRateMonoMp3

# Use custom voice model
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp speech tts synthesize --endpoint https://myservice.cognitiveservices.azure.com/ \
    --text "This uses my custom trained voice" \
    --outputAudio custom-voice.wav \
    --voice my-custom-voice-model
    --endpointId my-custom-voice-endpoint-id
```

### Azure App Configuration Operations

```bash
# List App Configuration stores in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appconfig account list --subscription <subscription> \
                            [--resource-group <resource-group>]

# Delete a key-value setting
# Returns: { key, label, existed, message } — 'existed' is true if the key was present and deleted, false if it was already absent
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appconfig kv delete --subscription <subscription> \
                          --account <account> \
                          --key <key> \
                          [--label <label>]

# Get key-value settings in an App Configuration store
# Use --key to retrieve a single key-value, or --key-filter for wildcard matches (e.g., 'App*'). --key and --key-filter are mutually exclusive.
# Use --label to scope to a specific label, or --label-filter for wildcard label matches. --label and --label-filter are mutually exclusive.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appconfig kv get --subscription <subscription> \
                       --account <account> \
                       [--key <key>] \
                       [--label <label>] \
                       [--key-filter <key-filter>] \
                       [--label-filter <label-filter>]

# Lock (make it read-only) or unlock (remove read-only) a key-value setting
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appconfig kv lock set --subscription <subscription> \
                            --account <account> \
                            --key <key> \
                            [--label <label>] \
                            [--lock]

# Set a key-value setting
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appconfig kv set --subscription <subscription> \
                       --account <account> \
                       --key <key> \
                       --value <value> \
                       [--label <label>] \
                       [--content-type <content-type>] \
                       [--tags <tags>]
```

### Azure App Lens Operations

```bash
# Diagnose resource using Azure App Lens
# Only --resource and --question are required; --subscription, --resource-group, and --resource-type are optional and used to narrow down results when multiple resources share the same name; --tenant is optional
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp applens resource diagnose --resource <resource> \
                                --question <question> \
                                [--subscription <subscription>] \
                                [--resource-group <resource-group>] \
                                [--resource-type <resource-type>] \
                                [--tenant <tenant>]
```

### Azure Application Insights Operations

#### Code Optimization Recommendations

```bash
# List code optimization recommendations across all Application Insights components in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp applicationinsights recommendation list --subscription <subscription>

# Scope to a specific resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp applicationinsights recommendation list --subscription <subscription> \
                                              --resource-group <resource-group>
```

### Azure App Service Operations

#### Databases

```bash
# Add a database connection to an App Service
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice database add --subscription <subscription> \
                              --resource-group <resource-group> \
                              --app <app> \
                              --database-type <database-type> \
                              --database-server <database-server> \
                              --database <database> \
                              [--connection-string <connection-string>] \
                              [--tenant <tenant-id>]

# Examples:
# Add a SQL Server database connection
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice database add --subscription "my-subscription" \
                              --resource-group "my-rg" \
                              --app "my-webapp" \
                              --database-type "SqlServer" \
                              --database-server "myserver.database.windows.net" \
                              --database "mydb"

# Add a MySQL database connection with custom connection string
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice database add --subscription "my-subscription" \
                              --resource-group "my-rg" \
                              --app "my-webapp" \
                              --database-type "MySQL" \
                              --database-server "myserver.mysql.database.azure.com" \
                              --database "mydb" \
                              --connection-string "Server=myserver.mysql.database.azure.com;Database=mydb;Uid=myuser;Pwd=mypass;"

# Add a PostgreSQL database connection
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice database add --subscription "my-subscription" \
                              --resource-group "my-rg" \
                              --app "my-webapp" \
                              --database-type "PostgreSQL" \
                              --database-server "myserver.postgres.database.azure.com" \
                              --database "mydb"

# Add a Cosmos DB connection
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice database add --subscription "my-subscription" \
                              --resource-group "my-rg" \
                              --app "my-webapp" \
                              --database-type "CosmosDB" \
                              --database-server "myaccount" \
                              --database "mydb"
```

**Database Types Supported:**

-   `SqlServer` - Azure SQL Database
-   `MySQL` - Azure Database for MySQL
-   `PostgreSQL` - Azure Database for PostgreSQL
-   `CosmosDB` - Azure Cosmos DB

**Parameters:**

-   `--subscription`: Azure subscription ID (required)
-   `--resource-group`: Resource group containing the App Service (required)
-   `--app`: Name of the App Service web app (required)
-   `--database-type`: Type of database - SqlServer, MySQL, PostgreSQL, or CosmosDB (required)
-   `--database-server`: Database server name or endpoint (required)
-   `--database`: Name of the database (required)
-   `--connection-string`: Custom connection string (optional - auto-generated if not provided)
-   `--tenant`: Azure tenant ID for authentication (optional)

#### Web Apps

```bash
# Get App Service Web App details
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp get --subscription <subscription> \
                            [--resource-group <resource-group>] \
                            [--app <app>]

# Examples:
# List the App Service Web Apps details in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp get --subscription "my-subscription"

# List the App Service Web Apps details in a resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp get --subscription "my-subscription" \
                            --resource-group "my-resource-group"

# Get the details for a specific App Service Web App
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp get --subscription "my-subscription" \
                            --resource-group "my-resource-group" \
                            --app "my-app"
```

```bash
# Change the running state of an App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp change-state --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --app <app> \
                                     --state-change <state-change> \
                                     [--soft-restart] \
                                     [--wait-for-completion]

# Examples:
# Start the App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp change-state --subscription "my-subscription" \
                                     --resource-group "my-resource-group" \
                                     --app "my-app" \
                                     --state-change "start"

# Stop the App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp change-state --subscription "my-subscription" \
                                     --resource-group "my-resource-group" \
                                     --app "my-app" \
                                     --state-change "stop"

# Restart the App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp change-state --subscription "my-subscription" \
                                     --resource-group "my-resource-group" \
                                     --app "my-app" \
                                     --state-change "restart"

# Soft restart the App Service Web App waiting for restart to complete
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp change-state --subscription "my-subscription" \
                                     --resource-group "my-resource-group" \
                                     --app "my-app" \
                                     --state-change "restart" \
                                     --soft-restart \
                                     --wait-for-completion
```

#### Web App Application Settings

```bash
# Get application settings for an App Service Web App
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp appservice webapp settings get-appsettings --subscription <subscription> \
                                                 --resource-group <resource-group> \
                                                 --app <app>

# Examples:
# Get the application settings for an App Service Web App
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp appservice webapp settings get-appsettings --subscription "my-subscription" \
                                                 --resource-group "my-resource-group" \
                                                 --app "my-app"
```

```bash
# Update application settings for an App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp settings update-appsettings --subscription <subscription> \
                                                    --resource-group <resource-group> \
                                                    --app <app> \
                                                    --setting-name <setting-name> \
                                                    --setting-update-type <add/set/delete> \
                                                    [--setting-value <setting-value>]

# Examples:
# Add the application setting 'foo' with value 'bar' to an App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp settings update-appsettings --subscription "my-subscription" \
                                                    --resource-group "my-resource-group" \
                                                    --app "my-app" \
                                                    --setting-name "foo" \
                                                    --setting-update-type "add" \
                                                    --setting-value "bar"

# Set the application setting 'fizz' with value 'buzz' to an App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp settings update-appsettings --subscription "my-subscription" \
                                                    --resource-group "my-resource-group" \
                                                    --app "my-app" \
                                                    --setting-name "fizz" \
                                                    --setting-update-type "set" \
                                                    --setting-value "buzz"

# Delete the application setting 'baz' from an App Service Web App
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp settings update-appsettings --subscription "my-subscription" \
                                                    --resource-group "my-resource-group" \
                                                    --app "my-app" \
                                                    --setting-name "baz" \
                                                    --setting-update-type "delete"
```

#### Web App Deployments

```bash
# Get the deployments for an App Service web app
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp deployment get --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --app <app> \
                                       [--deployment-id <deployment-id>]

# Examples:
# List the deployments for an App Service web app
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp deployment get --subscription "my-subscription" \
                                       --resource-group "my-resource-group" \
                                       --app "my-app"

# Get the deployment for an App Service web app
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp deployment get --subscription "my-subscription" \
                                       --resource-group "my-resource-group" \
                                       --app "my-app" \
                                       --deployment-id "deployment-id"
```

#### Web App Diagnostics

```bash
# List detectors for an App Service Web App
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp diagnostic list --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --app <app>

# Examples:
# List diagnostic detectors for an App Service Web App
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp diagnostic list --subscription "my-subscription" \
                                        --resource-group "my-resource-group" \
                                        --app "my-web-app"
```

```bash
# Diagnose an App Service Web App with detector
# Results include the detector's table columns, rows, and rendering settings when available.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp diagnostic diagnose --subscription <subscription> \
                                            --resource-group <resource-group> \
                                            --app <app> \
                                            --detector-id <detector-id> \
                                            [--start-time <start-time>] \
                                            [--end-time <end-time>] \
                                            [--interval <interval>]

# Examples:
# Diagnose the Web App with detector
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp diagnostic diagnose --subscription "my-subscription" \
                                            --resource-group "my-resource-group" \
                                            --app "my-web-app" \
                                            --detector-id "LinuxMemoryDrillDown"

# Diagnose the Web App with detector between start and end time with interval
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp appservice webapp diagnostic diagnose --subscription "my-subscription" \
                                            --resource-group "my-resource-group" \
                                            --app "my-web-app" \
                                            --detector-id "LinuxMemoryDrillDown"
                                            --start-time "2026-01-01T00:00" \
                                            --end-time "2026-01-01T23:59" \
                                            --interval "PT1H"
```

### Azure Backup Operations

`--vault` accepts a vault name or a full vault resource ID
(`/subscriptions/{subscription}/resourceGroups/{resourceGroup}/providers/Microsoft.RecoveryServices/vaults/{vault}` or
`.../providers/Microsoft.DataProtection/backupVaults/{vault}`), and `--resource-group` accepts a resource group name or
resource group resource ID. A vault resource ID supplies the vault type and, when `--subscription` is omitted, the
subscription. `vault get` also takes the resource group from the ID; other commands still require `--resource-group`.
Values that conflict with the resource ID are rejected, and `--subscription` must be omitted or be a subscription ID (not
a name) when a resource ID is used. Recovery Services-only commands reject Backup vault IDs.

#### Operation Status (RSV only)

```bash
# Read one asynchronous operation without polling or modifying backup.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup operation get --subscription <subscription> \
                                --resource-group <resource-group> \
                                --vault <vault> \
                                --operation <operation> \
                                [--container <container>] \
                                [--protected-item <protected-item>] \
                                [--fabric <fabric>] \
                                [--tenant <tenant>]
```

| Parameter | Required | Description |
|-----------|----------|-------------|
| `--operation` | Yes | Decoded opaque operation ID from an asynchronous status response header; not a job ID, URL or ARM resource ID. GUID format is not required. |
| `--vault` | Yes | Recovery Services vault name. DPP Backup vaults are not supported; there is no `--vault-type` option. |
| `--resource-group` | Yes | Resource group containing the vault. |
| `--subscription` | Yes | Subscription ID or display name. |
| `--container` | No | Decoded protection container name; requires `--protected-item`. Semicolon-delimited RSV names are supported. |
| `--protected-item` | No | Decoded protected item name; requires `--container`. |
| `--fabric` | No | Item-scope fabric, default `Azure`; requires both item-scope options. |
| `--tenant` | No | Tenant ID or display name for authentication. |

With neither item option, reads `vaults/{vault}/backupOperations/{operation}`. With both,
reads `vaults/{vault}/backupFabrics/{fabric}/protectionContainers/{container}/protectedItems/{item}/operationsStatus/{operation}`.
No arbitrary URL is accepted, and path separators, percent encoding, query/fragment delimiters and control characters are rejected in identifiers.

Returns an `operation` object with `operationId`, `resourceId`, `scope` (`vault` or `protectedItem`),
`vaultType` (`rsv`), `status`, optional `startTime`/`endTime`, safe `error` code and explanatory message,
optional `jobId`, `jobIds`, and `failedJobsError` codes. Backend error messages and unrelated extended
properties (including recovery scripts) are intentionally omitted. Only job IDs explicitly returned by
Azure are exposed; missing jobs is a valid result, including after success. Operation success is not
backup job success. Use `azurebackup job get --job <jobId>` only with an actual returned job ID.
A missing or expired operation returns not found; it does not fall back to a vault-wide job search.

#### Vault

```bash
# Creates a new backup vault. Rejects vaults found to already exist; use 'azurebackup vault update' to modify an existing vault. Specify --vault-type as 'rsv' for a Recovery Services vault or 'dpp' for a Backup vault (Data Protection). For DPP vaults a System-Assigned Managed Identity is enabled by default so the vault can authenticate to protected datasources (storage accounts, disks, PG Flex, etc.) - change later with 'azurebackup vault update --identity-type ...' if needed. Returns the created vault details.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault create --subscription <subscription> \
                               --resource-group <resource-group> \
                               --vault <vault> \
                               --location <location> \
                               --vault-type <vault-type> \
                               [--sku <sku>] \
                               [--enable-public-network-access <true|false>] \
                               [--storage-type <GeoRedundant|LocallyRedundant|ZoneRedundant>]

# Retrieves backup vault information. When --vault and --resource-group are specified, returns detailed information about a single vault including type, location, SKU, storage redundancy, and managed identity details when configured. Identity details include the identity type, principal ID, tenant ID, and attached user-assigned identities with their resource IDs, principal IDs, and client IDs. When omitted, lists all backup vaults (RSV and Backup vaults) in the subscription. Optionally filter by --vault-type ('rsv' or 'dpp') and/or --resource-group to narrow the listing results. Use --expand to include extended posture fields: 'security' (encryption key URI and cross-region restore state; DPP vaults additionally return encryption state — RSV vaults omit it because the vault GET API does not return an explicit state field; for RSV vaults the cross-region restore state is reconciled with the backup storage configuration, reported as enabled when either source reports it enabled, and any disagreement is explained in 'crossRegionRestoreNote'), 'mua' (Multi-User Authorization / Resource Guard link), or 'all'.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault get --subscription <subscription> \
                            [--resource-group <resource-group>] \
                            [--vault <vault>] \
                            [--vault-type <vault-type>] \
                            [--expand <expand>]

# Updates vault-level settings including soft delete, immutability, managed identity, and public network
# access. Use --identity-type with --user-assigned-identity (comma-separated user-assigned identity
# resource IDs) to attach user-assigned managed identities. Use --public-network-access ('Enabled' or
# 'Disabled') to control the Recovery Services vault networking access toggle (RSV only). Use --redundancy
# ('GeoRedundant', 'LocallyRedundant', or 'ZoneRedundant') to set Recovery Services vault storage redundancy
# through the vault API (properties.redundancySettings); the stored value is verified by read-back.
# Redundancy can change only before any item is protected, and LocallyRedundant/ZoneRedundant require
# Cross-Region Restore to be disabled. 'vault create --storage-type' sets the same property on the new vault.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault update --subscription <subscription> \
                               --resource-group <resource-group> \
                               --vault <vault> \
                               [--vault-type <vault-type>] \
                               [--soft-delete <soft-delete>] \
                               [--soft-delete-retention-days <soft-delete-retention-days>] \
                               [--immutability-state <immutability-state>] \
                               [--identity-type <identity-type>] \
                               [--user-assigned-identity <user-assigned-identity>] \
                               [--public-network-access <Enabled|Disabled>] \
                               [--tags <tags>] \
                               [--redundancy <GeoRedundant|LocallyRedundant|ZoneRedundant>]
```

#### Private Endpoint (RSV only)

```bash
# Creates a Private Endpoint (v2 experience) for a Recovery Services vault in a customer VNet subnet.
# Provisions the Microsoft.Network/privateEndpoints resource and, when --auto-approve is true, approves
# the resulting Private Endpoint Connection on the vault. Optionally links the Private Endpoint to one or
# more Private DNS zones by passing --private-dns-zone-ids (comma-separated Microsoft.Network/privateDnsZones
# resource IDs); a Private DNS zone group is created on the endpoint (name controlled by
# --private-dns-zone-group-name, default 'default'). Backup vaults (DPP) are not supported. The
# vault must have no protected items. --group-id must be 'AzureBackup' (primary region) or
# 'AzureBackup_secondary' (paired region / CRR).
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault privateendpoint create --subscription <subscription> \
                                               --resource-group <resource-group> \
                                               --vault <vault> \
                                               --private-endpoint-name <private-endpoint-name> \
                                               --vnet-subnet-id <vnet-subnet-id> \
                                               [--vault-type <vault-type>] \
                                               [--group-id <AzureBackup|AzureBackup_secondary>] \
                                               [--location <location>] \
                                               [--auto-approve <true|false>] \
                                               [--private-dns-zone-ids <private-dns-zone-ids>] \
                                               [--private-dns-zone-group-name <private-dns-zone-group-name>]

# Retrieves Private Endpoint Connections on a Recovery Services vault. When --private-endpoint-name is
# specified, returns that single connection; when omitted, lists every PEC on the vault. Backup vaults
# (DPP) are not supported.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault privateendpoint get --subscription <subscription> \
                                            --resource-group <resource-group> \
                                            --vault <vault> \
                                            [--vault-type <vault-type>] \
                                            [--private-endpoint-name <private-endpoint-name>]

# Deletes a Private Endpoint Connection from a Recovery Services vault. This removes the vault-side
# connection object only; the Microsoft.Network/privateEndpoints resource must be deleted separately.
# Backup vaults (DPP) are not supported.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault privateendpoint delete --subscription <subscription> \
                                               --resource-group <resource-group> \
                                               --vault <vault> \
                                               --private-endpoint-name <private-endpoint-name> \
                                               [--vault-type <vault-type>]

# Approves or rejects a pending Private Endpoint Connection on a Recovery Services vault. If the
# connection is already in the target state, returns it unchanged. Approve requires
# Microsoft.RecoveryServices/vaults/privateEndpointConnectionsApproval/action on the vault.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup vault privateendpoint approve-reject --subscription <subscription> \
                                                       --resource-group <resource-group> \
                                                       --vault <vault> \
                                                       --private-endpoint-name <private-endpoint-name> \
                                                       --action <approve|reject> \
                                                       [--vault-type <vault-type>] \
                                                       [--description <description>]
```

#### Policy

```bash
# Creates a backup policy for a specified workload type with schedule and retention rules.
# Supports daily/weekly/hourly schedules, multi-tier retention (daily/weekly/monthly/yearly), and archive
# tiering for Recovery Services vaults (RSV). Backup vaults (DPP) do not currently support archive tiering.
# Azure VM limits are validated before the request is sent: instant recovery 1-5 days for Standard policies
# (exactly 5 for Standard Weekly) or 1-30 days for Enhanced policies (Enhanced Hourly: up to 17 days with
# 6 snapshots per day, such as every 4 hours over 24 hours, and up to 22 days with 4-5), never longer than
# daily retention; daily retention 7-9999 days; weekly up to 5163 weeks; monthly up to 1188 months; yearly up to 99 years.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup policy create --subscription <subscription> \
                                --resource-group <resource-group> \
                                --vault <vault> \
                                --policy <policy> \
                                --workload-type <VM|SQL|SAPHANA|SAPASE|AzureFileShare|AzureDisk|AzureBlob|AKS|ElasticSAN|PostgreSQLFlexible|ADLS|CosmosDB> \
                                [--vault-type <vault-type>] \
                                # --- Common schedule (RSV + DPP) ---
                                [--time-zone <time-zone>] \
                                [--schedule-frequency <Daily|Weekly|Hourly>] \
                                [--schedule-times <HH:mm[,HH:mm...]>] \
                                [--schedule-days-of-week <day[,day...]>] \
                                [--hourly-interval-hours <4|6|8|12|24>] \
                                [--hourly-window-start-time <HH:mm>] \
                                [--hourly-window-duration-hours <4-24>] \
                                # --- Retention (RSV + DPP) ---
                                [--daily-retention-days <int>] \
                                [--weekly-retention-weeks <int>] \
                                [--weekly-retention-days-of-week <day[,day...]>] \
                                [--monthly-retention-months <int>] \
                                [--monthly-retention-week-of-month <First|Second|Third|Fourth|Last>] \
                                [--monthly-retention-days-of-week <day[,day...]>] \
                                [--monthly-retention-days-of-month <int[,int...]>] \
                                [--yearly-retention-years <int>] \
                                [--yearly-retention-months <month[,month...]>] \
                                [--yearly-retention-week-of-month <First|Second|Third|Fourth|Last>] \
                                [--yearly-retention-days-of-week <day[,day...]>] \
                                [--yearly-retention-days-of-month <int[,int...]>] \
                                [--archive-tier-mode <CopyOnExpiry|TierAfter>] \
                                [--archive-tier-after-days <int>] \
                                # --- RSV-VM only ---
                                [--policy-sub-type <Standard|Enhanced>] \
                                [--instant-rp-retention-days <int>] \
                                [--instant-rp-resource-group <resource-group>] \
                                [--snapshot-consistency <ApplicationConsistent|FileSystemConsistent|Crash>] \
                                # --- RSV VmWorkload (SQL/SAPHANA/SAPASE) ---
                                [--full-schedule-frequency <Daily|Weekly>] \
                                [--full-schedule-days-of-week <day[,day...]>] \
                                [--differential-schedule-days-of-week <day[,day...]>] \
                                [--differential-retention-days <int>] \
                                [--incremental-schedule-days-of-week <day[,day...]>] \
                                [--incremental-retention-days <int>] \
                                [--log-frequency-minutes <15-240>] \
                                [--log-retention-days <int>] \
                                [--is-compression <true|false>] \
                                [--is-sql-compression <true|false>] \
                                # --- Stage 2: smart tiering / snapshot / vault-tier copy / backup mode / PITR / tags ---
                                [--smart-tier <true|false>] \
                                [--enable-snapshot-backup <true|false>] \
                                [--snapshot-instant-rp-retention-days <int>] \
                                [--snapshot-instant-rp-resource-group <resource-group>] \
                                [--enable-vault-tier-copy <true|false>] \
                                [--vault-tier-copy-after-days <int>] \
                                [--backup-mode <Continuous|Vaulted>] \
                                [--pitr-retention-days <int>] \
                                [--policy-tags <key=value[,key=value...]>]

# Updates an existing RSV backup policy, preserving omitted settings. VM policies support Daily/Weekly
# schedules, Hourly on existing Enhanced (V2) policies, retention, instant recovery, snapshot consistency,
# archive tiering, and tags. Subtype assertions do not migrate policies. Other RSV workloads support only
# --schedule-time and --daily-retention-days. DPP policy update is not supported. The policy must exist.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup policy update --subscription <subscription> \
                                --resource-group <resource-group> \
                                --vault <vault> \
                                --policy <policy> \
                                [--vault-type <vault-type>] \
                                [--schedule-time <schedule-time>] \
                                [--daily-retention-days <daily-retention-days>] \
                                [--time-zone <time-zone>] \
                                [--schedule-frequency <Daily|Weekly|Hourly>] \
                                [--schedule-times <HH:mm>] \
                                [--schedule-days-of-week <day[,day...]>] \
                                [--weekly-retention-weeks <int>] \
                                [--weekly-retention-days-of-week <day[,day...]>] \
                                [--monthly-retention-months <int>] \
                                [--monthly-retention-week-of-month <First|Second|Third|Fourth|Last>] \
                                [--monthly-retention-days-of-week <day[,day...]>] \
                                [--monthly-retention-days-of-month <int[,int...]>] \
                                [--yearly-retention-years <int>] \
                                [--yearly-retention-months <month[,month...]>] \
                                [--yearly-retention-week-of-month <First|Second|Third|Fourth|Last>] \
                                [--yearly-retention-days-of-week <day[,day...]>] \
                                [--yearly-retention-days-of-month <1-28|Last[,1-28|Last...]>] \
                                [--hourly-interval-hours <4|6|8|12>] \
                                [--hourly-window-start-time <HH:mm>] \
                                [--hourly-window-duration-hours <4-24>] \
                                [--policy-sub-type <Standard|Enhanced>] \
                                [--instant-rp-retention-days <1-5 Standard|1-30 Enhanced>] \
                                [--instant-rp-resource-group <name-prefix>] \
                                [--snapshot-consistency <ApplicationConsistent|CrashConsistent>] \
                                [--archive-tier-after-days <int-at-least-45>] \
                                [--archive-tier-mode <TierAfter|TierRecommended>] \
                                [--smart-tier <true|false>] \
                                [--policy-tags <key=value[,key=value...]>]

# Retrieves backup policy information. When --policy is specified, returns detailed information about a single policy including datasource types, protected items count, schedule and retention details, tiering policies, sub-protection policies, and workload-specific properties (time zone, instant restore settings, compression). RSV policy details are returned under 'details' and Backup vault (DPP) policy details under 'dppDetails', each mirroring the current Azure Backup SDK surface. When --policy is omitted, lists all backup policies configured in the vault. The returned contract reflects the currently supported SDK properties and may be revisited when the underlying Azure.ResourceManager SDK packages are upgraded.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup policy get --subscription <subscription> \
                             --resource-group <resource-group> \
                             --vault <vault> \
                             [--vault-type <vault-type>] \
                             [--policy <policy>]
```

**Policy update semantics (RSV Azure VM):**

- The 11 added VM-only options are the three hourly window/interval options, `--policy-sub-type`, the two instant recovery options, `--snapshot-consistency`, the two archive options, `--smart-tier`, and `--policy-tags`. These update settings are not a promise of identical support in policy create or other workloads.
- Updates merge into the fetched policy, preserving unmentioned settings modeled by the SDK, including unmodified retention tiers, subject to the schedule reconciliation rules below rather than applying create defaults. Preservation of unknown wire fields is not guaranteed. No supplied update settings means no change. Tags merge case-insensitively by key, preserve unmentioned tags, and cannot exceed 50 after merging. Instant recovery resource-group prefix updates preserve the existing suffix.
- `--policy-sub-type` only asserts that the existing policy is `Standard` (V1) or `Enhanced` (V2). A mismatch is rejected; update does **not** migrate between subtypes. Hourly requires an existing Enhanced policy.
- Existing Enhanced **Hourly** schedules accept partial updates: omit frequency and supply just an interval, start, or duration to retain the other hourly fields. The assembled schedule must have interval `4`, `6`, `8`, or `12`, a start time, and duration `4`–`24` hours that is at least the interval. Switching an Enhanced Daily/Weekly schedule to Hourly requires explicit Hourly frequency and all three hourly fields.
- An explicitly supplied `--hourly-window-start-time` is local `HH:mm` converted to UTC, as required by the [Enhanced-policy documentation](https://learn.microsoft.com/azure/backup/backup-azure-vms-enhanced-policy#tab/powershell). The effective time zone is supplied `--time-zone`, otherwise the existing policy time zone, otherwise UTC. For example, `08:00` in `India Standard Time` becomes `2000-01-01T02:30:00Z`. Conversion uses local `2000-01-01` time-zone rules, not today's DST offset, and may cross a UTC date boundary. Unknown time zones and invalid or ambiguous local times on that baseline are rejected; future seasonal DST adjustments are not calculated. An omitted hourly start retains its exact timestamp even when the time zone changes; resupply it to reinterpret a local time.
- Daily/Weekly schedules accept comma-separated `HH:mm` values with `--schedule-times`, or one time with legacy `--schedule-time`. Omission retains all existing times (including the window start when leaving Hourly); explicit schedule changes reconcile all retention times. Azure enforces schedule-specific limits. These two flags are mutually exclusive and cannot be used for Hourly; use `--hourly-window-start-time` instead. Daily/Weekly parsing retains its existing clock-value encoding without the hourly UTC conversion: the [REST example](https://learn.microsoft.com/azure/backup/backup-azure-arm-userestapi-createorupdatepolicy#tab/azure-vm) encodes Standard Weekly 10:00 Pacific as `10:00:00Z` with `timeZone: Pacific Standard Time`. This fix does not establish new Enhanced Daily/Weekly semantics. When leaving Hourly, supply an explicit local schedule time if reusing the unchanged UTC window timestamp would be inappropriate.
- Explicit `--schedule-frequency Weekly` always requires `--schedule-days-of-week`; an existing Weekly schedule can retain its days when frequency is omitted. Schedule days are not valid for Daily/Hourly. On schedule or retention updates, Weekly requires positive weekly retention whose days are a subset of backup schedule days. Setting weekly retention requires both `--weekly-retention-weeks` and `--weekly-retention-days-of-week`.
- Removing positive daily retention when switching to Weekly requires that explicit weekly retention pair, even when a weekly tier already exists. Daily retention is then removed; Weekly cannot accept `--daily-retention-days`. Daily/Hourly schedule or retention updates require positive daily retention: supply `--daily-retention-days` (`7`–`9999` for Azure VM policies) if absent, such as when leaving Weekly.
- Schedule, retention, or instant recovery updates resulting in a **Standard Weekly** policy require effective instant recovery retention of **5 days**. Specify `--instant-rp-retention-days 5` unless the existing value is already 5. Omission preserves the existing value; it is never automatically changed. Tags-only and time-zone-only updates are not blocked by this precondition, which does not apply to Enhanced policies.
- Monthly retention requires a count plus either absolute day-of-month selectors (`1`–`28` or `Last`) or both relative week-of-month and day-of-week selectors. Yearly retention additionally requires months of the year. Do not mix absolute and relative selectors. Retention-only updates preserve existing retention times; explicit schedule updates reconcile retention times and remove incompatible schedule branches.
- `--instant-rp-retention-days` accepts `1`–`5` for Standard (V1) Daily policies, exactly `5` for Standard Weekly policies, and `1`–`30` for Enhanced (V2) policies, and cannot exceed the effective daily retention. Enhanced Hourly schedules are further capped by snapshots per day ([Enhanced-policy documentation](https://learn.microsoft.com/azure/backup/backup-azure-vms-enhanced-policy)): up to `17` days with 6 snapshots per day (for example, every 4 hours over 24 hours) and up to `22` days with 4–5. Hourly schedule changes are checked against the existing value. These limits are checked against the fetched policy before the update is sent, because Azure otherwise rejects them as `UserErrorInvalidRequestParameter` without naming the parameter (`NO_PARAM`). `--instant-rp-resource-group` is a name prefix (1–50 letters, digits, underscores, or hyphens), not a resource ID. `ApplicationConsistent` restores default application-consistent behavior; `CrashConsistent` requests ARM `OnlyCrashConsistent`.
- If Azure still returns `UserErrorInvalidRequestParameter`, the error names the parameter when Azure provides it, lists the options that were supplied, and states the Azure VM policy limits so the request can be corrected.
- Archive modes are **`TierAfter` or `TierRecommended`, not `CopyOnExpiry`**. `TierAfter` requires at least 45 days, supplied via `--archive-tier-after-days` or retained from an existing `TierAfter` duration in days. Archive days alone select `TierAfter`. `TierRecommended` cannot be combined with archive days.
- `--smart-tier true` selects `TierRecommended`; **`--smart-tier false` disables archive tiering** (`DoNotTier`). Either value is mutually exclusive with both archive flags. Omission preserves existing tiering. Azure enforces remaining service-side limits and vault security restrictions.

#### Protected Item

```bash
# Retrieves protected item information. When --protected-item is specified, returns detailed information about a single backup instance including protection status, datasource details, policy assignment, lifecycle and recovery metadata, and workload-specific extended properties returned by Azure Backup. When --protected-item is omitted, lists all protected items in the vault. The explicit response contract mirrors the current Azure Backup SDK surface and must be revisited when the SDK version changes.
# For Recovery Services vaults, --protected-item and --container also accept friendly names (for example, a VM or storage account name); they are resolved to the full names from the protected item list.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protecteditem get --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --vault <vault> \
                                    [--vault-type <vault-type>] \
                                    [--protected-item <protected-item>] \
                                    [--container <container>]

# Enables backup protection for a resource by creating a protected item or backup instance. For RSV the tool waits for the underlying ConfigureBackup job to reach a terminal state and returns the final job status; for DPP the tool waits for the protect operation to complete and reads back the backup instance, returning ProtectionStatus (DPP protection is not a job - use 'azurebackup protecteditem get' or 'list' to verify). For RSV IaaS VM datasources, --disk-list-setting, --disks-list, and --exclude-all-data-disks configure selective disk backup (see https://learn.microsoft.com/azure/backup/selective-disk-backup-restore).
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protecteditem protect --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --vault <vault> \
                                        --datasource-id <datasource-id> \
                                        --policy <policy> \
                                        [--vault-type <vault-type>] \
                                        [--container <container>] \
                                        [--datasource-type <RSV: VM|SQL|SAPHANA|SAPASE|AzureFileShare; DPP: AzureDisk|AzureBlob|AKS|ElasticSAN|PostgreSQLFlexible|ADLS|CosmosDB>] \
                                        [--aks-snapshot-resource-group <resource-group>] \
                                        [--aks-label-selectors <selector[,selector...]>] \
                                        [--aks-include-cluster-scope-resources <true|false>] \
                                        [--disk-list-setting <include|exclude|resetexclusionsettings>] \
                                        [--disks-list <lun[,lun...]>] \
                                        [--exclude-all-data-disks]

# Updates the backup configuration of an already-protected RSV IaaS VM. Supports changing the attached backup policy and/or the selective disk backup configuration. Only supported for RSV IaaS VM protected items. At least one of --policy, --disk-list-setting, --disks-list, or --exclude-all-data-disks must be provided.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protecteditem update-protection --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --vault <vault> \
                                                  --datasource-id <datasource-id> \
                                                  [--vault-type <vault-type>] \
                                                  [--container <container>] \
                                                  [--policy <policy>] \
                                                  [--disk-list-setting <include|exclude|resetexclusionsettings>] \
                                                  [--disks-list <lun[,lun...]>] \
                                                  [--exclude-all-data-disks]

# Restores a soft-deleted backup item to an active protection state. For RSV vaults, pass the datasource ARM resource ID as --datasource-id. For DPP vaults, pass the datasource ARM resource ID to find and restore the soft-deleted backup instance.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protecteditem undelete --subscription <subscription> \
                                         --resource-group <resource-group> \
                                         --vault <vault> \
                                         --datasource-id <datasource-id> \
                                         [--vault-type <vault-type>] \
                                         [--container <container>]
```

#### Protectable Item

```bash
# Lists protectable items (SQL databases, SAP HANA databases, Azure File shares) discovered in the Recovery Services vault. For Azure File shares, first run 'container register' then 'protectableitem inquire' so the shares are discovered.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protectableitem list --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --vault <vault> \
                                       [--vault-type <vault-type>] \
                                       [--workload-type <SQL|SQLDatabase|SQLInstance|SAPHana|SAPHanaDatabase|SAPHanaSystem|SAPHanaDBInstance|SAPHanaDBI|VM|IaaSVM|VirtualMachine|FileShare|AzureFileShare|AFS|SAPAse|SAPAseDatabase|ASE|Sybase>]

# Triggers the RSV Inquire (discovery) operation on a registered Azure File share protection container so the vault (re)discovers the file shares available for backup protection. Identify the container by --container (protection container name) or --storage-account (storage account name or ARM resource ID); exactly one is required. The Azure API is fire-and-forget and returns HTTP 202 Accepted with no body; the tool returns an acceptance record. RSV only; DPP vaults are not supported.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup protectableitem inquire --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --vault <vault> \
                                          [--container <container>] \
                                          [--storage-account <storage-account>]
```

#### Container

```bash
# Registers an Azure Storage account with a Recovery Services vault (RSV) as an Azure File share backup container. Accepts a bare storage account name (assumed to live in the vault resource group) or a fully qualified ARM resource ID. Idempotent: if the storage account is already registered, the tool returns the existing registration. By default a management lock is acquired on the storage account to prevent accidental deletion; pass --acquire-lock false to skip. RSV only; DPP vaults are not supported.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup container register --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --vault <vault> \
                                     --storage-account <storage-account> \
                                     [--acquire-lock <true|false>]

# Triggers the RSV RefreshContainers (discovery) operation on a Recovery Services vault so it picks up new/changed containers (default backup management type: AzureStorage for Azure File share storage accounts). The Azure API is fire-and-forget and returns HTTP 202 Accepted with no body; the tool returns an acceptance record. RSV only; DPP vaults are not supported.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup container refresh --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --vault <vault> \
                                    [--backup-management-type <backup-management-type>]
```

#### Backup

```bash
# Checks whether a datasource is protected and returns vault and policy details.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup backup status --subscription <subscription> \
                                --datasource-id <datasource-id> \
                                --location <location>
```

#### Job

```bash
# Retrieves backup job information. When --job is specified, returns detailed information about a single job. When omitted, lists all backup jobs in the vault.
# For a single failed or partially failed job, the response also includes 'errorDetails' (error code, title, message, and recommendations), 'dynamicErrorMessage' (RSV), and 'failedTasks' (failed or warning tasks).
# --job accepts a job ID (GUID) or the full backup job resource ID returned by job listings; a resource ID must match --subscription, --resource-group, --vault and, if specified, --vault-type.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup job get --subscription <subscription> \
                          --resource-group <resource-group> \
                          --vault <vault> \
                          [--vault-type <vault-type>] \
                          [--job <job>]
```

#### Container

```bash
# Retrieves a single Recovery Services vault (RSV) protection container by name or by storage account.
# Supply either --container (fully qualified RSV container name) or --storage-account (bare storage
# account name or ARM resource ID); the container name is derived automatically for storage accounts.
# When the container is not registered the response is HTTP 200 with 'registered: false' and
# 'container: null' — this is the idempotency signal for register/refresh callers. --resource-group
# identifies the vault; a storage account ARM ID may identify an account in a different resource group.
# Only supported for Recovery Services vaults (RSV); Backup vaults (DPP) return HTTP 400.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup container get --subscription <subscription> \
                                --resource-group <resource-group> \
                                --vault <vault> \
                                [--container <container>] \
                                [--storage-account <storage-account>]
```

```bash
# Lists storage accounts that a Recovery Services vault (RSV) can register as Azure File share backup containers. A storage-account filter can only be used with the default AzureStorage backup management type.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup container list-available --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --vault <vault> \
                                           [--filter <filter>] \
                                           [--storage-account <storage-account>]
```

#### Recovery Point

```bash
# Retrieves recovery point information for a protected item. When --recovery-point is specified, returns a single recovery point. When omitted, lists all available recovery points.
# For Recovery Services vaults, --protected-item and --container also accept friendly names (for example, a VM or storage account name); they are resolved to the full names from the protected item list.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup recoverypoint get --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --vault <vault> \
                                    --protected-item <protected-item> \
                                    [--vault-type <vault-type>] \
                                    [--container <container>] \
                                    [--recovery-point <recovery-point>]
```

#### Governance

```bash
# Scans the subscription to find Azure resources that are not currently protected by any backup policy
# using two-level discovery: ARM resource enumeration plus RSV vault protectable-items enrichment
# to discover unprotected sub-resources (SQL databases, SAP HANA databases, Azure file shares).
# Results include a 'discoverySource' field ('arm' or 'vault') indicating how each item was found.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup governance find-unprotected --subscription <subscription> \
                                              [--resource-type-filter <resource-type-filter>] \
                                              [--resource-group <resource-group>] \
                                              [--tag-filter <tag-filter>]

# Configures the immutability state for a backup vault.
# --immutability-state: Disabled | Unlocked | Locked (Enabled is a backward-compat alias for Unlocked).
# --immutability-type: AsPerPolicy | TimeBased. TimeBased additionally requires --immutability-duration-days (30-36135).
# WARNING: Locked is IRREVERSIBLE and cannot be relaxed by any subsequent call.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup governance immutability --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --vault <vault> \
                                          --immutability-state <immutability-state> \
                                          --immutability-type <immutability-type> \
                                          [--immutability-duration-days <immutability-duration-days>] \
                                          [--vault-type <vault-type>]

# Configures the soft delete settings for a backup vault.
# --soft-delete: On | Off | AlwaysOn. WARNING: AlwaysOn is IRREVERSIBLE.
# --soft-delete-retention-days: required, 14-180. Sent on every PATCH — api-version
# 2026-02-01+ rejects state-only updates.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup governance soft-delete --subscription <subscription> \
                                         --resource-group <resource-group> \
                                         --vault <vault> \
                                         --soft-delete <soft-delete> \
                                         --soft-delete-retention-days <soft-delete-retention-days> \
                                         [--vault-type <vault-type>]
```

#### Disaster Recovery

```bash
# Enables Cross-Region Restore on a GRS-enabled vault.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup disasterrecovery enable-crr --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --vault <vault> \
                                              [--vault-type <vault-type>]
```

#### Security

```bash
# Enables Multi-User Authorization (MUA) on a vault by linking a Resource Guard.
# --resource-guard-id is required. To disable MUA, use 'security disable-mua'.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup security enable-mua --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --vault <vault> \
                                      --resource-guard-id <resource-guard-id> \
                                      [--vault-type <vault-type>]
```

```bash
# Disables Multi-User Authorization (MUA) on a vault by unlinking the Resource Guard.
# Critical operations will no longer require approval after this call.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup security disable-mua --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --vault <vault> \
                                       [--vault-type <vault-type>]
```

```bash
# Configures Customer-Managed Key (CMK) encryption on a vault using a key from Azure Key Vault.
# Supports both RSV and DPP vaults. Requires managed identity with Key Vault Crypto Service Encryption User role.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup security configure-encryption --subscription <subscription> \
                                                --resource-group <resource-group> \
                                                --vault <vault> \
                                                --key-vault-uri <key-vault-uri> \
                                                --key-name <key-name> \
                                                --identity-type <identity-type> \
                                                [--vault-type <vault-type>] \
                                                [--key-version <key-version>] \
                                                [--user-assigned-identity-id <user-assigned-identity-id>]
```

#### Resource Guard

```bash
# Creates a Resource Guard for Multi-User Authorization (MUA). Once a vault is linked to this
# Resource Guard, protected operations (disable soft delete, remove immutability, stop protection,
# disable MUA) will require approval from a security admin with Backup MUA Admin role on the guard.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup resourceguard create --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --resource-guard <resource-guard> \
                                       --location <location> \
                                       [--excluded-operations <excluded-operations>] \
                                       [--tags <tags>]
```

```bash
# Gets a Resource Guard by name, or lists Resource Guards in a resource group or subscription.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup resourceguard get --subscription <subscription> \
                                    [--resource-group <resource-group>] \
                                    [--resource-guard <resource-guard>]
```

```bash
# Deletes a Resource Guard. Any vaults still linked to this guard will no longer be protected
# by MUA after deletion.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azurebackup resourceguard delete --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --resource-guard <resource-guard>
```

### Azure CLI Operations

#### Generate

```bash
# Generate an Azure CLI command based on user intent
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp extension cli generate --cli-type <cli-type>
                             --intent <intent>
```

#### Install

```bash
# Get installation instructions for Azure CLI, Azure Developer CLI or Azure Functions Core Tools CLI
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp extension cli install --cli-type <cli-type>
```

### Azure Communication Services Operations

#### Email

```bash
# Send email using Azure Communication Services
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication email send --endpoint <endpoint> \
                               --from <sender-email> \
                               --to <recipient-email> \
                               --subject <email-subject> \
                               --message <email-content> \
                               [--is-html] \
                               [--cc <cc-recipient-email>] \
                               [--bcc <bcc-recipient-email>] \
                               [--reply-to <reply-to-email>]

# Examples:
# Send plain text email
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication email send --endpoint "https://mycomms.communication.azure.com" \
                               --from "sender@verified-domain.com" \
                               --to "recipient@example.com" \
                               --subject "Important message" \
                               --message "Hello from Azure Communication Services!"

# Send HTML-formatted email with CC
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication email send --endpoint "https://mycomms.communication.azure.com" \
                               --from "sender@verified-domain.com" \
                               --to "recipient@example.com" \
                               --cc "manager@example.com" \
                               --subject "Monthly Report" \
                               --message "<h1>Monthly Report</h1><p>Please find attached your monthly report.</p>" \
                               --is-html

# Send to multiple recipients with BCC and reply-to
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication email send --endpoint "https://mycomms.communication.azure.com" \
                               --from "notifications@verified-domain.com" \
                               --to "recipient1@example.com,recipient2@example.com" \
                               --bcc "archive@example.com" \
                               --reply-to "support@example.com" \
                               --subject "System Notification" \
                               --message "This is an automated notification."
```

**Options:**
-   `--endpoint`: Azure Communication Services endpoint URL (required)
-   `--from`: Email address to send from, must be from a verified domain (required)
-   `--to`: Recipient email address(es), comma-separated for multiple recipients (required)
-   `--subject`: Email subject line (required)
-   `--message`: Email content body (required)
-   `--is-html`: Flag indicating the message content is HTML format (optional)
-   `--cc`: Carbon copy recipient email address(es), comma-separated for multiple recipients (optional)
-   `--bcc`: Blind carbon copy recipient email address(es), comma-separated for multiple recipients (optional)
-   `--reply-to`: Reply-to email address(es), comma-separated for multiple addresses (optional)

#### SMS

```bash
# SMS message using Azure Communication Services
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication sms send --endpoint <endpoint> \
                             --from <sender-phone-number> \
                             --to <recipient-phone-number> \
                             --message <message-text> \
                             [--enable-delivery-report] \
                             [--tag <custom-tag>]

# Examples:
# Send SMS to single recipient
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication sms send --endpoint "https://mycomms.communication.azure.com" \
                             --from "+1234567890" \
                             --to "+1234567891" \
                             --message "Hello from Azure Communication Services!"

# Send SMS to multiple recipients with delivery reporting
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp communication sms send --endpoint "https://mycomms.communication.azure.com"
                             --from "+1234567890" \
                             --to "+1234567891,+1234567892" \
                             --message "Broadcast message" \
                             --enable-delivery-report \
                             --tag "marketing-campaign"
```

**Options:**
-   `--endpoint`: Azure Communication Services endpoint URL (required)
-   `--from`: SMS-enabled phone number in E.164 format (required)
-   `--to`: Recipient phone number(s) in E.164 format, comma-separated for multiple recipients (required)
-   `--message`: SMS message content (required)
-   `--enable-delivery-report`: Enable delivery reporting for the SMS message (optional)
-   `--tag`: Custom tag for message tracking (optional)


### Azure Compute Operations

#### Virtual Machines

```bash
# Get Virtual Machine(s) - behavior depends on provided parameters
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm get --subscription <subscription> \
                     [--resource-group <resource-group>] \
                     [--vm-name <vm-name>] \
                     [--instance-view]

# Examples:

# List all VMs in subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm get --subscription "my-subscription"

# List all VMs in a resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm get --subscription "my-subscription" \
                     --resource-group "my-rg"

# Get specific VM details
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm get --subscription "my-subscription" \
                     --resource-group "my-rg" \
                     --vm-name "my-vm"

# Get specific VM with instance view (runtime status)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm get --subscription "my-subscription" \
                     --resource-group "my-rg" \
                     --vm-name "my-vm" \
                     --instance-view
```

**Command Behavior:**
- **With `--vm-name`**: Gets detailed information about a specific VM (requires `--resource-group`). Optionally include `--instance-view` for runtime status.
- **With `--resource-group` only**: Lists all VMs in the specified resource group.
- **With neither**: Lists all VMs in the subscription.

**Returns:**
- VM information including name, location, VM size, provisioning state, OS type, license type, zones, and tags.
- When `--instance-view` is specified: Also includes power state, provisioning state, VM agent status, disk status, and extension status.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Conditional | Resource group name (required when using `--vm-name`) |
| `--vm-name`, `--name` | No | Name of the virtual machine |
| `--instance-view` | No | Include instance view details (only available with `--vm-name`) |

```bash
# Create Virtual Machine (automatically creates networking resources when missing)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription <subscription> \
                        --resource-group <resource-group> \
                        --vm-name <vm-name> \
                        --location <location> \
                        --admin-username <admin-username> \
                        --image <image> \
                        [--admin-password <admin-password>] \
                        [--ssh-public-key <ssh-public-key>] \
                        [--vm-size <vm-size>] \
                        [--os-type <os-type>] \
                        [--virtual-network <virtual-network>] \
                        [--subnet <subnet>] \
                        [--public-ip-address <public-ip-address>] \
                        [--network-security-group <network-security-group>] \
                        [--source-address-prefix <source-address-prefix>] \
                        [--no-public-ip] \
                        [--zone <zone>] \
                        [--os-disk-size-gb <os-disk-size-gb>] \
                        [--os-disk-type <os-disk-type>]

Defaults to Standard_D2s_v5 size when `--vm-size` is not specified. `--image` is required and has no default; specify an alias (e.g., `Ubuntu2404`, `Win2022Datacenter`), a Marketplace URN (`publisher:offer:sku:version`), or a shared gallery image ID (starting with `/sharedGalleries/`). When new NSG rules are created, SSH/RDP access is allowed from any source unless `--source-address-prefix` is provided. When providing `--ssh-public-key`, supply the key content directly (e.g., `ssh-rsa AAAA...`, `ssh-ed25519 AAAA...`). In stdio mode, a file path to a `.pub` file (e.g., `~/.ssh/id_rsa.pub`) is also accepted and resolved locally. In HTTP/remote mode, only key content is accepted — file paths are rejected for security and return an error asking for the key content directly.

# Examples:

# Create Linux VM with SSH key
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-linux-vm" \
                        --location "eastus" \
                        --admin-username "azureuser" \
                        --image "Ubuntu2404" \
                        --ssh-public-key "ssh-ed25519 AAAAC3..."

# Create Windows VM with password
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-win-vm" \
                        --location "eastus" \
                        --admin-username "adminuser" \
                        --admin-password "ComplexPassword123!" \
                        --image "Win2022Datacenter"

# Create VM with specific size and no public IP
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-private-vm" \
                        --location "eastus" \
                        --admin-username "azureuser" \
                        --image "Ubuntu2404" \
                        --ssh-public-key "ssh-ed25519 AAAAC3..." \
                        --vm-size "Standard_D4s_v3" \
                        --no-public-ip
```

**Image Formats:**

The `--image` option accepts three formats:

1. **Alias** — a short name that maps to a predefined Marketplace image or shared gallery image (see table below).
2. **Marketplace URN** — `publisher:offer:sku:version` (e.g., `MicrosoftWindowsServer:WindowsServer2022:2022-datacenter-azure-edition:latest`).
3. **Shared gallery image ID** — a path starting with `/sharedGalleries/` (e.g., `/sharedGalleries/WINDOWSSERVER.1P/images/2022-DATACENTER-AZURE-EDITION/versions/latest`).

If omitted, defaults to `Ubuntu2404`.

**Image Aliases:**

Marketplace aliases map to a `publisher:offer:sku:version` URN:

| Alias | OS | Publisher | Offer | SKU | Version |
|-------|------|-----------|-------|-----|---------|
| `Ubuntu2604` | Linux | Canonical | ubuntu-26_04-lts | server | latest |
| `Ubuntu2404` | Linux | Canonical | ubuntu-24_04-lts | server | latest |
| `Ubuntu2204` | Linux | Canonical | 0001-com-ubuntu-server-jammy | 22_04-lts-gen2 | latest |
| `Debian12` | Linux | Debian | debian-12 | 12-gen2 | latest |
| `Debian11` | Linux | Debian | debian-11 | 11-gen2 | latest |
| `RHEL9` | Linux | RedHat | RHEL | 9_0 | latest |
| `CentOS8` | Linux | OpenLogic | CentOS | 8_5-gen2 | latest |
| `Win2022Datacenter` | Windows | MicrosoftWindowsServer | WindowsServer2022 | 2022-datacenter-azure-edition | latest |
| `Win11Pro` | Windows | MicrosoftWindowsDesktop | windows-11 | win11-22h2-pro | latest |
| `Win10Pro` | Windows | MicrosoftWindowsDesktop | Windows-10 | win10-22h2-pro-g2 | latest |

Shared gallery aliases map to a shared gallery image ID:

| Alias | OS | Shared Gallery Image ID |
|-------|------|-------------------------|
| `Win2022Datacenter1P` | Windows | `/sharedGalleries/WINDOWSSERVER.1P/images/2022-DATACENTER-AZURE-EDITION/versions/latest` |

**Examples using different image formats:**

```bash
# Using an alias
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-sub" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --location "eastus" \
                        --admin-username "azureuser" \
                        --admin-password "P@ssw0rd!" \
                        --image "Win2022Datacenter"

# Using a Marketplace URN
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-sub" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --location "eastus" \
                        --admin-username "azureuser" \
                        --admin-password "P@ssw0rd!" \
                        --image "MicrosoftWindowsServer:WindowsServer2022:2022-datacenter-azure-edition:latest"

# Using a shared gallery image ID
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm create --subscription "my-sub" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --location "eastus" \
                        --admin-username "azureuser" \
                        --admin-password "P@ssw0rd!" \
                        --image "/sharedGalleries/WINDOWSSERVER.1P/images/2022-DATACENTER-AZURE-EDITION/versions/latest"
```

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vm-name` | Yes | Name of the virtual machine |
| `--location` | Yes | Azure region |
| `--admin-username` | Yes | Admin username |
| `--image` | Yes | Image alias (e.g., `Ubuntu2404`), Marketplace URN (`publisher:offer:sku:version`), or shared gallery image ID (`/sharedGalleries/...`). No default. |
| `--admin-password` | Conditional | Admin password (required for Windows, optional for Linux) |
| `--ssh-public-key` | Conditional | SSH public key content for Linux VMs. Accepted formats: `ssh-rsa`, `ssh-ed25519`, `ssh-dss`, `ecdsa-sha2-nistp256`, `ecdsa-sha2-nistp384`, `ecdsa-sha2-nistp521`, `sk-ssh-ed25519@openssh.com`, `sk-ecdsa-sha2-nistp256@openssh.com`. In stdio mode, a file path (e.g., `~/.ssh/id_rsa.pub`) may be provided instead. In HTTP/remote mode, only key content is accepted — file paths are rejected for security. |
| `--vm-size` | No | VM size (default: Standard_D2s_v5) |
| `--os-type` | No | OS type: 'linux' or 'windows' (auto-detected from image) |
| `--virtual-network` | No | Virtual network name |
| `--subnet` | No | Subnet name |
| `--public-ip-address` | No | Public IP address name |
| `--network-security-group` | No | Network security group name |
| `--source-address-prefix` | No | Source IP/CIDR for created NSG inbound rules (default: `*`) |
| `--no-public-ip` | No | Do not create a public IP address |
| `--zone` | No | Availability zone |
| `--os-disk-size-gb` | No | OS disk size in GB |
| `--os-disk-type` | No | OS disk type: 'Premium_LRS', 'StandardSSD_LRS', 'Standard_LRS' |

```bash
# Update Virtual Machine configuration
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm update --subscription <subscription> \
                        --resource-group <resource-group> \
                        --vm-name <vm-name> \
                        [--vm-size <vm-size>] \
                        [--tags <tags>] \
                        [--license-type <license-type>] \
                        [--boot-diagnostics <boot-diagnostics>] \
                        [--user-data <user-data>]

# Examples:

# Add tags to a VM
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm update --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --tags "environment=prod,team=compute"

# Enable Azure Hybrid Benefit
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm update --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --license-type "Windows_Server"

# Enable boot diagnostics
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm update --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --boot-diagnostics "true"
```

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vm-name` | Yes | Name of the virtual machine |
| `--vm-size` | No | New VM size (may require VM to be deallocated) |
| `--tags` | No | Comma-separated tags in `key=value` format (e.g., `env=prod,team=compute`). Use bare `--tags` or `--tags ''` to clear all existing tags. |
| `--license-type` | No | License type: 'Windows_Server', 'RHEL_BYOS', 'SLES_BYOS', 'None' |
| `--boot-diagnostics` | No | Enable or disable boot diagnostics: 'true' or 'false' |
| `--user-data` | No | Base64-encoded user data for the VM (e.g., a cloud-init or shell script). Must be Base64-encoded; the ARM API requires this format. |

```bash
# Delete a Virtual Machine
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm delete --subscription <subscription> \
                        --resource-group <resource-group> \
                        --vm-name <vm-name> \
                        [--force-deletion]

# Examples:

# Delete a VM
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm delete --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm"

# Force delete a VM even if it is in a running or failed state
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vm delete --subscription "my-subscription" \
                        --resource-group "my-rg" \
                        --vm-name "my-vm" \
                        --force-deletion
```

**Command Behavior:**
- Deletes the VM. Associated resources (disks, NICs, public IPs) are NOT automatically deleted.
- **With `--force-deletion`**: Passes `forceDeletion=true` to the Azure API, which force-deletes the VM even if it is in a running or failed state.
- **Not-found handling**: If the specified VM does not exist, the command returns `Success: false` with a descriptive message ("...was not found in resource group '...'. Nothing was deleted.") rather than throwing an error. This makes the operation idempotent.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vm-name` | Yes | Name of the virtual machine to delete |
| `--force-deletion` | No | Force delete the VM even if running or failed (Azure API forceDeletion) |

```bash
# Change Virtual Machine Power State
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription <subscription> \
                             --resource-group <resource-group> \
                             --vm-name <vm-name> \
                             --power-action <start|stop|deallocate|restart> \
                             [--no-wait] \
                             [--skip-shutdown]

# Examples:

# Start a VM
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action start

# Stop a VM (graceful shutdown)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action stop

# Stop a VM immediately (skip OS shutdown)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action stop \
                             --skip-shutdown

# Deallocate a VM (release compute resources, stop billing)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action deallocate

# Restart a VM
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action restart

# Start a VM without waiting for completion
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vm power-state --subscription "my-subscription" \
                             --resource-group "my-rg" \
                             --vm-name "my-vm" \
                             --power-action start \
                             --no-wait
```

**Command Behavior:**
- Changes the power state of a virtual machine. Equivalent to `az vm start/stop/deallocate/restart`.
- **start**: Powers on a stopped or deallocated VM.
- **stop**: Shuts down the OS and powers off the VM (VM is still allocated and billing continues). Use `--skip-shutdown` to force power off without OS shutdown.
- **deallocate**: Shuts down the OS, powers off the VM, and releases compute resources (billing stops for compute).
- **restart**: Restarts the VM (equivalent to stop then start).
- **With `--no-wait`**: Returns immediately after initiating the operation without waiting for completion.

**Returns:**
- VM name, ID, resource group, requested power action, completion status, and a status message.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vm-name` | Yes | Name of the virtual machine |
| `--power-action` | Yes | Power action to apply (not the current power state): `start`, `stop`, `deallocate`, or `restart` |
| `--no-wait` | No | Return immediately without waiting for the operation to complete |
| `--skip-shutdown` | No | Skip OS shutdown when stopping (force power off). Only valid with `--power-action stop` |

#### Virtual Machine Scale Sets

```bash
# Get Virtual Machine Scale Set(s) - behavior depends on provided parameters
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss get --subscription <subscription> \
                       [--resource-group <resource-group>] \
                       [--vmss-name <vmss-name>] \
                       [--instance-id <instance-id>]

# Examples:

# List all VMSS in subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss get --subscription "my-subscription"

# List all VMSS in a resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss get --subscription "my-subscription" \
                       --resource-group "my-rg"

# Get specific VMSS details
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss get --subscription "my-subscription" \
                       --resource-group "my-rg" \
                       --vmss-name "my-vmss"

# Get specific VM instance in a VMSS
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss get --subscription "my-subscription" \
                       --resource-group "my-rg" \
                       --vmss-name "my-vmss" \
                       --instance-id "0"
```

**Command Behavior:**
- **With `--instance-id`**: Gets detailed information about a specific VM instance in the scale set (requires `--vmss-name` and `--resource-group`).
- **With `--vmss-name`**: Gets detailed information about a specific VMSS (requires `--resource-group`).
- **With `--resource-group` only**: Lists all VMSS in the specified resource group.
- **With neither**: Lists all VMSS in the subscription.

**Returns:**
- VMSS information including name, location, SKU, capacity, provisioning state, upgrade policy, overprovision setting, zones, and tags.
- When `--instance-id` is specified: Returns VM instance information including instance ID, name, location, VM size, provisioning state, OS type, zones, and tags.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Conditional | Resource group name (required when using `--vmss-name`) |
| `--vmss-name` | No | Name of the virtual machine scale set |
| `--instance-id` | No | Instance ID of the VM in the scale set (requires `--vmss-name`) |

```bash
# Create Virtual Machine Scale Set (automatically creates networking resources when missing)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --vmss-name <vmss-name> \
                          --location <location> \
                          --admin-username <admin-username> \
                          --image <image> \
                          [--admin-password <admin-password>] \
                          [--ssh-public-key <ssh-public-key>] \
                          [--vm-size <vm-size>] \
                          [--os-type <os-type>] \
                          [--virtual-network <virtual-network>] \
                          [--subnet <subnet>] \
                          [--instance-count <instance-count>] \
                          [--upgrade-policy <upgrade-policy>] \
                          [--zone <zone>] \
                          [--os-disk-size-gb <os-disk-size-gb>] \
                          [--os-disk-type <os-disk-type>]

Defaults to two Standard_D2s_v5 instances when size or instance count are not provided. `--image` is required and has no default; specify an alias (e.g., `Ubuntu2404`, `Win2022Datacenter`), a Marketplace URN (`publisher:offer:sku:version`), or a shared gallery image ID (starting with `/sharedGalleries/`). When providing `--ssh-public-key`, supply the key content directly (e.g., `ssh-rsa AAAA...`, `ssh-ed25519 AAAA...`). In stdio mode, a file path to a `.pub` file (e.g., `~/.ssh/id_rsa.pub`) is also accepted and resolved locally. In HTTP/remote mode, only key content is accepted — file paths are rejected for security and return an error asking for the key content directly.

# Examples:

# Create Linux VMSS with SSH key
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss create --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss" \
                          --location "eastus" \
                          --admin-username "azureuser" \
                          --image "Ubuntu2404" \
                          --ssh-public-key "ssh-ed25519 AAAAC3..." \
                          --instance-count 3

# Create Windows VMSS with automatic upgrade policy
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss create --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-win-vmss" \
                          --location "eastus" \
                          --admin-username "adminuser" \
                          --admin-password "ComplexPassword123!" \
                          --image "Win2022Datacenter" \
                          --upgrade-policy "Automatic"
```

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vmss-name` | Yes | Name of the VMSS (max 9 chars for Windows) |
| `--location` | Yes | Azure region |
| `--admin-username` | Yes | Admin username |
| `--image` | Yes | Image alias (e.g., `Ubuntu2404`), Marketplace URN (`publisher:offer:sku:version`), or shared gallery image ID (`/sharedGalleries/...`). No default. |
| `--admin-password` | Conditional | Admin password (required for Windows) |
| `--ssh-public-key` | Conditional | SSH public key content for Linux VMSS. Accepted formats: `ssh-rsa`, `ssh-ed25519`, `ssh-dss`, `ecdsa-sha2-nistp256`, `ecdsa-sha2-nistp384`, `ecdsa-sha2-nistp521`, `sk-ssh-ed25519@openssh.com`, `sk-ecdsa-sha2-nistp256@openssh.com`. In stdio mode, a file path (e.g., `~/.ssh/id_rsa.pub`) may be provided instead. In HTTP/remote mode, only key content is accepted — file paths are rejected for security. |
| `--vm-size` | No | VM size (default: Standard_D2s_v5) |
| `--os-type` | No | OS type: 'linux' or 'windows' |
| `--virtual-network` | No | Virtual network name |
| `--subnet` | No | Subnet name |
| `--instance-count` | No | Number of VM instances (default: 2) |
| `--upgrade-policy` | No | Upgrade policy: 'Automatic', 'Manual', 'Rolling' (default: 'Manual') |
| `--zone` | No | Availability zone |
| `--os-disk-size-gb` | No | OS disk size in GB |
| `--os-disk-type` | No | OS disk type |

```bash
# Update Virtual Machine Scale Set configuration
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss update --subscription <subscription> \
                          --resource-group <resource-group> \
                          --vmss-name <vmss-name> \
                          [--capacity <capacity>] \
                          [--vm-size <vm-size>] \
                          [--upgrade-policy <upgrade-policy>] \
                          [--overprovision] \
                          [--enable-auto-os-upgrade] \
                          [--scale-in-policy <scale-in-policy>] \
                          [--tags <tags>]

# Examples:

# Scale VMSS to 5 instances
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss update --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss" \
                          --capacity 5

# Enable automatic OS upgrades
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss update --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss" \
                          --enable-auto-os-upgrade true

# Set scale-in policy to remove oldest VMs first
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute vmss update --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss" \
                          --scale-in-policy "OldestVM"
```

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vmss-name` | Yes | Name of the VMSS |
| `--capacity` | No | Number of VM instances |
| `--vm-size` | No | VM size |
| `--upgrade-policy` | No | Upgrade policy: 'Automatic', 'Manual', 'Rolling' |
| `--overprovision` | No | Enable or disable overprovisioning |
| `--enable-auto-os-upgrade` | No | Enable automatic OS image upgrades |
| `--scale-in-policy` | No | Scale-in policy: 'Default', 'OldestVM', 'NewestVM' |
| `--tags` | No | Comma-separated tags in `key=value` format (e.g., `env=prod,team=compute`). Use bare `--tags` or `--tags ''` to clear all existing tags. |

```bash
# Delete a Virtual Machine Scale Set
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss delete --subscription <subscription> \
                          --resource-group <resource-group> \
                          --vmss-name <vmss-name> \
                          [--force-deletion]

# Examples:

# Delete a VMSS
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss delete --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss"

# Force delete a VMSS even if it is in a running or failed state
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute vmss delete --subscription "my-subscription" \
                          --resource-group "my-rg" \
                          --vmss-name "my-vmss" \
                          --force-deletion
```

**Command Behavior:**
- Deletes the VMSS and all its VM instances. This operation is irreversible.
- **With `--force-deletion`**: Passes `forceDeletion=true` to the Azure API, which force-deletes the VMSS even if it is in a running or failed state.
- **Not-found handling**: If the specified VMSS does not exist, the command returns `Success: false` with a descriptive message ("...was not found in resource group '...'. Nothing was deleted.") rather than throwing an error. This makes the operation idempotent.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--vmss-name` | Yes | Name of the VMSS to delete |
| `--force-deletion` | No | Force delete the VMSS even if running or failed (Azure API forceDeletion) |

#### Disks

```bash
# List all managed disks in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk get --subscription <subscription>

# List all managed disks in a specific resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk get --subscription <subscription> \
                       --resource-group <resource-group>

# Get details of a specific managed disk
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk get --subscription <subscription> \
                       --resource-group <resource-group> \
                       --disk-name <disk-name>
```

**Options:**
-   `--disk-name`: The name of the managed disk (optional - if not provided, lists all disks)
-   `--resource-group`: The resource group to filter by (optional - if not provided, lists disks across all resource groups; required when specifying a disk name)
-   `--subscription`: Azure subscription ID or name (optional - defaults to AZURE_SUBSCRIPTION_ID environment variable)

```bash
# Create an empty managed disk (location defaults to resource group's location)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --size-gb <size>

# Create a managed disk from a snapshot or another disk (by resource ID)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --source <snapshot-or-disk-resource-id>

# Create a managed disk from a VHD blob URI
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --source <blob-uri>

# Create a managed disk from a Shared Image Gallery image version (OS disk)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --gallery-image-reference <image-version-resource-id>

# Create a managed disk from a specific data disk LUN in a gallery image version
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --gallery-image-reference <image-version-resource-id> \
                          --gallery-image-reference-lun <lun>

# Create a managed disk ready for upload
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --upload-type Upload \
                          --upload-size-bytes <size-in-bytes>

# Create a managed disk ready for upload with security data (Trusted Launch)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --upload-type UploadWithSecurityData \
                          --upload-size-bytes <size-in-bytes> \
                          --security-type TrustedLaunch \
                          --hyper-v-generation V2

# Create a managed disk with a specific location, SKU, and all options
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk create --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --size-gb <size> \
                          --location <location> \
                          --sku <sku> \
                          --os-type <os-type> \
                          --zone <zone> \
                          --hyper-v-generation <generation> \
                          --tags <space-separated-tags> \
                          --disk-encryption-set <encryption-set-resource-id> \
                          --encryption-type <encryption-type> \
                          --disk-access <disk-access-resource-id> \
                          --tier <performance-tier> \
                          --max-shares <count> \
                          --network-access-policy <policy> \
                          --enable-bursting <true|false> \
                          --disk-iops-read-write <iops> \
                          --disk-mbps-read-write <mbps> \
                          --upload-type <upload-type> \
                          --upload-size-bytes <size-in-bytes> \
                          --security-type <security-type> \
                          --gallery-image-reference <image-version-resource-id> \
                          --gallery-image-reference-lun <lun>
```

**Command Behavior:**
- Creates a new Azure managed disk in the specified resource group.
- Either `--size-gb`, `--source`, `--gallery-image-reference`, or `--upload-type` must be specified.
- When `--source` is a resource ID (snapshot or managed disk), the disk is created as a copy. When `--source` is a blob URI, the disk is imported from the VHD.
- When `--gallery-image-reference` is specified, the disk is created from a Shared Image Gallery image version. Use `--gallery-image-reference-lun` to select a specific data disk from the image; if omitted, the OS disk is used.
- When `--upload-type` is specified with `--upload-size-bytes`, creates a disk in a ready-to-upload state. Use `UploadWithSecurityData` with `--security-type` and `--hyper-v-generation V2` for Trusted Launch or Confidential VM scenarios.
- If `--location` is not specified, defaults to the resource group's location.
- Supports configuring disk size, storage SKU, OS type, availability zone, hypervisor generation, tags, encryption settings, performance tier, shared disk, network access, on-demand bursting, IOPS and throughput limits (UltraSSD only), upload type, and security type.

**Returns:**
- Disk information including name, location, resource group, disk size, SKU, provisioning state, OS type, zones, and tags.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID or name |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--disk-name` | Yes | Name of the managed disk to create |
| `--source` | Conditional | Source to create the disk from: a resource ID of a snapshot or managed disk, or a blob URI of a VHD. Required if `--size-gb`, `--gallery-image-reference`, and `--upload-type` are not specified. |
| `--size-gb` | Conditional | Size of the disk in GB. Required if `--source`, `--gallery-image-reference`, and `--upload-type` are not specified. When used with `--source`, overrides the source size. |
| `--location` | No | Azure region (defaults to the resource group's location if not specified) |
| `--sku` | No | Storage SKU (e.g., Premium_LRS, Standard_LRS, StandardSSD_LRS, UltraSSD_LRS) |
| `--os-type` | No | OS type for the disk (Windows or Linux) |
| `--zone` | No | Availability zone for the disk |
| `--hyper-v-generation` | No | Hypervisor generation (V1 or V2) |
| `--tags` | No | Space-separated tags in key=value format (e.g., env=prod team=infra) |
| `--disk-encryption-set` | No | Resource ID of the disk encryption set for customer-managed key encryption |
| `--encryption-type` | No | Encryption type (e.g., EncryptionAtRestWithCustomerKey, EncryptionAtRestWithPlatformAndCustomerKeys) |
| `--disk-access` | No | Resource ID of the disk access resource for private endpoint connections |
| `--tier` | No | Performance tier for the disk (e.g., P30, P40, P50) |
| `--max-shares` | No | Maximum number of VMs that can attach the disk simultaneously |
| `--network-access-policy` | No | Network access policy (AllowAll, AllowPrivate, DenyAll) |
| `--enable-bursting` | No | Enable on-demand bursting (true or false) |
| `--disk-iops-read-write` | No | IOPS limit for the disk (UltraSSD only) |
| `--disk-mbps-read-write` | No | Throughput limit in MBps for the disk (UltraSSD only) |
| `--gallery-image-reference` | Conditional | Resource ID of a Shared Image Gallery image version to create the disk from. Required if `--size-gb`, `--source`, and `--upload-type` are not specified. |
| `--gallery-image-reference-lun` | No | LUN of the data disk in the gallery image version (if omitted, creates from the OS disk) |
| `--upload-type` | Conditional | Upload type for the disk (Upload or UploadWithSecurityData). Required if `--size-gb`, `--source`, and `--gallery-image-reference` are not specified. When specified, `--upload-size-bytes` is required. |
| `--upload-size-bytes` | Conditional | Size in bytes for upload disks, including the VHD footer (required when `--upload-type` is specified) |
| `--security-type` | Conditional | Security type for the disk. Accepted values: ConfidentialVM_DiskEncryptedWithCustomerKey, ConfidentialVM_DiskEncryptedWithPlatformKey, ConfidentialVM_VMGuestStateOnlyEncryptedWithPlatformKey, Standard, TrustedLaunch. Required when `--upload-type` is UploadWithSecurityData. |

```bash
# Delete a managed disk
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp compute disk delete --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name>
```

**Command Behavior:**
- Deletes an Azure managed disk from the specified resource group.
- This is an idempotent operation: returns `Deleted = true` if the disk was successfully removed, or `Deleted = false` if the disk was not found.
- The disk must not be attached to a virtual machine. Detach it first before deleting.

**Returns:**
- `Deleted`: Boolean indicating whether the disk was deleted.
- `DiskName`: Name of the disk that was targeted for deletion.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID or name |
| `--resource-group`, `-g` | Yes | Resource group name |
| `--disk-name` | Yes | Name of the managed disk to delete |

```bash
# Update a managed disk's size
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk update --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --size-gb <size>

# Update a managed disk without specifying resource group (resolved by searching subscription)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk update --subscription <subscription> \
                          --disk-name <disk-name> \
                          --sku <sku>

# Update multiple properties of a managed disk
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp compute disk update --subscription <subscription> \
                          --resource-group <resource-group> \
                          --disk-name <disk-name> \
                          --size-gb <size> \
                          --sku <sku> \
                          --disk-iops-read-write <iops> \
                          --disk-mbps-read-write <mbps> \
                          --max-shares <count> \
                          --network-access-policy <policy> \
                          --enable-bursting <true|false> \
                          --tags <space-separated-tags> \
                          --disk-encryption-set <encryption-set-resource-id> \
                          --encryption-type <encryption-type> \
                          --disk-access <disk-access-resource-id> \
                          --tier <performance-tier>
```

**Command Behavior:**
- Updates properties of an existing Azure managed disk. Only specified properties are modified; unspecified properties remain unchanged.
- If `--resource-group` is not specified, the disk is located by name within the subscription.
- Disk size can only be increased, not decreased.
- IOPS and throughput limits (`--disk-iops-read-write`, `--disk-mbps-read-write`) apply to UltraSSD disks only.

**Returns:**
- Updated disk information including name, location, resource group, disk size, SKU, provisioning state, OS type, zones, and tags.

**Parameters:**
| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID or name |
| `--disk-name` | Yes | Name of the managed disk to update |
| `--resource-group`, `-g` | No | Resource group name (if not provided, disk is located by searching the subscription) |
| `--size-gb` | No | New size of the disk in GB (can only increase) |
| `--sku` | No | New storage SKU (e.g., Premium_LRS, Standard_LRS, StandardSSD_LRS, UltraSSD_LRS) |
| `--disk-iops-read-write` | No | IOPS limit for the disk (UltraSSD only) |
| `--disk-mbps-read-write` | No | Throughput limit in MBps (UltraSSD only) |
| `--max-shares` | No | Maximum number of VMs that can attach the disk simultaneously |
| `--network-access-policy` | No | Network access policy (AllowAll, AllowPrivate, DenyAll) |
| `--enable-bursting` | No | Enable on-demand bursting (true or false) |
| `--tags` | No | Space-separated tags in key=value format (e.g., env=prod team=infra) |
| `--disk-encryption-set` | No | Resource ID of the disk encryption set for customer-managed key encryption |
| `--encryption-type` | No | Encryption type (e.g., EncryptionAtRestWithCustomerKey, EncryptionAtRestWithPlatformAndCustomerKeys) |
| `--disk-access` | No | Resource ID of the disk access resource for private endpoint connections |
| `--tier` | No | Performance tier for the disk (e.g., P30, P40, P50) |

### Azure Confidential Ledger Operations

```bash
# Append a tamper-proof entry to a Confidential Ledger
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp confidentialledger entries append --ledger <ledger-name> \
                                        --content <json-or-text-data> \
                                        [--collection-id <collection-id>]

# Retrieve a Confidential Ledger entry with verification proof
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp confidentialledger entries get --ledger <ledger-name> \
                                     --transaction-id <transaction-id> \
                                     [--collection-id <collection-id>]
```

**Options:**
-   `--ledger`: Confidential Ledger name (required)
-   `--content`: JSON or text data to insert into the ledger (required for the append command)
-   `--collection-id`: Collection ID to store the data with (optional)
-   `--transaction-id`: Ledger transaction identifier to retrieve (required for the get command)

### Azure Container Apps Operations

```bash
# List Azure Container Apps
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp containerapps list --subscription <subscription> \
                                         [--resource-group <resource-group>] \
                                         [--tenant <tenant-id>]
```

### Azure Container Registry (ACR) Operations

```bash
# List Azure Container Registries in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp acr registry list --subscription <subscription>

# List Azure Container Registries in a specific resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp acr registry list --subscription <subscription> \
                        --resource-group <resource-group>

# List repositories across all registries in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp acr registry repository list --subscription <subscription>

# List repositories across all registries in a specific resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp acr registry repository list --subscription <subscription> \
                                   --resource-group <resource-group>

# List repositories in a specific registry
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp acr registry repository list --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --registry <registry>
```

### Azure Cosmos DB Operations

```bash
# List Cosmos DB resources (accounts, databases, or containers) in a subscription.
# Omit --account to list accounts; add --resource-group to scope the account list to a resource group.
# Provide --account to list databases. Provide --account and --database to list containers.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos list --subscription <subscription> \
                  [--account <account>] \
                  [--database <database>] \
                  [--resource-group <resource-group>] \
                  [--auth-method <auth-method>]

# Query items in a Cosmos DB container
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container item query --subscription <subscription> \
                                           --account <account> \
                                           --database <database> \
                                           --container <container> \
                                           [--query "SELECT * FROM c"] \
                                           [--auth-method <auth-method>]

# Infer an approximate schema for a Cosmos DB container by sampling documents. Reports top-level properties only; nested
# objects/arrays appear as `object` / `array`. To discover nested paths (e.g., a vector property's dot-path), fetch a
# sample document via `cosmos database container item get`.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container schema infer --subscription <subscription> \
                                           --account <account> \
                                           --database <database> \
                                           --container <container> \
                                           [--sample-size 10] \
                                           [--auth-method <auth-method>]

# Get the most recently modified documents from a Cosmos DB container.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container item list-recent --subscription <subscription> \
                                                 --account <account> \
                                                 --database <database> \
                                                 --container <container> \
                                                 [--count 10] \
                                                 [--auth-method <auth-method>]

# Get a single Cosmos DB document by id (provide --partition-key to scope to one partition; otherwise cross-partition).
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container item get --subscription <subscription> \
                                         --account <account> \
                                         --database <database> \
                                         --container <container> \
                                         --id <id> \
                                         [--partition-key <partition-key>] \
                                         [--auth-method <auth-method>]

# Search Cosmos DB documents where a given --search-property matches a --search-phrase via Cosmos `FullTextContains`.
# Matching is word-tokenized (not substring) and uses the container's full-text analyzer, so the configured language
# stemming and stop-word list apply (e.g., common English words like 'the' or 'hello' may be filtered out). Requires a
# full-text index on the --search-property.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container item text-search --subscription <subscription> \
                                                 --account <account> \
                                                 --database <database> \
                                                 --container <container> \
                                                 --search-property <property> \
                                                 --search-phrase <phrase> \
                                                 [--properties-to-select <p1,p2,...>] \
                                                 [--count 10] \
                                                 [--auth-method <auth-method>]

# Vector similarity search against a Cosmos DB container. Provide --search-text plus --openai-endpoint and
# --embedding-deployment; the tool generates the query vector via Azure OpenAI and runs the search against the
# configured vector index. Optionally, provide --embedding-dimensions to request a specific number for models that
# support custom dimensions like "text-embedding-3-small" or "text-embedding-3-large". Optionally pass
# --properties-to-select to project specific fields; when omitted the full document is returned with the vector
# property stripped so the embedding doesn't bloat the response. Requires a vector index on the vector property.
# The --openai-endpoint must use HTTPS and point to a trusted Azure first-party domain (e.g. *.openai.azure.com,
# *.cognitiveservices.azure.com, *.services.ai.azure.com, or their US Government / China sovereign cloud
# equivalents); any other endpoint is rejected with a 400 Bad Request before the service is called.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cosmos database container item vector-search --subscription <subscription> \
                                                   --account <account> \
                                                   --database <database> \
                                                   --container <container> \
                                                   --vector-property <vector-property> \
                                                   --search-text "free-form text" \
                                                   --openai-endpoint <azure-openai-endpoint> \
                                                   --embedding-deployment <deployment> \
                                                   [--properties-to-select <p1,p2,...>] \
                                                   [--count 10] \
                                                   [--embedding-dimensions <n>] \
                                                   [--auth-method <auth-method>]
```

### Azure Optimization Operations

#### Optimization Recommendations

```bash
# List top cost-saving recommendations for a subscription, or across all accessible subscriptions in the signed-in tenant (or --tenant) when --subscription is omitted
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp optimization recommendation list [--subscription <subscription>] \
                                       [--top <top>] \
                                       [--tenant <tenant>]

# Get alternative compute resize/SKU options for a VM or VM scale set
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp optimization recommendation alternatives --subscription <subscription> \
                                               --resource-id <resource-id> \
                                               [--new-skus <new-skus>] \
                                               [--new-vm-series <new-vm-series>] \
                                               [--new-processor-types <new-processor-types>] \
                                               [--exclude-skus <exclude-skus>] \
                                               [--exclude-vm-series <exclude-vm-series>] \
                                               [--exclude-processor-types <exclude-processor-types>] \
                                               [--tenant <tenant>]

# Explain a recommendation with current-versus-target utilization projections
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp optimization recommendation explain --subscription <subscription> \
                                          --resource-id <resource-id> \
                                          [--target-sku <target-sku>] \
                                          [--view <Detail|Trend|Both>] \
                                          [--tenant <tenant>]
```

### Azure Data Explorer Operations

```bash
# Get details for a Azure Data Explorer cluster
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto cluster get --subscription <subscription> \
                        --cluster <cluster>

# List Azure Data Explorer clusters in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto cluster list --subscription <subscription> \
                        [--resource-group <resource-group>]

# List databases in a Azure Data Explorer cluster
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto database list [--cluster-uri <cluster-uri> | --subscription <subscription> --cluster <cluster>]

# Retrieves a sample of data from a specified Azure Data Explorer table.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto sample [--cluster-uri <cluster-uri> | --subscription <subscription> --cluster <cluster>]
                   --database <database> \
                   --table <table> \
                   [--limit <limit>]

# List tables in a Azure Data Explorer database
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto table list [--cluster-uri <cluster-uri> | --subscription <subscription> --cluster <cluster>] \
                       --database <database>

# Retrieves the schema of a specified Azure Data Explorer table.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto table schema [--cluster-uri <cluster-uri> | --subscription <subscription> --cluster <cluster>] \
                         --database <database> \
                         --table <table>

# Query Azure Data Explorer database.
# KQL queries are validated for safety: max 10,000 characters; tautology patterns
# (e.g., 'or 1==1', 'or true') and management commands (.drop, .alter, .create,
# .delete, .set, .append, .set-or-append, .set-or-replace, .ingest, .purge, .execute)
# are rejected.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp kusto query [--cluster-uri <cluster-uri> | --subscription <subscription> --cluster <cluster>] \
                  --database <database> \
                  --query <kql-query>

```

Access tokens are reused for the lifetime of a cached Kusto client and refreshed
five minutes before expiration or at the credential's earlier refresh time.
With the current cache implementations, cross-call reuse occurs in stdio mode
when caching is enabled; HTTP mode does not retain clients across calls.
Tokens remain scoped to the client's credential and cloud; they are not shared
across tenants.

### Azure NetApp Files Operations

```bash
# Gets an Azure NetApp Files account by name from a specified resource group.
# Returns the account name, resource ID, location, and provisioning state.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account get --account <account> \
                              --resource-group <resource-group> \
                              --subscription <subscription> \
                              [--tenant <tenant>]

# Creates an Azure NetApp Files account in a specified resource group and region.
# Returns the account name, resource ID, location, and provisioning state.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account create --account <account> \
                                 --location <location> \
                                 --resource-group <resource-group> \
                                 --subscription <subscription> \
                                 [--tenant <tenant>]

# Updates the tags or NFSv4 user ID mapping domain of an Azure NetApp Files account.
# Providing an empty JSON object for --tags removes all tags.
# Returns the updated account name, resource ID, location, and provisioning state.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account update --account <account> \
                                 --resource-group <resource-group> \
                                 --subscription <subscription> \
                                 [--tags <json-key-value-object>] \
                                 [--nfs-v4-id-domain <nfs-v4-id-domain>] \
                                 [--tenant <tenant>]

# Creates a capacity pool in an Azure NetApp Files account.
# Size is specified in TiB and must be a positive multiple of 4.
# Returns the pool configuration and provisioning state.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles pool create --account <account> \
                              --pool <pool> \
                              --size <size-in-tib> \
                              --service-level <Flexible|Premium|Standard|StandardZRS|Ultra> \
                              --resource-group <resource-group> \
                              --subscription <subscription> \
                              [--location <location>] \
                              [--qos-type <Auto|Manual>] \
                              [--cool-access <true|false>] \
                              [--encryption-type <Single|Double>] \
                              [--custom-throughput-mibps <throughput>] \
                              [--tags <json-key-value-object>] \
                              [--tenant <tenant>]

# Gets a capacity pool by name from an Azure NetApp Files account.
# Returns the pool configuration, resource ID, location, and provisioning state.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles pool get --account <account> \
                                    --pool <pool> \
                                    --resource-group <resource-group> \
                                    --subscription <subscription> \
                                    [--tenant <tenant>]

# Updates mutable properties of an Azure NetApp Files capacity pool.
# Providing an empty JSON object for --tags removes all tags.
# Returns the updated pool configuration and provisioning state.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles pool update --account <account> \
                              --pool <pool> \
                              --resource-group <resource-group> \
                              --subscription <subscription> \
                              [--size <size-in-tib>] \
                              [--qos-type <Auto|Manual>]

### Azure Database for MySQL Operations

```bash
# Hierarchical list command for MySQL resources
# Without parameters: lists all MySQL servers in the subscription
# With --resource-group: lists servers in that resource group
# With --server: lists all databases on that server (--user required)
# With --server and --database: lists all tables in that database (--user required)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql list --subscription <subscription> \
                 [--resource-group <resource-group>] \
                 [--user <user>] \
                 [--server <server>] \
                 [--database <database>]

# Executes a SQL statement on a MySQL database. Only a single statement is executed per call; SQL comments and stacked statements are rejected. The signed-in user's database permissions determine what the statement may do.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql database query --user <user> \
                           --server <server> \
                           --database <database> \
                           --query <query>

# Get the schema of a specific table in a MySQL database
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql table schema get --user <user> \
                             --server <server> \
                             --database <database> \
                             --table <table>

# Retrieve the configuration of a MySQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql server config get --subscription <subscription> \
                              --resource-group <resource-group> \
                              --server <server>

# Retrieve a specific parameter of a MySQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql server param get --subscription <subscription> \
                             --resource-group <resource-group> \
                             --server <server> \
                             --param <parameter>

# Set a specific parameter of a MySQL server to a specific value
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp mysql server param set --subscription <subscription> \
                             --resource-group <resource-group> \
                             --server <server> \
                             --param <parameter> \
                             --value <value>
```

### Azure NetApp Files Operations

```bash
# Gets Azure NetApp Files accounts from a specified resource group. Optionally filters by account name
# Returns a list of accounts with the account name, resource ID, location, and provisioning state.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account get --resource-group <resource-group> \
                              --subscription <subscription> \
                              [--account <account>] \
                              [--tenant <tenant>]

# Creates an Azure NetApp Files account in a specified resource group and region.
# Returns the account name, resource ID, location, and provisioning state.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account create --account <account> \
                                 --location <location> \
                                 --resource-group <resource-group> \
                                 --subscription <subscription> \
                                 [--tenant <tenant>]

# Updates the tags of an Azure NetApp Files account.
# Providing an empty JSON object for --tags removes all tags.
# Returns the updated account name, resource ID, location, and provisioning state.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp netappfiles account update --account <account> \
                                 --resource-group <resource-group> \
                                 --subscription <subscription> \
                                 [--tags <json-key-value-object>] \
                                 [--nfs-v4-id-domain <nfs-v4-id-domain>] \
                                 [--tenant <tenant>]
```

### Azure Database for PostgreSQL Operations

```bash
# Hierarchical list command for PostgreSQL resources
# Without parameters: lists all PostgreSQL servers in the resource group
# With --server: lists all databases on that server
# With --server and --database: lists all tables in that database (optionally scoped to a --schema, defaults to 'public')
# Database and table results are capped at 10,000 entries. When the results are truncated,
# the response includes "resultsTruncated": true.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres list --subscription <subscription> \
                    --resource-group <resource-group> \
                    --user <user> \
                    [--server <server>] \
                    [--database <database>] \
                    [--schema <schema>]

# Execute a query on a PostgreSQL database. Only a single statement is executed per call; SQL comments and stacked statements are rejected. The signed-in user's database permissions determine what the statement may do.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres database query --user <user> \
                              --server <server> \
                              --database <database> \
                              --query <query>

# Get the schema of a specific table in a PostgreSQL database
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres table schema get --user <user> \
                                --server <server> \
                                --database <database> \
                                --table <table>

# Retrieve the configuration of a PostgreSQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres server config get --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --server <server>

# Retrieve a specific parameter of a PostgreSQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres server param get --subscription <subscription> \
                                --resource-group <resource-group> \
                                --server <server> \
                                --param <parameter>

# Set a specific parameter of a PostgreSQL server to a specific value
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp postgres server param set --subscription <subscription> \
                                --resource-group <resource-group> \
                                --server <server> \
                                --param <parameter> \
                                --value <value>
```

### Azure Deploy Operations

```bash
# Get the application service log for a specific azd environment
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp deploy app logs get --workspace-folder <workspace-folder> \
                          --azd-env-name <azd-env-name> \
                          [--limit <limit>] \
                          [--subscription <subscription>]

# Generate a mermaid architecture diagram for the application topology, following the schema defined in [DeployAppTopologySchema.cs](../../../tools/Azure.Mcp.Tools.Deploy/src/Schemas/DeployAppTopologySchema.cs)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deploy architecture diagram generate --raw-mcp-tool-input <app-topology>

# Get the iac generation rules for the resource types
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deploy iac rules get --deployment-tool <deployment-tool> \
                           [--iac-type <iac-type>] \
                           [--resource-types <resource-types>]

# Get the ci/cd pipeline guidance
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deploy pipeline guidance get [--is-azd-project <is-azd-project>] \
                                   [--pipeline-platform <pipeline-platform>] \
                                   [--deploy-option <deploy-option>]

# Get a deployment plan for a specific project
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deploy plan get --project-name <project-name> \
                      [--target-app-service <target-app-service>] \
                      [--provisioning-tool <provisioning-tool>] \
                      [--source-type <source-type>] \
                      [--iac-options <iac-options>] \
                      [--deploy-option <deploy-option>] \
                      [--resource-group <resource-group>] \
                      [--subscription <subscription>]
```

### Azure Device Provisioning Service Operations

```bash
# Get Azure Device Provisioning Service details by service name in a specific resource group.
# The response excludes linked-hub connection strings, authorization policies, and keys.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deviceprovisioning service get --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --service <device-provisioning-service-name>

# Diagnose one device from its latest stored DPS registration state.
# Reports current state, journey-aware guidance, expected-Hub and expected-enrollment evidence,
# deterministic confidence and unknowns, observed correlation IDs, and an escalation package.
# Customer retry observations are bounded and are not represented as server-observed history.
# The command does not retry or register the device, inspect internal telemetry, prove IoT Hub
# connectivity or matched-enrollment selection, or claim an authoritative root cause.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deviceprovisioning device diagnose --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --service <device-provisioning-service-name> \
                                        --registration-id <device-registration-id> \
                                        [--expected-hub <iot-hub-hostname>] \
                                        [--expected-journey <firstProvisioning|reprovisioning|reconnect|unknown>] \
                                        [--expected-enrollment-id <individual-enrollment-id>] \
                                        [--expected-enrollment-group-id <enrollment-group-id>] \
                                        [--observed-attempt-count <count>] \
                                        [--first-observed-attempt-utc <timestamp>] \
                                        [--last-observed-attempt-utc <timestamp>] \
                                        [--observed-device-error <bounded-error-text>]

# Get a point-in-time stored registration-state snapshot for one to 10 devices.
# Reports cohort progress, assigned-Hub distribution, expected-Hub mismatches, and exceptional devices.
# The command does not poll, register devices, prove IoT Hub connectivity, or infer matched enrollments or retries.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deviceprovisioning onboarding status --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --service <device-provisioning-service-name> \
                                           --registration-ids <registration-id>... \
                                           [--expected-hub <iot-hub-hostname>] \
                                           [--include-device-details <true-or-false>]

# Validate one existing individual enrollment or an enrollment group with an optional manifest of up to 10 devices.
# X.509 validation resolves verified DPS CA references and checks the complete public chain, registration identity,
# trust-anchor match, and supported RSA or ECDSA algorithms.
# The command does not perform registration, retrieve keys, or establish authoritative enrollment selection.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deviceprovisioning onboarding validate --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --service <device-provisioning-service-name> \
                                             [--enrollment-id <registration-id>] \
                                             [--enrollment-group-id <enrollment-group-id>] \
                                             [--registration-id <device-registration-id>] \
                                             [--intended-hub <iot-hub-hostname>] \
                                             [--certificate-chain <public-pem-chain>] \
                                             [--tpm-endorsement-key <public-tpm-ek>] \
                                             [--device-manifest <inline-json-for-1-to-10-devices>] \
                                             [--include-registration-state <true-or-false>] \
                                             [--include-device-details <true-or-false>]

# Responses are compact by default. Set --include-device-details true only when full per-device
# findings are needed; aggregate counts and exceptional devices remain available in compact mode.

# Validate a larger fleet through an agent by using the
# azure-device-provisioning-onboarding skill. The skill reads a customer manifest,
# invokes this command in batches of at most 10, checkpoints progress, and aggregates results.
```

### Azure Device Registry Operations

```bash
# List Azure Device Registry namespaces in a subscription or resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp deviceregistry namespace list --subscription <subscription> \
                                    [--resource-group <resource-group>]
```

### Azure Event Grid Operations

```bash
# List all Event Grid topics in a subscription or resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventgrid topic list --subscription <subscription> \
                           [--resource-group <resource-group>]


# List all Event Grid subscriptions in a subscription, resource group, or topic
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventgrid subscription list --subscription <subscription> \
                                  [--resource-group <resource-group>] \
                                  [--topic <topic>]
                                  [--location <location>]

# Publish custom events to Event Grid topics
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventgrid events publish --subscription <subscription> \
                               --topic <topic> \
                               --data <json-event-data> \
                               [--resource-group <resource-group>] \
                               [--schema <schema-type>]
```

### Azure Event Hubs

```bash
# Delete a Consumer Group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub consumergroup delete --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --namespace <namespace> \
                                              --eventhub <eventhub-name> \
                                              --consumer-group <consumer-group-name>

# Get Consumer Groups (list all in event hub or get specific consumer group)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub consumergroup get --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --namespace <namespace> \
                                           --eventhub <eventhub-name> \
                                           [--consumer-group <consumer-group-name>]

# Create or update a Consumer Group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub consumergroup update --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --namespace <namespace> \
                                              --eventhub <eventhub-name> \
                                              --consumer-group <consumer-group-name> \
                                              [--user-metadata <user-metadata>]
```

```bash
# Delete an Event Hub
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub delete --subscription <subscription> \
                                --resource-group <resource-group> \
                                --namespace <namespace> \
                                --eventhub <eventhub-name>

# Get Event Hubs (list all in namespace or get specific event hub)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub get --subscription <subscription> \
                             --resource-group <resource-group> \
                             --namespace <namespace> \
                             [--eventhub <eventhub-name>]

# Create or update an Event Hub
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs eventhub update --subscription <subscription> \
                                --resource-group <resource-group> \
                                --namespace <namespace> \
                                --eventhub <eventhub-name> \
                                [--partition-count <count>] \
                                [--message-retention-in-hours <hours>] \
                                [--status <status>]
```

```bash
# Delete an Event Hubs Namespace
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs namespace delete --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --namespace <namespace>

# Get Event Hubs Namespaces (list all in subscription/resource group or get specific namespace)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs namespace get --subscription <subscription> \
                              [--resource-group <resource-group>] \
                              [--namespace <namespace>]

# Create or update an Event Hubs Namespace
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp eventhubs namespace update --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --namespace <namespace> \
                                 [--location <location>] \
                                 [--sku-name <sku-name>] \
                                 [--sku-tier <Basic|Standard|Premium>] \
                                 [--sku-capacity <sku-capacity>] \
                                 [--is-auto-inflate-enabled <true/false>] \
                                 [--maximum-throughput-units <units>] \
                                 [--kafka-enabled <true/false>] \
                                 [--zone-redundant <true/false>] \
                                 [--disable-local-auth <true|false>] \
                                 [--tags <json-tags>]
```

### Azure File Shares Operations

```bash
# Get a specific Azure File Share or list Azure File Shares in a subscription or resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare get --subscription <subscription> \
                               --resource-group <resource-group> \
                               --name <file-share-name>

# Create a new File Share
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare create --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --name <file-share-name> \
                                  --location <azure-region> \
                                  [--mount-name <mount-name>] \
                                  [--media-tier <SSD|HDD>] \
                                  [--redundancy <Local|Zone>] \
                                  [--protocol <NFS>] \
                                  [--provisioned-storage-in-gib <size>] \
                                  [--provisioned-io-per-sec <iops>] \
                                  [--provisioned-throughput-mib-per-sec <throughput>] \
                                  [--public-network-access <Enabled|Disabled>] \
                                  [--nfs-root-squash <NoRootSquash|RootSquash|AllSquash>] \
                                  [--nfs-encryption-in-transit <Enabled|Disabled>] \
                                  [--allowed-subnets <comma-separated-subnet-ids>] \
                                  [--tags <json-tags>]

# Update an existing File Share
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare update --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --name <file-share-name> \
                                  [--provisioned-storage-in-gib <size>] \
                                  [--provisioned-io-per-sec <iops>] \
                                  [--provisioned-throughput-mib-per-sec <throughput>] \
                                  [--public-network-access <Enabled|Disabled>] \
                                  [--nfs-root-squash <NoRootSquash|RootSquash|AllSquash>] \
                                  [--nfs-encryption-in-transit <Enabled|Disabled>] \
                                  [--allowed-subnets <comma-separated-subnet-ids>] \
                                  [--tags <json-tags>]

# Delete a File Share
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare delete --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --name <file-share-name>

# Check File Share name availability
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare check-name-availability --subscription <subscription> \
                                                   --name <file-share-name> \
                                                   --location <location>
```

```bash
# Get a specific File Share snapshot
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare snapshot get --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --file-share-name <file-share-name> \
                                        --snapshot-name <snapshot-name>

# Create a File Share snapshot
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare snapshot create --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --file-share-name <file-share-name>

# Update a File Share snapshot
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare snapshot update --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --file-share-name <file-share-name> \
                                           --snapshot-name <snapshot-name> \
                                           [--tags <json-tags>]

# Delete a File Share snapshot
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare snapshot delete --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --file-share-name <file-share-name> \
                                           --snapshot-name <snapshot-name>
```

```bash
# Get a specific private endpoint connection or list all private endpoint connections for a file share
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare peconnection get --subscription <subscription> \
                                            --resource-group <resource-group> \
                                            --file-share-name <file-share-name> \
                                            [--connection-name <connection-name>]

# Update the state of a private endpoint connection for a file share
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares fileshare peconnection update --subscription <subscription> \
                                               --resource-group <resource-group> \
                                               --file-share-name <file-share-name> \
                                               --connection-name <connection-name> \
                                               --status <Approved|Rejected> \
                                               [--description <description>]
```

```bash
# Get Azure File Shares service limits and provisioning constants for a region
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares limits --subscription <subscription> \
                        --location <azure-region>

# Get provisioning recommendations for File Shares
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares rec --subscription <subscription> \
                     --location <azure-region> \
                     --provisioned-storage-in-gib <size>

# Get usage data and metrics for File Shares
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp fileshares usage --subscription <subscription> \
                       --location <azure-region>
```

### Microsoft Foundry Extensions Operations

```bash
# List knowledge indexes in a Microsoft Foundry project
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions knowledge index list \
    --endpoint <project-endpoint>

# Get the schema of a knowledge index in Microsoft Foundry
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions knowledge index schema \
    --endpoint <project-endpoint> \
    --index <index-name>

# Create chat completions using Azure OpenAI in Microsoft Foundry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions openai chat-completions-create \
    --subscription <subscription> \
    --resource-group <resource-group> \
    --resource-name <resource-name> \
    --deployment <deployment-name> \
    --message-array <json-message-array> \
    [--auth-method <auth-method>]

# Create text completions using Azure OpenAI in Microsoft Foundry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions openai create-completion \
    --subscription <subscription> \
    --resource-group <resource-group> \
    --resource-name <resource-name> \
    --deployment <deployment-name> \
    --prompt-text <prompt> \
    [--auth-method <auth-method>]

# Create embeddings using Azure OpenAI in Microsoft Foundry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions openai embeddings-create \
    --subscription <subscription> \
    --resource-group <resource-group> \
    --resource-name <resource-name> \
    --deployment <deployment-name> \
    --input-text <text> \
    [--auth-method <auth-method>]

# List available Azure OpenAI model deployments in a Microsoft Foundry resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions openai models-list \
    --subscription <subscription> \
    --resource-group <resource-group> \
    --resource-name <resource-name>

# List or get Microsoft Foundry resource details (endpoint, SKU, location). --resource-group is required when --resource-name is specified.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp foundryextensions resource get \
    --subscription <subscription> \
    [--resource-group <resource-group>] \
    [--resource-name <resource-name>]   # --resource-group required when --resource-name is provided
```

### Foundry IQ (Azure AI Search) Operations

```bash

# Get detailed properties of AI Search indexes
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search index get --service <service> \
                       [--index <index>]

# Query AI Search index
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search index query --service <service> \
                         --index <index> \
                         --query <query> \
                         [--query-type <simple|full|semantic>] \
                         [--semantic-configuration <semantic-configuration>]

# Get AI Search knowledge bases (all or a specific one)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search knowledge base get --service <service>
                                [--knowledge-base <knowledge-base>]

# Run retrieval against an AI Search knowledge base
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search knowledge base retrieve --service <service> \
                                     --knowledge-base <knowledge-base> \
                                     [--query <query>] \
                                     [--messages <messages>] \
                                     [--include-reference-source-data <true|false>]

# Get AI Search knowledge sources (all or a specific one)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search knowledge source get --service <service>
                                  [--knowledge-source <knowledge-source>]

# List AI Search accounts in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp search service list --subscription <subscription> \
                         [--resource-group <resource-group>]
```

### Azure Function App Operations

```bash
# Get detailed properties of function apps, including kind, VNet integration subnet, and Flex Consumption
# configuration (deployment storage, runtime, maximum instance count, instance memory). vnetRouteAllEnabled is
# returned only for non-Flex plans because Flex Consumption routes all VNet-integrated outbound traffic through the VNet.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp functionapp get --subscription <subscription> \
                      [--resource-group <resource-group>] \
                      [--function-app <function-app-name>]
```

### Azure Functions Operations

```bash
# List supported programming languages for Azure Functions with runtime versions, prerequisites, and development tools
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp functions language list

# Get project initialization files for a new Azure Functions app including host.json, local.settings.json, and language-specific files
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp functions project get --language <language>

# List all available function templates for a language or get the complete source code for a specific template
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp functions template get --language <language> \
                             [--template <template-name>] \
                             [--runtime-version <runtime-version>]
```

### Azure Insights Operations

```bash
# Get architectural insights for a subscription or tenant based on existing resources (via Azure Resource Graph + MCP sampling)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp insights get [--scope <subscription|tenant>] \
                   [--subscription <subscription>] \
                   [--query <user-intent>] \
                   [--nocache]

# Example:
# Get subscription-scoped insights with an user intent
 azmcp insights get --scope subscription \
                    --subscription <subscription> \
                    --query "Prioritise cost and reliability patterns" \

# Get tenant-scoped insights with an user intent; force data re-fetch
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp insights get --scope tenant \
                   --query "Prioritise cost and reliability patterns" \
                   --nocache
```

### Azure IoT Hub Operations

```bash
# Get IoT Hub details by hub name in a specific resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub hub get --subscription <subscription> \
                     --resource-group <resource-group> \
                     --hub-name <iot-hub-name>

# Show a device identity from an IoT Hub device registry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub device show --subscription <subscription> \
                         --resource-group <resource-group> \
                         --hub-name <iot-hub-name> \
                         --device-id <device-id>

# List devices in an IoT Hub
# Returns one page of device identities. --max-count sets the page size (default 100, maximum 100); values less than 1 or greater than 100 are rejected.
# When the hub has more devices than were returned, the response sets truncated=true with an explanatory message.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub device list --subscription <subscription> \
                         --resource-group <resource-group> \
                         --hub-name <iot-hub-name> \
                         [--max-count <max-count>]

# Get device statistics for an IoT Hub identity registry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub device stats --subscription <subscription> \
                          --resource-group <resource-group> \
                          --hub-name <iot-hub-name>

# Get a device twin from an IoT Hub device registry
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub device twin get --subscription <subscription> \
                             --resource-group <resource-group> \
                             --hub-name <iot-hub-name> \
                             --device-id <device-id>

# Run an IoT Hub query and return the matching results. The tool pages through IoT Hub internally and
# aggregates every page, so a single call returns the full result set. Provide --query (raw SQL) or
# --filters (structured predicates; fields are auto-discovered from the twin registry, validated, then
# compiled). Use --max-count to cap the total items returned; if more matches exist than the cap, the tool
# returns an error indicating the max-count limit was hit. Omit --max-count to return every match.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub query run --subscription <subscription> \
                       --resource-group <resource-group> \
                       --hub-name <iot-hub-name> \
                       [--query <query>] \
                       [--filters <filters-json>] \
                       [--from <source>] \
                       [--logical-operator <operator>] \
                       [--max-count <max-count>]

# Get the current IoT Hub-reported health snapshot for message-routing endpoints
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub routing endpoint-health --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --hub-name <iot-hub-name> \
                                     [--endpoint-name <endpoint-name>]

# Get factual hub and target metric evidence for IoT Hub message-routing endpoints
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iothub routing endpoint-diagnostics --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --hub-name <iot-hub-name> \
                                          [--endpoint-name <endpoint-name>] \
                                          [--start-time <iso8601-datetime> --end-time <iso8601-datetime>] \
                                          [--interval <iso8601-duration>]
```

Diagnostics defaults to the previous 24 hours with `PT1H` buckets. `--start-time` and `--end-time` must
be supplied together. The maximum observation window is 30 days, and the selected window and interval
cannot exceed 720 buckets.

Diagnostics distinguishes values returned, no values returned, failed queries, and partial evidence
through per-metric availability metadata. Missing metric values do not mean zero traffic. Target
metrics describe the parent resource and can include other clients; they do not prove endpoint
delivery. Current target existence is separate from historical metrics, with any existence-check
error under `target.error`. Targets are resolved from each endpoint's `endpointUri`; key-based Event
Hubs, Service Bus, and Storage endpoints have no endpoint URI, so they report `target.resolutionStatus`
as `unresolved` with no target evidence. These routing tools do not determine overall hub health or device ingress
health. Each routing operation has a
100-second timeout covering all requests and retries. Expiration returns HTTP 408 rather than
presenting incomplete work as a successful result; caller cancellation is preserved.

### Azure IoT Operations

```bash
# List Azure IoT Operations instances in a subscription or resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iotoperations instance list --subscription <subscription> \
                                  [--resource-group <resource-group>]

# Get details of a specific Azure IoT Operations instance
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp iotoperations instance get --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --instance <instance-name>
```

### Azure Key Vault Operations

#### Administration

```bash
# Gets Key Vault Managed HSM account settings
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp keyvault admin settings get --vault <vault-name>
```

#### Certificates

```bash
# Creates a certificate in a key vault with the default policy
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp keyvault certificate create --vault <vault-name> \
                                  --name <certificate-name>

# Get a specific certificate or list all certificates. If --name is provided, returns a specific certificate; otherwise, lists all certificates in the key vault.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp keyvault certificate get --vault <vault-name> \
                               [--name <certificate-name>]

# Imports an existing certificate (PFX or PEM) into a key vault
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp keyvault certificate import --vault <vault-name> \
                                  --certificate <certificate-name> \
                                  --certificate-data <path-or-base64-or-raw-pem> \
                                  [--password <pfx-password>]
```

#### Keys

```bash
# Creates a key in a key vault
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp keyvault key create --vault <vault-name> \
                          --key <key-name> \
                          --key-type <key-type>

# Get a specific key or list all keys. If --key is provided, returns a specific key; otherwise, lists all keys in the key vault.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp keyvault key get --vault <vault-name> \
                       [--key <key-name>] \
                       [--include-managed]
```

#### Secrets

Tools that handle sensitive data such as secrets require user consent before execution through a security mechanism called **elicitation**. When you run commands that access sensitive information, the MCP client will prompt you to confirm the operation before proceeding.

> **🛡️ Elicitation (user confirmation) Security Feature:**
>
> Elicitation prompts appear when tools may expose sensitive information like:
> - Key Vault secrets
> - Connection strings and passwords
> - Certificate private keys
> - Other confidential data
>
> These prompts protect against unauthorized access to sensitive information. You can bypass elicitation in automated scenarios using the `--dangerously-disable-elicitation` server start option, but this should only be used in trusted environments.

```bash
# Creates a secret in a key vault (will prompt for user consent)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp keyvault secret create --vault <vault-name> \
                             --name <secret-name> \
                             --value <secret-value>

# Get a specific secret or list all secrets. If --secret is provided, returns a specific secret with its value (requires user consent); otherwise, lists all secrets in the key vault (returns secret names and properties, not values).
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp keyvault secret get --vault <vault-name> \
                          [--secret <secret-name>]
```

### Azure Kubernetes Service (AKS) Operations

```bash
# Lists Azure Kubernetes Service (AKS) clusters
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp aks cluster get --subscription <subscription>

# Gets details for a specific Azure Kubernetes Service (AKS) cluster
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp aks cluster get --subscription <subscription> \
                      --resource-group <resource-group> \
                      --cluster <cluster>

# Gets Azure Kubernetes Service (AKS) nodepool details
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp aks nodepool get --subscription <subscription> \
                       --resource-group <resource-group> \
                       --cluster <cluster> \
                       [--nodepool <nodepool>]
```

### Azure Load Testing Operations

```bash
# Create load test
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting test create --subscription <subscription> \
                              --test-id <test-id> \
                              --test-resource-name <test-resource-name> \
                              [--resource-group <resource-group>] \
                              [--display-name <display-name>] \
                              [--description <description>] \
                              [--endpoint <endpoint>] \
                              [--virtual-users <virtual-users>] \
                              [--duration <duration>] \
                              [--ramp-up-time <ramp-up-time>]

# Get load test
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting test get --subscription <subscription> \
                           --test-id <test-id> \
                           --test-resource-name <test-resource-name> \
                           [--resource-group <resource-group>]

# Create load test resources
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testresource create --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      [--test-resource-name <test-resource-name>]

# List load test resources
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testresource list --subscription <subscription> \
                                    [--resource-group <resource-group>] \
                                    [--test-resource-name <test-resource-name>]

# Get load test run (single run or list all runs for a test)
# Get a single test run by ID:
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testrun get --subscription <subscription> \
                              --test-resource-name <test-resource-name> \
                              [--resource-group <resource-group>] \
                              [--testrun-id <testrun-id>] \
                              [--test-id <test-id>]
# Note: Either --testrun-id or --test-id must be provided, but not both.

# Create or update load test run
# Note: Create operations are NOT idempotent (each creates new execution with unique timestamps).
#       Update operations ARE idempotent (repeated calls with same values produce same result).
# Create a new test run:
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testrun createorupdate --subscription <subscription> \
                                         --test-id <test-id> \
                                         --test-resource-name <test-resource-name> \
                                         --testrun-id <testrun-id> \
                                         [--resource-group <resource-group>] \
                                         [--display-name <display-name>] \
                                         [--description <description>] \
                                         [--old-testrun-id <old-testrun-id>]

# Rerun an existing test run:
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testrun createorupdate --subscription <subscription> \
                                         --test-id <test-id> \
                                         --test-resource-name <test-resource-name> \
                                         --testrun-id <new-testrun-id> \
                                         [--resource-group <resource-group>] \
                                         [--old-testrun-id <existing-testrun-id>]

# Update test run metadata (idempotent):
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp loadtesting testrun createorupdate --subscription <subscription> \
                                         --test-id <test-id> \
                                         --test-resource-name <test-resource-name> \
                                         --testrun-id <testrun-id> \
                                         [--resource-group <resource-group>] \
                                         [--display-name <updated-display-name>] \
                                         [--description <updated-description>]
```

### Azure Managed Grafana Operations

```bash
# List Azure Managed Grafana
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp grafana list --subscription <subscription> \
                  [--resource-group <resource-group>]
```

### Azure Marketplace Operations

```bash
# List marketplace products available to a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp marketplace product list --subscription <subscription> \
                               [--language <language-code>] \
                               [--search <terms>] \
                               [--filter <odata-filter>] \
                               [--orderby <odata-orderby>] \
                               [--select <odata-select>] \
                               [--expand <odata-expand>] \
                               [--cursor <pagination-cursor>]

# Returns one page and nextCursor when more results can be requested.
# Pass nextCursor unchanged as --cursor with the same subscription, tenant, language, search, filter, orderby, select, and expand.

# Get details about an Azure Marketplace product
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp marketplace product get --subscription <subscription> \
                              --product-id <product-id> \
                              [--include-stop-sold-plans <true/false>] \
                              [--language <language-code>] \
                              [--lookup-offer-in-tenant-level <true/false>] \
                              [--plan-id <plan-id>] \
                              [--sku-id <sku-id>] \
                              [--include-service-instruction-templates <true/false>]
```

### Azure MCP Best Practices

```bash
# Get best practices for secure, production-grade Azure usage
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp get azure bestpractices get --resource <resource> --action <action>

# Resource options:
#   general        - General Azure best practices
#   azurefunctions - Azure Functions specific best practices
#   static-web-app - Azure Static Web Apps specific best practices
#   coding-agent   - Coding Agent configuration best practices
#
# Action options:
#   all             - Best practices for both code generation and deployment (only for static-web-app and coding-agent)
#   code-generation - Best practices for code generation (for general and azurefunctions)
#   deployment      - Best practices for deployment (for general and azurefunctions)

# Get best practices for building AI applications, workflows and agents in Azure
# Call this before generating code for any AI application, working with Microsoft Agent Framework,
# or implementing AI solutions in Azure.
azmcp get azure bestpractices ai_app

# AI App Development:
#   ai_app - Comprehensive guidance for AI applications including:
#     • Microsoft Agent Framework usage and patterns
#     • Best practices for AI app/agent development in Azure
```

### Azure MCP Tools

The `azmcp tools list` command provides flexible ways to explore and discover available tools in the Azure MCP server. It supports multiple modes and filtering options that can be combined for precise control over the output format and content.

**Available Options:**
- `--namespace-mode`: List only top-level service namespaces instead of individual tools
- `--name-only`: Return only tool/namespace names without descriptions, options, or metadata
- `--namespace <namespace>`: Filter results to specific namespace(s). Can be used multiple times to include multiple namespaces

**Option Combinations:**
- Use `--name-only` alone to get a simple list of all tool names
- Use `--namespace-mode` alone to see available service namespaces with full details
- Combine `--namespace-mode` and `--name-only` to get just the namespace names
- Use `--namespace` with any other option to filter results to specific services
- All options can be combined for maximum flexibility

```bash
# List all available tools in the Azure MCP server
azmcp tools list

# List only the available top-level service namespaces
azmcp tools list --namespace-mode

# List only tool names without descriptions or metadata
azmcp tools list --name-only

# Filter tools by specific namespace(s)
azmcp tools list --namespace storage
azmcp tools list --namespace storage --namespace keyvault

# Combine options: get namespace names only for specific namespaces
azmcp tools list --namespace-mode --name-only
azmcp tools list --namespace-mode --name-only --namespace storage

# Combine options: get tool names only for specific namespace(s)
azmcp tools list --name-only --namespace storage
azmcp tools list --name-only --namespace storage --namespace keyvault
```

### Azure Monitor Operations

#### Activity Logs

```bash
# List the activity logs of an Azure Resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor activitylog list --subscription <subscription> \
                               --resource-group <resource-group> \
                               --resource-type <resource-type> \
                               --resource-name <resource-name> \
                               --hours: <hours> \
                               --event-level: <event-level> \
                               --top: <top>
```

#### Log Analytics

```bash
# List tables in a Log Analytics workspace
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor table list --subscription <subscription> \
                         --workspace <workspace> \
                         --resource-group <resource-group>

# List Log Analytics workspaces in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor workspace list --subscription <subscription> \
                            [--resource-group <resource-group>]

# Query logs from Azure Monitor using KQL.
# KQL queries are validated for safety: max 10,000 characters; tautology patterns
# (e.g., 'or 1==1', 'or true') and management commands (.drop, .alter, .create,
# .delete, .set, .append, .set-or-append, .set-or-replace, .ingest, .purge, .execute)
# are rejected.
# --table is required only when --query is a predefined query name ('recent' or 'errors').
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor resource log query --subscription <subscription> \
                                 --resource-id <resource-id> \
                                 --query <kql-query> \
                                 [--table <table>] \
                                 [--hours <hours>] \
                                 [--limit <limit>]

# Query logs from a Log Analytics workspace using KQL.
# KQL queries are validated for safety: max 10,000 characters; tautology patterns
# (e.g., 'or 1==1', 'or true') and management commands (.drop, .alter, .create,
# .delete, .set, .append, .set-or-append, .set-or-replace, .ingest, .purge, .execute)
# are rejected.
# --table is required only when --query is a predefined query name ('recent' or 'errors').
# --resource-group optionally narrows the workspace lookup.
# If more than one workspace has the same name, specify --resource-group or pass the workspace ID (GUID) in --workspace.
# Queries that use classic Application Insights table names (e.g., traces, exceptions) fail with an error that names
# the equivalent App* table (e.g., traces -> AppTraces) and lists the Application Insights resources linked to the workspace.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor workspace log query --subscription <subscription> \
                                  --workspace <workspace> \
                                  --query <kql-query> \
                                  [--resource-group <resource-group>] \
                                  [--table <table>] \
                                  [--hours <hours>] \
                                  [--limit <limit>]

# Examples:
# Query logs from a specific table
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor workspace log query --subscription <subscription> \
                                  --workspace <workspace> \
                                  --table "AppEvents_CL" \
                                  --query "| order by TimeGenerated desc"

# Search a Basic or Auxiliary table in a Log Analytics workspace.
# Operation plane: data. ARM workspace and table lookups are setup only.
# Use workspace log query for Analytics tables.
# --query must begin with '|' and omit the primary table name.
# The server binds --table and caps output at --limit (default 20, maximum 100).
# --timespan is a positive ISO 8601 duration (such as "P1D") or a closed
# RFC 3339 start/end interval, up to 30 days. Basic queries cover only the last 30 days.
# Results preserve column types and flag service-reported partial results.
# Scan cost depends on ingested volume across --timespan, not --limit.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor workspace log search --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --workspace <workspace> \
                                   --table <table> \
                                   --query <search-pipeline> \
                                   --timespan <timespan> \
                                   [--limit <limit>] \
                                   [--tenant <tenant>]

# Search the last day of a Basic or Auxiliary table for error records
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor workspace log search --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --workspace <workspace> \
                                   --table "ContainerLogV2" \
                                   --query "| where LogLevel == 'error' | project TimeGenerated, LogMessage" \
                                   --timespan "P1D" \
                                   --limit 50
```

#### Ingestion

```bash
# Upload custom log data through the Logs Ingestion API using a data collection rule.
# --data-collection-rule is the rule's immutable ID (dcr-...), --stream is the declared stream
# (for example Custom-MyTable_CL) and --log-data is a JSON array of objects, up to 1 MB.
# --ingestion-endpoint must be an Azure Monitor data collection endpoint (*.ingest.monitor.azure.com).
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor ingestion upload --ingestion-endpoint <ingestion-endpoint> \
                               --data-collection-rule <data-collection-rule-id> \
                               --stream <stream> \
                               --log-data <log-data-json> \
                               [--tenant <tenant>]

# Validate log data before ingestion. Checks payload shape and, using the stream declared in the
# data collection rule (looked up by --data-collection-rule NAME), column types. --stream is optional
# when the rule declares exactly one stream. Returns errors and warnings as JSON.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor ingestion validate --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --data-collection-rule <data-collection-rule-name> \
                                 --log-data <log-data-json> \
                                 [--stream <stream>] \
                                 [--tenant <tenant>]
```

#### Health Models

```bash
# List health models in a subscription (optionally scoped to a resource group)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor healthmodels list --subscription <subscription> \
                                [--resource-group <resource-group>]

# Get (show) a single health model by name
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor healthmodels get --subscription <subscription> \
                               --resource-group <resource-group> \
                               --health-model <health-model-name>

# Inspect the entities of a health model: state, signals, what drives a state, dependencies, history, annotations
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor healthmodels inspect --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --health-model <health-model-name> \
                                   [--entity <entity>] \
                                   [--where-health <Healthy|Degraded|Unhealthy|Unknown|NotHealthy>] \
                                   [--walk <Causes|Dependencies|Dependents>] \
                                   [--include <Signals|History|SignalHistory|Annotations>] \
                                   [--start-at <start-at>] \
                                   [--end-at <end-at>] \
                                   [--timestamp <timestamp>] \
                                   [--top <top>] \
                                   [--cursor <cursor>]
```

#### Metrics

```bash
# List available metric definitions for a resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics definitions --subscription <subscription> \
                                  --resource <resource> \
                                  [--resource-group <resource-group>] \
                                  [--resource-type <resource-type>] \
                                  [--metric-namespace <metric-namespace>] \
                                  [--search-string <search-string>] \
                                  [--limit <limit>]

# Query Azure Monitor metrics for a resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics query --subscription <subscription> \
                            --resource <resource> \
                            --metric-namespace <metric-namespace> \
                            --metric-names <metric-names> \
                            [--resource-group <resource-group>] \
                            [--resource-type <resource-type>] \
                            [--start-time <start-time>] \
                            [--end-time <end-time>] \
                            [--interval <interval>] \
                            [--aggregation <aggregation>] \
                            [--filter <filter>] \
                            [--max-buckets <max-buckets>]

# Examples:
# List all available metrics for a storage account
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics definitions --subscription <subscription> \
                                  --resource <resource> \
                                  --resource-type "Microsoft.Storage/storageAccounts"

# Find metrics related to transactions
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics definitions --subscription <subscription> \
                                  --resource <resource> \
                                  --search-string "transaction"

# Query CPU and memory metrics for a virtual machine
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics query --subscription <subscription> \
                            --resource <resource> \
                            --resource-group <resource-group> \
                            --metric-namespace "microsoft.compute/virtualmachines" \
                            --resource-type "Microsoft.Compute/virtualMachines" \
                            --metric-names "Percentage CPU,Available Memory Bytes" \
                            --start-time "2024-01-01T00:00:00Z" \
                            --end-time "2024-01-01T23:59:59Z" \
                            --interval "PT1H" \
                            --aggregation "Average"

# Query Azure Monitor metrics for multiple resources in a single batch request
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics batchquery --subscription <subscription> \
                                 --resources <resources> \
                                 --metric-namespace <metric-namespace> \
                                 --metric-names <metric-names> \
                                 [--resource-group <resource-group>] \
                                 [--resource-type <resource-type>] \
                                 [--start-time <start-time>] \
                                 [--end-time <end-time>] \
                                 [--interval <interval>] \
                                 [--aggregation <aggregation>] \
                                 [--filter <filter>] \
                                 [--order-by <order-by>] \
                                 [--top <top>] \
                                 [--max-buckets <max-buckets>]

# Query CPU metrics across multiple storage accounts at once
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor metrics batchquery --subscription <subscription> \
                                 --resources "storageaccount1,storageaccount2,storageaccount3" \
                                 --resource-group <resource-group> \
                                 --resource-type "Microsoft.Storage/storageAccounts" \
                                 --metric-namespace "Microsoft.Storage/storageAccounts" \
                                 --metric-names "Transactions" \
                                 --start-time "2024-01-01T00:00:00Z" \
                                 --end-time "2024-01-01T23:59:59Z" \
                                 --interval "PT1H" \
                                 --aggregation "Total"
```

#### Web Tests (Availability Tests)

```bash
# Create or update a web test in Azure Monitor
# When creating a new web test, --appinsights-component, --location, --webtest-locations, and --request-url are required.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor webtests createorupdate --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --webtest-resource <webtest-resource-name> \
                                      [--appinsights-component <component-resource-id>] \
                                      [--location <location>] \
                                      [--webtest-locations <locations>] \
                                      [--request-url <url>] \
                                      [--webtest <display-name>] \
                                      [--description <description>] \
                                      [--enabled <true|false>] \
                                      [--expected-status-code <code>] \
                                      [--follow-redirects <true|false>] \
                                      [--frequency <seconds>] \
                                      [--headers <key=value,key2=value2>] \
                                      [--http-verb <get|post|..>] \
                                      [--ignore-status-code <true|false>] \
                                      [--parse-requests <true|false>] \
                                      [--request-body <body>] \
                                      [--retry-enabled <true|false>] \
                                      [--ssl-check <true|false>] \
                                      [--ssl-lifetime-check <days>] \
                                      [--timeout <seconds>]

# Get details for a specific web test, or list web tests when --webtest-resource is omitted
# When --webtest-resource is provided, --resource-group is required.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor webtests get --subscription <subscription> \
                          [--resource-group <resource-group>] \
                          [--webtest-resource <webtest-resource-name>]

```

#### Traces

> [!NOTE]
> Azure Monitor Trace Store is in **private preview**. These commands only work against an Azure
> Monitor Workspace that has been onboarded to Trace Store — `monitor traces account list` lists
> only onboarded workspaces, and the other commands fail if the workspace publishes no trace query
> endpoint. Reach out to the Azure Monitor team for the onboarding guide.
> These commands support Azure public cloud only; Azure China and Azure US Government are not supported.

Account list returns `accounts` and `areResultsTruncated`. If the workspace discovery query is
truncated, the trace-enabled accounts may be incomplete; narrow the scope with `--resource-group`.
The field, query, and cancel commands require
`--resource-group` and `--workspace` (the Azure Monitor Workspace resource name). Names are scoped
to a resource group; these commands look up that workspace directly rather than searching the
subscription or accepting a Log Analytics customer-ID GUID or full ARM resource ID.
Like `monitor workspace list`, account listing uses an optional `--resource-group` filter.
All commands use the shared `--subscription` ID/name resolver, including its default CLI-profile
and environment fallback behavior.

`query run` requires `--query` and submits a new query. `query resume` requires `--operation-id`
and only polls the existing operation. Both require `--resource-group` and `--workspace`.
Run's `--max-results` and resume's `--page-size` default to 100 and are clamped to 1–1000.
Resuming does not change the query or its submitted time range and row limit.
Queries collect subsequent result pages for up to 180 seconds and return the results collected so far.
If the status is `Running`, use `query resume` with the returned operation ID.
Requested row limits are approximate; responses preserve truncation and partial-result indicators.
For critical-path analysis, `--max-results` defaults to 10 and is clamped to 1-1000 requested rows.
For top-attributes analysis, it defaults to 10000 and is clamped to 1-10000 sampled traces.
Consolidated mode exposes resume as `resume_azure_monitor_trace_query` because each call advances the results.

```bash
# List distributed-trace accounts (Azure Monitor Workspaces with Trace Store enabled) in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces account list --subscription <subscription> \
                                  [--resource-group <resource-group>]

# Analyze the critical paths of explicit Trace Store trace IDs
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query analyze-critical-path --subscription <subscription> \
                                                 --resource-group <resource-group> \
                                                 --workspace <workspace> \
                                                 --trace-ids <trace-id> [<trace-id> ...] \
                                                 --start-time <iso-8601> \
                                                 --end-time <iso-8601> \
                                                 [--aggregate-by <field> [<field> ...]] \
                                                 [--percentiles <n> [<n> ...]] \
                                                 [--exclude-subtree-prefixes <prefix> [<prefix> ...]] \
                                                 [--deprioritize-subtree-prefixes <prefix> [<prefix> ...]] \
                                                 [--resolve-trace-links <true|false>] \
                                                 [--include-samples <true|false>] \
                                                 [--include-rollups <true|false>] \
                                                 [--max-results <n>]

# List the trace and span schema field names for a distributed-trace account
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces field list --subscription <subscription> \
                                --resource-group <resource-group> \
                                --workspace <workspace>

# Compare trace attributes between two populations
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query compare-attributes --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --workspace <workspace> \
                                              --query <current-kql> \
                                              --start-time <iso-8601> \
                                              --end-time <iso-8601> \
                                              [--compare-query <comparison-kql>] \
                                              [--compare-start-time <iso-8601>] \
                                              [--compare-end-time <iso-8601>] \
                                              [--max-results <n>]

# Compare critical paths between two trace populations
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query compare-critical-path --subscription <subscription> \
                                                 --resource-group <resource-group> \
                                                 --workspace <workspace> \
                                                 --start-time <iso-8601> \
                                                 --end-time <iso-8601> \
                                                 --trace-ids <trace-id> [<trace-id> ...] \
                                                 --compare-trace-ids <trace-id> [<trace-id> ...] \
                                                 [--compare-start-time <iso-8601>] \
                                                 [--compare-end-time <iso-8601>] \
                                                 [--aggregate-by <field> [<field> ...]] \
                                                 [--percentiles <n> [<n> ...]] \
                                                 [--exclude-subtree-prefixes <prefix> [<prefix> ...]] \
                                                 [--deprioritize-subtree-prefixes <prefix> [<prefix> ...]] \
                                                 [--resolve-trace-links <true|false>] \
                                                 [--include-samples <true|false>] \
                                                 [--include-rollups <true|false>] \
                                                 [--max-results <n>]

# Compare trace statistics between two populations
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query compare-statistics --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --workspace <workspace> \
                                              --query <current-kql> \
                                              --start-time <iso-8601> \
                                              --end-time <iso-8601> \
                                              [--compare-query <comparison-kql>] \
                                              [--compare-start-time <iso-8601>] \
                                              [--compare-end-time <iso-8601>] \
                                              [--max-results <n>]

# Resume polling an existing query without submitting a new one
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query resume --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --workspace <workspace> \
                                  --operation-id <operation-id> \
                                  [--page-size <n>] \
                                  [--include-spans <true|false>]

# Run a KQL query; polls up to 180s, then returns `status: "Running"` and an operationId
# Use `monitor traces query resume` with that operationId to continue polling
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query run --subscription <subscription> \
                               --resource-group <resource-group> \
                               --workspace <workspace> \
                               --query <kql-query> \
                               [--start-time <iso-8601>] \
                               [--end-time <iso-8601>] \
                               [--max-results <n>] \
                               [--include-spans <true|false>]

# Cancel an in-flight distributed-trace query operation
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query cancel --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --workspace <workspace> \
                                  --operation-id <operation-id>

# Find the top attributes distinguishing anomalous Trace Store traces from the overall pool
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp monitor traces query analyze-top-attributes --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --workspace <workspace> \
                                                  --overall-start-time <iso-8601> \
                                                  --overall-end-time <iso-8601> \
                                                  --selection-start-time <iso-8601> \
                                                  --selection-end-time <iso-8601> \
                                                  --selection-field <field> \
                                                  --selection-op <operator> \
                                                  --selection-value <literal> \
                                                  [--overall-query <kql-query>] \
                                                  [--top-n <n>] \
                                                  [--max-results <n>]

```

### Azure Monitor Instrumentation Operations

```bash

# Get a specific learning resource by path or list all available Azure Monitor onboarding learning resources
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp monitor instrumentation get-learning-resource [--path <resource-path>]

# Start deterministic instrumentation orchestration for a local workspace
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp monitor instrumentation orchestrator-start --workspace-path <absolute-workspace-path>

# Continue orchestration after completing the previous action
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp monitor instrumentation orchestrator-next --session-id <session-id> \
                                                --completion-note <what-was-completed>

# Send brownfield analysis findings JSON to continue migration flow
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp monitor instrumentation send-brownfield-analysis --session-id <session-id> \
                                                       --findings-json <json>

# Submit enhancement selection when orchestrator-start returns enhancement_available
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp monitor instrumentation send-enhancement-select --session-id <session-id> \
                                                      --enhancement-keys <comma-separated-keys>
```

**Notes:**
- `orchestrator-start` and `orchestrator-next` mirror the orchestration flow used by Azure Monitor onboarding.
- `send-brownfield-analysis` expects a JSON payload matching the `analysisTemplate` returned by `orchestrator-start` when status is `analysis_needed`.
- `send-enhancement-select` expects one or more enhancement keys from `enhancementOptions` returned by `orchestrator-start` when status is `enhancement_available`.

### Azure Managed Lustre Operations

```bash
# List Azure Managed Lustre file systems in a subscription or resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs list --subscription <subscription> \
                            [--resource-group <resource-group>]

# Create an Azure Managed Lustre filesystem
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs create --subscription <subscription> \
                              --sku <sku> \
                              --size <filesystem-size-in-tib> \
                              --subnet-id <subnet-id> \
                              --zone <zone> \
                              --maintenance-day <maintenance-day> \
                              --maintenance-time <maintenance-time> \
                              [--hsm-container <hsm-container>] \
                              [--hsm-log-container <hsm-log-container>] \
                              [--import-prefix <import-prefix>] \
                              [--root-squash-mode <root-squash-mode>] \
                              [--no-squash-nid-list <no-squash-nid-list>] \
                              [--squash-uid <squash-uid>] \
                              [--squash-gid <squash-gid>] \
                              [--custom-encryption] \
                              [--key-url <key-url>] \
                              [--source-vault <source-vault>] \
                              [--user-assigned-identity-id <user-assigned-identity-id>]

# Update an existing Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs update --subscription <subscription> \
                              --resource-group <resource-group> \
                              --name <filesystem-name> \
                              [--maintenance-day <maintenance-day>] \
                              [--maintenance-time <HH:mm>] \
                              [--root-squash-mode <mode>] \
                              [--no-squash-nid-list <nid1,nid2,...>] \
                              [--squash-uid <uid>] \
                              [--squash-gid <gid>]

# Returns the required number of IP addresses for a specific Azure Managed Lustre SKU and filesystem size
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs subnetsize ask --subscription <subscription> \
                                      --sku <azure-managed-lustre-sku> \
                                      --size <filesystem-size-in-tib>

# Checks if a subnet has enough available IP addresses for the specified Azure Managed Lustre SKU and filesystem size
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs subnetsize validate --subscription <subscription> \
                                           --subnet-id <subnet-resource-id> \
                                           --sku <azure-managed-lustre-sku> \
                                           --size <filesystem-size-in-tib> \
                                           --location <filesystem-location>

# Lists the available Azure Managed Lustre SKUs in a specific location
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs sku get --subscription <subscription> \
                                            --location <location>

# Create an expansion job to increase the storage capacity of an Azure Managed Lustre filesystem
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs expansion create --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --filesystem-name <filesystem-name> \
                                        --new-size <new-size-tib> \
                                        [--expansion-job-name <expansion-job-name>]

# Get expansion job details for an Azure Managed Lustre filesystem. Returns a specific job if expansion-job-name is provided, otherwise lists all expansion jobs.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs expansion get --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --filesystem-name <filesystem-name> \
                                     [--expansion-job-name <expansion-job-name>]

# Delete an expansion job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs expansion delete --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --filesystem-name <filesystem-name> \
                                        --expansion-job-name <expansion-job-name>

# Create an autoexport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoexport create --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --filesystem-name <filesystem-name> \
                                             [--job-name <job-name>] \
                                             [--autoexport-prefix <prefix>] \
                                             [--admin-status <Enable|Disable>]

# Cancel an autoexport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoexport cancel --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --filesystem-name <filesystem-name> \
                                             --job-name <job-name>

# Get details of autoexport jobs for an Azure Managed Lustre filesystem
# Returns a specific job if job-name is provided, or lists all jobs if omitted
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoexport get --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --filesystem-name <filesystem-name> \
                                          [--job-name <job-name>]

# Delete an autoexport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoexport delete --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --filesystem-name <filesystem-name> \
                                             --job-name <job-name>

# Get details of autoimport jobs for an Azure Managed Lustre filesystem
# Returns a specific job if job-name is provided, or lists all jobs if omitted
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoimport get --subscription <subscription> \
                                           --resource-group <resource-group> \
                                           --filesystem-name <filesystem-name> \
                                           [--job-name <job-name>]

# Create an autoimport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoimport create --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --filesystem-name <filesystem-name> \
                                             [--job-name <job-name>] \
                                             [--conflict-resolution-mode <Fail|Skip|OverwriteIfDirty|OverwriteAlways>] \
                                             [--autoimport-prefixes <prefix1> --autoimport-prefixes <prefix2> ...] \
                                             [--admin-status <Enable|Disable>] \
                                             [--enable-deletions <true|false>] \
                                             [--maximum-errors <number>]

# Cancel an autoimport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoimport cancel --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --filesystem-name <filesystem-name> \
                                              --job-name <job-name>

# Delete an autoimport job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob autoimport delete --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --filesystem-name <filesystem-name> \
                                              --job-name <job-name>

# Create a one-time import job for an Azure Managed Lustre filesystem
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob import create --subscription <subscription> \
                                         --resource-group <resource-group> \
                                         --filesystem-name <filesystem-name> \
                                         [--job-name <job-name>] \
                                         [--conflict-resolution-mode <Fail|Skip|OverwriteIfDirty|OverwriteAlways>] \
                                         [--import-prefixes <prefix1> --import-prefixes <prefix2> ...] \
                                         [--maximum-errors <number>]

# Get details of one-time import jobs for an Azure Managed Lustre filesystem
# Returns a specific job if job-name is provided, or lists all jobs if omitted
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob import get --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --filesystem-name <filesystem-name> \
                                      [--job-name <job-name>]

# Cancel a running one-time import job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob import cancel --subscription <subscription> \
                                         --resource-group <resource-group> \
                                         --filesystem-name <filesystem-name> \
                                         --job-name <job-name>

# Delete a one-time import job for an Azure Managed Lustre filesystem
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp managedlustre fs blob import delete --subscription <subscription> \
                                         --resource-group <resource-group> \
                                         --filesystem-name <filesystem-name> \
                                         --job-name <job-name>
```

### Azure Migrate Operations

#### Platform Landing Zone Modification Guidance

```bash
# Fetch official Azure Landing Zone modification guidance for a specific scenario
# ✅ Destructive | ✅ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azuremigrate platformlandingzone getguidance --scenario <scenario> \
                                                   [--policy-name <policy-name>] \
                                                   [--list-policies <true|false>]
```

**Available Scenarios:**

| Scenario | Description |
|----------|-------------|
| `resource-names` | Update resource naming prefixes and suffixes |
| `management-groups` | Customize management group names and IDs |
| `ddos` | Enable or disable DDoS protection plan |
| `bastion` | Turn off Bastion host |
| `dns` | Turn off Private DNS zones and resolvers |
| `gateways` | Turn off Virtual Network Gateways (VPN/ExpressRoute) |
| `regions` | Add or remove secondary regions |
| `ip-addresses` | Adjust CIDR ranges and IP address space |
| `policy-enforcement` | Change policy enforcement mode to DoNotEnforce |
| `policy-assignment` | Remove or disable a policy assignment |
| `ama` | Turn off Azure Monitoring Agent |
| `amba` | Deploy Azure Monitoring Baseline Alerts |
| `defender` | Turn off Defender Plans |
| `zero-trust` | Implement Zero Trust Networking |
| `slz` | Implement Sovereign Landing Zone controls |

**Policy-related Options:**
- `--policy-name`: Search for a specific policy by partial or full name
- `--list-policies`: Set to `true` to list ALL policies organized by archetype

**Examples:**
```bash
# Get guidance for enabling DDoS protection
# ✅ Destructive | ✅ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azuremigrate platformlandingzone getguidance --scenario ddos

# Search for policies related to DDoS
# ✅ Destructive | ✅ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azuremigrate platformlandingzone getguidance --scenario policy-enforcement \
                                                   --policy-name ddos

# List all available policies by archetype
# ✅ Destructive | ✅ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azuremigrate platformlandingzone getguidance --scenario policy-assignment \
                                                   --list-policies true
```

#### Platform Landing Zone Management

```bash
# Generate, download, and manage Azure Platform Landing Zones
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                               --resource-group <resource-group> \
                                               --migrate-project-name <migrate-project-name> \
                                               --action <action> \
                                               [action-specific-parameters]
```

**Actions:**

1. **Check Existing** (`--action check`)
   ```bash
   # Check if a platform landing zone already exists
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action check
   ```

2. **Update Parameters** (`--action update`)
   ```bash
   # Cache all parameters for generation of the platform landing zone
   # Defaults are applied automatically if not specified
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action update \
                                                  [--region-type <single|multi>] \
                                                  [--firewall-type <azurefirewall|nva>] \
                                                  [--network-architecture <hubspoke|vwan>] \
                                                  [--version-control-system <local|github|azuredevops>] \
                                                  [--regions <comma-separated-regions>] \
                                                  [--environment-name <environment-name>] \
                                                  [--organization-name <organization-name>] \
                                                  [--identity-subscription-id <subscription-id>] \
                                                  [--management-subscription-id <subscription-id>] \
                                                  [--connectivity-subscription-id <subscription-id>]
   ```

3. **Generate Landing Zone** (`--action generate`)
   ```bash
   # Generate the platform landing zone
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action generate
   ```

4. **Download Landing Zone** (`--action download`)
   ```bash
   # Download generated landing zone files to local workspace
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action download
   ```

5. **View Status** (`--action status`)
   ```bash
   # View cached parameters
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action status
   ```

6. **Create Azure Migrate Project** (`--action createmigrateproject`)
   ```bash
   # Create a new Azure Migrate project if one doesn't exist (requires location parameter)
   azmcp azuremigrate platformlandingzone request --subscription <subscription> \
                                                  --resource-group <resource-group> \
                                                  --migrate-project-name <migrate-project-name> \
                                                  --action createmigrateproject \
                                                  --location <azure-region>
   ```

### Azure Native ISV Operations

```bash
# List monitored resources in Datadog
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp datadog monitoredresources list --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --datadog-resource <datadog-resource>
```

### Azure Quick Review CLI Operations

These local-only commands are available when Azure Quick Review CLI (`azqr`) version 3.0.0 or later is installed and available on `PATH`.

`--resource-group` must be a valid Azure resource group name: 1-90 characters consisting of letters, digits, underscores (`_`), hyphens (`-`), periods (`.`), and parentheses (`(`, `)`), not ending with a period. Invalid values are rejected before the scan starts. Each scan writes its XLSX and JSON reports to a uniquely named file in the system temp directory, named with the resolved subscription ID.

```bash
# Scan a subscription for recommendations
azmcp extension azqr --subscription <subscription>

# Scan a subscription and scope to a specific resource group
azmcp extension azqr --subscription <subscription> \
                     --resource-group <resource-group-name>
```

### Azure Quota Operations

```bash
# Get the available regions for the resources types
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp quota region availability list --subscription <subscription> \
                                     --resource-types <resource-types> \
                                     [--cognitive-service-model-name <cognitive-service-model-name>] \
                                     [--cognitive-service-model-version <cognitive-service-model-version>] \
                                     [--cognitive-service-deployment-sku-name <cognitive-service-deployment-sku-name>]

# Check the usage for Azure resources type
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp quota usage check --subscription <subscription> \
                        --region <region> \
                        --resource-types <resource-types>
```

### Azure Policy Operations
```bash
# List Azure Policy Assignments
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp policy assignment list --subscription <subscription> \
                             [--scope <scope>] \
                             [--tenant <tenant>]
```

### Azure Pricing Operations

```bash
# Get Azure retail pricing information
# Requires at least one filter: --sku, --service, --region, --service-family, --price-type, or --filter
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp pricing get [--sku <sku>] \
                  [--service <service>] \
                  [--region <region>] \
                  [--service-family <service-family>] \
                  [--price-type <price-type>] \
                  [--currency <currency>] \
                  [--include-savings-plan] \
                  [--filter <odata-filter>]
```

| Option | Required | Default | Description |
|--------|----------|---------|-------------|
| `--sku` | No* | - | ARM SKU name (e.g., Standard_D4s_v5) |
| `--service` | No* | - | Azure service name (e.g., Virtual Machines, Storage) |
| `--region` | No* | - | Azure region (e.g., eastus, westeurope) |
| `--service-family` | No* | - | Service family (e.g., Compute, Storage, Databases) |
| `--price-type` | No* | - | Price type (Consumption, Reservation, DevTestConsumption) |
| `--currency` | No | USD | Currency code (e.g., USD, EUR) |
| `--include-savings-plan` | No | false | Include savings plan pricing (uses preview API) |
| `--filter` | No* | - | Raw OData filter for advanced queries |

\* At least one filter option is required.

### Azure RBAC Operations

```bash
# List Azure RBAC role assignments at a scope and any scope nested beneath it
# Assignments inherited from a parent scope are not included.
# --subscription must not be specified when --scope is a management group.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp role assignment list --scope <scope> \
                           [--subscription <subscription>]
```

### Azure Redis Operations

```bash
# Creates a new Azure Managed Redis resource (asynchronous; poll provisioningState until 'Succeeded')
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp redis create --subscription <subscription> \
                   --resource-group <resource-group> \
                   --resource <resource> \
                   --location <location> \
                   [--sku <sku>] \
                   [--access-keys-authentication <true|false>] \
                   [--public-network-access <true|false>] \
                   [--modules <modules>]
```

```bash
# Lists all Redis resources
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp redis list --subscription <subscription>
```

### Azure Resilience Management Operations

#### Goals: GA API contract

Goals use API version `2026-10-01` through `Azure.ResourceManager.ResilienceManagement`
`1.0.0`, requiring `Azure.Core` `1.63.0` and `System.ClientModel` `1.16.0`.
The released SDK is available from the repository's configured `azure-sdk-for-net`
feed; no local package or additional feed is required.

Assignment names must match `^[a-zA-Z0-9-]{3,24}$`: 3-24 ASCII letters, digits, or
hyphens. The six mutation commands reject invalid names before calling Azure.

All Goals commands are service-group-scoped: use `--service-group`, the assignment
selector, and optional `--tenant`, not `--subscription`. Assignment GET uses
`--name`; the six mutation commands use `--goal-assignment`. Tool names join
command groups with underscores and retain verb hyphens, for example
`resiliency_goal_assignment_recommend-capacity`.

- Assignment GET returns ID/name summaries without `--name`. Detailed GET and
  create/update results expose `properties.requireZonalResiliency`,
  `properties.serviceLevelResources[].serviceLevelIndicatorResourceId`, and
  provisioning state. No goal template is required or selectable.
- Resource GET returns ID/name summaries without `--name`. Detailed results expose
  `properties.resourceArmId` and `properties.zonalResiliency` (participation,
  attestation, exclusion reason, and user confirmations). Do not use legacy flat
  HA/DR fields as the GA contract; retained compatibility fields may be null.
- All six SDK mutation methods return untyped `ArmOperation`. Create, update, and
  delete wait for completion with a ten-minute bound and caller cancellation.
  Create/update then GET the hydrated assignment. Delete returns `deleted: true`
  when removed or `false` when already absent; underlying Azure resources and the
  service group are not deleted.
- Create cannot replace an existing assignment; omitted service-level targets become an empty
  list. GA PATCH cannot change `requireZonalResiliency`. Update requires exactly
  one of a non-empty `--service-level-resource-ids` array or
  `--clear-service-level-resources true`. It GETs the assignment and preserves its
  zonal requirement through the SDK's real `UpdateAsync`. Clear removes only SLI
  associations, not the SLI resources.
- Service-level IDs must identify existing `Microsoft.Monitor/slis` resources in
  the **same service group**, with caller read access. Service-source validation
  permits at most one SLI per category; do not invent IDs or fixtures. Resource ID
  lists must contain unique, complete ARM IDs and are ordinary arrays, not JSON
  strings.
- Recommend-capacity, refresh-resources, and update-resources return an `operation`
  containing `serviceGroup`, `goalAssignment`, the service `operationId`, `status`
  (`Accepted` or already-completed `Succeeded`), and `hasCompleted`. Acceptance
  does not prove completion. A synchronously completed operation may have no ID.
  Re-read assignment/member state when appropriate; there is no Goals operation
  status tool. On timeout, completion is unknown; inspect state before retrying.

```bash
# Get a resilience goal assignment, or list all goal assignments in a service group (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment get --service-group <service-group> \
                                     [--name <name>] [--tenant <tenant>]

# Create a goal assignment; the service requires zonal resiliency
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment create --service-group <service-group> \
                                        --goal-assignment <goal-assignment> \
                                        --require-zonal-resiliency true \
                                        [--service-level-resource-ids <existing-sli-arm-id> ...] [--tenant <tenant>]

# Replace SLI associations on an existing assignment; preserve the zonal requirement
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment update --service-group <service-group> \
                                        --goal-assignment <goal-assignment> \
                                        --service-level-resource-ids <existing-sli-arm-id> ... [--tenant <tenant>]

# Alternatively clear associations, not SLI resources; never combine the two update options
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment update --service-group <service-group> \
                                        --goal-assignment <goal-assignment> \
                                        --clear-service-level-resources true [--tenant <tenant>]

# Delete only the assignment and its tracked goal members, not underlying resources
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment delete --service-group <service-group> \
                                        --goal-assignment <goal-assignment> [--tenant <tenant>]

# Start a capacity assessment; omit IDs to discover non-resilient resources automatically
# Up to 50 unique underlying Azure resource ARM IDs; does not provision or resize resources
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment recommend-capacity --service-group <service-group> \
                                                    --goal-assignment <goal-assignment> \
                                                    [--resource-ids <arm-id> ...] [--tenant <tenant>]

# Rediscover tracked members after service-group membership changes
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment refresh-resources --service-group <service-group> \
                                                   --goal-assignment <goal-assignment> [--tenant <tenant>]

# Change zonal participation, attestation, or user confirmation using a GA JSON array
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal assignment update-resources --service-group <service-group> \
                                                  --goal-assignment <goal-assignment> \
                                                  --resources '<resources-json>' [--tenant <tenant>]

# Get a resource (member) of a goal assignment, or list all resources of the assignment (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency goal resource get --service-group <service-group> \
                                   --goal-assignment <goal-assignment> \
                                   [--name <name>] [--tenant <tenant>]
```

`update-resources` accepts a non-empty JSON array of at most 1 MB. Each entry
requires a unique underlying resource ARM ID and at least one zonal change:

```json
[
  {
    "properties": {
      "resourceArmId": "/subscriptions/{subscription}/resourceGroups/{resourceGroup}/providers/Microsoft.Compute/virtualMachines/{vm}",
      "zonalResiliency": {
        "goalParticipation": "Excluded",
        "attestationStatus": "NotAttested"
      }
    }
  }
]
```

Allowed case-sensitive values:

| Field inside `zonalResiliency` | Values |
|---|---|
| `goalParticipation` | `Included`, `Excluded` |
| `attestationStatus` | `NotAttested`, `ManuallyAttested` |
| `userConfirmation[].solutionDisplayName` | `ZonePinnedVmWithZrsDisk`, `VmInMultiZoneVmss` |
| `userConfirmation[].confirmationStatus` | `ApprovedByUser`, `ApprovalPending`, `ApprovalNotNeeded`, `RejectedByUser` |
| `userConfirmation[].reasonForRequestingConfirmation` (optional) | `ZonePinnedZrsDataDisksConditional`, `VmInMultiZoneScaleSetStatelessOnly` |

When supplied, `userConfirmation` must be non-empty; each entry requires a unique
solution name and confirmation status. Attest manually only after verifying actual
resilience. Unknown or duplicate fields, flat HA/DR payloads, and empty zonal
changes are rejected. See the [payload reference](https://github.com/microsoft/mcp/blob/main/.github/skills/resilience-management-operations/references/payloads.md#goal-resource-updates-ga)
for a user-confirmation example.

#### Usage plans, drills, and recovery

```bash

# Get a resilience usage plan, or list usage plans (omit --name; omit --resource-group to list across the subscription)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan get --subscription <subscription> \
                               [--resource-group <resource-group>] \
                               [--name <name>]

# Create a resilience usage plan in a resource group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan create --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --usage-plan <usage-plan> \
                                  --plan-type <plan-type> \
                                  [--tags '<json-object>']

# Delete a resilience usage plan from a resource group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan delete --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --usage-plan <usage-plan>

# Get a usage plan enrollment, or list all enrollments of a usage plan (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan enrollment get --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --usage-plan <usage-plan> \
                                          [--name <name>]

# Create or update an enrollment under a resilience usage plan, associating it with a service group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan enrollment create --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --usage-plan <usage-plan> \
                                             --enrollment <enrollment> \
                                             --service-group <service-group>

# Delete an enrollment from a resilience usage plan
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency usageplan enrollment delete --subscription <subscription> \
                                             --resource-group <resource-group> \
                                             --usage-plan <usage-plan> \
                                             --enrollment <enrollment>

# Get a resilience recoveryplan, or list all recovery plans in a service group (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan get --service-group <service-group> \
                                   [--name <name>]

# Create or update a Zonal resilience recoveryplan's identity, recovery group structure, and recovery group pre/post actions. Use recoveryplan resource update instead for recovery resource membership and protection settings. Ask the customer to select an identity type; do not assume SystemAssigned or another default. Identity types can switch on update, but an existing user-assigned identity cannot be replaced with a different user-assigned identity. The plan description must be 5 to 50 characters and is required on create; it is preserved when omitted on update. Additional groups and group actions are preserved when omitted and replaced when supplied.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan create --service-group <service-group> \
                                      --recoveryplan <recoveryplan> \
                                      --plan-type Zonal \
                                      [--plan-description <plan-description>] \
                                      --identity-type <SystemAssigned|UserAssigned|SystemAndUserAssigned|None> \
                                      [--user-assigned-identity <user-assigned-identity-resource-id>] \
                                      [--default-group-description <default-group-description>] \
                                      [--default-group-unique-id <guid>] \
                                      [--default-group-pre-actions '<json-array>'] \
                                      [--default-group-post-actions '<json-array>'] \
                                      [--additional-groups '<json-array>']

# Provide --user-assigned-identity when --identity-type is UserAssigned or SystemAndUserAssigned; the service supports one user-assigned identity per plan.
# --default-group-unique-id applies only when the plan is created; the default group's orderId is always 0.
# CustomRunbook actions accept an optional associatedIdentity object: {"type":"...","userAssignedIdentity":"<ARM ID>"}.
# Directly replacing one user-assigned identity with another is not currently supported.
# Additional group orderId values must be unique and sequential starting at 1. groupUniqueId is optional.
# Additional group objects may contain preActions and postActions arrays. Default group actions use the dedicated options above.
# Before adding an action, collect and explain each value to the customer:
# 1. type: ManualAction pauses for a person to complete a step; CustomRunbook runs an Azure Automation runbook.
# 2. name: a 3 to 24 character customer-facing action name containing only letters, numbers, or hyphens.
# 3. description: optional action instructions up to 100 characters; an empty value is allowed.
# 4. timeoutInMinutes: a positive whole number defining how long the action may run.
# 5. actionResourceId: required only for CustomRunbook; use the full Microsoft.Automation/automationAccounts/runbooks resource ID.
# 6. parameters: optional for CustomRunbook; use a JSON object whose values are strings.
# ManualAction example: [{"type":"ManualAction","name":"Confirm-dependencies","description":"Verify dependencies are ready","timeoutInMinutes":30}]
# CustomRunbook example: [{"type":"CustomRunbook","name":"Start-dependencies","description":"Start application dependencies","timeoutInMinutes":30,"actionResourceId":"/subscriptions/{subscription}/resourceGroups/{resourceGroup}/providers/Microsoft.Automation/automationAccounts/{account}/runbooks/{runbook}","parameters":{"environment":"production"}}]
# Omit an action option or property to preserve existing actions. Specify [] to clear that action list.

# Delete a resilience recoveryplan. Returns deleted=false when the plan does not exist.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan delete --service-group <service-group> \
                                      --recoveryplan <recoveryplan>

# Start failover for qualified recoveryplan resources. Provide source locations, selected full recovery-resource IDs, or both.
# Returns after the request is accepted with an operation ID and a recovery job ID when available.
# Use recoveryjob get to find and monitor the job. Validate qualification and readiness first when unknown.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan failover --service-group <service-group> \
                                        --recoveryplan <recoveryplan> \
                                        [--source-locations <source-location> [<source-location> ...]] \
                                        [--selected-resource-ids <recovery-resource-id> [<recovery-resource-id> ...]] \
                                        [--user-consent <Unspecified|Allowed>]

# Complete or finalize the current recoveryplan operation by validating resource permissions and updating plan state.
# Returns an operation ID for tracking. This does not commit a completed failover.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan finalize --service-group <service-group> \
                                        --recoveryplan <recoveryplan>

# Start reprotection after failover for all qualified resources, or limit it to selected full recovery-resource IDs.
# Returns after the request is accepted with an operation ID and a recovery job ID when available.
# Use recoveryjob get to find and monitor the job.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan reprotect --service-group <service-group> \
                                         --recoveryplan <recoveryplan> \
                                         [--selected-resource-ids <recovery-resource-id> [<recovery-resource-id> ...]]

# Validate which recoveryplan resources are qualified for failover from the specified source locations.
# Optionally limit validation to selected full recovery-resource IDs and provide execution consent.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan validateforfailover --service-group <service-group> \
                                                   --recoveryplan <recoveryplan> \
                                                   --source-locations <source-location> [<source-location> ...] \
                                                   [--selected-resource-ids <recovery-resource-id> [<recovery-resource-id> ...]] \
                                                   [--user-consent <Unspecified|Allowed>]

# Validate which recoveryplan resources are qualified for reprotect after failover.
# Optionally limit validation to selected full recovery-resource IDs; omit them to validate all qualified resources in the plan.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan validateforreprotect --service-group <service-group> \
                                                    --recoveryplan <recoveryplan> \
                                                    [--selected-resource-ids <recovery-resource-id> [<recovery-resource-id> ...]]

# Validate whether a recoveryplan is eligible to start a specified operation based on plan support, current state, readiness, and permissions.
# Supported operations are Failover, FailoverCommit, Reprotect, TestFailover, and TestFailoverCleanup.
# The operation must be explicitly selected; do not infer it from prior context, plan state, or resource metadata.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan validateforoperation --service-group <service-group> \
                                                    --recoveryplan <recoveryplan> \
                                                    --operation-name <Failover|FailoverCommit|Reprotect|TestFailover|TestFailoverCleanup>

# Configure recoveryplan resource inclusions, exclusions, removals, recovery groups, identities, and protection settings. At least one JSON array is required.
# First inclusion requires matching protection type and settings. CustomRunbook requires failover and reprotect runbook resource IDs.
# AzureSiteRecovery is supported for virtual machines and requires disk reprotect details. Existing configuration is preserved on sparse updates.
# ASR test-failover parameters are not required for inclusion or re-inclusion; when supplied, testFailoverParams.networkResourceId must identify a Microsoft.Network/virtualNetworks resource.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan resource update --service-group <service-group> \
                                                --recoveryplan <recoveryplan> \
                                                [--resources-to-update '<json-array>'] \
                                                [--resources-to-remove '<json-array>']

# Discover and assess whether a recoveryplan and its protected resources are ready for recovery operations. Waits for the readiness job to finish and returns its status, errors, failed tasks, and failed resources.
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan checkreadiness --service-group <service-group> \
                                              --recoveryplan <recoveryplan>

# Get a resource (member) of a recoveryplan, or list all resources of the plan (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryplan resource get --service-group <service-group> \
                                            --recoveryplan <recoveryplan> \
                                            [--name <name>]

# Get a recovery job, or list all recovery jobs of a recoveryplan (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryjob get --service-group <service-group> \
                                 --recoveryplan <recoveryplan> \
                                 [--name <name>]

# Retry an existing recoveryjob in the Failed state. Returns after acceptance; use recoveryjob get to monitor the job.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryjob retry --service-group <service-group> \
                                   --recoveryplan <recoveryplan> \
                                   --recoveryjob <recoveryjob>

# Resume an existing recoveryjob in the Paused state, optionally providing input for the paused action.
# Returns after acceptance; use recoveryjob get to monitor the job.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryjob resume --service-group <service-group> \
                                    --recoveryplan <recoveryplan> \
                                    --recoveryjob <recoveryjob> \
                                    [--description <description>]

# Get a resource (target) of a recoveryjob, or list all resources of the job (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency recoveryjob resource get --service-group <service-group> \
                                          --recoveryplan <recoveryplan> \
                                          --recoveryjob <recoveryjob> \
                                          [--name <name>]

# Create or update a resilience drill in a service group
# The service links the service group's recovery plan for the drill type automatically.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill create --service-group <service-group> \
                              --drill <drill> \
                              --subscription <subscription> \
                              --region <region> \
                              --drill-type <drill-type> \
                              --rbac-setup-mode <rbac-setup-mode> \
                              [--resource-group <resource-group>] \
                              [--goal-assignment-properties <json>] \
                              [--health-model-monitoring-properties <json>] \
                              [--sli-monitoring-properties <json>] \
                              [--identity <json>] \
                              [--chaos-resource-properties <json>] \
                              [--recovery-plan-properties <json>] \
                              [--monitoring-properties <json>]

# Get a resilience drill, or list all drills in a service group (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill get --service-group <service-group> \
                           [--name <name>]

# Start a new execution of a resilience drill in Failover or TestFailover mode
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill start --service-group <service-group> \
                             --drill <drill> \
                             --mode <Failover|TestFailover>

# End the running execution of a resilience drill and attest its outcome
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill end --service-group <service-group> \
                           --drill <drill> \
                           --attestation <Success|Failed> \
                           --attestation-notes <attestation-notes>

# Update mutable properties of a resilience drill
# Omitted fields are preserved. Use JSON "null" to clear monitoring; SLI selections replace previous selections.
# --resource-group must match the drill's creation-time resource group; the service rejects changes.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill update --service-group <service-group> \
                              --drill <drill> \
                              [--subscription <subscription> --region <region> [--resource-group <resource-group>]] \
                              [--rbac-setup-mode <AutomatedCustomRole|AutomatedBuiltinRoles|Manual>] \
                              [--goal-assignment-properties <json>] \
                              [--health-model-monitoring-properties <json-or-null>] \
                              [--sli-monitoring-properties <json-or-null>] \
                              [--identity <json>] \
                              [--chaos-resource-properties <json>] \
                              [--recovery-plan-properties <json>] \
                              [--monitoring-properties <json>]

# Delete a resilience drill from a service group
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill delete --service-group <service-group> \
                              --drill <drill>

# Start a resync and readiness check to confirm a resilience drill is ready to run
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill check-resync-readiness --service-group <service-group> \
                                              --drill <drill>

# Validate a resilience drill; sources may be omitted only for explicit Reprotect
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill validate-for-execution --service-group <service-group> \
                                              --drill <drill> \
                                              [--source-locations <source-locations>] \
                                              [--operation-name <Failover|Reprotect|FailoverReverse|ReprotectReverse>]

# Get a resource (target) of a drill, or list all resources of the drill (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill resource get --service-group <service-group> \
                                    --drill <drill> \
                                    [--name <name>]

# Add, update, or exclude the resources (targets) of a drill
# Use drill-resource IDs under .../drills/{drill}/drillResources/{name}, not underlying VM IDs.
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill resource add-or-update --service-group <service-group> \
                                              --drill <drill> \
                                              --fault-duration-minutes <fault-duration-minutes> \
                                              [--include-resources <include-resources>] \
                                              [--update-resources <update-resources>] \
                                              [--exclude-resources <exclude-resources>] \
                                              [--force-inclusion-and-update <force-inclusion-and-update>]

# Get a run of a drill, or list all runs of the drill (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run get --service-group <service-group> \
                               --drill <drill> \
                               [--name <name>]

# Add notes to a drill run
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run add-notes --service-group <service-group> \
                                     --drill <drill> \
                                     --drill-run <drill-run> \
                                     --notes <notes>

# Start failover for a drill run from physical source zones. Selected IDs must be full drill-resource IDs under this service group and drill.
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run failover --service-group <service-group> \
                                    --drill <drill> \
                                    --drill-run <drill-run> \
                                    --source-locations <source-location> \
                                    [--selected-resource-ids <drill-resource-id>] \
                                    [--auto-failover <true|false>] \
                                    [--user-consent <Unspecified|Allowed>]

# Resume a failover drill run paused after fault injection
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run resume --service-group <service-group> \
                                  --drill <drill> \
                                  --drill-run <drill-run>

# Mark a drill run stage complete, disabling further retries on that stage
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run mark-complete --service-group <service-group> \
                                         --drill <drill> \
                                         --drill-run <drill-run> \
                                         --stage <stage>

# Reprotect all qualified failed-over resources in a drill run, or only selected recovery-resource IDs
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run reprotect --service-group <service-group> \
                                     --drill <drill> \
                                     --drill-run <drill-run> \
                                     [--selected-resource-ids <selected-resource-id>]

# Generate or refresh the report for a drill run; a finalized report is left unchanged. Starts the operation and returns the operation ID, whether it completed, and the report summary when available; use `drill run get` to check progress.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run generate-report --service-group <service-group> \
                                           --drill <drill> \
                                           --drill-run <drill-run>

# Get a short-lived, read-only download URL for the generated report of a drill run (the URL grants access to the report)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ✅ Secret | ❌ LocalRequired
azmcp resiliency drill run get-report-download-url --service-group <service-group> \
                                                   --drill <drill> \
                                                   --drill-run <drill-run> \
                                                   [--format <Html>]

# Get a resource (target) of a drill run, or list all resources of the run (omit --name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resiliency drill run resource get --service-group <service-group> \
                                        --drill <drill> \
                                        --drill-run <drill-run> \
                                        [--name <name>]
```

### Azure Resiliency Agent Operations

```bash
# Get general guidance about Azure resiliency and availability zones
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent guidance get --request <request> \
                                        [--conversation-id <conversation-id>]

# Prepare one user-approved local file and return an opaque attachment ID
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent file attach --file-path <file-path>

# Assess an application architecture for availability-zone resilience
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent architecture assess --request <request> \
                                           [--attachment-ids <attachment-id>] \
                                           [--conversation-id <conversation-id>]

# Generate new resilient Bicep, ARM JSON, or Terraform
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent iac generate --request <request> \
                                    [--conversation-id <conversation-id>]

# Review and correct existing Bicep
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent bicep review --request <request> \
                                    [--attachment-ids <attachment-id>] \
                                    [--conversation-id <conversation-id>]

# Review and correct existing ARM JSON
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent arm review --request <request> \
                                  [--attachment-ids <attachment-id>] \
                                  [--conversation-id <conversation-id>]

# Review and correct existing Terraform
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent terraform review --request <request> \
                                        [--attachment-ids <attachment-id>] \
                                        [--conversation-id <conversation-id>]

# Inspect zonal-resiliency goals and goal-resource participation
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent goals get --request <request> \
                                 [--conversation-id <conversation-id>]

# Assign or delete a goal, attach SLIs, or change goal-resource participation
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent goals manage --request <request> \
                                    [--conversation-id <conversation-id>]

# Inspect Standard Usage Plans and Service Group enrollment
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent usageplan get --request <request> \
                                      [--conversation-id <conversation-id>]

# Create or attach a Standard Usage Plan
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent usageplan manage --request <request> \
                                         [--conversation-id <conversation-id>]

# Inspect Service Group metadata, criticality, hierarchy, and members
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent servicegroup get --request <request> \
                                         [--conversation-id <conversation-id>]

# Create or update an ordinary Azure Service Group
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent servicegroup manage --request <request> \
                                            [--conversation-id <conversation-id>]

# Check Azure zonal posture, prerequisites, and blockers
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent zonalresiliency get --request <request> \
                                           [--conversation-id <conversation-id>]

# Apply Azure zone-redundancy configuration changes
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent zonalresiliency manage --request <request> \
                                              [--conversation-id <conversation-id>]

# Generate existing-resource zonal-resiliency remediation scripts
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent zonalresiliency generate --request <request> \
                                                [--conversation-id <conversation-id>]

# Inspect Discovery Agents, access, saved results, and plans
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent discovery get --request <request> \
                                      [--conversation-id <conversation-id>]

# Configure and run Discovery or edit arrangement plans
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent discovery manage --request <request> \
                                         [--conversation-id <conversation-id>]

# Execute the latest persisted plan after confirmation
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent discovery execute --request <request> \
                                          [--conversation-id <conversation-id>]

# Assess Backup coverage and eligibility or provide recovery guidance
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent dataresiliency get --request <request> \
                                          [--conversation-id <conversation-id>]

# Orchestrate multi-step Backup readiness and confirmed changes
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent dataresiliency manage --request <request> \
                                            [--conversation-id <conversation-id>]

# Generate customer-run Azure Backup automation
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent dataresiliency generate --request <request> \
                                              [--conversation-id <conversation-id>]

# Inspect and check Azure resilience drills
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent drills get --request <request> \
                                  [--conversation-id <conversation-id>]

# Create or configure an Azure resilience drill
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent drills manage --request <request> \
                                     [--conversation-id <conversation-id>]

# Compare Azure Recovery Plans and analyze recovery history
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent recoveryplans get --request <request> \
                                         [--conversation-id <conversation-id>]

# Create or configure an Azure Recovery Plan
# ✅ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp resiliencyagent recoveryplans manage --request <request> \
                                            [--conversation-id <conversation-id>]
```

### Azure Resource Group Operations

```bash
# List resource groups in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp group list --subscription <subscription>

# List all resources in a resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp group resource list --subscription <subscription> --resource-group <resource-group>
```

### Azure Resource Health Operations

```bash
# Get availability status for a specific resource or list all resources (dual-mode)
# With --resourceId: Get availability status for a specific resource
# Without --resourceId: List availability statuses for all resources in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resourcehealth availability-status get --subscription <subscription> \
                                              [--resourceId <resource-id>] \
                                              [--resource-group <resource-group>]

# List service health events in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp resourcehealth health-events list --subscription <subscription> \
                                                [--event-type <event-type>] \
                                                [--status <status>] \
                                                [--tracking-id <tracking-id>] \
                                                [--filter <odata-filter>] \
                                                [--query-start-time <start-time>] \
                                                [--query-end-time <end-time>]
```

### Azure Service Bus Operations

```bash
# Returns runtime and details about the Service Bus queue
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp servicebus queue details --namespace <service-bus-namespace> \
                               --queue <queue>

# Gets runtime details a Service Bus topic
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp servicebus topic details --namespace <service-bus-namespace> \
                               --topic <topic>

# Gets runtime details and message counts for a Service Bus subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp servicebus topic subscription details --namespace <service-bus-namespace> \
                                            --topic <topic> \
                                            --subscription-name <subscription-name>
```

### Azure Service Fabric Operations

#### Managed Cluster Node

```bash
# Get nodes for a Service Fabric managed cluster (all nodes, or a single node by name)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp servicefabric managedcluster node get --subscription <subscription> \
                                            --resource-group <resource-group> \
                                            --cluster <cluster> \
                                            [--node <node>]
```

#### Managed Cluster Node Type

```bash
# Restart nodes of a specific node type in a Service Fabric managed cluster
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp servicefabric managedcluster nodetype restart --subscription <subscription> \
                                                    --resource-group <resource-group> \
                                                    --cluster <cluster> \
                                                    --node-type <node-type> \
                                                    --nodes <node1> [--nodes <node2> ...] \
                                                    [--update-type <Default|ByUpgradeDomain>]
```

### Azure SignalR Service Operations

```bash
# Get detailed properties of SignalR Service runtimes
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp signalr runtime get --subscription <subscription> \
                           [--resource-group <resource-group>] \
                           [--signalr <signalr-name>]
```

### Azure SQL Operations

#### Database

```bash
# Create a SQL database (supports optional performance and configuration parameters)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql db create --subscription <subscription> \
                    --resource-group <resource-group> \
                    --server <server-name> \
                    --database <database-name> \
                    [--sku-name <sku-name>] \
                    [--sku-tier <sku-tier>] \
                    [--sku-capacity <capacity>] \
                    [--collation <collation>] \
                    [--max-size-bytes <bytes>] \
                    [--elastic-pool-name <elastic-pool-name>] \
                    [--zone-redundant <true/false>] \
                    [--read-scale <Enabled|Disabled>]

# Delete a SQL database (idempotent – succeeds even if the database does not exist)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql db delete --subscription <subscription> \
                    --resource-group <resource-group> \
                    --server <server-name> \
                    --database <database-name>

# Gets a list of all databases in a SQL server, or shows details of a specific database
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql db get --subscription <subscription> \
                 --resource-group <resource-group> \
                 --server <server-name> \
                 [--database <database-name>]

# Rename an existing SQL database to a new name within the same server
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql db rename --subscription <subscription> \
                    --resource-group <resource-group> \
                    --server <server-name> \
                    --database <current-database-name> \
                    --new-database-name <new-database-name>

# Update an existing SQL database (applies only the provided configuration changes)
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql db update --subscription <subscription> \
                    --resource-group <resource-group> \
                    --server <server-name> \
                    --database <database-name> \
                    [--sku-name <sku-name>] \
                    [--sku-tier <sku-tier>] \
                    [--sku-capacity <capacity>] \
                    [--collation <collation>] \
                    [--max-size-bytes <bytes>] \
                    [--elastic-pool-name <elastic-pool-name>] \
                    [--zone-redundant <true/false>] \
                    [--read-scale <Enabled|Disabled>]
```

#### Elastic Pool

```bash
# List all elastic pools in a SQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql elastic-pool list --subscription <subscription> \
                            --resource-group <resource-group> \
                            --server <server-name>
```

#### Server

```bash
# Create a new SQL server
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server create --subscription <subscription> \
                        --resource-group <resource-group> \
                        --server <server-name> \
                        --location <location> \
                        --administrator-login <admin-username> \
                        --administrator-password <admin-password> \
                        [--version <server-version>] \
                        [--public-network-access <Enabled|Disabled>]  # Defaults to 'Disabled'

# List Microsoft Entra ID administrators for a SQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server entra-admin list --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --server <server-name>

# Create a firewall rule for a SQL server
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server firewall-rule create --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --server <server-name> \
                                      --firewall-rule-name <rule-name> \
                                      --start-ip-address <start-ip> \
                                      --end-ip-address <end-ip>

# Delete a firewall rule from a SQL server
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server firewall-rule delete --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --server <server-name> \
                                      --firewall-rule-name <rule-name>

# Gets a list of firewall rules for a SQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server firewall-rule list --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --server <server-name>

# Delete a SQL server
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server delete --subscription <subscription> \
                        --resource-group <resource-group> \
                        --server <server-name>

# List SQL servers in a resource group, or show details of a specific SQL server
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sql server get --subscription <subscription> \
                     --resource-group <resource-group> \
                     [--server <server-name>]
```

### Azure SRE Agent Operations

#### Agents

```bash
# List Azure SRE Agent resources in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents list --subscription <subscription>

# Get details for a specific SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents get --subscription <subscription> \
                          --resource-group <resource-group> \
                          --agent <agent-name>

# Create a new SRE Agent resource
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents create --subscription <subscription> \
                             --resource-group <resource-group> \
                             --agent <agent-name>

# Delete an SRE Agent resource
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents delete --subscription <subscription> \
                             --resource-group <resource-group> \
                             --agent <agent-name>
```

#### Agent Tools

```bash
# List custom tools attached to an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents tools list --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --agent <agent-name>

# Get a specific custom tool attached to an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents tools get --subscription <subscription> \
                                --resource-group <resource-group> \
                                --agent <agent-name> \
                                --name <tool-name>

# Create or update a custom tool on an SRE Agent resource
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent agents tools create --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --agent <agent-name>
```

#### Skills

```bash
# List skills available on an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent skills list --subscription <subscription> \
                           --resource-group <resource-group> \
                           --agent <agent-name>

# Create or update a skill on an SRE Agent resource
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent skills create --subscription <subscription> \
                             --resource-group <resource-group> \
                             --agent <agent-name> \
                             --name <skill-name> \
                             --content <skill-content>

# Delete a skill from an SRE Agent resource
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent skills delete --subscription <subscription> \
                             --resource-group <resource-group> \
                             --agent <agent-name> \
                             --name <skill-name>
```

#### Connectors

```bash
# List connectors on an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent connectors list --subscription <subscription> \
                               --resource-group <resource-group> \
                               --agent <agent-name>

# Get details of a specific connector
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent connectors get --subscription <subscription> \
                              --resource-group <resource-group> \
                              --agent <agent-name> \
                              --name <connector-name>

# Create or update a Kusto data connector
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent connectors create kusto --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --agent <agent-name> \
                                       --name <connector-name> \
                                       --cluster-url <kusto-cluster-url>

# Create or update an MCP connector (local-only)
# ✅ Destructive | ✅ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ✅ Secret | ✅ LocalRequired
azmcp sreagent connectors create mcp --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --agent <agent-name> \
                                     --name <connector-name> \
                                     --type <connector-type>

# Test a connector
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent connectors test --subscription <subscription> \
                               --resource-group <resource-group> \
                               --agent <agent-name> \
                               --name <connector-name>

# Delete a connector
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent connectors delete --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --agent <agent-name> \
                                 --name <connector-name>
```

#### Hooks

```bash
# List hooks configured for an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks list --subscription <subscription> \
                          --resource-group <resource-group> \
                          --agent <agent-name>

# Get details of a specific hook
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks get --subscription <subscription> \
                         --resource-group <resource-group> \
                         --agent <agent-name> \
                         --name <hook-name>

# Delete a hook
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks delete --subscription <subscription> \
                            --resource-group <resource-group> \
                            --agent <agent-name> \
                            --name <hook-name>

# List hooks activated for a thread
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks thread list --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --agent <agent-name> \
                                 --thread <thread-id>

# Activate a hook for a thread
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks thread activate --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --agent <agent-name> \
                                     --thread <thread-id> \
                                     --name <hook-name>

# Deactivate a hook for a thread
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent hooks thread deactivate --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --agent <agent-name> \
                                       --thread <thread-id> \
                                       --name <hook-name>
```

#### Threads

```bash
# List threads on an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads list --subscription <subscription> \
                            --resource-group <resource-group> \
                            --agent <agent-name>

# Get a single thread
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads get --subscription <subscription> \
                           --resource-group <resource-group> \
                           --agent <agent-name> \
                           --thread <thread-id>

# Create a new thread
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads create --subscription <subscription> \
                              --resource-group <resource-group> \
                              --agent <agent-name>

# Send a message to an existing thread
azmcp sreagent threads send-message --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --agent <agent-name> \
                                    --thread <thread-id> \
                                    --message <message>

# Delete a thread
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads delete --subscription <subscription> \
                              --resource-group <resource-group> \
                              --agent <agent-name> \
                              --thread <thread-id>

# Run an investigation prompt
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads investigate --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --agent <agent-name> \
                                   --message <investigation-prompt>

# Run an investigation prompt with auto-approval (yolo mode)
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent threads investigate yolo --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --agent <agent-name> \
                                        --message <investigation-prompt>
```

#### Scheduled Tasks

```bash
# List scheduled tasks
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks list --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --agent <agent-name>

# Create a scheduled task
# ❌ Destructive | ❌ Idempotent | ✅ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks create --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --agent <agent-name> \
                                     --name <task-name> \
                                     --message <message> \
                                     --schedule <cron-expression>

# Get details of a specific scheduled task
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks get --subscription <subscription> \
                                  --resource-group <resource-group> \
                                  --agent <agent-name> \
                                  --task <task-id>

# Pause / resume / delete
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks pause  --subscription <subscription> --resource-group <rg> --agent <agent> --task <task-id>
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks resume --subscription <subscription> --resource-group <rg> --agent <agent> --task <task-id>
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent scheduledtasks delete --subscription <subscription> --resource-group <rg> --agent <agent> --task <task-id>
```

#### Incidents

```bash
# List active incidents
azmcp sreagent incidents active-list --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --agent <agent-name>

# Create an incident response plan
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent incidents create --subscription <subscription> \
                                --resource-group <resource-group> \
                                --agent <agent-name> \
                                --name <plan-name> \
                                --description <description> \
                                --severity <severity> \
                                --trigger-condition <condition> \
                                --services <service-1> <service-2> \
                                --steps <step-1> <step-2>

# List incident response plans
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent incidents plans list --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --agent <agent-name>

# Create an incident response plan
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent incidents plans create --subscription <subscription> \
                                      --resource-group <resource-group> \
                                      --agent <agent-name> \
                                      --name <plan-name> \
                                      --severity <severity> \
                                      --trigger-condition <condition>

# Configure PagerDuty / ServiceNow connectors (local-only)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ✅ LocalRequired
azmcp sreagent incidents setup pagerduty   --subscription <s> --resource-group <rg> --agent <a> --name <n> --api-key-env <env>
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ✅ Secret | ✅ LocalRequired
azmcp sreagent incidents setup servicenow  --subscription <s> --resource-group <rg> --agent <a> --name <n> --instance-url <url> --auth-type BearerToken --token-env <env>
```

#### Workflows

```bash
# Generate YAML for an agent or tool workflow
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent workflows generate --kind <agent|tool> \
                                  --name <name> \
                                  --description <description>

# Validate YAML content
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent workflows validate --kind <agent|tool> --yaml-content <yaml>

# Apply a YAML workflow to an SRE Agent resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent workflows apply --subscription <s> --resource-group <rg> --agent <a> --yaml-content <yaml>
```

#### Docs / Memories / Common Prompts

```bash
# Get documentation for a topic
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs get --topic <topic>

# List all memories in the knowledge base
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs memories list --subscription <s> --resource-group <rg> --agent <a>

# Search and manage knowledge base memories
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs memories search --subscription <s> --resource-group <rg> --agent <a> --search <text>
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs memories add    --subscription <s> --resource-group <rg> --agent <a> --name <doc> --content <body>
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs memories delete --subscription <s> --resource-group <rg> --agent <a> --name <doc>

# Trigger a full reindex of the knowledge base
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent docs memories reindex --subscription <s> --resource-group <rg> --agent <a>

# Generate architecture documentation
azmcp sreagent architecture generate --requirements <text>

# Manage common prompts
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent commonprompts list   --subscription <s> --resource-group <rg> --agent <a>
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent commonprompts get    --subscription <s> --resource-group <rg> --agent <a> --name <prompt-name>
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent commonprompts create --subscription <s> --resource-group <rg> --agent <a> --name <prompt-name> --content <body>
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp sreagent commonprompts delete --subscription <s> --resource-group <rg> --agent <a> --name <prompt-name>
```

### Azure Storage Operations

#### Account

```bash
# Create a new Storage account with custom configuration
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage account create --subscription <subscription> \
                             --account <unique-account-name> \
                             --resource-group <resource-group> \
                             --location <location> \
                             [--sku <sku>] \
                             [--access-tier <access-tier>] \
                             [--enable-hierarchical-namespace <true|false>] \
                             [--allow-shared-key-access <true|false>] \
                             [--tenant <tenant>]
```

#### Storage Account Create Parameters

| Parameter | Required | Description |
|-----------|----------|-------------|
| `--subscription` | Yes | Azure subscription ID or display name. |
| `--account` | Yes | Globally unique storage account name using 3-24 lowercase letters and numbers. |
| `--resource-group` | Yes | Resource group name. |
| `--location` | Yes | Azure region, such as `eastus` or `westus2`. |
| `--sku` | No | Storage account SKU for StorageV2 accounts. Valid values: `Standard_LRS`, `Standard_GRS`, `Standard_RAGRS`, `Standard_ZRS`, `Premium_LRS`, `Premium_ZRS`, `Standard_GZRS`, `Standard_RAGZRS`. Defaults to `Standard_LRS`. |
| `--access-tier` | No | Default access tier for blob storage. Valid values: `Hot`, `Cool`, `Cold`, `Premium`. Defaults to `Hot`. |
| `--enable-hierarchical-namespace` | No | Whether to enable the Azure Data Lake Storage Gen2 hierarchical namespace. Defaults to `false`. |
| `--allow-shared-key-access` | No | Allow Shared Key authentication. Defaults to `false`; use Microsoft Entra ID unless explicitly opting in. |
| `--tenant` | No | Azure tenant ID or name. |

```bash
# Get detailed properties of Storage accounts
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage account get --subscription <subscription> \
                          [--account <account>] \
                          [--resource-group <resource-group>] \
                          [--tenant <tenant>]
```

#### Blob Storage

```bash
# Create a blob container with optional public access
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage blob container create --account <account> \
                                    --container <container>

# Get detailed properties of a Storage container, or one page of up to 100 containers (fixed page size).
# Pass nextCursor unchanged as --cursor with the same account, prefix, and tenant. Do not combine --cursor with --container.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage blob container get --account <account> \
                                 [--container <container>] \
                                 [--prefix <prefix>] \
                                 [--cursor <nextCursor>]

# Get detailed properties of a Storage blob, or one page of up to 100 blobs and directory prefixes (fixed page size).
# Pass nextCursor unchanged as --cursor with the same account, container, prefix, delimiter, and tenant. Do not combine --cursor or --delimiter with --blob.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage blob get --account <account> \
                           --container <container> \
                           [--blob <blob>] \
                           [--prefix <prefix>] \
                           [--delimiter <delimiter>] \
                           [--cursor <nextCursor>]

# Upload a file to a Storage blob
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp storage blob upload --account <account> \
                          --container <container> \
                          --blob <blob> \
                          --local-file-path <path-to-local-file>
```

##### Blob Get Listing Parameters

Use `--delimiter /` to browse one level of virtual directories. Each page contains at most 100 blobs and
directory prefixes combined. `prefixes` contains virtual directory paths, including their delimiter.
Continue with `--cursor <nextCursor>` and the same account, container, prefix, delimiter, and tenant,
even when the previous page was empty. Listing requires a data-plane role such as **Storage Blob Data
Reader** or **Storage Blob Data Contributor**.

```bash
# Browse blobs and virtual directories under datasets/
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage blob get --account <account> --container <container> --prefix datasets/ --delimiter /

# Continue browsing with the cursor from the previous response
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage blob get --account <account> --container <container> \
                      --prefix datasets/ --delimiter / --cursor "<nextCursor>"
```

#### Disk Diagnostics

Disk diagnostics use an Azure public cloud Storage Intelligence endpoint and application scope by
default.
Server operators can override them with `AZURE_MCP_STORAGE_INTELLIGENCE_ENDPOINT` and
`AZURE_MCP_STORAGE_INTELLIGENCE_SCOPE`. Each value defaults independently; operators should set the
endpoint and application scope supplied for their Storage Intelligence deployment. Endpoint overrides
must use HTTPS and the production host `https://storageintelligenceweb.production.portalrp.azure.com`.
Non-production hosts are not allowlisted.

No sovereign-cloud endpoint mappings are built in. Other hosts require the explicit server-start option
`--dangerously-disable-ssrf-protections-by-namespace storage`. This disables SSRF protection for the
entire Storage namespace; use it only for trusted operator-managed endpoints. HTTPS remains required
for disk diagnostics even with this bypass.

The optional `--tenant` accepts a Microsoft Entra tenant GUID or display name. It takes precedence over
`AZURE_MCP_STORAGE_INTELLIGENCE_TENANT_ID` and applies consistently to attached-disk ARM lookups
and Storage Intelligence authentication. If neither is configured, the existing credential or
authenticated remote-caller context is used. In remote HTTP on-behalf-of mode, an explicitly selected
tenant must match the authenticated caller's tenant; it cannot switch caller identity.

Direct VM scale set selection requires the canonical nested instance resource ID:
`/subscriptions/{subscription}/resourceGroups/{resource-group}/providers/Microsoft.Compute/virtualMachineScaleSets/{scale-set}/virtualMachines/{instance}`.
The optional `--disk` argument accepts at most 64 attached disk names. Timestamps must use ISO 8601
with an explicit `Z` or UTC offset, such as `2026-07-19T00:00:00Z` or
`2026-07-19T00:00:00.1234567+05:30`. Provide `--start-time` and `--end-time` together, or omit both
to analyze the previous 24 hours. A provisional 10 MiB client safety cap rejects larger successful
responses with a sanitized upstream-service error. High-cardinality responses may require this cap to
be revised after Storage Intelligence publishes or measures its maximum response size.
Host-side latency metrics depend on Storage Intelligence telemetry support. The recorded test uses a
`Standard_D2ds_v6` VM in `westus2` to exercise the V6 host-telemetry path.

```bash
# Diagnose VM or managed disk performance using Storage Intelligence
# Requires the caller to be authorized for the Storage Intelligence Disk.Read scope and have Reader and Monitoring Reader access to the target resource
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage disk diagnose --resource-id <vm-or-managed-disk-resource-id> \
                            [--tenant <tenant>] \
                            [--disk <attached-disk-name>...] \
                            [--start-time <iso-8601-timestamp>] \
                            [--end-time <iso-8601-timestamp>]

# Diagnose a VM by friendly name, optionally selecting attached disks by name
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage disk diagnose --subscription <subscription> \
                            --resource-group <resource-group> \
                            --vm <virtual-machine-name> \
                            [--tenant <tenant>] \
                            [--disk <attached-disk-name>...] \
                            [--start-time <iso-8601-timestamp>] \
                            [--end-time <iso-8601-timestamp>]
```

#### Table Storage

```bash
# List one page of up to 100 table names in an Azure Storage account (fixed page size).
# Pass nextCursor unchanged as --cursor with the same account and tenant to continue.
# For all Storage listings, continue after empty pages with nextCursor; an omitted/null nextCursor means completion.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storage table list --account <account> [--cursor <nextCursor>]
```

### Azure Storage Sync Operations

#### Storage Sync Service

```bash
# Create a new Storage Sync Service for cloud file share synchronization
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync service create --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --name <service-name> \
                                 --location <location> \
                                 [--tags <tag-key=tag-value>]

# Delete a Storage Sync Service (idempotent – succeeds even if the service does not exist)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync service delete --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --name <service-name>

# Get a specific Storage Sync Service or list all services. If --name is provided, returns a specific service; otherwise, lists all services.
# When useIdentity is false, Azure File Sync accesses cloud endpoint storage accounts through the 'Microsoft.StorageSync' service principal, which needs the 'Reader and Data Access' role on each storage account.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync service get --subscription <subscription> \
                              [--resource-group <resource-group>] \
                              [--name <service-name>]

# Update an existing Storage Sync Service configuration
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync service update --subscription <subscription> \
                                 --resource-group <resource-group> \
                                 --name <service-name> \
                                 [--tags <tag-key=tag-value>]
```

#### Sync Group

```bash
# Create a new Sync Group within a Storage Sync Service
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync syncgroup create --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --name <service-name> \
                                   --sync-group-name <syncgroup-name>

# Delete a Sync Group (idempotent – succeeds even if the group does not exist)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync syncgroup delete --subscription <subscription> \
                                   --resource-group <resource-group> \
                                   --name <service-name> \
                                   --sync-group-name <syncgroup-name>

# Get a specific Sync Group or list all sync groups. If --sync-group-name is provided, returns a specific sync group; otherwise, lists all sync groups in the Storage Sync Service.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync syncgroup get --subscription <subscription> \
                                --resource-group <resource-group> \
                                --name <service-name> \
                                [--sync-group-name <syncgroup-name>]
```

#### Cloud Endpoint

```bash
# Create a new Cloud Endpoint within a Sync Group
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync cloudendpoint create --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --name <service-name> \
                                       --sync-group-name <syncgroup-name> \
                                       --cloud-endpoint-name <endpoint-name> \
                                       --storage-account-resource-id <storage-account-resource-id> \
                                       --azure-file-share-name <share-name> \
                                       [--change-enumeration-interval-days <1-20>]

# Update a Cloud Endpoint's Azure file share change enumeration interval
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync cloudendpoint update --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --name <service-name> \
                                       --sync-group-name <syncgroup-name> \
                                       --cloud-endpoint-name <endpoint-name> \
                                       --change-enumeration-interval-days <1-20>

# Delete a Cloud Endpoint (idempotent – succeeds even if the endpoint does not exist)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync cloudendpoint delete --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --name <service-name> \
                                       --sync-group-name <syncgroup-name> \
                                       --cloud-endpoint-name <endpoint-name>

# Get a specific Cloud Endpoint or list all cloud endpoints. If --cloud-endpoint-name is provided, returns a specific cloud endpoint; otherwise, lists all cloud endpoints in the Sync Group.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync cloudendpoint get --subscription <subscription> \
                                    --resource-group <resource-group> \
                                    --name <service-name> \
                                    --sync-group-name <syncgroup-name> \
                                    [--cloud-endpoint-name <endpoint-name>]

# Trigger change detection on a Cloud Endpoint
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync cloudendpoint changedetection --subscription <subscription> \
                                                --resource-group <resource-group> \
                                                --name <service-name> \
                                                --sync-group-name <syncgroup-name> \
                                                --cloud-endpoint-name <endpoint-name> \
                                                --directory-path <path> \
                                                [--change-detection-mode <mode>] \
                                                [--paths <path1> <path2> ...]
```

#### Registered Server

```bash
# Get a specific Registered Server or list all registered servers. If --server-id is provided, returns a specific registered server; otherwise, lists all registered servers in the Storage Sync Service.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync registeredserver get --subscription <subscription> \
                                       --resource-group <resource-group> \
                                       --name <service-name> \
                                       [--server-id <server-id>]

# Unregister a server from a Storage Sync Service
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync registeredserver unregister --subscription <subscription> \
                                              --resource-group <resource-group> \
                                              --name <service-name> \
                                              --server-id <server-id>

# Update a Registered Server configuration
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync registeredserver update --subscription <subscription> \
                                          --resource-group <resource-group> \
                                          --name <service-name> \
                                          --server-id <server-id>
```

#### Server Endpoint

```bash
# Create a new Server Endpoint within a Sync Group
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync serverendpoint create --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --name <service-name> \
                                        --sync-group-name <syncgroup-name> \
                                        --server-endpoint-name <endpoint-name> \
                                        --server-resource-id <server-resource-id> \
                                        --server-local-path <local-path> \
                                        [--cloud-tiering <true|false>] \
                                        [--volume-free-space-percent <percent>] \
                                        [--tier-files-older-than-days <days>] \
                                        [--local-cache-mode <DownloadNewAndModifiedFiles|UpdateLocallyCachedFiles>]

# Delete a Server Endpoint (idempotent – succeeds even if the endpoint does not exist)
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync serverendpoint delete --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --name <service-name> \
                                        --sync-group-name <syncgroup-name> \
                                        --server-endpoint-name <endpoint-name>

# Get a specific Server Endpoint or list all server endpoints. If --server-endpoint-name is provided, returns a specific server endpoint; otherwise, lists all server endpoints in the Sync Group.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync serverendpoint get --subscription <subscription> \
                                     --resource-group <resource-group> \
                                     --name <service-name> \
                                     --sync-group-name <syncgroup-name> \
                                     [--server-endpoint-name <endpoint-name>]

# Update a Server Endpoint configuration
# ❌ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp storagesync serverendpoint update --subscription <subscription> \
                                        --resource-group <resource-group> \
                                        --name <service-name> \
                                        --sync-group-name <syncgroup-name> \
                                        --server-endpoint-name <endpoint-name> \
                                        [--cloud-tiering <true|false>] \
                                        [--volume-free-space-percent <percent>] \
                                        [--tier-files-older-than-days <days>] \
                                        [--local-cache-mode <DownloadNewAndModifiedFiles|UpdateLocallyCachedFiles>]
```

### Azure Subscription Management

```bash
# List available Azure subscriptions with default subscription indicator
# Returns subscriptionId, displayName, state, tenantId, and isDefault for each subscription
# The isDefault field is true for the default subscription set via 'az account set' or AZURE_SUBSCRIPTION_ID env var
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp subscription list [--tenant-id <tenant-id>]
```

### Azure Terraform Best Practices

```bash
# Get secure, production-grade Azure Terraform best practices for effective code generation and command execution.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraformbestpractices get
```

### Azure Terraform Operations

#### AzureRM Provider Documentation

```bash
# Retrieve AzureRM Terraform provider documentation for a Terraform resource or data source named with the azurerm_ prefix
# Reads reference documentation only; does not query or modify live Azure resources
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraform azurerm get --resource-type <resource-type> \
                                 [--doc-type <doc-type>] \
                                 [--argument <argument>] \
                                 [--attribute <attribute>]
```

#### AzAPI Provider Documentation

```bash
# Retrieve AzAPI Terraform provider documentation and schema for an Azure resource type in ARM namespace format
# Reads reference documentation only; does not query or modify live Azure resources
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraform azapi get --resource-type <resource-type> \
                               [--api-version <api-version>]
```

#### Azure Verified Modules (AVM)

```bash
# List all available Azure Verified Modules (AVM) for Terraform (both resource and pattern modules)
# Returns each module with a moduleType field: 'resource' (avm-res-*) or 'pattern' (avm-ptn-*)
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraform avm list

# List all available versions of a specified Azure Verified Module (both resource and pattern modules)
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraform avm versions --module-name <module-name>

# Retrieve the documentation (README.md) for a specific version of an Azure Verified Module (both resource and pattern modules)
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp azureterraform avm get --module-name <module-name> \
                             --module-version <module-version>
```

#### Azure Export for Terraform (aztfexport)

```bash
# Generate an aztfexport command to export a single existing Azure resource to Terraform configuration
# Use when the resource is identified by its full Azure resource ID; exports only that resource, not its resource group
# Use --provider azapi for AzAPI instead of the default AzureRM provider
# Returns a command for local execution or installation instructions; does not execute the export or modify Azure resources
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azureterraform aztfexport resource --resource-id <resource-id> \
                                         [--output-folder <output-folder>] \
                                         [--provider <provider>] \
                                         [--terraform-resource-name <terraform-resource-name>] \
                                         [--include-role-assignment] \
                                         [--parallelism <parallelism>] \
                                         [--continue-on-error]

# Generate an aztfexport command to export an existing Azure resource group and all its resources to Terraform configuration
# Use when the request names a resource group rather than a single Azure resource ID
# Use --provider azapi for AzAPI instead of the default AzureRM provider
# Returns a command for local execution or installation instructions; does not execute the export or modify Azure resources
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azureterraform aztfexport resourcegroup --resource-group <resource-group> \
                                              [--output-folder <output-folder>] \
                                              [--provider <provider>] \
                                              [--name-pattern <name-pattern>] \
                                              [--include-role-assignment] \
                                              [--parallelism <parallelism>] \
                                              [--continue-on-error]

# Generate an aztfexport command to export Azure resources matching a Resource Graph query
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azureterraform aztfexport query --query <query> \
                                      [--output-folder <output-folder>] \
                                      [--provider <provider>] \
                                      [--name-pattern <name-pattern>] \
                                      [--include-role-assignment] \
                                      [--parallelism <parallelism>] \
                                      [--continue-on-error]
```

#### Conftest Policy Validation

```bash
# Generate a conftest command to validate the Terraform .tf source files in a workspace folder against Azure policies
# Use for a folder of Terraform configuration; to validate a tfplan.json plan file, use conftest plan
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azureterraform conftest workspace --workspace-folder <workspace-folder> \
                                        [--policy-set <policy-set>] \
                                        [--severity-filter <severity-filter>] \
                                        [--custom-policies <custom-policies>]

# Generate a conftest command to validate an already generated Terraform plan JSON file (tfplan.json) against Azure policies
# Use for a plan file; to validate Terraform .tf source files, use conftest workspace
# ❌ Destructive | ✅ Idempotent | ✅ OpenWorld | ✅ ReadOnly | ❌ Secret | ✅ LocalRequired
azmcp azureterraform conftest plan --plan-folder <plan-folder> \
                                   [--policy-set <policy-set>] \
                                   [--severity-filter <severity-filter>] \
                                   [--custom-policies <custom-policies>]
```

### Azure Virtual Desktop Operations

```bash
# List Azure Virtual Desktop host pools in a subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool list --subscription <subscription> \
                                   [--resource-group <resource-group>]

# List session hosts in a host pool
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool host list --subscription <subscription> \
                                               [--hostpool <hostpool-name> | --hostpool-resource-id <hostpool-resource-id>] \
                                               [--resource-group <resource-group>]

# List user sessions on a session host
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool host user-list --subscription <subscription> \
                                                           [--hostpool <hostpool-name> | --hostpool-resource-id <hostpool-resource-id>] \
                                                           --sessionhost <sessionhost-name> \
                                                           [--resource-group <resource-group>]
```

#### Resource Group Optimization

The Virtual Desktop commands support an optional `--resource-group` parameter that provides significant performance improvements when specified:

- **Without `--resource-group`**: Commands enumerate through all resources in the subscription
- **With `--resource-group`**: Commands directly access resources within the specified resource group, avoiding subscription-wide enumeration

**Host Pool List Usage:**

```bash
# Standard usage - enumerates all host pools in subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool list --subscription <subscription>

# Optimized usage - lists host pools in specific resource group only
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool list --subscription <subscription> \
                                   --resource-group <resource-group>
```

**Session Host Usage patterns:**

```bash
# Standard usage - enumerates all host pools in subscription
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool host list --subscription <subscription> \
                                                --hostpool <hostpool-name>

# Optimized usage - direct resource group access
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool host list --subscription <subscription> \
                                                --hostpool <hostpool-name> \
                                                --resource-group <resource-group>

# Alternative with resource ID (no resource group needed)
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp virtualdesktop hostpool host list --subscription <subscription> \
                                                --hostpool-resource-id /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.DesktopVirtualization/hostPools/<pool>
```

### Azure Well-Architected Framework Operations

```bash
# Get Azure Well-Architected Framework guidance for a specific Azure service or list all supported services.
# If --service is provided, returns guidance for that specific service; otherwise, lists all supported services.
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp wellarchitectedframework serviceguide get [--service <service-name>]
```

### Azure Workbooks Operations

```bash
# Create a new workbook
# ✅ Destructive | ❌ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp workbooks create --subscription <subscription> \
                       --resource-group <resource-group> \
                       --display-name <display-name> \
                       --serialized-content <json-content> \
                       [--source-id <source-id>]

# Delete a workbook
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp workbooks delete --workbook-id <workbook-resource-id>

# List Azure Monitor workbooks in a resource group
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp workbooks list --subscription <subscription> \
                     --resource-group <resource-group> \
                     [--category <category>] \
                     [--kind <kind>] \
                     [--source-id <source-id>]

# Show details of a specific workbook by resource ID
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp workbooks show --workbook-id <workbook-resource-id>

# Update an existing workbook
# ✅ Destructive | ✅ Idempotent | ❌ OpenWorld | ❌ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp workbooks update --workbook-id <workbook-resource-id> \
                       [--display-name <display-name>] \
                       [--serialized-content <json-content>]
```

### Bicep

```bash
# Get Bicep schema for a specific Azure resource type
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp bicepschema get --resource-type <resource-type> \
```

### Cloud Architect

> [!NOTE]
> The `cloudarchitect design` command is a local, stateless tool and does not support `--subscription` or `--tenant-id`.

```bash
# Design Azure cloud architectures through guided questions
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cloudarchitect design [--question <question>] \
                            [--question-number <question-number>] \
                            [--total-questions <total-questions>] \
                            [--answer <answer>] \
                            [--next-question-needed <true/false>] \
                            [--confidence-score <confidence-score>] \
                            [--state <state>]

# Example:
# Start an interactive architecture design session
# ❌ Destructive | ✅ Idempotent | ❌ OpenWorld | ✅ ReadOnly | ❌ Secret | ❌ LocalRequired
azmcp cloudarchitect design --question "What type of application are you building?" \
                            --question-number 1 \
                            --total-questions 5 \
                            --confidence-score 0.1
```

## Response Format

All responses follow a consistent JSON format:

```json
{
  "status": "200|403|500, etc",
  "message": "",
  "options": [],
  "results": [],
  "duration": 123
}
```

### Tool and Namespace Result Objects

When invoking `azmcp tools list` (with or without `--namespace-mode`), each returned object now includes a `count` field:

| Field | Description |
|-------|-------------|
| `name` | Command or namespace name |
| `description` | Human-readable description |
| `command` | Fully qualified CLI invocation path |
| `subcommands` | (Namespaces only) Array of leaf command objects |
| `option` | (Leaf commands only) Array of options supported by the command |
| `count` | Namespaces: number of subcommands; Leaf commands: always 0 (options not counted) |

This quantitative field enables quick sizing of a namespace without traversing nested arrays. Leaf command complexity should be inferred from its option list, not the `count` field.

## Error Handling

The CLI returns structured JSON responses for errors, including:

- Service availability issues
- Authentication errors
