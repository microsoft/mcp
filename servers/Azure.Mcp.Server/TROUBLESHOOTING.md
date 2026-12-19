# Troubleshooting

This guide helps you diagnose and resolve common issues with the Azure MCP Server. For comprehensive authentication guidance, see our [detailed Authentication guide](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md).

## Table of Contents

  - [Common Issues](#common-issues)
    - [Platform Package Installation Issues](#platform-package-installation-issues)
    - [MCPB (MCP Bundle) Installation Issues](#mcpb-mcp-bundle-installation-issues)
    - [Console window is empty when running Azure MCP Server](#console-window-is-empty-when-running-azure-mcp-server)
    - [Can I select what tools to load in the MCP server?](#can-i-select-what-tools-to-load-in-the-mcp-server)
  - [Development in VS Code](#development-in-vs-code)
    - [Bring your own language model key](#bring-your-own-language-model-key)
    - [Locating MCP Server Binaries in VS Code](#locating-mcp-server-binaries-in-vs-code)
  - [VS Code Limitations](#tool-limitations)
    - [128-Tool Limit Issue](#128-tool-limit-issue)
      - [How to Check Your Tool Count](#how-to-check-your-tool-count)
    - [VS Code only shows a subset of tools available](#vs-code-only-shows-a-subset-of-tools-available)
    - [A new command is missing from consolidated mode or the README](#a-new-command-is-missing-from-consolidated-mode-or-the-readme)
    - [VS Code Permission Dialog for Language Model Calls](#vs-code-permission-dialog-for-language-model-calls)
    - [VS Code Cache Problems](#vs-code-cache-problems)
    - [MCP Tools That Require Additional Input Fail Silently](#mcp-tools-that-require-additional-input-fail-silently)
  - [Remote MCP Server](#remote-mcp-server)
    - [HostAccessDeniedException: Host access is not allowed](#hostaccessdeniedexception-host-access-is-not-allowed)
  - [Logging and Diagnostics](#logging-and-diagnostics)
    - [Logging](#logging)
      - [Support Logging](#support-logging)
      - [Collecting logs with dotnet-trace](#collecting-logs-with-dotnet-trace)
      - [Collecting logs with VS Code](#collecting-logs-with-vs-code)
      - [Collecting logs with PerfView](#collecting-logs-with-perfview)
      - [Visualizing EventSource logs in PerfView](#visualizing-eventsource-logs-in-perfview)
    - [Observability with OpenTelemetry](#observability-with-opentelemetry)
  - [Authentication](#authentication)
    - [401 Unauthorized: Local authorization is disabled](#401-unauthorized-local-authorization-is-disabled)
    - [403 Forbidden: Authorization Failure](#403-forbidden-authorization-failure)
    - [Azure AI Search with Resource-Level Access](#azure-ai-search-with-resource-level-access)
    - [Service Principal Returns 403 for OneLake Operations in VS Code](#service-principal-returns-403-for-onelake-operations-in-vs-code)
    - [Primary Access Token from Wrong Issuer](#primary-access-token-from-wrong-issuer)
    - [Network and Firewall Restrictions](#network-and-firewall-restrictions)
    - [Enterprise Environment Scenarios](#enterprise-environment-scenarios)
    - [Azure Cosmos DB (RBAC for SQL Data Plane)](#azure-cosmos-db-rbac-for-sql-data-plane)
    - [Working with Administrators](#working-with-administrators)
    - [AADSTS500200 error: User account is a personal Microsoft account](#aadsts500200-error-user-account-is-a-personal-microsoft-account)
    - [Using Azure Entra ID with Docker](#using-azure-entra-id-with-docker)
  - [Sovereign Cloud Support](#sovereign-cloud-support)

## Common Issues

### Console window is empty when running Azure MCP Server

By default, Azure MCP Server communicates with MCP Clients via standard I/O. Any logs output to standard I/O are subject to interpretation from the MCP Client. See [Logging](#logging) for information on how to view logs.

### Can I select what tools to load in the MCP server?

Yes, you can control which tools are exposed using several approaches. The `--namespace` and `--tool` options cannot be used together.

#### Option 1: Filter by Service Namespace
Use the `--namespace` option to expose only tools for specific Azure services:

```json
{
  "servers": {
    "Azure Storage": {
      "type": "stdio",
      "command": "<absolute-path-to>/azure-mcp/core/src/AzureMcp.Cli/bin/Debug/net10.0/azmcp[.exe]",
      "args": [
        "server",
        "start",
        "--namespace",
        "storage"
      ]
    },
    "Azure KeyVault": {
      "type": "stdio",
      "command": "<absolute-path-to>/azure-mcp/core/src/AzureMcp.Cli/bin/Debug/net10.0/azmcp[.exe]",
      "args": [
        "server",
        "start",
        "--namespace",
        "keyvault"
      ]
    }
  }
}
```

#### Option 2: Filter by Specific Tools
Use the `--tool` option to expose only specific tools by name. This provides the most granular control. It automatically switches to `all` mode:

```json
{
  "servers": {
    "Azure Storage Accounts Only": {
      "type": "stdio",
      "command": "<absolute-path-to>/azure-mcp/core/src/AzureMcp.Cli/bin/Debug/net10.0/azmcp[.exe]",
      "args": [
        "server",
        "start",
        "--tool",
        "azmcp_storage_account_get",
        "--tool",
        "azmcp_storage_account_create"
      ]
    },
    "Essential Azure Tools": {
      "type": "stdio",
      "command": "<absolute-path-to>/azure-mcp/core/src/AzureMcp.Cli/bin/Debug/net10.0/azmcp[.exe]",
      "args": [
        "server",
        "start",
        "--tool",
        "azmcp_subscription_list",
        "--tool",
        "azmcp_group_list",
        "--tool",
        "azmcp_storage_account_get"
      ]
    }
  }
}
```

## Tool Limitations

### 128-Tool Limit Issue

#### Problem
> [!WARNING]
> Known Issue: "You may not include more than 128 tools in your request"

When configuring Azure MCP with 'all' toolsets, you may encounter this error:

![128 tools limit error](https://github.com/microsoft/mcp/blob/main/docs/images/128-tools-limit-error.png)

#### Root Cause
VS Code Copilot has a 128-tool limit per request. Combining multiple comprehensive toolsets (like GitHub MCP 'all' + Azure MCP 'all') exceeds this limit. See the [VS Code discussion](https://github.com/microsoft/vscode/issues/248021) for more details.

#### Workarounds

**Option 1: Use VS Code Custom Chat Modes (Recommended)**

VS Code supports [custom chat modes](https://code.visualstudio.com/docs/copilot/chat/chat-modes#_custom-chat-modes) for scenario-specific tool configurations:

*Setup Steps:*
1. Install your desired MCP servers (Azure, GitHub, etc.)
2. Create custom chat modes in VS Code for different workflows
3. Switch between modes based on your current task
4. Use the tool picker to discover and add tools as needed
5. Stay within the 128-tool limit per mode while maintaining flexibility

**Option 2: Use Selective Tool Loading**

Configure targeted MCP servers for specific needs instead of loading all tools:

*Example Configuration:*
```json
{
  "servers": {
    "Azure Storage": {
      "type": "stdio",
      "command": "npx",
      "args": ["-y", "@azure/mcp@latest", "server", "start", "--namespace", "storage"]
    },
    "Azure KeyVault": {
      "type": "stdio",
      "command": "npx",
      "args": ["-y", "@azure/mcp@latest", "server", "start", "--namespace", "keyvault"]
    },
    "GitHub Issues": {
      "type": "stdio",
      "command": "npx",
      "args": ["-y", "@modelcontextprotocol/server-github@latest"]
    }
  }
}
```
*Result: ~15-20 tools total instead of 128+*

*Available Azure Services for `--namespace` flag:*
See the complete list of [Available Azure MCP Servers](https://github.com/microsoft/mcp/blob/main/README.md#-available-azure-mcp-servers) in the README.

You can start the server with multiple services by specifying after the `--namespace` flag, such as `--namespace storage --namespace keyvault`.

**Option 3: Use Consolidated Mode (Recommended)**

Azure MCP's consolidated mode groups related operations into curated tools, providing an optimal balance:

*Example Configuration:*
```json
{
  "servers": {
    "Azure MCP": {
      "type": "stdio",
      "command": "npx",
      "args": ["-y", "@azure/mcp@latest", "server", "start", "--mode", "consolidated"]
    }
  }
}
```

*Result: consolidated tools covering all Azure services*

**Benefits:**
- Better for AI agents: Groups related operations meaningfully
- Optimized tool count: Well under VS Code's 128-tool limit
- Task-oriented: Named after user intents (e.g., `get_azure_databases_details`)
- Full functionality: All individual commands accessible through consolidated tools

**Option 4: Use Dynamic Tool Selection**

Azure MCP's single tool proxy mode exposes one tool that routes to all Azure services:

*Example Configuration:*
```json
{
  "servers": {
    "Azure Dynamic": {
      "type": "stdio",
      "command": "npx",
      "args": ["-y", "@azure/mcp@latest", "server", "start", "--mode", "single"]
    }
  }
}
```

> [!NOTE]
> This counts as 1 tool but can access all Azure services. However, combining with other comprehensive toolsets may still hit the 128-tool limit.

#### How to Check Your Tool Count
1. Open VS Code Command Palette (Ctrl+Shift+P)
2. Run "MCP: List Servers"
3. Check the tool count for each server in the output window

### VS Code only shows a subset of tools available

The Azure MCP Server can run in multiple modes. Review your MCP configuration to ensure it matches your expectations:

- `azmcp server start` - Launches an MCP server with namespace proxy mode (default - one tool per Azure service namespace)
- `azmcp server start --mode consolidated` - Launches an MCP server with consolidated tools (curated tools grouping related operations, optimized for AI agents)
- `azmcp server start --mode all` - Launches an MCP server with all ~800+ individual tools exposed separately
- `azmcp server start --namespace <service-name>` - Launches an MCP server with tools for the specified service (e.g., `storage`, `keyvault`)
- `azmcp server start --mode single` - Launches an MCP server with a single `azure` tool that performs internal dynamic proxy and tool selection
- `azmcp server start --mode namespace` - Explicitly use namespace proxy mode (same as default)

### A new command is missing from consolidated mode or the README

When a newly registered command appears in `all` mode but is missing from consolidated mode or the public command examples, update all of these surfaces:

1. Add the command to the best matching `mappedToolList` in `servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json`. The command and consolidated tool must have identical tool metadata. Update the consolidated tool description to mention the new capability.
2. Add a representative prompt to `servers/Azure.Mcp.Server/README.md`. Update the supported-service description when the command introduces a new resource or capability.
3. Update `servers/Azure.Mcp.Server/docs/azmcp-commands.md` and `servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`.
4. Build the server, verify the command registration, and run the consolidated discovery tests:

    ```powershell
    dotnet build servers/Azure.Mcp.Server/src/Azure.Mcp.Server.csproj
    servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe tools list --namespace <service> --mode all
    dotnet test core/Azure.Mcp.Core/tests/Azure.Mcp.Core.Tests/Azure.Mcp.Core.Tests.csproj -- --filter-class '*ConsolidatedToolDiscoveryStrategyTests'
    ```

See the [new command guide](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#consolidated-mode-requirements) for the complete authoring checklist.

### VS Code Permission Dialog for Language Model Calls

When using the Azure MCP Server in VS Code, you may see a permission dialog requesting authorization for the MCP server to make language model calls:

![VS Code MCP Permission Dialog](https://github.com/user-attachments/assets/8fddb369-046b-46d1-84c2-b1dd4a1b4e6a)

The dialog shows: "The MCP server 'Azure' has issued a request to make an language model call. Do you want to allow it to make requests during chat?"

**To continue using the Azure MCP Server, you must click one of the following:**
- **"Allow in this Session"** - Allows the server to make language model calls for the current VS Code session
- **"Always"** - Permanently allows the server to make language model calls

This permission is required because some Azure MCP tools may need to make additional language model calls to process complex requests or provide enhanced responses.

### VS Code Cache Problems
If you encounter issues with stale configurations, reload the VS Code window:

- Press Ctrl+Shift+P (or Cmd+Shift+P on macOS).
- Select Developer: Reload Window.

If the issue persists, you can take a more aggressive approach by clearing the following folders:

**For Windows:**
- %APPDATA%\Code\Cache
- %APPDATA%\Code\CachedData
- %APPDATA%\Code\User\workspaceStorage
- %APPDATA%\Code\logs

**For macOS:**
- ~/Library/Application Support/Code/Cache
- ~/Library/Application Support/Code/CachedData
- ~/Library/Application Support/Code/User/workspaceStorage
- ~/Library/Application Support/Code/logs

**For Linux:**
- ~/.config/Code/Cache
- ~/.config/Code/CachedData
- ~/.config/Code/User/workspaceStorage
- ~/.config/Code/logs

Clear Node Modules Cache

- npm cache clean --force

### MCP Tools That Require Additional Input Fail Silently

The **Elicitation** feature in VS Code lets MCP tools request user input through interactive prompts during execution. If elicitation is not supported, affected tools may fail without showing prompts or may return errors about client compatibility. Updating VS Code usually resolves the issue.

#### Requirements
Elicitation is supported starting with **VS Code version 1.102 or newer** (released June 2025).

#### Symptoms
When elicitation isn't supported, you may experience:
- MCP tools that need user input fail without explanation
- Missing interactive prompts when tools request additional information
- Error messages indicating elicitation is unsupported by the client

![Elicitation error message](images/elicitation_not_supported.png)

#### Solution
Update VS Code to version 1.102 or newer:

1. Open VS Code
2. Go to **Help** > **Check for Updates**
3. Install the latest version if available
4. Restart VS Code after updating

To verify your VS Code version:
- Go to **Help** > **About** (or **Code** > **About Visual Studio Code** on macOS)
- Check that the version number is 1.102.0 or higher

> [!NOTE]
> If you're using VS Code Insiders, elicitation support is included in versions from June 2025 onwards.

## Authentication

For comprehensive authentication guidance including advanced scenarios for protected resources, firewall restrictions, and enterprise environments, see our [detailed Authentication guide](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md).

### 401 Unauthorized: Local authorization is disabled

This error indicates that the targeted resource is configured to disallow access using **Access Keys**, which Azure MCP uses for authentication in certain scenarios.

#### Root Cause
Azure MCP relies on **access key-based authentication** for some resources. However, many Azure services (e.g., **Cosmos DB**, **Azure Storage**) can be configured to enforce **Azure Entra ID** authentication only, disabling local authorization methods such as:

- Primary or secondary access keys
- Shared access signatures (SAS)
- Connection strings with embedded keys

When these methods are disabled, Azure MCP access attempts will result in a `401 Unauthorized` error.

#### Working with Resource Administrators
If you encounter this error in an enterprise environment, work with your resource administrator to:

1. **Verify RBAC Permissions**: Ensure your account has appropriate data plane roles:
   - For Storage: `Storage Blob Data Reader`, `Storage Blob Data Contributor`, or `Storage Blob Data Owner`
   - For Cosmos DB: `Cosmos DB Built-in Data Reader`, `Cosmos DB Built-in Data Contributor`
   - For Key Vault: `Key Vault Secrets User`, `Key Vault Crypto User`

2. **Confirm Authentication Method**: Ask your administrator:
   - "Is local authentication disabled on this resource?"
   - "What RBAC roles are available for data plane access?"
   - "Should I use user authentication or a service principal?"

3. **Network Considerations**: If the resource is behind a firewall or uses private endpoints:
   - "Are there network restrictions I need to be aware of?"
   - "Do I need VPN access to reach private endpoints?"
   - "What IP addresses should be allowlisted for access?"

### 403 Forbidden: Authorization Failure

This error indicates that the access token doesn't have sufficient permissions to access the requested resource.

#### Possible Causes and Resolutions

- **Insufficient RBAC Permissions**

        Ensure that the service principal or user principal has appropriate **Role-Based Access Control (RBAC)** permissions at the correct scope (resource group, subscription, or resource level).

- **Incorrect Subscription or Tenant Context**

        Verify that the subscription and tenant are properly specified. When using an LLM (e.g., via Copilot Chat), provide explicit context:

    > List all my storage accounts in subscription `<subscription-id-or-name>`, located in tenant `<tenant-id-or-name>`.

- **Unintended Account Being Used**

        If you have multiple accounts signed in, the authentication process may be using a different account than intended.
    To ensure the correct account is used, set this environment variable and restart both your IDE and the MCP server:

    ```bash
    AZURE_MCP_ONLY_USE_BROKER_CREDENTIAL=true
    ```

    This will prompt you to select your desired account for authentication.

### Azure AI Search with Resource-Level Access

The Search index and knowledge commands connect directly to the named Search service. They do not need to discover
subscriptions or require subscription-wide roles. `search service list` is different: it discovers services through the
management plane and still requires access to the requested subscription or resource group.

If a direct Search command returns 401 or 403, check the following:

- **Identity and tenant:** Confirm that MCP uses the same identity and tenant as your working SDK client. In VS Code,
  the default credential chain can prefer the VS Code account over Azure CLI. Specify `--tenant <tenant-id>` on the
  Search command to select the service's tenant. Use a GUID to avoid tenant enumeration; tenant display names require
  discovery permissions. Omitting `--tenant` continues to use the default credential context.
- **Operation permissions:** Getting or listing indexes, knowledge bases, or knowledge sources requires permission
  to read their definitions. Querying documents and retrieving content require separate content permissions.
  The current `search index query` and `search knowledge base retrieve` implementations first read the definition,
  so they require both types of permission. Search Index Data Reader alone does not grant definition access.
  Ask your administrator for the required permissions at the Search resource scope, using appropriate built-in or
  custom roles. Do not grant subscription-wide Owner or Contributor merely to enable these commands.
  See the [Search role and operation matrix](https://learn.microsoft.com/azure/search/search-security-rbac).
- **Service configuration:** Check that role-based access is enabled, role assignments have propagated, and the
  service's firewall or private-endpoint configuration permits requests from the MCP host. A 403 does not by itself
  prove that the selected tenant or RBAC role is wrong.

For **local Azure CLI authentication**, sign in to the target tenant even when no subscription is available:

```powershell
az login --tenant <tenant-id> --allow-no-subscriptions
$env:AZURE_TOKEN_CREDENTIALS = "AzureCliCredential"
azmcp search index get --service <service> --index <index> --tenant <tenant-id>
```

For an MCP server launched by an IDE, set `AZURE_TOKEN_CREDENTIALS` in that server's environment and restart it;
setting the variable in an unrelated terminal does not update a running server. Tenant selection does not change
the identity or grant additional permissions.

For **remote HTTP authentication**, use the configured server authentication strategy rather than signing in with
Azure CLI on the server. With OBO, the requested tenant must match the authenticated caller's tenant; `--tenant` cannot
switch to another caller or bypass their permissions. With hosting-environment identity, that identity needs the
appropriate resource-scoped permissions.

Support for querying/retrieving with content-reader-only permissions, without preliminary definition reads, is tracked
separately in [#4053](https://github.com/microsoft/mcp/issues/4053). The current commands do not silently fall back to a
different query or retrieval mode when definition access is denied.

### Service Principal Returns 403 for OneLake Operations in VS Code

When using Azure MCP Server inside VS Code with a Service Principal authenticated via Azure CLI (`az login --service-principal`), OneLake DFS operations (such as `directory_create`, `upload_file`) may return `403 Forbidden`, even though the Service Principal has the correct permissions (e.g., Workspace Admin in Microsoft Fabric).

#### Symptoms

- OneLake **blob** operations (e.g., `file_list` without a path) may succeed with `200 OK`
- OneLake **DFS** operations (e.g., `directory_create`, `upload_file`) fail with `403 Forbidden`
- The same Service Principal works correctly when used from Python scripts or other tools outside VS Code
- Fabric REST API operations (e.g., `item_create`) may also fail with `401 Unauthorized`

#### Root Cause

When running inside VS Code, the `VSCODE_PID` environment variable is automatically set for all child processes. The Azure MCP Server's credential chain detects this variable and reorders authentication to prioritize `VisualStudioCodeCredential` (the account signed into VS Code) over other credentials like `AzureCliCredential`.

This means even if you have logged in via `az login --service-principal`, the MCP Server will use your VS Code account's token instead. If that account lacks the required data plane permissions on the target resource, operations will fail with 403.

The credential chain when `VSCODE_PID` is detected becomes:

```
VisualStudioCodeCredential → EnvironmentCredential → VisualStudioCredential → AzureCliCredential → ...
```

#### Resolution

Set the `AZURE_TOKEN_CREDENTIALS` environment variable to explicitly use `AzureCliCredential`, bypassing the VS Code credential prioritization:

**Windows (User-level, persistent):**

```powershell
[System.Environment]::SetEnvironmentVariable('AZURE_TOKEN_CREDENTIALS', 'AzureCliCredential', 'User')
```

**macOS/Linux:**

```bash
# Add to ~/.bashrc, ~/.zshrc, or equivalent
export AZURE_TOKEN_CREDENTIALS=AzureCliCredential
```

> [!IMPORTANT]
> After setting this environment variable, you must **fully close and reopen VS Code** (not just reload the window). The `Developer: Reload Window` command reuses the same VS Code process, which was started before the new environment variable was set. Only a complete restart creates a new process that inherits the updated environment.

For more details on available credential options, see [Controlling Authentication Methods with AZURE_TOKEN_CREDENTIALS](#controlling-authentication-methods-with-azure_token_credentials).

### Controlling Authentication Methods with AZURE_TOKEN_CREDENTIALS

The Azure Identity SDK supports fine-grained control over which authentication methods are attempted through the `AZURE_TOKEN_CREDENTIALS` environment variable. This can help resolve authentication issues by excluding problematic credential types or focusing on specific authentication methods.

#### Exclude Credential Categories

To use only **production credentials** (Environment, Azure Pipelines when configured, Workload Identity, Managed Identity), set:
```bash
AZURE_TOKEN_CREDENTIALS=prod
```

To use only **development credentials** (Visual Studio, Visual Studio Code, Azure CLI, Azure PowerShell, Azure Developer CLI), set:
```bash
AZURE_TOKEN_CREDENTIALS=dev
```

When `prod` is used, the credential chain becomes:
```
Environment → Azure Pipelines (when configured) → Workload Identity → Managed Identity
```
**Note:** `InteractiveBrowserCredential` is NOT added as fallback. Authentication will fail fast if none of these credentials are available.

When `dev` is used, the credential chain becomes:
```
Visual Studio → Visual Studio Code → Azure CLI → Azure PowerShell → Azure Developer CLI → InteractiveBrowserCredential
```
**Note:** `InteractiveBrowserCredential` IS added as fallback for development scenarios.

#### Use Specific Credentials Only

To use only a specific credential type, set `AZURE_TOKEN_CREDENTIALS` to the name of a single credential:

```bash
# Use only Azure CLI credential
AZURE_TOKEN_CREDENTIALS=AzureCliCredential

# Use only Visual Studio Code credential
AZURE_TOKEN_CREDENTIALS=VisualStudioCodeCredential

# Use only Environment credential (for CI/CD scenarios)
AZURE_TOKEN_CREDENTIALS=EnvironmentCredential

# Use an Azure Pipelines workload identity service connection
AZURE_TOKEN_CREDENTIALS=AzurePipelinesCredential

# Use only Interactive Browser credential
AZURE_TOKEN_CREDENTIALS=InteractiveBrowserCredential

# Use only Managed Identity credential (for Azure-hosted apps)
AZURE_TOKEN_CREDENTIALS=ManagedIdentityCredential
```

**Important:** When using a specific credential name, `InteractiveBrowserCredential` is NOT added as fallback (except when explicitly requesting `InteractiveBrowserCredential`). Authentication will fail fast if the specified credential is unavailable. This ensures production scenarios (like Azure Web Apps with Managed Identity) fail immediately rather than attempting interactive browser authentication.

**Available credential names:**
- `AzureCliCredential`
- `AzureDeveloperCliCredential`
- `AzurePowerShellCredential`
- `AzurePipelinesCredential`
- `EnvironmentCredential`
- `InteractiveBrowserCredential`
- `ManagedIdentityCredential`
- `VisualStudioCodeCredential`
- `VisualStudioCredential`
- `WorkloadIdentityCredential`

#### Using Managed Identity in Azure

For Azure-hosted applications (Web Apps, Function Apps, Container Apps, AKS, etc.), use Managed Identity:

```bash
# For System-Assigned Managed Identity
AZURE_TOKEN_CREDENTIALS=prod
# or
AZURE_TOKEN_CREDENTIALS=ManagedIdentityCredential

# For User-Assigned Managed Identity, also set:
AZURE_CLIENT_ID=<your-managed-identity-client-id>
```

The `AZURE_CLIENT_ID` environment variable specifies which User-Assigned Managed Identity to use. If not set, System-Assigned Managed Identity will be used.

### Primary Access Token from Wrong Issuer

When running Azure MCP Server in the **VS Code context**, you may encounter an authentication error like:

```
Authenticate: Bearer authorization_uri="https://login.windows.net/<Tenant>",
error="invalid_token",
error_description="The primary access token is from the wrong issuer.
It must match the tenant associated with this subscription.
Please use correct authority to get the token."
```

#### Why This Happens
VS Code may default to a tenant different from the one associated with your Azure subscription. When the MCP Server requests a token, the issuer in that token must match the subscription's tenant. If they don't match, the request fails.

#### Resolution
Specify the preferred tenant in your **VS Code global `settings.json`** file.

**Steps:**
1. Determine your correct **Tenant ID**:
   ```bash
   az account show --query tenantId -o tsv
   ```
2. Add the following setting to the VS Code global settings file:

   **Stable (GA) VS Code**
   `~/AppData/Roaming/Code/User/settings.json` (Windows)
   `~/Library/Application Support/Code/User/settings.json` (macOS)
   `~/.config/Code/User/settings.json` (Linux)

   **Insiders VS Code**
   `~/AppData/Roaming/Code - Insiders/User/settings.json` (Windows)
   `~/Library/Application Support/Code - Insiders/User/settings.json` (macOS)
   `~/.config/Code - Insiders/User/settings.json` (Linux)

   ```jsonc
   "@azure.argTenant": "<Tenant-Id-of-the-preferred-tenant>"
   ```

3. Restart VS Code and the Azure MCP Server.

**Example:**
```json
{
  "@azure.argTenant": "11111111-2222-3333-4444-555555555555"
}
```

This ensures tokens are requested for the correct authority, matching the subscription's tenant, and resolves the `invalid_token` issuer mismatch.


### Network and Firewall Restrictions

Azure MCP Server requires network connectivity to Azure services and authentication endpoints. In enterprise environments with strict network controls, additional configuration may be needed.

#### Common Network Issues

1. **Corporate Firewall Blocking Azure Endpoints**
   - Authentication fails with connection timeout errors
   - Unable to reach `login.microsoftonline.com` or `management.azure.com`

2. **Proxy Server Configuration**
   - HTTP/HTTPS proxy not configured for Azure MCP Server
   - Corporate proxy certificates not trusted

3. **Private Endpoint Connectivity**
   - Azure MCP Server rejects outgoing requests to private and reserved destination addresses by default, even when VPN or ExpressRoute routing is available
   - Private endpoint DNS resolution can therefore produce an intentional SSRF-protection error instead of a connectivity error

#### Working with Network Administrators

**Essential Information to Provide:**

1. **Required Endpoints for Authentication:**
   ```
   login.microsoftonline.com:443
   login.windows.net:443
   management.azure.com:443
   graph.microsoft.com:443
   ```

2. **Resource-Specific Endpoints:**
   ```
   Storage: *.blob.core.windows.net:443, *.table.core.windows.net:443
   Key Vault: *.vault.azure.net:443
   Cosmos DB: *.documents.azure.com:443
   Service Bus: *.servicebus.windows.net:443
   ```

3. **Proxy Configuration (if applicable):**
   ```bash
   # Set these environment variables if using a corporate proxy
   export HTTP_PROXY=http://proxy.company.com:8080
   export HTTPS_PROXY=http://proxy.company.com:8080
   export NO_PROXY=localhost,127.0.0.1
   ```

**Security warning:** The server selects one explicit outgoing proxy in `ALL_PROXY`,
`HTTPS_PROXY`, then `HTTP_PROXY` order and applies it to both HTTP and HTTPS requests.
Requests actually routed through that proxy omit transport-level DNS/IP checks because
the trusted proxy becomes the network boundary. Requests excluded by `NO_PROXY` use the
protected direct route and retain those checks. When none of those settings selects a
proxy, `.NET`'s `HttpClient.DefaultProxy` supplies environment, operating-system, PAC,
and bypass rules with the same behavior. Use only trusted proxies with restricted network
access; endpoint validation remains independently active, including public-target validation
of the original destination's IPs.

```mermaid
flowchart TD
    A[Outgoing HTTP request] --> B{Is an explicit ALL_PROXY,<br/>HTTPS_PROXY, or HTTP_PROXY configured?}
    B -- Yes --> C{Does destination match NO_PROXY?}
    C -- Yes --> D[Connect through the protected direct route]
    C -- No --> E[Connect through the explicit proxy]
    D --> J[SAFE: Transport IP address filtering is used]
    E --> F[WARNING: Transport IP address filtering is not used]
    B -- No --> G{Is the system proxy or a PAC rule applicable for this destination?}
    G -- Yes --> H[Connect through the system proxy or PAC rule]
    H --> F
    G -- No --> I[Connect directly to destination]
    I --> J[SAFE: Transport IP address filtering is used]
```

`NO_PROXY` changes whether an outgoing request is sent through the selected explicit
proxy. Matching destinations use the protected direct route, so transport IP address
filtering remains enabled. System and PAC rules are also evaluated per destination,
with filtering enabled whenever their initial routing decision selects no proxy, subject
to the dynamic-rule limitation described below.

**Known limitation:** System and PAC proxy rules are evaluated once to select the protected
direct or proxy transport, and the selected proxy transport evaluates the same rules again
when connecting. If a dynamic proxy configuration changes its answer between those evaluations,
routing can differ from the initial security decision. In particular, if the first evaluation
selects a proxy but the later evaluation bypasses it, the resulting direct connection uses the
proxy-designated transport and does not receive direct-route DNS/IP filtering. Use only trusted,
stable system and PAC proxy configurations whose routing decision for a destination does not
change during a request.

#### Troubleshooting Network Connectivity

**Test basic connectivity:**
```bash
curl -I https://login.microsoftonline.com
curl -I https://management.azure.com
```

**Check private endpoint DNS resolution:**
```bash
# Private endpoints normally resolve to a private IP such as 10.x.x.x.
# Azure MCP Server intentionally rejects that destination by default.
nslookup mystorageaccount.blob.core.windows.net
```

**Temporarily allow a trusted private endpoint in server mode:**
```bash
azmcp server start \
  --dangerously-disable-ssrf-protections-by-namespace storage
```

`--dangerously-disable-ssrf-protections-by-namespace` is available only on
`server start`. Use the tool's original top-level namespace, such as `storage`,
`keyvault`, `appconfig`, or `acr`; repeat the option for multiple namespaces.
The special value `ALL` disables protection for every resolved tool namespace.
This option disables both endpoint validation and transport-level private-address
checks for those tools, so use it only temporarily in a fully trusted environment.
Direct CLI commands do not establish a tool namespace context and cannot use this
override; they remain protected. A trusted outgoing proxy is an alternative when it
actually routes the destination because proxy routing takes precedence over transport-level
DNS/IP protection. Endpoint validation remains active unless a namespace override also
disables it.

**Verify certificate trust:**
```bash
openssl s_client -connect login.microsoftonline.com:443 \
  -servername login.microsoftonline.com
```

**Private endpoint network access options:**
- VPN connection to the corporate network
- ExpressRoute connectivity
- Point-to-site VPN configuration
- Bastion host or jump server access

These options provide network routing but do not by themselves allow Azure MCP Server
to send requests to private addresses. Use server mode with the narrowest temporary
namespace override, or a trusted outgoing proxy that routes the destination, when private
endpoint access is required.

#### Questions to Ask Your Network Administrator

- Are there firewall rules blocking outbound HTTPS traffic to Azure endpoints?
- Is a corporate proxy server required for internet access?
- Are there Conditional Access policies affecting network access?
- Do Azure resources use private endpoints that require VPN access?
- Are corporate CA certificates properly installed and trusted?

### Enterprise Environment Scenarios

Many enterprise environments have additional security controls that can affect Azure MCP Server authentication and operation.

#### Service Principal Authentication for Restricted Environments

In environments where interactive authentication isn't suitable or allowed:

1. **Request Service Principal Creation:**
   Ask your Azure administrator to create a service principal with this information:
   ```
   Application Name: Azure MCP Server - [Your Name/Team]
   Required Permissions:
   - Reader role at subscription/resource group level
   - Data plane roles for specific resources (e.g., Storage Blob Data Reader)
   Justification: Development/testing with Azure MCP Server
   ```

2. **Configuration:**
   Once created, configure these environment variables:
   ```bash
   export AZURE_CLIENT_ID="service-principal-client-id"
   export AZURE_CLIENT_SECRET="service-principal-secret"
   export AZURE_TENANT_ID="your-tenant-id"
   ```

3. **Certificate-Based Authentication (Preferred):**
   For enhanced security, request certificate-based authentication:
   ```bash
   export AZURE_CLIENT_ID="service-principal-client-id"
   export AZURE_CLIENT_CERTIFICATE_PATH="/path/to/certificate.pem"
   export AZURE_TENANT_ID="your-tenant-id"
   ```

#### Conditional Access Policy Compliance

Organizations may enforce Conditional Access policies that affect authentication:

**Common Policy Requirements:**
- Device compliance (Azure AD joined devices)
- Multi-factor authentication (MFA)
- Location-based restrictions
- Application-specific controls

**Working with Identity Administrators:**

1. **Check Policy Impact:**

   Questions to ask:
   - Are there Conditional Access policies affecting my authentication?
   - Is my device compliant with organizational policies?
   - Do I need to use a specific authentication method?
   - Can I get an exception for development scenarios?

2. **Policy Compliance Steps:**
   - Ensure your device is Azure AD joined or hybrid joined
   - Complete device compliance enrollment if required
   - Use compliant authentication methods (avoid saved credentials in non-compliant browsers)
   - Connect from approved network locations if location policies exist

#### Resource Access in Locked-Down Environments

When resources are heavily restricted:

1. **Minimum Required Information to Gather:**

   **Resource Details:**
   - Resource names and types
   - Resource group and subscription
   - Whether private endpoints are used
   - Network restrictions (IP allowlists, VNet integration)

   **Access Requirements:**
   - Required RBAC roles
   - Network access requirements
   - Authentication method preferences

2. **Escalation Path:**

   **Level 1: Resource Administrator**
   - Resource-specific permissions
   - RBAC role assignments

   **Level 2: Network Administrator**
   - Firewall rules and network access
   - Private endpoint connectivity

   **Level 3: Identity Administrator**
   - Conditional Access policies
   - Service principal creation

### Azure Cosmos DB (RBAC for SQL Data Plane)

Azure Cosmos DB supports data plane access via Microsoft Entra ID (RBAC). If key-based authentication is disabled (recommended), grant a Microsoft Entra user or service principal a built-in data role at the Cosmos account scope.

**Prerequisites:**
- Azure CLI installed (`az version`)
- Logged in to the correct tenant/subscription (`az login`)
- Resource group and account name for the Cosmos DB account

**Built-in roles:**

| Role | Role ID | Access |
|---|---|---|
| Data Reader | `00000000-0000-0000-0000-000000000001` | Read-only |
| Data Contributor | `00000000-0000-0000-0000-000000000002` | Read/write |

**PowerShell — assign Data Contributor to a user:**

```powershell
$user = 'user@contoso.com'
$resourceGroup = 'rg-name'
$account = 'cosmos-account-name'

$resourceId = az cosmosdb show -g $resourceGroup -n $account --query "id" -o tsv

$roleId = az cosmosdb sql role definition show -a $account -g $resourceGroup `
  -i 00000000-0000-0000-0000-000000000002 --query id -o tsv

$principalId = az ad user show --id $user --query 'id' -o tsv

az cosmosdb sql role assignment create `
  --resource-group $resourceGroup `
  --account-name $account `
  --principal-id $principalId `
  --role-definition-id $roleId `
  --scope $resourceId
```

**Bash — assign Data Reader to a service principal:**

```bash
spAppId="00000000-0000-0000-0000-000000000000" # replace with your app (client) ID
resourceGroup="rg-name"
account="cosmos-account-name"

resourceId=$(az cosmosdb show -g "$resourceGroup" -n "$account" --query id -o tsv)

roleId=$(az cosmosdb sql role definition show -a "$account" -g "$resourceGroup" \
  -i 00000000-0000-0000-0000-000000000001 --query id -o tsv)

principalId=$(az ad sp show --id "$spAppId" --query id -o tsv)

az cosmosdb sql role assignment create \
  --resource-group "$resourceGroup" \
  --account-name "$account" \
  --principal-id "$principalId" \
  --role-definition-id "$roleId" \
  --scope "$resourceId"
```

**Notes:**
- Scope can be narrowed to database or container level if needed.
- RBAC propagation may take several minutes after assignment.
- Authenticate via a supported credential (for example, `az login`) before using Cosmos DB tools in Azure MCP.

### Working with Administrators

When escalating authentication or access issues, provide the following information to speed up resolution.

#### Information to Provide

**To your resource administrator:**
```
Application name: Azure MCP Server
Required roles: resource-specific data plane roles
  - Storage:     Storage Blob Data Reader / Contributor / Owner
  - Cosmos DB:   Cosmos DB Built-in Data Reader / Contributor
  - Key Vault:   Key Vault Secrets User / Crypto User
  - Service Bus: Azure Service Bus Data Receiver / Sender
Scope: subscription / resource group / specific resource
Principal: your user account or service principal
```

**To your network administrator:**
```
Required endpoints (outbound HTTPS/443):
  - login.microsoftonline.com
  - login.windows.net
  - management.azure.com
  - graph.microsoft.com

Resource-specific endpoints:
  - Storage:     *.blob.core.windows.net, *.table.core.windows.net
  - Key Vault:   *.vault.azure.net
  - Cosmos DB:   *.documents.azure.com
  - Service Bus: *.servicebus.windows.net
```

**To your identity administrator:**
```
Issue: Conditional Access policy may be blocking authentication
Device compliance status: [provide your device status]
Authentication method: Azure MCP Server uses Azure Identity SDK
                       with DefaultAzureCredential chain
Affected tenant: [your tenant ID]
```

#### Escalation Path

| Level | Administrator | Handles |
|---|---|---|
| 1 | Resource administrator | RBAC role assignments, resource-specific permissions |
| 2 | Network administrator | Firewall rules, private endpoints, proxy configuration |
| 3 | Identity administrator | Conditional Access policies, service principal creation |

#### Questions to Ask

**Resource administrator:**
- Is local authentication disabled on this resource?
- What RBAC roles are available for data plane access?
- Should I use user authentication or a service principal?

**Network administrator:**
- Are there firewall rules blocking outbound HTTPS to Azure endpoints?
- Is a corporate proxy required for internet access?
- Do resources use private endpoints that require VPN access?
- Are corporate CA certificates properly installed and trusted?

**Identity administrator:**
- Are there Conditional Access policies affecting my authentication?
- Is my device compliant with organizational policies?
- Can I get an exception for development scenarios?
- Do I need to use a specific authentication method?

### AADSTS500200 error: User account is a personal Microsoft account

This error occurs when trying to authenticate with a personal Microsoft account (@hotmail.com, @outlook.com, @live.com, @gmail.com, etc.) against Azure resources.

#### Why This Happens

Azure MCP Server uses the Azure Identity SDK's `DefaultAzureCredential` for authentication, which requires **Microsoft Entra ID** credentials to access Azure resources. Personal Microsoft accounts use a different authentication system that isn't compatible with Azure resource access patterns.

See the [Authentication guide](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md) for detailed information about supported authentication methods.

#### Resolution Options

**Option 1: Use an Organizational Account (Recommended)**
- Switch to a work or school account that's part of a Microsoft Entra ID tenant
- Contact your organization's IT administrator to gain access to your company's Azure subscription

**Option 2: Request Access to Existing Azure Subscription**
- Ask your organization to add your work account to their Azure subscription
- Learn more: [Add organization users and manage access](https://learn.microsoft.com/azure/devops/organizations/accounts/add-organization-users?view=azure-devops&tabs=browser)

**Option 3: Create a New Azure Subscription with Entra ID Tenant**
- Create a new Azure subscription, which automatically creates a Microsoft Entra ID tenant
- This gives you full control but requires setting up your own Azure environment
- Learn more: [Associate or add an Azure subscription to your Microsoft Entra tenant](https://learn.microsoft.com/entra/fundamentals/how-subscriptions-associated-directory)

**Option 4: Create a Microsoft Entra ID Tenant for Your Personal Account**
- If you must use a personal account, create a new Microsoft Entra ID tenant first
- Then associate your Azure subscription with this tenant
- Learn more:
  - [Quickstart: Create a new tenant in Microsoft Entra ID](https://learn.microsoft.com/entra/fundamentals/create-new-tenant)
  - [Set up a new Microsoft Entra tenant](https://learn.microsoft.com/entra/identity-platform/quickstart-create-new-tenant)

#### Next Steps
1. Choose the option that best fits your scenario
2. Complete the authentication setup as described in the [Authentication guide](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md)
3. Verify access by running `az account show` to confirm you're authenticated with the correct account type

### MCPB (MCP Bundle) Installation Issues

#### Error: Bundle fails to open in Claude Desktop

1. **Ensure Claude Desktop is installed and up to date**: Download the latest version from [claude.com/download](https://claude.com/download).
2. **Download the correct platform bundle**: Verify you downloaded the `.mcpb` file matching your operating system and architecture from the [GitHub Releases](https://github.com/microsoft/mcp/releases?q=Azure.Mcp.Server-) page.
3. **Uninstall and reinstall the Azure MCP Server MCPB**:
   1. In Claude Desktop, open the hamburger menu on the top left:
   2. Go to **File** > **Settings** > **Extensions**
   3. Click on the three dots button (`...`) on the right of the Azure MCP Server extension and select **Uninstall**.
   4. After uninstalling, try installing the correct MCP Bundle by dragging the `.mcpb` file into the Claude Desktop window.

### Platform Package Installation Issues

The Azure MCP wrapper automatically installs the correct platform-specific package when needed. However, if you encounter persistent errors about missing platform packages (e.g., `@azure/mcp-linux-x64`, `@azure/mcp-win32-x64`, `@azure/mcp-darwin-x64`), this may indicate network connectivity issues or permission problems.

#### Error Examples:
- `Failed to load platform specific package '@azure/mcp-linux-x64'`
- `Cannot find module '@azure/mcp-linux-x64'`
- `'@azure/mcp-linux-x64' module is missing`

#### Resolution Steps:

**First, ensure you have the latest VS Code version** (v1.101 or later), as older versions may cause compatibility issues with the Azure MCP Server on Ubuntu systems.

**The wrapper will attempt automatic installation first.** If auto-installation fails, try these manual steps:

1. **Clear npm cache and reinstall:**
   ```bash
   npm cache clean --force
   npm uninstall -g @azure/mcp
   npm install -g @azure/mcp@latest
   ```

2. **If using npx, clear the cache:**
   ```bash
   npx clear-npx-cache
   npx -y @azure/mcp@latest server start
   ```

3. **Manually install the platform package:**
   ```bash
   npm install @azure/mcp-linux-x64@latest  # Linux x64
   npm install @azure/mcp-darwin-x64@latest # macOS x64
   npm install @azure/mcp-win32-x64@latest  # Windows x64
   ```

4. **Check your internet connection and try again**

5. **Verify Node.js and npm versions:**
   ```bash
   node --version  # Should be an active LTS version
   npm --version
   ```

#### Common Causes of Auto-Installation Failure:
- **Network connectivity issues** during package installation
- **Permission problems** preventing npm from installing packages
- **Corporate firewall/proxy** blocking npm registry access
- **Disk space issues** preventing package extraction
- **npm cache corruption** preventing proper package resolution

#### For Enterprise Users:
If you're behind a corporate firewall, you may need to:
- Configure npm proxy settings
- Whitelist npm registry domains (`*.npmjs.org`, `registry.npmjs.org`)
- Work with IT to ensure npm can download packages

### Using Azure Entra ID with Docker

To use Azure Entra ID with the Docker image update the MCP client configuration to use `--volume` rather than `--env-file`.  The value for `--volume` is a mapping from the host machine's `.azure` folder to the corresponding `.azure` directory in the container.

1. On the host machine, log into Azure via Azure CLI.
2. Update MCP client configuration to point to the user's `.azure` folder.
   ```json
      {
         "mcpServers": {
            "Azure MCP Server": {
               "command": "docker",
               "args": [
                  "run",
                  "-i",
                  "--rm",
                  "--volume",
                  "~/.azure:/root/.azure",
                  "mcr.microsoft.com/azure-sdk/azure-mcp:latest"
               ]
            }
         }
      }
   ```

#### For Windows Users

On Windows, Azure CLI stores credentials in an encrypted format that cannot be accessed from within Docker containers. On Linux and Mac, credentials are stored as plain JSON files that can be shared with containers. Consequently, mapping the `.azure` directory from the user profile to the container will not work on Windows. A workaround is to use WSL to log into the Azure CLI and then map that to the Docker container. There is an open issue to address this (https://github.com/Azure/azure-sdk-for-net/issues/19167).

1. In a WSL console
   ```bash
   mkdir /mnt/c/users/<username>/.azure-wsl
   AZURE_CONFIG_DIR=/mnt/c/users/<username>/.azure-wsl
   az login
   ```
2. Update MCP client configuration to point that folder.
   ```json
      {
         "mcpServers": {
            "Azure MCP Server": {
               "command": "docker",
               "args": [
                  "run",
                  "-i",
                  "--rm",
                  "--volume",
                  "C:\\users\\<username>\\.azure-wsl:/root/.azure",
                  "mcr.microsoft.com/azure-sdk/azure-mcp:latest"
               ]
            }
         }
      }
   ```

## Sovereign Cloud Support

For configuration options, see the [Sovereign Cloud Support](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md#sovereign-cloud-support) section in the README.

### Authentication Failures

Authentication against a sovereign cloud most commonly fails because the local tooling is still authenticated against the public cloud. Before starting the server, switch your tools to the target cloud:

```bash
# Azure CLI
az cloud set --name AzureChinaCloud
az login

# Azure PowerShell
Connect-AzAccount -Environment AzureChinaCloud

# Azure Developer CLI
azd config set cloud.name AzureChinaCloud
azd auth login
```

If authentication still fails after switching clouds, check the following:

- **Wrong tenant** — Sovereign cloud tenants are separate from the public cloud. Confirm the tenant ID belongs to your sovereign cloud subscription:
  ```bash
  az account show --query tenantId -o tsv
  ```

- **Wrong cloud name** — An unrecognized value falls back to the public cloud silently. Verify the value you passed to `--cloud` or `AZURE_CLOUD` matches a supported alias. See the [README](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md#sovereign-cloud-support) for the full list.

- **Network connectivity** — Sovereign clouds use different authority hosts. Confirm you can reach the correct endpoint:
  | Cloud | Authority Host |
  |-------|----------------|
  | Azure China Cloud | `https://login.chinacloudapi.cn` |
  | Azure US Government | `https://login.microsoftonline.us` |

#### Sovereign cloud in Remote (using Azure Container Apps)

When authenticating in remote, the following environment variables need to be set on the container:

- AZURE_CLOUD
- AzureAd__ClientCredentials__0__TokenExchangeUrl

If encountering authentication issues in remote, verify these environment variables are set correctly.
For more information, see the [azd templates](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/azd-templates/README.md).

## Remote MCP Server

Azure MCP Server supports being deployed as a Remote MCP Server using HTTP transport. Detailed setup instructions on how to self-host the Azure MCP server can be found here:

- [Azure MCP Server - Azure Container Apps with Microsoft Foundry agent](https://github.com/Azure-Samples/azmcp-foundry-aca-mi/blob/main/README.md)
- [Azure MCP Server - Azure Container Apps with Copilot Studio agent](https://github.com/Azure-Samples/azmcp-copilot-studio-aca-mi/blob/main/README.md)

### HostAccessDeniedException: Host access is not allowed

`HostAccessDeniedException` means a tool attempted to read or write the server's filesystem,
read host environment information (including special folder paths), or start a host process
when the server's host-access policy prohibits that operation. HTTP transport denies these
tool-time operations to isolate remote callers from the server host. Command base classes
report this policy denial as `403 Forbidden`; the exception type may also appear in logs or error details.

This is not an Azure RBAC or operating-system file permission error. Running `az login`,
granting additional Azure roles, or changing filesystem permissions will not remove the restriction.

- Provide required values explicitly instead of relying on host defaults. For example, pass
  `subscription` when calling a subscription-scoped tool over HTTP; the server does not read
  the host's Azure CLI profile or `AZURE_SUBSCRIPTION_ID` for tool defaults.
- For operations that require local files or external programs, run the tool locally using
  stdio, or use a remote-capable tool that does not require host access.
- Tool developers should use the injected host services and respect their access checks.
  Do not bypass the policy with direct filesystem, environment, or process APIs.

### TLS Termination and HTTPS

The Azure MCP Server binds to HTTP (not HTTPS), delegating TLS termination to the platform's reverse proxy or ingress controller — the recommended pattern for production deployments on Azure.

| Hosting Platform | How HTTPS Works |
|---|---|
| **Azure Container Apps** | The built-in ingress proxy terminates TLS and exposes an HTTPS FQDN, even for internal-only apps. Microsoft [recommends this pattern](https://learn.microsoft.com/azure/container-apps/ingress-overview) over end-to-end TLS into the container. |
| **Azure App Service** | Provides HTTPS endpoints via `*.azurewebsites.net` automatically. Custom domains support managed certificates or bring your own certificate. |
| **AKS** | HTTPS is configured via an ingress controller (e.g., NGINX, Application Gateway) with TLS termination at the ingress layer. |

This follows the standard pattern for `ASP.NET` workloads on Azure — the application handles business logic while the platform handles transport security, certificate provisioning, and rotation.

> [!NOTE]
> If you are self-hosting outside Azure without a reverse proxy, you must either place a TLS-terminating proxy (such as NGINX, Caddy, or Envoy) in front of the server, or configure Kestrel for HTTPS directly.

### HTTPS redirection issues

In some environments, HTTPS redirection is not needed and may need to be disabled. HTTPS redirection can be opted-out by using the `AZURE_MCP_DANGEROUSLY_DISABLE_HTTPS_REDIRECTION` environment variable.

```bash
export AZURE_MCP_DANGEROUSLY_DISABLE_HTTPS_REDIRECTION=false
```

### OAuth metadata discovery behind a reverse proxy

A client (e.g., VS Code) that is not pre-configured with authorization details may fetch [OAuth Protected Resource Metadata](https://datatracker.ietf.org/doc/html/rfc9728) from the Azure MCP Server to discover them.

Clients may fail to complete authorization when the server is behind a TLS-terminating reverse proxy (e.g., Azure Container Apps). The proxy forwards requests as http, which causes one of these symptoms:

- Without `McpServer:Resource`, the server advertises http authorization URLs in its OAuth Protected Resource Metadata, causing a scheme mismatch that breaks the authorization flow.
- With `McpServer:Resource`, requests to the metadata URL (for example, `/.well-known/oauth-protected-resource/mcp`) return `404` because the request scheme does not match the configured `https` resource.

To fix this, set `AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS`. Without `McpServer:Resource`, the server reads the client's original scheme from the `X-Forwarded-Proto` header. With `McpServer:Resource`, the server serves the metadata endpoint by path and advertises the configured public metadata URL. Use this setting only when the server is reachable solely through a trusted proxy:

```bash
export AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS=true
```


### AADSTS9010010 when signing in to a remote server using CIMD

**What to check:** Compare the [RFC 8707](https://www.rfc-editor.org/rfc/rfc8707) `resource` parameter and requested scopes with the server's app registration. Clients may use the `resource` and `scopes_supported` values from the server's protected resource metadata. Check that the resource exactly matches an Application ID URI and that the scope is exposed by the app registration. Pay attention to trailing-slash differences, such as `https://mcp.contoso.com` versus `https://mcp.contoso.com/`. These checks may identify configuration issues, but do not establish the cause of the error.

**Troubleshooting:**
1. Inspect the metadata the server advertises, for example `curl https://<server-host>/.well-known/oauth-protected-resource/mcp` when the endpoint path is `/mcp`.
2. Set `McpServer__Resource` to the exact MCP endpoint URI that clients use and configure the same value as an Application ID URI of the server's app registration. Its path also determines the MCP route.
3. Ensure the app registration exposes `Mcp.Tools.ReadWrite`. The server derives the advertised scope from `McpServer__Resource`; there is no separate `ScopesSupported` setting.
4. Prefer a non-root endpoint such as `/mcp` so the resource URI has an unambiguous path.

For setup steps, see [Protected Resource Metadata and Endpoint Configuration](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md#protected-resource-metadata-and-endpoint-configuration).

### Common Issues

#### 401 Unauthorized - Missing incoming authentication configuration

**Causes:** Missing incoming authentication settings, resulting in `IDX10204` errors or an empty tenant in OAuth metadata (`https://login.microsoftonline.com//v2.0`).

**Resolution:** Set these environment variables on the server container, then restart:

| Environment variable | Value |
|---|---|
| `AzureAd__Instance` | `https://login.microsoftonline.com/` (use your cloud's login endpoint for sovereign clouds). |
| `AzureAd__TenantId` | The MCP server app registration's tenant ID. |
| `AzureAd__ClientId` | The MCP server app registration's client ID, not the managed identity's client ID. |

**Important:** `AZURE_TENANT_ID` and `AZURE_CLIENT_ID` do not configure incoming authentication. Keep incoming authentication enabled.

**Setup reference:** [Container configuration](https://github.com/Azure-Samples/azmcp-foundry-aca-mi/blob/main/infra/modules/aca-infrastructure.bicep#L98) and [app registration](https://github.com/Azure-Samples/azmcp-foundry-aca-mi/blob/main/infra/modules/entra-app.bicep). The incoming-auth settings also apply to AKS.

#### 401 Unauthorized - Invalid Token

**Causes:** Token expired, wrong audience, or missing bearer token.

**Resolution:**
1. Verify token acquisition:
   ```bash
   az account get-access-token --resource api://<your-client-id>
   ```

2. Validate token claims at [jwt.ms](https://jwt.ms):
   - `aud`: Must match server's ClientId
   - `tid`: Must match server's TenantId
   - `scp`: Must include `Mcp.Tools.ReadWrite`

#### 403 Forbidden - Insufficient Permissions

**Causes:** Missing scope/app role or user not assigned to application.

**Resolution:**
1. For delegated permissions, check scope in token:
   ```bash
   az ad app permission admin-consent --id <client-id>
   ```

2. Verify user assignment in Azure Portal:
   - Entra ID → Enterprise Applications → [Your App] → Users and groups

#### OBO Token Exchange Failures

**Causes:** Server app missing API permissions or client token lacks scopes.

**Resolution:**
1. Grant Azure Management API permissions:
   ```bash
   az ad app permission add \
     --id <server-client-id> \
     --api https://management.azure.com/ \
     --api-permissions user_impersonation=Scope

   az ad app permission admin-consent --id <server-client-id>
   ```

2. Add `knownClientApplications` to server's app manifest:
   ```json
   {
     "knownClientApplications": ["<client-app-id>"]
   }
   ```

#### Azure Service Access Denied

**Causes:** Missing RBAC permissions on Azure resources.

**Resolution:**

**For OBO (per-user):**
```bash
az role assignment create \
  --assignee user@domain.com \
  --role "Storage Blob Data Reader" \
  --scope /subscriptions/<sub-id>/resourceGroups/<rg>
```

**For Hosting Environment (managed identity):**
```bash
IDENTITY_ID=$(az webapp identity show \
  --name <app-name> \
  --resource-group <rg> \
  --query principalId -o tsv)

az role assignment create \
  --assignee $IDENTITY_ID \
  --role Reader \
  --scope /subscriptions/<sub-id>
```

## Logging and Diagnostics

### Logging

The Azure MCP Server is instrumented using the .NET [EventSource](https://learn.microsoft.com/dotnet/api/system.diagnostics.tracing.eventsource) to emit detailed information. Logging follows the pattern of marking operation start, completion, and exceptions. These logs are invaluable for diagnosing Azure MCP Server issues.

Server logs can be obtained by capturing events for provider "Microsoft-Extensions-Logging".

#### Support Logging

For troubleshooting scenarios, you can enable detailed debug-level logging using the `--dangerously-write-support-logs-to-dir` option. This option creates log files with automatically-generated timestamps (e.g., `azmcp_20251202_143052.log`) in the specified folder, ensuring logs are written locally and not accidentally sent over the network.

> [!WARNING]
> Support logging may include sensitive information. Use with extreme caution and only when requested by support.

> [!NOTE]
> When support logging is enabled, all telemetry is automatically disabled to prevent sensitive debug information from being sent to telemetry endpoints.

**Example configuration in mcp.json:**

```json
{
  "servers": {
    "Azure MCP Server (Support Mode)": {
      "type": "stdio",
      "command": "npx",
      "args": [
        "-y",
        "@azure/mcp@latest",
        "server",
        "start",
        "--dangerously-write-support-logs-to-dir",
        "/path/to/logs"
      ]
    }
  }
}
```

**Command-line usage:**

```bash
azmcp server start --dangerously-write-support-logs-to-dir /path/to/logs
```

The log files will be created with timestamp-based names (e.g., `azmcp_20251202_143052.log`) and will contain detailed debug-level information that can help diagnose issues with the Azure MCP Server.

#### Collecting logs with dotnet-trace

`dotnet-trace` is a cross-platform CLI for collecting .NET Core traces:

1. Install [dotnet-trace](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace)
2. Find the process ID for the server (azmcp.exe)
3. Run: `dotnet-trace collect -p {your-process-id} --providers 'Microsoft-Extensions-Logging:4:5'`
4. Collect the trace
5. A `.nettrace` file will be output

On Windows, use [PerfView](https://github.com/Microsoft/perfview) to visualize the `.nettrace` file. On other operating systems, use third-party tools.

For more information, see: [Logging in .NET Core and ASP.NET Core: Event Source](https://learn.microsoft.com/aspnet/core/fundamentals/logging#event-source) and [Well-known event providers in .NET](https://learn.microsoft.com/dotnet/core/diagnostics/well-known-event-providers)

#### Collecting logs with VS Code

By default, VS Code logs informational, warning, and error level messages. To get detailed interaction information:

1. Open Command Palette (Ctrl+Shift+P)
2. Search for "MCP: List Servers"
3. Select "Azure MCP Server"
4. Select "Show Output"
5. Examine the "Output" window in VS Code
6. Select "MCP: Azure MCP Server" from the dropdown menu
7. Click "Set Log Level..." and choose "Trace" or "Debug"

#### Collecting logs with PerfView

[PerfView](https://github.com/Microsoft/perfview) is a free performance analysis tool for Windows:

1. Download and open [PerfView](https://github.com/Microsoft/perfview)
2. Select "Collect" file menu item then "Collect"
3. Find the process ID for the server (azmcp.exe)
4. Select "Focus process" checkbox and enter the process ID or executable name
5. Expand "Advanced Options" section
6. In "Additional Providers" list, add `*Microsoft-Extensions-Logging` (include the `*`)
7. Press "Start Collection"

#### Visualizing EventSource logs in PerfView

1. Download and open [PerfView](https://github.com/Microsoft/perfview)
2. In the file explorer, double-click to expand the `.nettrace` file
3. Select the "Events" item
4. Under Event Types, examine events under `Microsoft-Extensions-Logging/*`

### Observability with OpenTelemetry

The server supports observability with [OpenTelemetry](https://opentelemetry.io/).

The `ServerStarted` activity reports configured SSRF namespace override scope/count
without exporting raw override namespaces. This is startup configuration, not proof
of protection on every request. See
[Startup Usage Telemetry](https://github.com/microsoft/mcp/blob/main/docs/design/HttpClientFactory.md#startup-usage-telemetry)
for tag values and limitations. These tags honor existing telemetry opt-outs.

To export telemetry to an OTLP endpoint, set the `AZURE_MCP_ENABLE_OTLP_EXPORTER` environment variable to `true`. By default, when OpenTelemetry is enabled, the server exports telemetry using the default gRPC endpoint at `localhost:4317`. See the [OTLP exporter documentation](https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol/README.md) for configuration details.

You can try it locally with the [standalone Aspire dashboard](https://learn.microsoft.com/dotnet/aspire/fundamentals/dashboard/standalone):

```bash
docker run --rm -it -d \
    -p 18888:18888 \
    -p 4317:18889 \
    --name aspire-dashboard \
    mcr.microsoft.com/dotnet/aspire-dashboard:9.0
```

To export telemetry to Azure Monitor, set the `APPLICATIONINSIGHTS_CONNECTION_STRING` environment variable.

![image](https://github.com/microsoft/mcp/blob/main/docs/images/mcp-trace-aspire.png)

## Development Environment

### Development in VS Code

#### Running Azure MCP Server Locally for Development

When developing or debugging the Azure MCP Server locally, you have two options depending on your needs:

**Option 1: HTTP Mode (Remote)**

**Prerequisites: Create launchSettings.json**

> [!NOTE]
> Internal contributors may skip this step as the `launchSettings.json` file is already provided in the repository.

Before running the server in HTTP mode, you need to create the `launchSettings.json` file with the `debug-remotemcp` profile:

1. Create the directory (if it doesn't exist):
   ```bash
   mkdir -p servers/Azure.Mcp.Server/src/Properties
   ```

2. Create `servers/Azure.Mcp.Server/src/Properties/launchSettings.json` with the following content:
   ```json
   {
     "profiles": {
       "debug-remotemcp": {
         "commandName": "Project",
         "commandLineArgs": "server start --transport http --outgoing-auth-strategy UseHostingEnvironmentIdentity",
         "environmentVariables": {
           "ASPNETCORE_ENVIRONMENT": "Development",
           "ASPNETCORE_URLS": "http://localhost:<port>",
           "AzureAd__TenantId": "<your-tenant-id>",
           "AzureAd__ClientId": "<your-client-id>",
           "AzureAd__Instance": "https://login.microsoftonline.com/"
         }
       }
     }
   }
   ```

3. Replace `<your-tenant-id>` and `<your-client-id>` with your actual tenant ID and client ID.

```bash
dotnet build
dotnet run --project servers/Azure.Mcp.Server/src/ --launch-profile debug-remotemcp
```

This starts the MCP server in **remote HTTP mode** with the following configuration:
- **Command line arguments:** `server start --transport http --outgoing-auth-strategy UseHostingEnvironmentIdentity`
- **Environment variables** for Entra ID authentication and ASP.NET Core settings
- **HTTP endpoint:** `https://localhost:1031` for easier debugging and testing

**To connect to the MCP server, configure your mcp.json:**

```json
{
  "servers": {
    "Azure MCP Server": {
      "url": "https://localhost:1031/",
      "type": "http"
    }
  }
}
```

**Option 2: Stdio Mode (Local)**

If you need to test the server in stdio mode (standard input/output), first build the project and then run the executable directly:

```bash
dotnet build
./servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe server start  # Windows
./servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp server start      # macOS/Linux
```

This runs the MCP server in **stdio mode**, which communicates via standard input/output rather than HTTP. This mode is useful for testing MCP client configurations that expect stdio transport.

**To connect to the MCP server, configure your mcp.json:**

```json
{
  "servers": {
    "azure-mcp-server": {
      "type": "stdio",
      "command": "<absolute-path-to>/mcp/servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp[.exe]",
      "args": ["server", "start"]
    }
  }
}
```

#### Bring your own language model key

[Bring your own language model key](https://code.visualstudio.com/docs/copilot/language-models#_bring-your-own-language-model-key)
An existing API key from a language model provider can be used to access that provider's models in VS Code chat, in addition to the built-in models available through Copilot. Supported providers include Anthropic, Azure, Google Gemini, Groq, Ollama, OpenAI, and OpenRouter.


### Locating MCP Server Binaries in VS Code

The Azure MCP Server extension installs its platform-specific binaries in the user profile directory under:

```
<User-Profile-Dir>/.vscode/extensions/ms-azuretools.vscode-azure-mcp-server-<version>-<platform>/server
```

**Examples:**
- **Windows:** `C:\Users\<YourUserName>\.vscode\extensions\ms-azuretools.vscode-azure-mcp-server-1.0.0-win32-x64`
- **macOS:** `/Users/<YourUserName>/.vscode/extensions/ms-azuretools.vscode-azure-mcp-server-1.0.0-darwin-x64`
- **Linux:** `/home/<YourUserName>/.vscode/extensions/ms-azuretools.vscode-azure-mcp-server-1.0.0-linux-x64`

This can be useful for:
- Verifying the exact version installed
- Checking platform-specific binaries
- Troubleshooting and replacing binaries in development builds
