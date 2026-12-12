# Deploying the Azure Catalyst tools to Azure App Service (Microsoft tenant)

This guide hosts the Azure MCP Server on Azure App Service (Linux) in the Microsoft corporate tenant
(`72f988bf-86f1-41af-91ab-2d7cd011db47`) and exposes only the fourteen Azure Catalyst tools:

| Tool | Purpose |
|---|---|
| `azure_catalyst_inventory_create` | Creates (or reuses) the caller's inventory session on the Azure Migrate Discovery Service. Does not start processing; hands the session to the upload tool. |
| `azure_catalyst_inventory_upload` | Starts the inventory operation for the session (Discovery Service invoke) and returns a write-only upload URL and an `azcopy` command. When the upload panel is enabled, it first returns only the panel; the invoke happens when the user picks a file (`start: true`). |
| `azure_catalyst_inventory_update` | Updates an existing inventory from the user's message alone (Discovery Service invoke `inputType: Text`), without a file. |
| `azure_catalyst_inventory_wait` | Waits quietly, for up to a few minutes per call, for the inventory operation, when the latest inventory result asks for it. |
| `azure_catalyst_inventory_status` | Returns the state of the inventory operation, and the inventory summary card when it finishes. |
| `azure_catalyst_inventory_export` | Returns a read-only download URL and an `azcopy` command for an output of a finished inventory: the refined inventory (`output=refined`, the default; Discovery Service `artifacts=external`) or the offline zip (`output=offline`; `artifacts=internal`). |
| `azure_catalyst_assessment_settings` | Shows the assessment settings card (target region and other settings), prefilled with a region found in the user's email when there is one. |
| `azure_catalyst_assessment_create` | Starts an assessment of the user's inventory with the chosen settings. |
| `azure_catalyst_assessment_wait` | Waits quietly, for up to a few minutes per call, for the assessment, when the latest assessment result asks for it. |
| `azure_catalyst_assessment_status` | Returns the state of the assessment, and the assessment report card when it finishes. |
| `azure_catalyst_businesscase_create` | Starts a business case from the user's inventory: a machine assessment from the collector ZIP (`inventory-sas-uri`) for a target region, then the HA skill on the Discovery Service and the business case evaluation. Returns at once with the `nextStatusParameters` for the status tool. The assessment calls go through `IAssessmentService`, which calls the Assessment Service with the caller's token. |
| `azure_catalyst_businesscase_status` | Moves the business case to its next stage and returns its state, and the ROI report when it finishes. |
| `azure_catalyst_businesscase_wait` | Waits quietly, for up to a few minutes per call, for the business case, when the latest business case result asks for it. |
| `azure_catalyst_session_archive` | Archives the user's current inventory and business case sessions so the next ones start fresh. Called only when the user asks. |

## How authentication works

```
MCP client ──(user token, aud = MCP app)──▶ Azure MCP Server (App Service) ──(same token, unchanged)──▶ Discovery Service /mcprestapi
```

- The MCP server validates the inbound Entra ID token (`AzureAd__*` settings).
- The inventory tools forward the **same** bearer token to the Discovery Service. No On-Behalf-Of exchange happens,
  so the MCP server's app registration must be the audience the Discovery Service accepts.
- Tokens and SAS query strings are never logged.
- The Discovery Service endpoint defaults to `DiscoveryServiceApi.BaseUrl` and can be overridden with
  `AZUREMIGRATE_DS_BASE_URL`.
- The business case tools forward the same bearer token to the Assessment Service
  (`/businessCaseRestApi/machineAssessmentsFromZip`, api-version `2022-01-05-preview`). The endpoint defaults to
  Stamp03 and can be overridden with `AZUREMIGRATE_ASSESSMENT_SERVICE_URL`; the workspace id defaults to
  `azure-migrate-mcp` and can be overridden with `AZUREMIGRATE_ASSESSMENT_WORKSPACE_ID`. Create and status calls must
  use the same workspace id.

## Prerequisites

