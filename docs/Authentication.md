# Authentication in Azure MCP Server

Azure MCP Server runs in two transport modes — **stdio** (local) and **HTTP** (remote) — each with a different authentication model.

| | Stdio (local) | HTTP (remote) |
|---|---|---|
| **Who authenticates to Azure?** | The server itself, using your developer credentials | Depends on the outgoing auth strategy (see below) |
| **Inbound auth required?** | No — communication is over local process pipes | Yes — Entra ID bearer tokens protect every request |
| **Typical use** | IDE extensions, CLI, local agents | Cloud-hosted server shared by multiple clients/agents |

## Local Authentication (Stdio Transport)

When the server runs locally (the default), it authenticates directly to Azure services using credentials available on your machine.

### How credentials are resolved

The server uses a chain of credential providers. The first one that succeeds is used:

```mermaid
flowchart TD
    Start{"Broker mode?"} -- yes --> Broker["OS broker (WAM on Windows)"]
    Start -- no --> Env["EnvironmentCredential"]
    Env -- fail --> VS["VisualStudioCredential"]
    VS -- fail --> VSCode["VisualStudioCodeCredential"]
    VSCode -- fail --> CLI["AzureCliCredential"]
    CLI -- fail --> PS["AzurePowerShellCredential"]
    PS -- fail --> AZD["AzureDeveloperCliCredential"]
    AZD -- fail --> Browser["InteractiveBrowserCredential"]
    Browser -- fail --> Failed(["Authentication failed"])
    Broker --> OK(["Authenticated"])
    Env -- ok --> OK
    VS -- ok --> OK
    VSCode -- ok --> OK
    CLI -- ok --> OK
    PS -- ok --> OK
    AZD -- ok --> OK
    Browser -- ok --> OK
```

> [!NOTE]
> You can skip the chain and pin a specific credential by setting the `AZURE_TOKEN_CREDENTIALS` environment variable to the credential name. For example, to use only Azure CLI: `AZURE_TOKEN_CREDENTIALS=AzureCliCredential`.

If Azure CLI starts slowly, set `AZURE_MCP_CLI_AUTH_TIMEOUT_SECONDS=60` in the
server's environment to allow up to 60 seconds for each CLI token request.
The value must be an integer from 1 through 300. When unset, the Azure Identity
default remains unchanged. This adjusts the process deadline only: it does not
change the selected account, tenant, credential order, permissions, or caller
cancellation. Apply the same setting to live-test processes that use the shared
credential.

The explicit test
`Azure.Mcp.Core.Tests.Services.Azure.Authentication.CustomChainedCredentialTests.AzureCliAuthentication_AcquiresLiveTokensWithinConfiguredTimeout`
checks Graph and Service Bus token acquisition without creating resources or
sending messages. Run it explicitly with the timeout setting, `AZURE_TENANT_ID`,
and `AZURE_MCP_TEST_PRINCIPAL_ID` set to the intended signed-in user's object ID.
It verifies both token identities without logging or storing tokens.

> [!TIP]
> In VS Code, run **Azure: Sign In** from the Command Palette (ctrl+shift+p) to authenticate quickly.

### Broker mode

Set `AZURE_MCP_ONLY_USE_BROKER_CREDENTIAL=true` to skip the chain entirely and use the OS authentication broker (Web Account Manager on Windows). On unsupported operating systems it falls back to browser-based login.

### RBAC

