---
name: validate-remote-cimd
description: 'Deploy a remote Azure MCP Server to Azure Container Apps with Microsoft Entra Client ID Metadata Document (CIMD) settings, host the client metadata document in a public gist, scaffold a minimal MCP SDK client, and sign in end to end. Use when: validate CIMD, test client ID metadata document, test remote MCP auth, test McpServer Resource or AuthorizationServers, CIMD test client.'
argument-hint: 'Provide a test subscription ID and a resource group name to create or reuse'
user-invocable: true
disable-model-invocation: false
---

# Validate Remote CIMD

End-to-end validation of CIMD against a remote Azure MCP Server built from the current branch. The scripts in `scripts/` do the work. They share state through `.work/cimd/state.json` (gitignored), so each step picks up the outputs of the previous one.

```mermaid
flowchart LR
    A[Deploy-CimdServer] --> B[Publish-CimdClientMetadata]
    B --> C[Approve CIMD client in Entra]
    C --> D[New-CimdTestClient]
    D --> E[Invoke-CimdTestClient]
    E --> F[Remove-CimdResources]
```

## Safety

- Use a **test tenant and test subscription only**. The deployment creates an app registration, an exposed scope, and a public endpoint.
- The deployment sets `AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS=true`. That is safe here only because Container Apps ingress is the only path to the container. Don't reuse these settings for a host that can be reached directly.
- The server runs with `--read-only` and uses its managed identity for outgoing calls. Grant that identity only `Reader`, and only on a test scope.
- No secrets are created. The client is public (PKCE, `token_endpoint_auth_method: none`). Don't commit `.work/`.

## Prerequisites

Confirm these before running anything:

| Requirement | Check |
|---|---|
| PowerShell 7+ | `$PSVersionTable.PSVersion` |
| Azure CLI, signed in to the test tenant | `az account show` |
| Bicep CLI | `az bicep version` (install with `az bicep install`) |
| GitHub CLI with the `gist` scope | `gh auth status` (add the scope with `gh auth refresh -s gist`) |
| .NET SDK from `global.json` | `dotnet --version` |
| Node.js 20+ | `node --version` |
| Rights to create app registrations and configure delegated permissions | Application Administrator or equivalent |

## Inputs

Ask the user for anything not already provided:

- **SubscriptionId** (required): test subscription.
- **ResourceGroup** (required): created if missing.
- **Location**: defaults to `eastus2`.
- **ServerAppClientId**: an existing server app registration to reuse. By default the script creates one.
- **ReaderScope**: scope to grant the server identity `Reader` on, such as `/subscriptions/<id>/resourceGroups/<rg>`. Needed only to call tools that read Azure resources.
- **GistId**: an existing gist to reuse. Reusing keeps the client identity URL stable, so Entra recognizes the same CIMD client.

## Steps

Run every script from the repository root in PowerShell 7.

### 1. Deploy the server

```powershell
./.github/skills/validate-remote-cimd/scripts/Deploy-CimdServer.ps1 -SubscriptionId <sub> -ResourceGroup <rg> [-ReaderScope <scope>]
```

This script:

1. Deploys `infra/main.bicep` (ACR, managed identity, Log Analytics, Container Apps environment).
2. Sets the app registration's Application ID URI to `https://<app-fqdn>/mcp`, sets `requestedAccessTokenVersion` to 2, and exposes the `Mcp.Tools.ReadWrite` delegated scope.
3. Publishes `azmcp` for `linux-musl-x64` from this branch, builds the image with `az acr build`, and deploys the container app with:
   - `McpServer__Resource=https://<app-fqdn>/mcp`
   - `McpServer__AuthorizationServers__0=https://login.microsoftonline.com/<tenant>/oauth21/2026-08`
   - `AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS=true`, because ingress terminates TLS
4. Waits until the protected resource metadata URL returns 200.

Use `-SkipBuild` to redeploy configuration without rebuilding the image.

### 2. Publish the client metadata document

```powershell
./.github/skills/validate-remote-cimd/scripts/Publish-CimdClientMetadata.ps1 [-GistId <id>] [-RedirectUri http://localhost:8090/callback]
```