- Azure CLI signed in to the Microsoft tenant: `az login --tenant 72f988bf-86f1-41af-91ab-2d7cd011db47`.
- A subscription in the Microsoft tenant where you can create a resource group and an App Service.
- .NET SDK matching `global.json` (to publish the server).
- An Entra ID app registration in the Microsoft tenant (`<MCP_APP_ID>`) that:
  - exposes the delegated scope `Mcp.Tools.ReadWrite` (Application ID URI `api://<MCP_APP_ID>`);
  - is configured on the Discovery Service as the MCP audience (`Aad.Mcp.Audience = <MCP_APP_ID>`,
    `Aad.Mcp.RequiredScope = Mcp.Tools.ReadWrite`);
  - pre-authorizes every client that will call the MCP server for the scope, and those client app IDs are in the
    Discovery Service allow-list (`Aad.Mcp.AllowedCallerAppIds`), for example Visual Studio Code
    `aebc6443-996d-45c2-90f0-388ff96faa56` or Azure CLI `04b07795-8ddb-461a-bbee-02f9e1bf7b46`.

## 1. Set variables

```powershell
$tenant  = "72f988bf-86f1-41af-91ab-2d7cd011db47"
$sub     = "<SUBSCRIPTION_ID>"
$rg      = "<RESOURCE_GROUP>"
$loc     = "eastus2"
$plan    = "<APP_SERVICE_PLAN>"
$app     = "<WEB_APP_NAME>"          # becomes https://<WEB_APP_NAME>.azurewebsites.net
$mcpApp  = "<MCP_APP_ID>"

az account set --subscription $sub
```

## 2. Create the App Service

```powershell
az group create -n $rg -l $loc
az appservice plan create -g $rg -n $plan --is-linux --sku P0v3
az webapp create -g $rg -p $plan -n $app --runtime "DOTNETCORE:9.0"
az webapp config set -g $rg -n $app --always-on true
az webapp update -g $rg -n $app --https-only true
```

The published server is self-contained, so the runtime stack only provides the Linux host.

## 3. Configure app settings

```powershell
az webapp config appsettings set -g $rg -n $app --settings `
  ASPNETCORE_URLS="http://0.0.0.0:8080" `
  WEBSITES_PORT="8080" `
  ASPNETCORE_FORWARDEDHEADERS_ENABLED="true" `
  AZURE_MCP_DANGEROUSLY_ENABLE_FORWARDED_HEADERS="true" `
  AZURE_MCP_COLLECT_TELEMETRY="false" `
  AzureAd__Instance="https://login.microsoftonline.com/" `
  AzureAd__TenantId="$tenant" `
  AzureAd__ClientId="$mcpApp" `
  AzureAd__Audiences__0="$mcpApp" `
  AzureAd__Audiences__1="api://$mcpApp"
```

- The forwarded-headers settings are required because App Service terminates TLS in front of the app; without them
  the server advertises `http://` URLs in its OAuth protected resource metadata.
- Optional: `AZUREMIGRATE_INVENTORY_SKILL_TYPE` overrides the Discovery Service skill type (default `Discovery`).
- Optional: `AZUREMIGRATE_HA_SKILL_TYPE` overrides the Discovery Service skill type used for the HA session (default `HA`).
- Optional: `AZUREMIGRATE_HA_MOCK` (default on) mocks the HA step until the HA skill is deployed: the business case tools use a
  `ha-mock-*` session without calling the Discovery Service and finish the business case from the HA evaluate result. Set it
  to `false` to call the Discovery Service.
- Optional: `AZUREMIGRATE_DS_BASE_URL` points the inventory tools at a different Discovery Service, for example
  another stamp or a local OneBox.