Regardless of which credential is used, the authenticated identity must have the appropriate Azure RBAC roles on the target resources (for example, **Storage Blob Data Reader** for storage operations). See [What is Azure RBAC?](https://learn.microsoft.com/azure/role-based-access-control/overview) for details. For **User-Assigned Managed Identity**, also set `AZURE_CLIENT_ID` to the managed identity's client ID. If unset, System-Assigned Managed Identity is used.

### Choosing credentials by environment

| Environment | Recommended setup |
|---|---|
| **Local development** | Sign in with `az login`, VS Code Azure extension, or Azure PowerShell. The chain picks it up automatically. |
| **Azure Pipelines** | Use an Azure Resource Manager service connection with workload identity federation and select `AzurePipelinesCredential` as described below. |
| **Other CI / CD pipelines** | Set `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`, and `AZURE_TENANT_ID` environment variables (service principal). |
| **Production (hosted)** | HTTP transport is recommended for production hosting — see Remote [Authentication (HTTP Transport)](#remote-authentication-http-transport). If STDIO is required, set AZURE_TOKEN_CREDENTIALS=prod to restrict the chain to Environment, Azure Pipelines (when configured), Workload Identity, and Managed Identity credentials only — no interactive browser fallback. |

### Azure Pipelines workload identity

Azure MCP Server can authenticate as an Azure Resource Manager service connection configured with workload identity federation. This avoids client secrets and does not depend on Azure CLI or Azure PowerShell login state.

Set `AZURE_TOKEN_CREDENTIALS=AzurePipelinesCredential` in an `AzureCLI@2` or `AzurePowerShell@5` task and map `SYSTEM_ACCESSTOKEN` explicitly:

```yaml
- task: AzurePowerShell@5
  displayName: Run Azure MCP
  env:
    AZURE_TOKEN_CREDENTIALS: AzurePipelinesCredential
    SYSTEM_ACCESSTOKEN: $(System.AccessToken)
  inputs:
    azureSubscription: my-workload-identity-service-connection
    azurePowerShellVersion: LatestVersion
    scriptType: InlineScript
    Inline: |
      # Run Azure MCP commands here.
    pwsh: true
```

The task provides `AZURESUBSCRIPTION_TENANT_ID`, `AZURESUBSCRIPTION_CLIENT_ID`, and `AZURESUBSCRIPTION_SERVICE_CONNECTION_ID`. Azure Pipelines does not map `SYSTEM_ACCESSTOKEN` automatically, so the `env` entry shown above is required. These service connection variables are supported only by `AzureCLI@2` and `AzurePowerShell@5` tasks.

When `AZURE_TOKEN_CREDENTIALS=prod`, Azure MCP adds `AzurePipelinesCredential` after `EnvironmentCredential` only when all four variables are available, then preserves the `WorkloadIdentityCredential` and `ManagedIdentityCredential` fallbacks. The service connection identity must have the Azure RBAC permissions required by the commands being run.

---

## Continuation key storage

<!-- cspell:ignore DPAPI -->

The host uses ASP.NET Core Data Protection keys for protected continuation and
confirmation state. Set `AZURE_MCP_DATA_PROTECTION_KEY_DIRECTORY` to an absolute
directory to select persistent file storage. Restrict its permissions to the
host identity. A container-local directory disappears when the container is
replaced; selecting a directory does not create a persistent or shared volume.

On Windows, the host applies current-user DPAPI encryption when it configures
that file repository. Those keys are not a cross-machine sharing profile.
On Linux, this directory setting does not configure XML key encryption.
Configuring a repository independently also disables the framework's default
encryption selection. Configure encryption separately when the deployment
requires encrypted key XML; do not assume that persistence implies encryption.

Custom hosts can configure the existing Data Protection builder before the
continuation service is resolved:

```csharp
services.AddDataProtection()
    .PersistKeysToFileSystem(sharedKeyDirectory)
    .ProtectKeysWithCertificate(certificate)
    .SetApplicationName("MyServiceBusMcpHost");
```

`sharedKeyDirectory` is a `DirectoryInfo` for restricted persistent storage;
`certificate` is an `X509Certificate2` with its private key available to each
authorized host. Provision and protect those resources through the deployment's
credential and storage mechanisms. The packaged CLI's directory setting does
not load a certificate or configure this custom-host profile.

Replicas must use the same persistent repository, decryption capability, and
stable application name. Different application names remain isolated even when
they share a repository. Retain the old decryption certificates while their
protected keys are needed. Continuation expiry remains capped by the issuing
credential and protection key; rotation does not extend an existing token.
Revocation and unavailable key storage do not fall back to process-local keys.

The `ContinuationProtectorTests` process cases issue state in one process,
exit, redeem it in another, then revoke and reject it through fresh processes.
They cover Windows DPAPI and certificate-protected storage on Windows and
Linux. These checks do not certify a deployed volume, certificate distribution,
or a cloud provider.

## Remote Authentication (HTTP Transport)

When the Azure MCP Server is hosted remotely (for example, on Azure Container Apps) using HTTP transport, authentication operates in two layers:

1. **Inbound authentication** — the client authenticates to the Azure MCP Server (protocol-hardened in MCP 2026-07-28)
2. **Outbound authentication** — the Azure MCP Server authenticates to downstream Azure services and external MCP servers (see [External MCP Server OAuth Compliance](#external-mcp-server-oauth-compliance-mcp-2026-07-28) for registry server requirements under MCP 2026-07-28)

```mermaid
sequenceDiagram
    participant Client
    participant AzureMCPServer as Azure MCP Server
    participant Entra as Entra ID
    participant Azure as Azure Services

    Client->>Entra: 1. Obtain bearer token
    Client->>AzureMCPServer: 2. Call MCP Server with bearer token
    AzureMCPServer->>Entra: 3. Validate inbound token
    AzureMCPServer->>Entra: 4. Obtain outbound token
    AzureMCPServer->>Azure: 5. Call Azure service with outbound token
```

> [!NOTE]
> **MCP 2026-07-28 changes:** Inbound authentication validates JWT issuer, audience, and scope via Microsoft.Identity.Web. For registry-backed external MCP servers, HTTPS and non-empty scope entries are enforced by the server; issuer/audience validation of the outbound Azure Identity token is performed by the downstream resource. See [External MCP Server OAuth Compliance](#external-mcp-server-oauth-compliance-mcp-2026-07-28) for details.

> [!TIP]
> Want to get started quickly? The [`azd` templates](#deploy-with-azd-templates) below automate the entire setup illustrated above.

### Inbound Authentication

Every incoming request must carry a valid Entra ID bearer token with the required claims in the `Authorization` header. The inbound token can be obtained in one of two ways depending on the OAuth flow the client uses:

| OAuth Flow | Inbound Authentication | Required Claim |
|---|---|---|
| [Authorization Code](https://learn.microsoft.com/entra/identity-platform/v2-oauth2-auth-code-flow) | **Delegated** — a user signs in and obtains a bearer token | `Mcp.Tools.ReadWrite` scope |
| [Client Credentials](https://learn.microsoft.com/entra/identity-platform/v2-oauth2-client-creds-grant-flow) | **Application** — an application obtains a bearer token (no user involved) | `Mcp.Tools.ReadWrite.All` role |

> [!NOTE]
> The inbound authentication is determined entirely by the OAuth flow the client uses — the Azure MCP Server validates the incoming token and required claim but does not control how it is obtained.

### Client ID Metadata Documents (CIMD)

CIMD identifies the OAuth **client** using the URL of its metadata document; the MCP server remains a separately registered protected resource. The server does not host the client's document or require CIMD-specific token validation. See Microsoft's [CIMD documentation](https://learn.microsoft.com/entra/agent-id/client-id-metadata-documents) for current availability and requirements.

The `McpServer` settings below were added to support CIMD discovery and resource alignment. For the CIMD setup documented here, configure the canonical MCP endpoint URI, such as `https://mcp.contoso.com/mcp`, and the tenant-specific CIMD authorization server. The path in the resource URI determines where the MCP endpoint is mapped, and the server advertises the fixed `Mcp.Tools.ReadWrite` delegated scope using that URI as its Application ID URI.

> [!IMPORTANT]
> Use a non-root endpoint such as `https://mcp.contoso.com/mcp` without a trailing slash for this Entra setup. Set the same canonical URI as `McpServer:Resource` and the Application ID URI.

To use a CIMD-capable client with the remote server:

1. **Configure the client.** Follow Microsoft's [client configuration guide](https://learn.microsoft.com/entra/agent-id/configure-client-id-metadata-document) and verify that the chosen authorization server supports CIMD.
2. **Configure the server and its app registration.** Follow [Configure an MCP endpoint at `/mcp`](#configure-an-mcp-endpoint-at-mcp) below. Use the same canonical MCP endpoint URI for `McpServer:Resource` and the Entra Application ID URI, and expose `Mcp.Tools.ReadWrite`. The server advertises `<Application ID URI>/Mcp.Tools.ReadWrite` automatically. Configure `AzureAd` with the tenant and client ID of the server app registration; see Microsoft's [Entra MCP guide](https://learn.microsoft.com/entra/agent-id/secure-mcp-server-with-entra-id) for the current CIMD authorization server identifier.
3. **Configure the authorization server.** Set `McpServer:AuthorizationServers` to the `https://login.microsoftonline.com/<tenant-id>/oauth21/2026-08` identifier, which supports CIMD. Without it, the server advertises the standard v2.0 identifier, which may not support CIMD.
4. **Approve access.** The client requests the advertised resource and delegated scope. Follow Microsoft's [CIMD client management guide](https://learn.microsoft.com/entra/agent-id/manage-client-id-metadata-document-clients) for current tenant approval and consent requirements. The signed-in user also needs appropriate Azure RBAC permissions for the requested operations.

### Protected Resource Metadata and Endpoint Configuration

MCP clients that are not pre-configured with authorization details discover them from the server's [OAuth 2.0 Protected Resource Metadata](https://www.rfc-editor.org/rfc/rfc9728) (PRM), which is linked from the `resource_metadata` parameter of the `WWW-Authenticate` header on `401` responses.

The settings in this section support the [CIMD setup above](#client-id-metadata-documents-cimd) by controlling the endpoint and the metadata clients use to obtain tokens. They are opt-in: existing deployments do not need to change. If you don't configure them, the server keeps its default behavior:

- The MCP endpoint is served at `/`.
- The PRM `resource` is derived from the request scheme and host.
- The authorization server is `<AzureAd:Instance>/<AzureAd:TenantId>/v2.0`.
- The advertised scope is `<AzureAd:ClientId>/Mcp.Tools.ReadWrite`.

For the CIMD walkthrough, configure `McpServer:Resource` to the canonical endpoint URI. Its path determines the MCP route, while the full URI is advertised as the PRM resource and used to derive the delegated scope. Clients send the PRM `resource` as an [RFC 8707](https://www.rfc-editor.org/rfc/rfc8707) `resource` parameter that must match an Application ID URI registered in Entra ID. When `Resource` is omitted, the MCP endpoint remains at `/`.

These settings use the standard .NET configuration system. Set them in `appsettings.json` or another configuration provider, or override them with environment variables.

| Configuration key | Environment variable | Description |
|---|---|---|
| `McpServer:Resource` | `McpServer__Resource` | Canonical URI for the MCP endpoint and protected resource, for example `https://mcp.contoso.com/mcp`. Its path determines where the MCP endpoint is mapped; a URI without a path maps at `/`. Must be `https` (`http` is allowed only for loopback hosts) and must not contain a query or fragment. The value is advertised exactly as configured. |
| `McpServer:AuthorizationServers:0` | `McpServer__AuthorizationServers__0` | Authorization server identifier to advertise instead of the default. Add more entries with `:1`, `:2`, and so on. |

#### Configure an MCP endpoint at `/mcp`

1. For this CIMD setup, choose a non-root URL that clients will use for the MCP endpoint, for example `https://mcp.contoso.com/mcp`.
2. In the MCP server's Entra ID app registration, add the same URL as an Application ID URI. Make sure the app exposes the `Mcp.Tools.ReadWrite` delegated scope. Depending on your tenant's app management policies, Entra ID may require an `https` Application ID URI to use a verified domain of the tenant.
3. Configure the server app registration to issue v2 access tokens by setting `requestedAccessTokenVersion` to `2` in its manifest. The server's Microsoft.Identity.Web AOT integration validates the audience against `AzureAd:ClientId` for v2 tokens (or `api://<ClientId>` for v1 tokens); it does not apply `AzureAd:Audience`.
4. Add the `AzureAd` and `McpServer` settings to `appsettings.json`, replacing the placeholders. Use the same tenant in both sections:

   ```json
   {
     "AzureAd": {
       "Instance": "https://login.microsoftonline.com/",
       "TenantId": "<tenant-id>",
       "ClientId": "<server-app-client-id>"
     },
     "McpServer": {
       "Resource": "https://mcp.contoso.com/mcp",
       "AuthorizationServers": [
         "https://login.microsoftonline.com/<tenant-id>/oauth21/2026-08"
       ]
     }
   }
   ```

   Or set the equivalent environment variables:

   ```bash
   export AzureAd__Instance=https://login.microsoftonline.com/
   export AzureAd__TenantId=<tenant-id>
   export AzureAd__ClientId=<server-app-client-id>
   export McpServer__Resource=https://mcp.contoso.com/mcp
   export McpServer__AuthorizationServers__0="https://login.microsoftonline.com/<tenant-id>/oauth21/2026-08"
   ```

5. Start the server in remote HTTP mode and configure MCP clients to connect to `https://mcp.contoso.com/mcp`.
6. Verify the advertised metadata:

   ```bash
   curl https://mcp.contoso.com/.well-known/oauth-protected-resource/mcp
   ```

   The response should contain the configured `resource` and `authorization_servers`, plus the `Mcp.Tools.ReadWrite` delegated scope derived from the resource. An unauthenticated request to `/mcp` returns `401` with a `resource_metadata` value that points to this metadata URL.

When `Resource` has a path, the server maps MCP requests there, and the challenge points to the matching metadata path (for example, `/.well-known/oauth-protected-resource/mcp`). The configured public `Resource` also determines the metadata URL's scheme and host. Without `Resource`, MCP remains at `/` and the SDK derives the resource from each request. Behind a TLS-terminating reverse proxy (for example, Azure Container Apps ingress), set `AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS=true`. With `Resource`, the metadata endpoint then matches on path only, so it is served even though the proxy forwards requests over `http`, and the challenge still advertises the configured public metadata URL. Without `Resource`, the flag applies `X-Forwarded-Proto` to discovery URLs only. In both cases the request itself is not modified. Use the flag only when the server is reachable solely through a trusted proxy. Invalid values fail at startup.

#### Override advertised authorization servers

The following examples assume `AzureAd` is configured as above and show the effect of `McpServer:AuthorizationServers`. In both cases, the resource, endpoint path, and derived `Mcp.Tools.ReadWrite` scope stay the same.

Without an override, the server derives the advertised authorization server from `AzureAd:Instance` and `AzureAd:TenantId`:

```json
{
  "McpServer": {
    "Resource": "https://mcp.contoso.com/mcp"
  }
}
```

With the `AzureAd` settings above, the protected resource metadata includes:

```json
{
  "authorization_servers": [
    "https://login.microsoftonline.com/<tenant-id>/v2.0"
  ]
}
```

With an override, the server advertises the configured authorization server identifier instead. For the CIMD preview, use the tenant-specific identifier:

```json
{
  "McpServer": {
    "Resource": "https://mcp.contoso.com/mcp",
    "AuthorizationServers": [
      "https://login.microsoftonline.com/<tenant-id>/oauth21/2026-08"
    ]
  }
}
```

The protected resource metadata then includes:

```json
{
  "authorization_servers": [
    "https://login.microsoftonline.com/<tenant-id>/oauth21/2026-08"
  ]
}
```

The override changes discovery metadata only; it does not change `AzureAd` token validation. The advertised authorization server must issue tokens accepted by the server's `AzureAd` configuration. The default authorization server may not support CIMD discovery.

The equivalent environment variable is `McpServer__AuthorizationServers__0`. Advertise the authorization server identifier, not the full `/.well-known/openid-configuration` metadata URL.

Keep the following in mind when configuring these settings:

- **Align the resource, Application ID URI, endpoint, and scope.** Clients may request a token with the PRM `resource` as the RFC 8707 `resource` parameter together with the advertised scope. Use the same endpoint URI in `McpServer:Resource` and Entra ID; its path determines the server route, and the server advertises the fixed `Mcp.Tools.ReadWrite` scope by appending it to the resource URI (removing trailing slashes before appending).
- **Keep discovery and validation aligned.** `AzureAd` configures the issuer and token validation; `McpServer:AuthorizationServers` only changes the authorization server identifiers advertised to clients. Use the same tenant in both. The Microsoft.Identity.Web AOT integration validates v2 token audiences against `AzureAd:ClientId` and v1 token audiences against `api://<AzureAd:ClientId>`; it does not apply `AzureAd:Audience`. For this custom Application ID URI setup, configure the server app registration to issue v2 access tokens. Advertised scopes must resolve to the `Mcp.Tools.ReadWrite` delegated permission on the server's app registration, and incoming tokens must contain the `Mcp.Tools.ReadWrite` scope or `Mcp.Tools.ReadWrite.All` app role.
- **Authorization and consent.** `McpServer:AuthorizationServers` changes discovery only; it does not change token validation. The advertised server must issue tokens accepted by `AzureAd`, and the `Mcp.Tools.ReadWrite` permission must be consented to according to tenant policy.
- **Single-tenant only.** Issuer validation is bound to `AzureAd__TenantId`. Multi-tenant configurations (such as `organizations` or `common` authorities) have not been validated with these settings.

### Outbound Authentication

The `--outgoing-auth-strategy` flag (`UseOnBehalfOf` or `UseHostingEnvironmentIdentity`) is passed when starting the Azure MCP Server and controls how it obtains outbound tokens to access downstream Azure services:

| Outbound Authentication | Behavior |
|---|---|
| **On-Behalf-Of** (`UseOnBehalfOf`) | Azure MCP Server exchanges the inbound user bearer token for a new token to access the downstream service |
| **Hosting Environment Identity** (`UseHostingEnvironmentIdentity`) | Azure MCP Server uses the hosting environment identity (typically a Managed Identity) to obtain a token to access the downstream service |

> [!NOTE]
> If `--outgoing-auth-strategy` is not specified, the server defaults to **On-Behalf-Of** .

### Supported Authentication Combinations

Use the following to verify your chosen inbound and outbound combination is supported:

| Inbound Authentication | Outbound Authentication | Supported |
|---|---|---|
| Delegated | On-Behalf-Of | ✅ |
| Delegated | Hosting Environment Identity | ✅ |
| Application | Hosting Environment Identity | ✅ |
| Application | On-Behalf-Of | ❌ Application bearer token carries no user identity, so there is nothing to exchange in an On-Behalf-Of flow |

### Choosing an Outbound Authentication Strategy

The right strategy depends on your security, auditing, and deployment requirements:

| | On-Behalf-Of | Hosting Environment Identity |
|---|---|---|
| **Per-user RBAC** | Yes | No — shared identity |
| **Audit trail** | Per-user | Server identity only |
| **Inbound auth type** | Delegated only | Delegated or Application |
| **Setup complexity** | Higher | Lower |
| **Best for** | Multi-tenant / enterprise / compliance-sensitive scenarios | Single-team or single-client-application scenarios |

### Deploy with azd Templates

Configuring Entra ID app registrations, scopes, roles, and hosting infrastructure manually is complex. The following Azure Developer CLI (`azd`) templates automate the entire setup including deploying Azure MCP Server to Azure Container Apps:

| Template | Outbound Strategy | Client (Agent) |
|---|---|---|
| [**azmcp-obo-template**](https://github.com/Azure-Samples/azmcp-obo-template) | On-Behalf-Of | Foundry Agent, Copilot Studio, C# Client |
| [**azmcp-foundry-aca-mi**](https://github.com/Azure-Samples/azmcp-copilot-studio-aca-mi) | Hosting Environment Identity | Foundry Agent |

Each `azd` template provisions:

- Entra ID app registration(s) with the correct scopes and roles
- Managed identity with appropriate RBAC assignments
- Azure Container App configured to run the Azure MCP Server with all required environment variables and server flags

---

## External MCP Server OAuth Compliance (MCP 2026-07-28)

When the Azure MCP Server acts as an MCP client to external, OAuth-protected MCP servers (configured via registry), it must comply with MCP 2026-07-28 authorization hardening rules.

### OAuth Configuration Requirements

External MCP servers configured in the registry with `OAuthScopes` must meet these requirements:

| Requirement | Details |
|---|---|
| **HTTPS endpoint** | All OAuth-protected registry servers must use HTTPS (`https://` scheme) — enforced by the server |
| **Non-empty scopes** | All scopes in `OAuthScopes` must be non-empty strings — enforced by the server |
| **Issuer validation** | A deployment requirement: the server's issuer identity should be resolvable and validated by its OAuth provider. Azure Identity bearer tokens carry issuer/audience claims that the downstream resource validates; the Azure MCP registry client does not perform additional client-side issuer binding |
| **Application type** | A deployment requirement: registry servers should be registered as the correct OAuth application type (confidential vs public client) with their OAuth provider |
| **Scope registration** | A deployment requirement: all scopes in `OAuthScopes` should be registered with the OAuth provider |
| **Protected resource metadata** | Recommended: Publish `.well-known/oauth-protected-resource` metadata per [RFC 9728](https://www.rfc-editor.org/rfc/rfc9728) (OAuth 2.0 Protected Resource Metadata) |

### Known Limitation: MCP Protocol Resource Parameter

**Issue:** MCP 2026-07-28 protocol specifies that token endpoint requests include a `resource` parameter (per [RFC 8707](https://www.rfc-editor.org/rfc/rfc8707), Resource Indicators for OAuth 2.0), but some OAuth providers (e.g., Entra ID) do not support this parameter.

**Impact:** Access tokens are currently obtained **without** the resource parameter. This may result in overly-broad token scope.

**Workaround:** Configure your OAuth provider to accept token requests from Azure MCP Server even without the `resource` parameter. This is a known limitation documented in [modelcontextprotocol/csharp-sdk issue #939](https://github.com/modelcontextprotocol/csharp-sdk/issues/939).

**Recommended mitigation strategies:**
1. Use narrow OAuth scopes that limit token usage to specific resources
2. Implement rate limiting or request signing to protect token endpoints
3. Monitor token usage patterns for unexpected requests
4. Follow OAuth provider guidance for handling requests without the resource parameter

### Issuer Binding and Validation

When registering an external MCP server with OAuth scopes, ensure that:
- The server's URL matches its registered issuer identity
- The issuer is resolvable and publishes OpenID Connect metadata
- Your OAuth provider can validate the issuer claim in received tokens

Example registry entry for an OAuth-protected MCP server:

```json
{
  "servers": {
    "external-secure-server": {
      "url": "https://my-mcp-server.example.com",
      "title": "External MCP Server",
      "OAuthScopes": ["mcp:invoke"]
    }
  }
}
```

In this example:
- URL and issuer match (`my-mcp-server.example.com`)
- OAuth scopes are explicit and minimal
- The server is registered in your OAuth provider as a resource/API

### Testing OAuth-Protected External Servers

To verify compliance:

1. **Verify issuer resolution:** Ensure the server's `.well-known/openid-configuration` is reachable
2. **Test token acquisition:** Confirm tokens can be obtained with your configured scopes
3. **Test token usage:** Verify that MCP requests succeed with acquired tokens
4. **Test scope validation:** Confirm that requests with insufficient scopes are rejected
5. **Test issuer mismatch:** Verify rejection when token issuer doesn't match server identity

---