This creates or updates a public gist with a `client.json` whose `client_id` equals its own raw URL, `https://gist.githubusercontent.com/<user>/<gist-id>/raw/client.json`. The raw URL is cached, so the script polls until the new content is served. That can take a few minutes.

### 3. Scaffold the client

```powershell
./.github/skills/validate-remote-cimd/scripts/New-CimdTestClient.ps1
```

This copies `templates/client.ts` and `templates/package.json` to `.work/cimd/client` and runs `npm install`. The client uses `@modelcontextprotocol/sdk` 1.32.2: it sets `clientMetadataUrl` on its OAuth provider, uses PKCE with a loopback redirect, and connects over Streamable HTTP.

### 4. Run and verify

```powershell
./.github/skills/validate-remote-cimd/scripts/Invoke-CimdTestClient.ps1
./.github/skills/validate-remote-cimd/scripts/Invoke-CimdTestClient.ps1 -Tool <tool-name> -ToolArgs '{"subscription":"<sub>"}'
```

The preflight checks fail fast with a specific message. Then `client.ts` opens a browser for sign-in. On first sign-in, Entra discovers the CIMD URL and creates the client identity if tenant policy allows it. The user may be prompted to consent to `Mcp.Tools.ReadWrite`; if tenant policy requires admin approval, an administrator must grant the client access before the sign-in can complete. The separate pre-approval process is only needed for tenants that require clients to be added by an administrator.

Run the first command to list tools, then pick a tool from the output and run the second command with that tool's arguments.

Expected results:

- The printed authorize URL has `client_id=<gist raw URL, URL-encoded>`, `resource=https://<app-fqdn>/mcp`, `scope` containing `https://<app-fqdn>/mcp/Mcp.Tools.ReadWrite`, and `code_challenge_method=S256`.
- The token has `aud` equal to the server app's client ID or Application ID URI, `scp` containing `Mcp.Tools.ReadWrite`, and `ver` of `2.0`.
- `tools/list` returns tools, and the optional tool call succeeds.

### 5. Clean up

```powershell
./.github/skills/validate-remote-cimd/scripts/Remove-CimdResources.ps1 [-DeleteAppRegistration] [-DeleteGist]
```

Keep the gist and app registration to validate again later with the same client identity URL.

## Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| Metadata URL returns 404 | The forwarded-headers flag is missing, so the server sees `http`. Check `AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS` on the container app. |
| Challenge advertises `http://` metadata | Same cause as the 404. |
| Preflight: authorization server doesn't support CIMD | The tenant or authorization server identifier doesn't have the CIMD preview. Without it, the SDK falls back to dynamic client registration, which Entra doesn't support. |
| `AADSTS9010010` | The `resource` parameter doesn't match the Application ID URI or scope, often because of a trailing slash. `McpServer__Resource`, the Application ID URI, and the scope prefix must be identical. |
| Can't set the Application ID URI | Tenant policy may require a verified domain. Use a tenant that allows `azurecontainerapps.io` URIs, or use a custom domain. |
| Redirect URI mismatch | `REDIRECT_URL` must exactly match `redirect_uris` in `client.json`. Republish with the same `-RedirectUri`. |
| Client not allowed or consent required | The tenant's consent policy may require an administrator to add the CIMD client or grant `Mcp.Tools.ReadWrite`. See [Manage Client ID Metadata Document clients](https://learn.microsoft.com/entra/agent-id/manage-client-id-metadata-document-clients). If the gist URL changed, the new URL is a different client identity. |
| Entra can't read the metadata document | The gist raw URL is served as `text/plain`. If Entra rejects it, host `client.json` on GitHub Pages and set `cimdUrl` in the state file. |
| Token `ver` is `1.0` | `requestedAccessTokenVersion` isn't 2 on the server app registration. |
| Server returns 403 on a tool call | The managed identity lacks RBAC on the target. Rerun the deployment with `-ReaderScope`. |
| Callback never arrives | Port 8090 is in use or blocked. Pick another port and republish with the matching `-RedirectUri`. |

Check container logs with `az containerapp logs show -g <rg> -n <app> --follow`.