- Optional: `AZMIGRATE_INVENTORY_WIDGET_DOMAINS` turns on the inventory upload panel. See
  [Enable the inventory upload panel](#7-optional-enable-the-inventory-upload-panel).

## 4. Set the startup command

```powershell
az webapp config set -g $rg -n $app --startup-file `
  "chmod +x /home/site/wwwroot/azmcp && /home/site/wwwroot/azmcp server start --transport http --tool azure_catalyst_inventory_create --tool azure_catalyst_inventory_upload --tool azure_catalyst_inventory_update --tool azure_catalyst_inventory_wait --tool azure_catalyst_inventory_status --tool azure_catalyst_inventory_export --tool azure_catalyst_assessment_settings --tool azure_catalyst_assessment_create --tool azure_catalyst_assessment_wait --tool azure_catalyst_assessment_status --tool azure_catalyst_businesscase_create --tool azure_catalyst_businesscase_status --tool azure_catalyst_businesscase_wait --tool azure_catalyst_session_archive --outgoing-auth-strategy UseHostingEnvironmentIdentity"
```

- `--tool` limits the server to the fourteen Azure Catalyst tools.
- `--outgoing-auth-strategy UseHostingEnvironmentIdentity` avoids the default On-Behalf-Of setup; the tools
  forward the caller's token themselves and do not use the hosting identity.

## 5. Publish and deploy

From the repository root:

```powershell
$out = "$env:TEMP\azmcp-linux"
dotnet publish servers\Azure.Mcp.Server\src\Azure.Mcp.Server.csproj -c Release -r linux-x64 --self-contained -o $out
Compress-Archive -Path "$out\*" -DestinationPath "$env:TEMP\azmcp-linux.zip" -Force
az webapp deploy -g $rg -n $app --src-path "$env:TEMP\azmcp-linux.zip" --type zip
```

## 6. Verify

```powershell
$url = "https://$app.azurewebsites.net"

# Without a token the server must reject the call.
curl.exe -s -o NUL -w "%{http_code}`n" -X POST "$url/" -H "Content-Type: application/json" -d "{}"   # expect 401

# With a user token for the MCP app, list the tools.
$token = az account get-access-token --scope "api://$mcpApp/Mcp.Tools.ReadWrite" --query accessToken -o tsv
curl.exe -s -X POST "$url/" -H "Authorization: Bearer $token" -H "Content-Type: application/json" `
  -H "Accept: application/json, text/event-stream" `
  -d '{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}'
```

The second call requires Azure CLI to be pre-authorized on `<MCP_APP_ID>`. The response should list only
the fourteen `azure_catalyst_*` tools in the table above.

## 7. Optional: enable the inventory upload panel

With the panel on, MCP Apps hosts such as Cowork show an upload panel for `azure_catalyst_inventory_upload`
instead of an `azcopy` command. The flow is card-first:

1. The agent calls `azure_catalyst_inventory_upload`. The server shows the panel without invoking the Discovery
   Service and returns at once, so the panel renders. The agent writes one line asking the user to upload the file and,
   in the same turn, calls `azure_catalyst_inventory_wait` with only the `session-id` (no operation id). It does not call
   the upload tool again, because the host would render a second panel for it. Each such wait call waits quietly
   (about 80 seconds) for the panel's upload, and the agent calls it
   again until it returns the operation id (the host shows its running indicator meanwhile). After about 30 minutes
   without a file the agent stops and resumes at the user's next message.
2. When the user picks a file, the panel calls `azure_catalyst_inventory_upload` with `start: true`. Only now does the
   server invoke the Discovery Service; it returns the write-only SAS URL and the operation id to the panel.
3. The panel uploads the file with a single browser PUT to the SAS URL, so the file never passes through MCP or the
   chat. It then tells `azure_catalyst_inventory_wait` that the file is uploaded, silently tells the agent
   (`ui/update-model-context`) the operation id as a fallback if its turn has ended, and shows only "Uploaded". The panel
   shows no inventory progress of its own and posts nothing to the chat; progress appears in the chat as the agent's text.
4. The pending session-only wait call returns the operation id as soon as the upload finishes and hands over to
   tracking: the agent writes "Processing inventory…" once, calls `azure_catalyst_inventory_wait` with the
   operation id and `text-only` true until it completes (like a refine change). When the import succeeds, the wait
   tool reads the Discovery Service session (GET session) and returns its `outputSummary` as `summary`; the agent
   replies with a 3–4 line summary of that text (outcome, what was analysed, issues with server counts), in plain chat
   with no card, followed by the refined inventory download link (the
   agent exports it with `output` `refined`, as for a refine change) and a separate bold **Next step:** line of at most
   2 lines. The next step is
   driven by the session's `outputResult` (operation status carries no warnings state): `CompletedWithWarnings` (or
   warnings in the result text) asks the user to review and refine the inventory, and `Completed` offers the
   assessment. A refine change or question still replies from the operation status `result`, but whether it still has
   warnings is also read from the session's `outputResult`. When `outputResult` is absent or another value, the agent asks to refine if the summary reports any issue
   and otherwise offers the assessment. If the session has no summary, the agent falls back to the "Inventory ready: …" reply.

Without the setting, the server keeps the `azcopy` flow.

All three parts are needed:

1. **App setting.** Set the origins of the storage accounts the Discovery Service issues upload SAS URLs for
   (comma-separated). The app restarts.

   ```powershell
   az webapp config appsettings set -g $rg -n $app --settings `
     AZMIGRATE_INVENTORY_WIDGET_DOMAINS="https://<REPORT_STORAGE_ACCOUNT>.blob.core.windows.net"
   ```

2. **Storage CORS rule** on each of those storage accounts (Blob service), so the browser PUT from the panel is
   allowed. The widget origin differs per host and per plugin, so use the host's wildcard origin:

   - Allowed origins: `https://*.widget-renderer.usercontent.microsoft`
   - Allowed methods: `PUT`, `OPTIONS`
   - Allowed headers: at least `x-ms-blob-type` and `content-type`, which the panel sends (or `*`)

3. **Plugin `validDomains`.** Cowork removes every widget connect domain that is not in the plugin package's
   `validDomains`, so the package must list the MCP server host and each storage host (no scheme), for example
   `"validDomains": ["<WEB_APP_NAME>.azurewebsites.net", "<REPORT_STORAGE_ACCOUNT>.blob.core.windows.net"]`.
   Bump the plugin version and re-publish it.

Verify with the same token as in step 6: in `tools/list`, `azure_catalyst_inventory_upload` must have
`_meta.ui.resourceUri` set to `ui://azuremigrate/inventory-upload-v12.html`, and `resources/read` for that URI must return
the panel HTML with the storage origins in its CSP connect domains.

Start a new chat after publishing, because an existing chat may keep the old tool list.

## 8. Optional: let a card read a blob in the browser (CORS `GET`)

A card (MCP Apps widget) that reads a SAS URL itself, for example to preview the business case `ROI.md` without the
MCP server downloading it, needs `GET` in the storage CORS rule. Allowing `PUT` for the upload panel does not allow it.

Why a link works but the card's `fetch` does not:

| Who sends the `GET` to the SAS URL | CORS check |
|---|---|
| User clicks a download link (browser opens or saves the file) | None. Navigation is not subject to CORS. |
| MCP server (`HttpClient`) | None. CORS exists only in browsers. |
| Card JavaScript (`fetch(sasUrl)`) | Yes. The response must carry `Access-Control-Allow-Origin` for the card's origin. |

The SAS token authorizes the request at storage; CORS only decides whether the browser hands the response to the
card's script. A plain `GET` has no preflight, but storage adds `Access-Control-Allow-Origin` only when a CORS rule
matches both the origin and the method, so without `GET` in the rule the card gets a CORS error even though the blob
was served. Each method must be listed; the rule is matched per method.

For the end-to-end flow of a business case card that previews `ROI.md` this way, see
[sequence diagram 01](sequence-diagrams/01-business-case-roi-client-preview.md).

Rule on each storage account the card reads from (Blob service):

- Allowed origins: `https://*.widget-renderer.usercontent.microsoft` (keep it scoped; do not use `*`)
- Allowed methods: `PUT`, `GET`, `HEAD`, `OPTIONS` (`HEAD` is optional, to read the size before downloading)
- Allowed headers: `x-ms-blob-type`, `content-type` (or `*`)

The card must also list the storage origin in its CSP connect domains, and the plugin package must list the storage
host in `validDomains` (see step 7).

Verify the rule with the card's real origin (each plugin gets its own `cowork-<hash>` subdomain):

```powershell
$origin = "https://cowork-<hash>.widget-renderer.usercontent.microsoft"
$r = Invoke-WebRequest -Uri "<SAS_URL>" -Headers @{ Origin = $origin } -SkipHttpErrorCheck
$r.StatusCode; $r.Headers['Access-Control-Allow-Origin']   # 200 and the origin echoed back
```

## Troubleshooting

| Symptom | Check |
|---|---|
| `401` from the MCP server with a token | Token audience must be `<MCP_APP_ID>` or `api://<MCP_APP_ID>` and the tenant must match `AzureAd__TenantId`. |
| Card shows a CORS error reading a SAS URL, but the same link downloads fine | The storage CORS rule lacks `GET` for the widget origin (step 8). |
| Tool returns `401`/`403` from the Discovery Service | The client app ID is missing from `Aad.Mcp.AllowedCallerAppIds`, or the token lacks `Mcp.Tools.ReadWrite`. |
| Create reports an existing session | The user already has an active session for the skill type; the tool reuses it. |
| App fails to start | Run `az webapp log tail -g $rg -n $app`; confirm the startup command and that `azmcp` is in `/home/site/wwwroot`. |
