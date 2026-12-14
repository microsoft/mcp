# Azure Backup MCP — Feature Owner Onboarding Guide

This guide takes Azure Backup engineers who have **never worked on an MCP tool** from zero to a
merged pull request. Use it to **modify an existing backup tool** or to **add a new one**.

No prior MCP knowledge is assumed. You only need to be comfortable with C# and the Azure Backup
concepts behind your feature.

> **Source:** [github.com/microsoft/mcp](https://github.com/microsoft/mcp). Repository links in
> this guide point to the public `main` branch. Paths in code blocks, such as
> `tools/Azure.Mcp.Tools.AzureBackup/...`, are relative to the root of your clone.

---

## Start here: pick your path

| I want to… | Read these sections | Typical time |
|:--|:--|:--|
| **First day:** get access, build, and try the backup tools yourself | [1](#1-onboard-to-the-repository-and-test-the-tools) | Half a day |
| Understand MCP and how a backup command works | [2](#2-mcp-in-10-minutes) → [3](#3-anatomy-of-a-backup-command) | ~1 hour |
| **Change an existing backup tool** (new option, bug fix, new workload, DPP support, better description) | [1](#1-onboard-to-the-repository-and-test-the-tools) → [4](#4-current-backup-commands) → [5](#5-playbook-modify-an-existing-tool) → [8](#8-what-to-update-for-each-kind-of-change) → [9](#9-pull-request-checklist) | Same day |
| **Add a brand-new backup tool** | [1](#1-onboard-to-the-repository-and-test-the-tools) → [3](#3-anatomy-of-a-backup-command) → [6](#6-playbook-add-a-new-tool) → [7](#7-testing-in-depth) → [8](#8-what-to-update-for-each-kind-of-change) → [9](#9-pull-request-checklist) | 1–3 days, including recordings |
| Let Copilot do the heavy lifting | [10. Skills](#10-skills-you-can-use) | — |
| Fix a failing build, test, or recording | [12. Troubleshooting](#12-troubleshooting-and-faq) | — |

---

## Contents

1. [Onboard to the repository and test the tools](#1-onboard-to-the-repository-and-test-the-tools)
2. [MCP in 10 minutes](#2-mcp-in-10-minutes)
3. [Anatomy of a backup command](#3-anatomy-of-a-backup-command)
4. [Current backup commands](#4-current-backup-commands)
5. [Playbook: modify an existing tool](#5-playbook-modify-an-existing-tool)
6. [Playbook: add a new tool](#6-playbook-add-a-new-tool)
7. [Testing in depth](#7-testing-in-depth)
8. [What to update for each kind of change](#8-what-to-update-for-each-kind-of-change)
9. [Pull request checklist](#9-pull-request-checklist)
10. [Skills you can use](#10-skills-you-can-use)
11. [Command cheat sheet](#11-command-cheat-sheet)
12. [Troubleshooting and FAQ](#12-troubleshooting-and-faq)
13. [Known documentation drift](#13-known-documentation-drift)
14. [Glossary](#14-glossary)
15. [Reference documents](#15-reference-documents)

---

## 1. Onboard to the repository and test the tools

Do this section once, on your first day. When you finish, you can build the server, call any
backup tool yourself, and run the test suites.

### 1.1 Get access

| What | Who needs it | How |
|:--|:--|:--|
| **GitHub account** with two-factor authentication | Everyone | [github.com/signup](https://github.com/signup) |
| **Microsoft onboarding** | Microsoft employees | Link your GitHub account to the Microsoft GitHub organization, then follow the internal onboarding referenced in the [Getting Started section of CONTRIBUTING.md](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#getting-started). |
| **Contributor License Agreement (CLA)** | Non-Microsoft contributors | A CLA bot comments on your first PR; sign once. See the [README](https://github.com/microsoft/mcp/blob/main/README.md). |
| **Azure subscription** for testing | Everyone who runs tools or live tests | Use a **dedicated test subscription**. Two permission levels apply. **Running backup tools** (manual testing, live tests against existing resources) needs *Backup Reader* for read-only tools and *Backup Contributor* for write tools on the vaults' resource group. Some operations, such as protecting a VM or registering a storage account, also need permissions on the source resource. **Deploying the test infrastructure** (`Deploy-TestResources.ps1`) creates a resource group **and role assignments**, so it needs *Owner*, or *Contributor* plus *User Access Administrator* (or *Role Based Access Control Administrator*), on the test subscription. Cross-subscription MUA and Resource Guard scenarios also need a second subscription. |
| **Azure OpenAI embeddings deployment** (`text-embedding-3-large`) | Anyone changing a tool description | Used by the ToolDescriptionEvaluator. Microsoft contributors can use the team deployment referenced in the [evaluator Quickstart](https://github.com/microsoft/mcp/blob/main/eng/tools/ToolDescriptionEvaluator/Quickstart.md); others need their own. |
| **NuGet feed credentials** | Only when adding or upgrading a NuGet package | Install the Azure Artifacts Credential Provider as described in [CONTRIBUTING.md › Central NuGet Feed](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#central-nuget-feed). |

> **Tip:** The repository ships an `@onboarding` Copilot agent. In VS Code Copilot Chat, type
> `@onboarding how do I set up my dev environment?` to get interactive help.

### 1.2 Tour of the repository

| Folder | What lives there | Do backup feature owners edit it? |
|:--|:--|:--|
| [`core/`](https://github.com/microsoft/mcp/tree/main/core) | Shared libraries: MCP protocol, command base classes, option binding, auth, and the test harness | Rarely. Read it to understand base classes. |
| [`servers/Azure.Mcp.Server/`](https://github.com/microsoft/mcp/tree/main/servers/Azure.Mcp.Server) | The `azmcp` executable. `src/Program.cs` registers every toolset, including `AzureBackupSetup`. `docs/` holds the command reference and test prompts. | **Yes:** docs, `README.md`, `consolidated-tools.json`, and changelog entries |
| [`tools/Azure.Mcp.Tools.AzureBackup/`](https://github.com/microsoft/mcp/tree/main/tools/Azure.Mcp.Tools.AzureBackup) | **The Azure Backup toolset**: commands, options, services, tests, test infrastructure, and skills | **Yes**, most of your work |
| `tools/Azure.Mcp.Tools.*` | The other ~60 Azure service toolsets | No, but they are good references |
| [`eng/`](https://github.com/microsoft/mcp/tree/main/eng) | Build, test, deployment, and validation scripts (`eng/scripts/*.ps1`) and the ToolDescriptionEvaluator | You run them; you don't edit them |
| [`docs/`](https://github.com/microsoft/mcp/tree/main/docs) | Repository-wide guides: recorded tests, changelog entries, AOT, auth, and renames | Read them |
| [`.github/`](https://github.com/microsoft/mcp/tree/main/.github) | Skills, agents, PR template, workflows, and CODEOWNERS | Read them; you rarely edit them |

Key repository-wide rules are in [`AGENTS.md`](https://github.com/microsoft/mcp/blob/main/AGENTS.md)
and [`CONTRIBUTING.md`](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md). Skim both
once.

### 1.3 Install prerequisites

| Tool | Why |
|:--|:--|
| **.NET 10 SDK** (version pinned in [`global.json`](https://github.com/microsoft/mcp/blob/main/global.json)) | Build and test |
| **PowerShell 7+** | All `eng/scripts` scripts |
| **Node.js LTS** (`node`, `npm`, and `npx` on PATH) | Running the released server, MCP Inspector, packaging checks, and cspell |
| **VS Code** with **GitHub Copilot**, **GitHub Copilot Chat**, and **C# Dev Kit** | Editing, debugging, running the local MCP server, and skills |
| **Azure CLI** and **Azure PowerShell** (`Az` module) | Signing in for tool runs and live tests, and deploying test resources |
| **Bicep CLI** | Test infrastructure (`test-resources.bicep`) |
| **GitHub CLI** (`gh`), optional | Forking, creating PRs, and checking CI from the terminal |

### 1.4 Fork, clone, branch, and build

The repository uses the **fork and pull request** model
([CONTRIBUTING.md › Development Process](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#development-process)).

```powershell
# 1. Fork microsoft/mcp on GitHub, then clone your fork.
#    (gh repo fork microsoft/mcp --clone does both and adds the upstream remote; skip to step 2.)
git clone https://github.com/<your-github-user>/mcp.git
cd mcp
git remote add upstream https://github.com/microsoft/mcp.git
git fetch upstream

# 2. Always branch from the latest upstream main
git checkout -b <alias>/azurebackup-<feature> upstream/main

# 3. Build the backup toolset (fast) and the server executable
dotnet build tools/Azure.Mcp.Tools.AzureBackup/src
dotnet build servers/Azure.Mcp.Server/src

# 4. Sanity check: list the backup tools your build exposes
servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe tools list --name-only --namespace azurebackup
```

The first build restores packages and takes several minutes; later builds are incremental.
Optionally, install the pre-push formatting hook with `./eng/scripts/Install-GitHooks.ps1`.
On macOS or Linux, the executable is `azmcp` with no `.exe` suffix, here and in every later
command.

### 1.5 The contribution workflow at a glance

```text
 Issue / design ─► Branch from upstream/main ─► Code + unit tests ─► Try it manually (1.6–1.7)
        │                                                                        │
        ▼                                                                        ▼
 Recorded tests ─► Docs + metadata + changelog (section 8) ─► Local validation (section 11)
        │
        ▼
 PR from your fork (section 9) ─► Review + "/azp run mcp - pullrequest - live" ─► Merge ─► Release
```

- Open or claim a GitHub issue first, and discuss significant changes with the area owners
  (CODEOWNERS for `/tools/Azure.Mcp.Tools.AzureBackup/`) before you code.
- Keep **one tool per PR**.
- Changelog entries are compiled into `CHANGELOG.md` at release time, so you only add a YAML
  entry.

### 1.6 How to test the tools

There are five ways to exercise a backup tool. Use **A** to see current shipped behavior, **B–D**
while developing, and **E** before every PR.

| Way | Needs a local build? | Calls Azure? | Best for |
|:--|:-:|:-:|:--|
| **A. Released server** (VS Code extension or `npx @azure/mcp`) | No | Yes | Seeing what customers get today and reproducing reported issues |
| **B. CLI against your build** | Yes | Yes | Fast iteration on one command with exact parameters |
| **C. Copilot Chat against your build** | Yes | Yes | End-to-end check that the **agent picks your tool** and fills parameters from natural language |
| **D. MCP Inspector against your build** | Yes | Yes | Seeing the tool's schema and description exactly as clients see them, and calling it with raw JSON |
| **E. Automated tests** (unit, recorded, live) | Yes | Unit and recorded: no. Live: yes. | Regression safety; required for every PR |

All manual options use your Azure sign-in, so run `az login` (and `Connect-AzAccount` for
scripts) against your **test** subscription first.

#### A. Use the released server

Use this to see current shipped behavior before you change anything.

- **VS Code:** install the [Azure MCP Server extension](https://marketplace.visualstudio.com/items?itemName=ms-azuretools.vscode-azure-mcp-server),
  then ask backup questions in Copilot Chat (Agent mode).
- **npx** (no install), using the same CLI syntax as in B:

  ```powershell
  npx -y @azure/mcp@latest azurebackup vault get --subscription <sub-id>
  ```

> When you test your local build (C), **disable the released Azure MCP server** in VS Code.
> Otherwise the agent sees two copies of every backup tool and may call the released one.

#### B. Run a tool from the command line

Every tool is also a CLI command. This is the fastest loop: edit, `dotnet build`, run.

```powershell
$azmcp = "servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe"

& $azmcp azurebackup vault get --subscription <sub-id>
& $azmcp azurebackup policy get --subscription <sub-id> --resource-group <rg> --vault <vault>
& $azmcp azurebackup policy get --help                  # every option and its description
& $azmcp tools list --namespace azurebackup             # full tool metadata as agents see it

# Negative checks: expect a 400 with an actionable message
& $azmcp azurebackup policy get --subscription <sub-id> --resource-group <rg>      # missing --vault
& $azmcp azurebackup policy get --subscription <sub-id> --resource-group <rg> --vault <vault> --vault-type xyz
```

The output is the JSON envelope the agent receives. `status` is the HTTP-like status code
(200, 400, 403, 404, …), `message` is a human-readable message or error guidance, and
`results` holds the command's result record serialized in camelCase.

#### C. Talk to your local build from Copilot Chat

Create `.vscode/mcp.json` in your clone. It is a local file, so don't commit it:

```json
{
  "servers": {
    "Azure MCP Server (Local Debug)": {
      "type": "stdio",
      "command": "${workspaceFolder}/servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe",
      "args": ["server", "start", "--mode", "all", "--namespace", "azurebackup"]
    }
  }
}
```

1. Build `servers/Azure.Mcp.Server/src`.
2. In VS Code, run **MCP: List Servers**, then start or restart **Azure MCP Server (Local Debug)**.
3. Open Copilot Chat in **Agent** mode. In the tools picker, confirm that the `azurebackup_*`
   tools from your local server are enabled.
4. Ask natural-language questions, such as the prompts for your tool in
   [`e2eTestPrompts.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/e2eTestPrompts.md).
5. Expand each **Ran `azurebackup_…`** entry in the chat to check **which tool** was called,
   **which parameters** were passed, and the raw result.

> **Stop the server before you rebuild, then start it again.** A running server locks the
> DLLs in `servers/Azure.Mcp.Server/src/bin/`, so builds fail with "file is being used by
> another process". Even when a build succeeds, the running server keeps the old binary loaded.

#### D. Inspect and call tools with MCP Inspector

[MCP Inspector](https://github.com/modelcontextprotocol/inspector) is the protocol's official
test client. It shows each tool's name, description, and input schema, and lets you call tools
with explicit JSON:

```powershell
npx @modelcontextprotocol/inspector servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe server start --mode all --namespace azurebackup
```

In the browser UI, select **Connect** → **Tools** → **List Tools**, choose your tool, fill in the
parameters, and select **Run Tool**. Use it to confirm the following:

- Required and optional parameters appear as you intended.
- Descriptions read well.
- The `annotations` (read-only, destructive, and so on) are correct.

#### E. Run the automated tests

| Suite | Command | Azure needed? |
|:--|:--|:--|
| Unit tests (mocked service) | `./eng/scripts/Test-Code.ps1 -Paths AzureBackup` | No |
| One test class | `dotnet test --project tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests --filter-class "*PolicyGetCommandTests"` | No |
| Recorded tests (playback) | `./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType Recorded` with **Playback** mode (see below) | No (replays saved HTTP) |
| Unit + recorded | `./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType All` with **Playback** mode | No |
| Live tests | `./eng/scripts/Deploy-TestResources.ps1 -Paths AzureBackup`, then `./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType Live` with **Live** mode | **Yes**; creates billable resources, so ask first |

> **`-TestType` selects *which* tests run; it does not choose playback or live.** The mode comes
> from `"TestMode"` in `tests/Azure.Mcp.Tools.AzureBackup.Tests/.testsettings.json`. If that
> file is **absent**, recorded tests replay offline. If it exists, `"Playback"` replays offline,
> while **`"Live"`** (the value `Deploy-TestResources.ps1` writes) and `"Record"` make **real
> Azure calls, including writes**. Before any offline run with `-TestType Recorded` or `All`,
> confirm `"TestMode": "Playback"` or remove the file. Set `"Live"` only when you intend live
> validation.

Run the unit tests right after your first build to confirm that your environment works. For
recording new tests, see [section 7](#7-testing-in-depth).

### 1.7 Manual test checklist for a backup tool

Run through this list for every tool you add or change, using **B**, **C**, or **D** against
your local build. Record the results in your PR description.

**Functional**

- [ ] Happy path on a **Recovery Services vault (RSV)**.
- [ ] Happy path on a **Backup vault (DPP)**, or a clear "not supported" message if it's RSV-only.
- [ ] Vault-type **auto-detection** works when `--vault-type` is omitted.
- [ ] `--vault` given as a **full ARM resource ID** works.
- [ ] `--subscription` works with both the **subscription ID and its name**.
- [ ] Long-running operations return in reasonable time with a job or operation ID that
      `azurebackup_job_get` or `azurebackup_operation_get` can follow.

**Errors**

- [ ] A missing required option returns **400** and names the option.
- [ ] An invalid value (such as an enum or range) returns **400** and lists the allowed values.
- [ ] A vault or item that doesn't exist returns **404** with a helpful message.
- [ ] Insufficient RBAC (for example, a *Backup Reader* identity on a write tool) returns
      **403** with a clear message.
- [ ] Nothing sensitive (keys, tokens, or connection strings) appears in output or logs.

**Agent experience**

- [ ] Every prompt you add to `e2eTestPrompts.md` makes Copilot choose **your** tool (C).
- [ ] Prompts for **neighboring backup tools** still choose those tools (no regressions).
- [ ] For destructive tools, the client asks for confirmation, and the description warns about
      irreversible effects.
- [ ] The tool is still reachable in **namespace** and **consolidated** modes (see 1.8).

**Hygiene**

- [ ] Never test irreversible settings, such as immutability `Locked` or soft delete
      `AlwaysOn`, on shared or long-lived vaults.
- [ ] Delete what you created, or let the test resource group expire.

### 1.8 Test in other server modes

Customers rarely run `--mode all`. Change the `args` in your `mcp.json` and restart to confirm
your tool works the way customers reach it:

| Mode | `args` | What to verify |
|:--|:--|:--|
| Namespace (default) | `["server", "start", "--namespace", "azurebackup"]` | The agent reaches your command through the single `azurebackup` tool. |
| Consolidated | `["server", "start", "--mode", "consolidated", "--namespace", "azurebackup"]` | Your command appears under the right group in `consolidated-tools.json` (for example `get_azure_backup_details`). |
| All | `["server", "start", "--mode", "all", "--namespace", "azurebackup"]` | Each command is its own tool. This is best for development. |

To test **remote HTTP mode** (multi-user hosting), follow
[CONTRIBUTING.md › Run the Azure MCP server in HTTP mode](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#run-the-azure-mcp-server-in-http-mode).

### 1.9 Debug a command

- **Fastest:** set breakpoints in VS Code and run `azmcp.exe` with the CLI arguments under a
  `coreclr` launch configuration (`"program"` set to the `azmcp.exe` path above and `"args"` set to
  `["azurebackup", "policy", "get", ...]`).
  <!-- cspell:ignore coreclr VMPROTECTEDITEM DISKID OUTPUTKEY -->
- **Through the agent:** start the local debug MCP server (C), then use **Debug: Attach to
  Process** and select `azmcp.exe`.
- **From tests:** debug a single unit test with C# Dev Kit's Test Explorer.

---

## 2. MCP in 10 minutes

### What is MCP?

The **Model Context Protocol (MCP)** is an open protocol that lets AI agents, such as GitHub
Copilot in VS Code or Claude, call external **tools**. An **MCP server** publishes a list of
tools. Each tool has a name, a natural-language description, and a JSON schema of parameters.
When a user asks *"Is my VM backed up?"*, the agent reads the tool descriptions, **chooses** the
best match, fills in the parameters, and calls it.

**Azure MCP Server** (`azmcp`) is Microsoft's MCP server for Azure. Azure Backup is one
**namespace** (`azurebackup`) inside it.

### How a C# command becomes an AI tool

Each backup operation is written **once**, as a C# command class. The same code is then
exposed three ways:

```text
                     C# command class (e.g. PolicyGetCommand)
                                    │
         ┌──────────────────────────┼───────────────────────────┐
         ▼                          ▼                           ▼
   CLI command                MCP tool name               Consolidated tool
 azmcp azurebackup         azurebackup_policy_get     get_azure_backup_details
   policy get                (--mode all)              (--mode consolidated)
```

| Concept | Rule | Example |
|:--|:--|:--|
| **Namespace** | One per service area | `azurebackup` |
| **Command group** | Lowercase noun; no dashes | `policy`, `protecteditem`, `vault privateendpoint` |
| **Command** | Lowercase verb, dashes allowed | `get`, `update-protection` |
| **MCP tool name** | `namespace_group[_subgroup]_command` | `azurebackup_vault_privateendpoint_get` |
| **Options and parameters** | C# property name converted to kebab-case | `ResourceGroup` → `--resource-group` |
| **Required or optional** | A non-nullable (`required`) property is a required option; a nullable (`?`) property is optional | `public required string Vault` vs `public string? Policy` |

### Why the description is the most important line you write

The agent selects a tool **only** by comparing the user's prompt with tool descriptions. A
correct tool with a vague description will never be called. That is why every new or changed
description is scored with the **ToolDescriptionEvaluator**, which needs a confidence of at
least `0.4` and a top-3 ranking. See [section 6, step 9](#step-9--make-the-tool-discoverable).

### Tool metadata (safety annotations)

Every command declares annotations that clients use to warn users or require confirmation:

| Flag | Meaning for backup tools |
|:--|:--|
| `ReadOnly` | Only reads (`get`, `list`, `status`). |
| `Destructive` | Can reduce protection or is irreversible: creating or updating policies, disabling MUA, setting soft delete to `AlwaysOn`, locking immutability, deleting. **When unsure, set it to `true`.** |
| `Idempotent` | Repeating the call with the same input has no extra effect. |
| `Secret` | Returns secrets. This is almost never true for backup. |
| `LocalRequired` | Needs local machine resources. This is `false` for every backup tool. |
| `OpenWorld` | Talks to arbitrary external systems. This is `false` for every backup tool. |

### Server modes you will hear about

| Mode | What the agent sees |
|:--|:--|
| `namespace` (default) | One tool per namespace (`azurebackup`), which routes internally. |
| `all` | Every command as its own tool (`azurebackup_policy_get`, …). **Best for development.** |
| `consolidated` | Related commands grouped by metadata (`get_azure_backup_details`, …). |
| `single` | A single `azure` tool for everything. |

### Two vault platforms behind one command set

Azure Backup has two resource providers. The toolset hides that split, so users get one set of
commands:

| Short name | Resource provider | Azure SDK | Typical workloads |
|:--|:--|:--|:--|
| **RSV** | Recovery Services vault (`Microsoft.RecoveryServices`) | `Azure.ResourceManager.RecoveryServicesBackup` | Azure VM, SQL in VM, SAP HANA, Azure Files |
| **DPP** | Backup vault (`Microsoft.DataProtection`) | `Azure.ResourceManager.DataProtectionBackup` | Disk, Blob, AKS, PostgreSQL Flexible, ADLS, Elastic SAN, Cosmos DB |

Most commands accept `--vault-type rsv|dpp`. If it's omitted, the service auto-detects by trying
RSV and then DPP.

---

## 3. Anatomy of a backup command

### The layers

```text
 Agent / CLI
     │  azurebackup_policy_get { vault, resource-group, policy? }
     ▼
 ┌─────────────────────────────────────────────────────────────────────────┐
 │ 1. Options POCO           PolicyGetOptions : BaseAzureBackupOptions     │  what the user can pass
 │ 2. Command                PolicyGetCommand : BaseAzureBackupCommand<…>  │  validate, call, shape
 │ 3. Service facade         IAzureBackupService / AzureBackupService      │  routes RSV vs DPP
 │ 4. Platform operations    RsvBackupOperations | DppBackupOperations     │  Azure SDK calls
 │ 5. Models + JSON context  BackupPolicyInfo, AzureBackupJsonContext      │  AOT-safe JSON output
 └─────────────────────────────────────────────────────────────────────────┘
     ▲
 Registered in AzureBackupSetup.cs (dependency injection + command tree)
```

### Walkthrough: `azurebackup policy get`

**① Options:** [`Options/Policy/PolicyGetOptions.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Options/Policy/PolicyGetOptions.cs).
`BaseAzureBackupOptions` already provides `--subscription`, `--tenant`, `--resource-group`,
`--vault`, and `--vault-type`, so this file adds only the command-specific option:

```csharp
public sealed class PolicyGetOptions : BaseAzureBackupOptions
{
    [Option(Description = AzureBackupOptionDefinitions.Policy)]
    public string? Policy { get; set; }          // nullable → optional --policy
}
```

**② Command:** [`Commands/Policy/PolicyGetCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Policy/PolicyGetCommand.cs).
Metadata (name, description, and safety flags) lives in one attribute. Options arrive already
bound and validated:

```csharp
[CommandMetadata(
    Id = "5f7ef3ae-…",            // unique GUID per command; never reuse
    Name = "get",
    Title = "Get Backup Policy",
    Description = """ Retrieves backup policy information. When --policy is specified … """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false, Idempotent = true, OpenWorld = false,
    ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class PolicyGetCommand(ILogger<PolicyGetCommand> logger, IAzureBackupService azureBackupService,
    ISubscriptionResolver subscriptionResolver)
    : BaseAzureBackupCommand<PolicyGetOptions, PolicyGetCommand.PolicyGetCommandResult>(subscriptionResolver)
{
    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, PolicyGetOptions options, CancellationToken cancellationToken)
    {
        AzureBackupTelemetryTags.AddSubscriptionTag(context.Activity, options.Subscription);
        AzureBackupTelemetryTags.AddVaultTags(context.Activity, options.VaultType);
        try
        {
            var policy = await azureBackupService.GetPolicyAsync(options.Vault, options.ResourceGroup,
                options.Subscription!, options.Policy!, options.VaultType, options.Tenant, cancellationToken);
            context.Response.Results = ResponseResult.Create(new([policy]), AzureBackupJsonContext.Default.PolicyGetCommandResult);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting policy. Policy: {Policy}, Vault: {Vault}", options.Policy, options.Vault);
            HandleException(context, ex);            // ALWAYS — turns exceptions into a proper status + message
        }
        return context.Response;
    }

    public sealed record PolicyGetCommandResult(List<BackupPolicyInfo> Policies);
}
```

(This is simplified. The real command also handles the list case.)

**③ Service facade:** [`Services/AzureBackupService.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/AzureBackupService.cs)
resolves the subscription and vault type, then dispatches:

```csharp
var resolvedType = await ResolveVaultTypeAsync(vaultName, resourceGroup, subscription, vaultType, tenant, cancellationToken);
return VaultTypeResolver.IsRsv(resolvedType)
    ? await rsvOps.GetPolicyAsync(vaultName, resourceGroup, subscription, policyName, tenant, cancellationToken)
    : await dppOps.GetPolicyAsync(vaultName, resourceGroup, subscription, policyName, tenant, cancellationToken);
```

**④ Platform operations:** `RsvBackupOperations` and `DppBackupOperations` call the Azure SDKs
and map SDK objects to toolset models. Workload differences are kept as data in
`RsvDatasourceRegistry` and `DppDatasourceRegistry`, not as `if` statements.

**⑤ JSON context:** [`Commands/AzureBackupJsonContext.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/AzureBackupJsonContext.cs)
must list every result and model type with `[JsonSerializable(typeof(...))]`. The server is
compiled **ahead-of-time (AOT)**, which forbids reflection-based JSON. A missing entry fails at
runtime, so it's not caught at compile time.

**⑥ Registration:** [`AzureBackupSetup.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/AzureBackupSetup.cs) registers the command
with dependency injection (`services.AddSingleton<PolicyGetCommand>()`) and attaches it to the
`policy` group (`policy.AddCommand<PolicyGetCommand>(serviceProvider)`).

### Where things live

```text
tools/Azure.Mcp.Tools.AzureBackup/
├── src/
│   ├── AzureBackupSetup.cs                         ← register commands + groups
│   ├── Commands/
│   │   ├── BaseAzureBackupCommand.cs               ← vault-scoped base (vault reference parsing, --vault-type check)
│   │   ├── AzureBackupJsonContext.cs               ← AOT JSON registration
│   │   ├── AzureBackupErrorGuidance.cs             ← friendly messages for invalid-parameter errors
│   │   └── {Group}/{Resource}{Operation}Command.cs
│   ├── Options/
│   │   ├── BaseAzureBackupOptions.cs               ← --vault, --resource-group, --vault-type, --subscription, --tenant
│   │   ├── AzureBackupOptionDefinitions.cs         ← shared option descriptions (const strings)
│   │   └── {Group}/{Resource}{Operation}Options.cs
│   ├── Services/
│   │   ├── IAzureBackupService.cs / AzureBackupService.cs      ← facade + routing
│   │   ├── IRsvBackupOperations.cs / RsvBackupOperations*.cs   ← RSV SDK calls
│   │   ├── IDppBackupOperations.cs / DppBackupOperations.cs    ← DPP SDK calls
│   │   ├── RsvDatasourceRegistry.cs / DppDatasourceRegistry.cs ← workload profiles (data-driven)
│   │   └── Policy/                                 ← policy builders and validators
│   └── Models/                                     ← result records, AzureBackupTelemetryTags
├── tests/
│   ├── Azure.Mcp.Tools.AzureBackup.Tests/
│   │   ├── {Group}/{Resource}{Operation}CommandTests.cs   ← unit tests (mocked service)
│   │   ├── Services/…Tests.cs                              ← service/validator unit tests
│   │   ├── AzureBackup*CommandTests.cs                     ← recorded tests (real HTTP, replayed)
│   │   └── assets.json                                     ← pointer to stored recordings
│   ├── test-resources.bicep                         ← Azure resources for live tests
│   ├── test-resources-pre.ps1 / test-resources-post.ps1
│   └── manual-test-*.md                             ← manual-only scenarios
├── docs/architecture.md, docs/feature-owner-onboarding.md (this file)
└── skills/                                          ← Copilot skills for this toolset
```

### Find the code for any tool

For `azurebackup_<group>_<command>`, look in:

- Command: `src/Commands/<Group>/<Group><Command>Command.cs`, for example
  `azurebackup_protecteditem_update-protection` → `Commands/ProtectedItem/ProtectedItemUpdateProtectionCommand.cs`
- Options: `src/Options/<Group>/<Group><Command>Options.cs`
- Unit tests: `tests/Azure.Mcp.Tools.AzureBackup.Tests/<Group>/<Group><Command>CommandTests.cs`
- Recorded tests: search for the tool name in `tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackup*CommandTests.cs`

---

## 4. Current backup commands

The `azurebackup` namespace currently exposes **34 tools** in 13 command groups plus the nested
`vault privateendpoint` group. The source of truth is
[`AzureBackupSetup.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/AzureBackupSetup.cs).

**Legend**

- **Vault:** `RSV`, `DPP`, `Both` (routed by `--vault-type` or auto-detected), or `Sub`
  (subscription- or resource-scoped rather than vault-scoped).
- **Mode:** `RO` = read-only; `Write` = mutating but not destructive; `Destructive` =
  `Destructive = true`.
- **Consolidated tool:** the group in
  [`consolidated-tools.json`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json).

### Vault

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_vault_get` | Get one vault or list RSV and DPP vaults; `--expand security\|mua\|all` adds posture fields | Both | RO | `get_azure_backup_details` |
| `azurebackup_vault_create` | Create an RSV or DPP vault; rejects existing vaults | Both | Destructive | `create_azure_backup_resources` |
| `azurebackup_vault_update` | Update redundancy, soft delete, immutability, identity, and public network access | Both | Destructive | `update_azure_backup_settings` |

### Vault private endpoint (`vault privateendpoint`)

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_vault_privateendpoint_create` | Create a v2 private endpoint for a vault, optionally auto-approving it | RSV | Destructive | `create_azure_backup_resources` |
| `azurebackup_vault_privateendpoint_get` | Get one private endpoint connection or list connections | RSV | RO | `get_azure_backup_details` |
| `azurebackup_vault_privateendpoint_delete` | Delete a private endpoint connection on the vault | RSV | Destructive | `update_azure_backup_settings` |
| `azurebackup_vault_privateendpoint_approve-reject` | Approve or reject a pending connection | RSV | Destructive | `update_azure_backup_settings` |

### Policy

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_policy_get` | Get one policy or list policies in a vault | Both | RO | `get_azure_backup_details` |
| `azurebackup_policy_create` | Create a workload policy with schedule and retention rules | Both | Destructive | `create_azure_backup_resources` |
| `azurebackup_policy_update` | Update an existing policy, preserving omitted settings | RSV | Destructive | `update_azure_backup_settings` |

### Protected item

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_protecteditem_get` | Get one protected item or backup instance, or list them | Both | RO | `get_azure_backup_details` |
| `azurebackup_protecteditem_protect` | Enable protection for a VM, disk, file share, SQL/HANA database, or other datasource | Both | Destructive | `create_azure_backup_resources` |
| `azurebackup_protecteditem_update-protection` | Change the policy or selective-disk configuration of a protected IaaS VM | RSV (IaaS VM) | Destructive | `update_azure_backup_settings` |
| `azurebackup_protecteditem_undelete` | Restore a soft-deleted item to active protection | Both | Destructive | `update_azure_backup_settings` |

### Protectable item

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_protectableitem_list` | List discovered SQL/HANA databases and file shares available for protection | RSV | RO | `get_azure_backup_details` |
| `azurebackup_protectableitem_inquire` | Trigger discovery inside a registered container | RSV | Write | `refresh_azure_backup_containers` |

### Container

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_container_get` | Check whether a storage account, VM, or workload server is registered | RSV | RO | `get_azure_backup_details` |
| `azurebackup_container_list-available` | List storage accounts that can be registered for Azure Files backup | RSV | RO | `get_azure_backup_details` |
| `azurebackup_container_refresh` | Trigger vault container discovery (`RefreshContainers`) | RSV | Write | `refresh_azure_backup_containers` |
| `azurebackup_container_register` | Register a storage account as an Azure Files backup container | RSV | Write | `refresh_azure_backup_containers` |

### Backup, job, operation, and recovery point

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_backup_status` | Check whether a datasource is protected (by ARM ID and location) | Sub (RSV API) | RO | `get_azure_backup_details` |
| `azurebackup_job_get` | Get one job, including failure diagnostics, or list jobs | Both | RO | `get_azure_backup_details` |
| `azurebackup_operation_get` | Read asynchronous operation status separately from job status | RSV | RO | `get_azure_backup_details` |
| `azurebackup_recoverypoint_get` | Get one recovery point or list recovery points for a protected item | Both | RO | `get_azure_backup_details` |

### Governance and disaster recovery

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_governance_find-unprotected` | Scan a subscription for resources without backup | Sub (RSV + DPP) | RO | `get_azure_backup_details` |
| `azurebackup_governance_immutability` | Configure vault immutability (`Locked` is irreversible) | Both | Destructive | `update_azure_backup_settings` |
| `azurebackup_governance_soft-delete` | Configure soft delete (`AlwaysOn` is irreversible) | Both | Destructive | `update_azure_backup_settings` |
| `azurebackup_disasterrecovery_enable-crr` | Enable Cross-Region Restore on a GRS vault | Both | Destructive | `update_azure_backup_settings` |

### Security and Resource Guard

| MCP tool name | Purpose | Vault | Mode | Consolidated tool |
|:--|:--|:--|:--|:--|
| `azurebackup_security_enable-mua` | Enable Multi-User Authorization by linking a Resource Guard | Both | Destructive | `update_azure_backup_settings` |
| `azurebackup_security_disable-mua` | Disable MUA by unlinking the Resource Guard | Both | Destructive | `update_azure_backup_settings` |
| `azurebackup_security_configure-encryption` | Configure customer-managed key (CMK) encryption | Both | Destructive | `update_azure_backup_settings` |
| `azurebackup_resourceguard_create` | Create a `Microsoft.DataProtection/resourceGuards` resource | Sub | Destructive | `create_azure_backup_resources` |
| `azurebackup_resourceguard_get` | Get one Resource Guard or list them | Sub | RO | `get_azure_backup_details` |
| `azurebackup_resourceguard_delete` | Delete a Resource Guard, which removes MUA from linked vaults | Sub | Destructive | `update_azure_backup_settings` |

### Not covered yet (good first contributions)

- **Restore**, **on-demand backup (backup now)**, and **stop protection** have no tools.
- DPP support is missing for private endpoints, `policy update`, containers, protectable items,
  `operation get`, and `protecteditem update-protection`.

---

## 5. Playbook: modify an existing tool

Most backup feature work is a **modification**, not a new tool. Extending a tool keeps the tool
list short and helps agent selection. Find your scenario below. Each one lists the files to
touch, then the [common closing steps](#55-common-closing-steps-for-every-modification).

### 5.1 Add a new option to an existing command

*Example: add `--include-archived` to `recoverypoint get`.*

| Step | File | What to do |
|:--|:--|:--|
| 1 | `src/Options/AzureBackupOptionDefinitions.cs` | Add a `const string` description for the option. Say what it does, its allowed values, its default, and which vault types support it. |
| 2 | `src/Options/<Group>/<Command>Options.cs` | Add a property such as `[Option(Description = AzureBackupOptionDefinitions.IncludeArchived)] public bool? IncludeArchived { get; set; }`. **New options on existing tools should be optional (nullable)** so existing prompts and callers keep working. |
| 3 | `src/Commands/<Group>/<Command>Command.cs` | Pass the value to the service. If it's valid only in some cases, such as RSV only or only alongside another option, add the rule in `ValidateOptions` with an actionable message. |
| 4 | `src/Services/IAzureBackupService.cs`, `AzureBackupService.cs`, and `Rsv/DppBackupOperations` | Add the parameter before `tenant` and `cancellationToken` (keep those last), use it in the SDK call, and update every caller and unit-test mock (`Service.XxxAsync(...)` argument lists) to match. |
| 5 | Unit tests | Add binding and validation cases (`[Theory]` with valid and invalid argument strings), and assert that the service receives the value (`Arg.Is(...)`). |
| 6 | Recorded test | If the HTTP request changes, add or update a recorded test and re-record (see [7.3](#73-record-and-play-back)). |
| 7 | Description | If the option changes *when* agents should pick the tool, update the command `Description` and re-run the evaluator. |
| 8 | Docs | Add the option to the command block and parameter table in `azmcp-commands.md`, then run `Update-AzCommandsMetadata.ps1`. Add a prompt that uses the option to `e2eTestPrompts.md`. |

### 5.2 Fix a bug or change behavior

1. **Reproduce first.** Run the CLI command from [section 1.6 B](#b-run-a-tool-from-the-command-line),
   or ask Copilot through the local debug server.
2. **Write a failing unit test** that captures the bug, either in the command tests or in a
   `Services/*Tests.cs` file if the logic is in the service, builder, or validator.
3. Fix the bug in the lowest layer that owns it: the SDK mapping goes in `*Operations`, routing in
   `AzureBackupService`, and input rules in the command's `ValidateOptions` or `Services/Policy/*Validator`.
4. If the HTTP traffic changes, **re-record** the affected recorded tests.
5. Add a changelog entry with `section: "Bugs Fixed"` that describes the user-visible symptom.

### 5.3 Add DPP (or RSV) support to a command that supports one vault type

1. In `AzureBackupService`, replace the RSV-only path or the `NotSupportedException` with the
   `ResolveVaultTypeAsync` → `IsRsv ? rsvOps : dppOps` pattern shown in
   [section 3](#walkthrough-azurebackup-policy-get).
2. Add the method to `IDppBackupOperations` and implement it in `DppBackupOperations`.
3. Reuse or extend the **shared model** so both platforms return the same shape. Add any
   DPP-only fields as nullable properties, and register new types in `AzureBackupJsonContext`.
4. Remove "RSV only" wording from the command `Description`, option descriptions, and
   `azmcp-commands.md`.
5. If the command derived from `SubscriptionCommand` because it was RSV-only, consider
   `BaseAzureBackupCommand` so `--vault-type` and vault resource IDs are handled for you.
6. Add a DPP vault to `test-resources.bicep` if one isn't present, plus a **DPP recorded test**.

### 5.4 Add a new workload or datasource type

Workload support is mostly **data-driven**:

1. **DPP:** add a `DppDatasourceProfile` to `DppDatasourceRegistry.AllProfiles` with the ARM
   type, aliases, store type, schedule and retention defaults, snapshot resource group needs,
   and naming modes. Look at the existing Disk, Blob, and AKS profiles first.
2. **RSV:** add an `RsvDatasourceProfile` to `RsvDatasourceRegistry.AllProfiles` with the SDK
   type selectors, container prefix, and discovery or registration requirements.
3. Check the commands that use workload logic: `policy create` (builders in `Services/Policy/`),
   `protecteditem protect`, `protectableitem list`, and `governance find-unprotected`.
4. Add registry tests (`DppDatasourceRegistryTests` / `RsvDatasourceRegistryTests`), builder
   tests, and a recorded test that protects or creates a policy for the new workload.
5. Update the workload table in [`architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md) and the descriptions that
   list supported workloads.

### 5.5 Common closing steps for every modification

- [ ] `dotnet build tools/Azure.Mcp.Tools.AzureBackup/src` succeeds with **0 warnings** (warnings fail CI).
- [ ] `dotnet format --include="tools/Azure.Mcp.Tools.AzureBackup/**/*.cs"`
- [ ] With `"TestMode": "Playback"` in `.testsettings.json` (or no settings file), `./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType All` passes (unit + recorded playback).
- [ ] Anything that changed behavior or HTTP traffic has been re-recorded, and `assets.json` is committed.
- [ ] Docs have been updated per the [change matrix](#8-what-to-update-for-each-kind-of-change).
- [ ] A changelog entry exists for anything a user would notice.

### 5.6 Changes that need extra care

| Change | Why it's risky | What to do |
|:--|:--|:--|
| Making an optional option **required** | Breaks existing callers and prompts | Avoid it. If unavoidable, treat it as a breaking change and use the `breaking-change` label. |
| **Removing or renaming** an option, command, or group | Breaks callers; tool names are a public contract | Follow the [Tool Rename Checklist](https://github.com/microsoft/mcp/blob/main/docs/tool-rename-checklist.md) and update `consolidated-tools.json`. |
| **Changing the response shape** | Agents and scripts parse the output | Add fields. Don't rename or remove them, and keep JSON property names camelCase. |
| Changing **metadata flags** (`ReadOnly`, `Destructive`, `Idempotent`, …) | Changes client confirmation prompts and can move the tool to another consolidated group | Move the tool to the consolidated group whose **six** flags all match, or add a new group (see [section 8](#8-what-to-update-for-each-kind-of-change)). |
| Changing the **description** | Changes which tool agents choose | Re-run the evaluator for **all** backup prompts, not only yours. |

---

## 6. Playbook: add a new tool

This section uses an **illustrative** command, `azurebackup backup trigger` (on-demand backup),
which is one of the gaps listed in [section 4](#not-covered-yet-good-first-contributions). Replace
names to match your feature.

### Step 0 — Design (write this in your issue before coding)

- [ ] Can an existing tool be extended instead? Check [section 4](#4-current-backup-commands)
      and [section 5](#5-playbook-modify-an-existing-tool).
- [ ] **Name:** `azmcp azurebackup <group> <command>`. Reuse an existing group if possible.
      Groups are lowercase concatenated nouns; commands are verbs.
- [ ] **Options:** reuse `--subscription`, `--resource-group`, `--vault`, `--vault-type`,
      `--protected-item`, and `--container`. Never use `--subscription-id`,
      `--resource-group-name`, or `-name` suffixes.
- [ ] **Vault support:** RSV, DPP, or both, and the error to return for the unsupported type.
- [ ] **Metadata flags:** decide `ReadOnly`, `Destructive`, and `Idempotent` (see
      [section 2](#tool-metadata-safety-annotations)), then find the consolidated group whose six
      flags match exactly, or plan a new group (see [section 8](#8-what-to-update-for-each-kind-of-change)).
- [ ] **Long-running?** If the SDK call is an LRO, use `WaitUntil.Started` plus
      `WaitForLroCompletionAsync` so playback tests don't spin on polling delays. Decide
      whether to return a job ID or wait for completion.
- [ ] **Response shape:** what agents need next, such as IDs to chain into `job get` or
      `operation get`.
- [ ] **SDK support:** confirm that the SDK version in
      [`Directory.Packages.props`](https://github.com/microsoft/mcp/blob/main/Directory.Packages.props) exposes the API. Ask
      before upgrading packages.
- [ ] **Public docs URL** for the Azure Backup capability. This is required in the PR description.
- [ ] **One tool per PR.** Plan a series of PRs for multi-tool features.

### Step 1 — Options

`src/Options/Backup/BackupTriggerOptions.cs`:

```csharp
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureBackup.Options.Backup;

public sealed class BackupTriggerOptions : BaseAzureBackupOptions
{
    [Option(Description = AzureBackupOptionDefinitions.ProtectedItem)]
    public required string ProtectedItem { get; set; }            // required → --protected-item

    [Option(Description = AzureBackupOptionDefinitions.Container)]
    public string? Container { get; set; }                        // optional → --container

    [Option(Description = AzureBackupOptionDefinitions.RetainUntil)]
    public DateTimeOffset? RetainUntil { get; set; }              // add the description const first
}
```

Rules:

- Derive from `BaseAzureBackupOptions` for vault-scoped commands. For subscription-scoped
  commands, implement `ISubscriptionOption` instead, as `ResourceGuardGetOptions` does.
- Use one flat class with `[Option]` attributes. **Do not** use `RegisterOptions`/`BindOptions`,
  `OptionDefinitions` static `Option<T>` objects, `.AsRequired()`, or an options inheritance
  chain beyond `BaseAzureBackupOptions`.
- Put description text in `AzureBackupOptionDefinitions` so it's shared and consistent.
- Enums work: `public AzureBackupSoftDeleteState? SoftDelete` becomes a constrained option.

### Step 2 — Service contract and implementation

1. `src/Services/IAzureBackupService.cs`: add the facade method.

   ```csharp
   Task<OperationResult> TriggerBackupAsync(string vaultName, string resourceGroup, string subscription,
       string protectedItem, string? container, DateTimeOffset? retainUntil,
       string? vaultType = null, string? tenant = null, CancellationToken cancellationToken = default);
   ```

2. `src/Services/AzureBackupService.cs`: resolve the subscription and vault type, then route to
   `rsvOps` or `dppOps` (copy the `GetPolicyAsync` pattern).
3. `IRsvBackupOperations` / `RsvBackupOperations` and `IDppBackupOperations` /
   `DppBackupOperations`: make the SDK call. Get ARM clients the same way neighboring methods
   do, so credentials, tenant, and the test proxy work automatically.
4. Put reusable output types in `src/Models/` as `sealed record`s.

Service rules:

- Stay **stateless**. The server runs in remote HTTP mode for many users at once, so don't
  cache per-user data in fields, read `HttpContext`, or branch on transport.
- Use `WaitUntil.Started` plus `WaitForLroCompletionAsync` for LROs.
- Throw meaningful exceptions, such as `ArgumentException` for bad input or
  `NotSupportedException` with guidance for unsupported vault types. The command turns them
  into responses.

### Step 3 — Command

`src/Commands/Backup/BackupTriggerCommand.cs`:

```csharp
[CommandMetadata(
    Id = "<run [guid]::NewGuid() and paste>",
    Name = "trigger",
    Title = "Trigger On-Demand Backup",
    Description = """
        Triggers an on-demand (ad hoc) backup for an already-protected item in a Recovery Services
        vault (RSV) or Backup vault (DPP). Use this to back up a VM, disk, database, or file share
        immediately instead of waiting for the scheduled policy. Returns the backup job ID; use
        'azurebackup job get' to track progress. Optionally set --retain-until to override retention.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = false,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class BackupTriggerCommand(
    ILogger<BackupTriggerCommand> logger,
    IAzureBackupService azureBackupService,
    ISubscriptionResolver subscriptionResolver)
    : BaseAzureBackupCommand<BackupTriggerOptions, BackupTriggerCommand.BackupTriggerCommandResult>(subscriptionResolver)
{
    public override void ValidateOptions(BackupTriggerOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        if (options.RetainUntil is { } until && until <= DateTimeOffset.UtcNow)
        {
            validationResult.Errors.Add("--retain-until must be a future date/time (ISO 8601).");
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, BackupTriggerOptions options, CancellationToken cancellationToken)
    {
        AzureBackupTelemetryTags.AddSubscriptionTag(context.Activity, options.Subscription);
        AzureBackupTelemetryTags.AddVaultTags(context.Activity, options.VaultType);

        try
        {
            var result = await azureBackupService.TriggerBackupAsync(
                options.Vault, options.ResourceGroup, options.Subscription!, options.ProtectedItem,
                options.Container, options.RetainUntil, options.VaultType, options.Tenant, cancellationToken);

            context.Response.Results = ResponseResult.Create(new(result), AzureBackupJsonContext.Default.BackupTriggerCommandResult);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error triggering backup. Vault: {Vault}, ProtectedItem: {ProtectedItem}", options.Vault, options.ProtectedItem);
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record BackupTriggerCommandResult(OperationResult Result);
}
```

Command rules:

- Make the class `sealed`, use a primary constructor, and put metadata **only** in
  `[CommandMetadata]`.
- Always call `HandleException(context, ex)`. For Azure `UserErrorInvalidRequestParameter`
  errors, `HandleAzureBackupException(...)` adds option-aware guidance.
- Override `GetErrorMessage` for friendly 404 and 403 messages (see `PolicyGetCommand`), and
  `GetStatusCode` only if an exception needs a different status than the default mapping.
- Log only safe values. **Never** log `{@Options}`, keys, tokens, or connection strings.
- Don't write `async` methods without `await`. CS1998 is a build break because warnings are
  errors.

### Step 4 — JSON context (AOT)

Add the following to `src/Commands/AzureBackupJsonContext.cs`:

```csharp
[JsonSerializable(typeof(BackupTriggerCommand.BackupTriggerCommandResult))]
// plus any NEW model types used inside the result
```

### Step 5 — Register the command

In `src/AzureBackupSetup.cs`:

```csharp
// ConfigureServices
services.AddSingleton<BackupTriggerCommand>();

// RegisterCommands — reuse the existing group, or create one with a clear description
backup.AddCommand<BackupTriggerCommand>(serviceProvider);
```

If you create a **new group**, its description is also shown to agents, so make it explicit.
Update `AzureBackupSetupTests` if it asserts the command tree.

### Step 6 — Build

```powershell
dotnet build tools/Azure.Mcp.Tools.AzureBackup/src
dotnet build servers/Azure.Mcp.Server/src
& servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe azurebackup backup trigger --help
```

### Step 7 — Unit tests

`tests/Azure.Mcp.Tools.AzureBackup.Tests/Backup/BackupTriggerCommandTests.cs`:

```csharp
public class BackupTriggerCommandTests : SubscriptionCommandUnitTestsBase<BackupTriggerCommand, IAzureBackupService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("trigger", CommandDefinition.Name);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Theory]
    [InlineData("--subscription sub --vault v --resource-group rg --protected-item pi", true)]
    [InlineData("--subscription sub --vault v --resource-group rg", false)]              // missing --protected-item
    [InlineData("--subscription sub --vault v --resource-group rg --protected-item pi --vault-type xyz", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.TriggerBackupAsync(default!, default!, default!, default!, default, default, default, default, default)
                .ReturnsForAnyArgs(new OperationResult(/* … */));
        }

        var response = await ExecuteCommandAsync(args);

        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        Service.TriggerBackupAsync(default!, default!, default!, default!, default, default, default, default, default)
            .ThrowsAsyncForAnyArgs(new RequestFailedException(404, "Not found"));

        var response = await ExecuteCommandAsync("--subscription sub --vault v --resource-group rg --protected-item pi");

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
    }

    // Also: success path deserializes via ValidateAndDeserializeResponse(response, AzureBackupJsonContext.Default.BackupTriggerCommandResult)
}
```

Minimum coverage: constructor and metadata, valid and invalid input (`[Theory]`), success with
deserialization, service errors (404, 403, generic), and each custom validation rule. Put
service, builder, and validator logic tests under `tests/.../Services/`.

### Step 8 — Recorded tests

Add the recorded tests to `AzureBackupCommandTests.cs`, or to a focused file such as
`AzureBackupBackupTriggerCommandTests.cs`, using the same base class and sanitizers:

```csharp
[Fact]
public async Task BackupTrigger_RsvVm_ReturnsJobId()
{
    var result = await CallToolAsync(
        "azurebackup_backup_trigger",
        new()
        {
            { "subscription", Settings.SubscriptionId },
            { "resource-group", Settings.ResourceGroupName },
            { "vault", $"{Settings.ResourceBaseName}-rsv" },
            // Saved while recording, replayed in playback (Settings.DeploymentOutputs is empty in playback)
            { "protected-item", RegisterOrRetrieveDeploymentOutputVariable("vmProtectedItem", "VMPROTECTEDITEM") }
        });

    var jobId = result.AssertProperty("result").AssertProperty("jobId").GetString();
    Assert.False(string.IsNullOrEmpty(jobId));
}
```

Then record and play back as described in [section 7.3](#73-record-and-play-back). If the
scenario needs new Azure resources, add them to `test-resources.bicep` and declare a Bicep
`output` for each value the test needs. Outputs surface as upper-case keys in
`Settings.DeploymentOutputs` (for example, `output diskId` → `DISKID`). Use
`test-resources-post.ps1` only for setup that Bicep can't do.

> **Never index `Settings.DeploymentOutputs` directly in a recorded test.** In playback, the
> harness replaces your settings with sanitized defaults whose `DeploymentOutputs` is empty, so
> the lookup throws `KeyNotFoundException` before the tool is called. Use
> `RegisterOrRetrieveDeploymentOutputVariable("<variableName>", "<OUTPUTKEY>")`, which stores
> the value in the recording during `Record` and reads it back during `Playback`.

### Step 9 — Make the tool discoverable

1. Write two or three realistic prompts, the way a customer would ask, for example
   *"Back up VM `<vm>` now in vault `<vault>`"*.
2. Test the description directly:

   ```powershell
   pushd eng/tools/ToolDescriptionEvaluator/src
   dotnet run -- --test-single-tool `
     --tool-description "<your description>" `
     --prompt "Back up VM myvm now in vault myvault" `
     --prompt "Trigger an on-demand backup for protected item X"
   popd
   ```

3. After adding the prompts to `e2eTestPrompts.md`, run the full evaluation for the area:
   `./eng/tools/ToolDescriptionEvaluator/scripts/Run-ToolDescriptionEvaluator.ps1 -BuildAzureMcp`.
4. The target is a confidence of **≥ 0.4** and a **top-3** ranking for every prompt, without
   pushing other `azurebackup_*` tools out of their own prompts. Put the score in the PR.

Tips for a high score: lead with the action verb and resource, use the words customers use
("back up now", "on-demand"), state RSV/DPP limits, and say what the tool returns and which tool
to call next.

### Step 10 — Docs, metadata, and changelog

Follow the **New tool** row of the [change matrix](#8-what-to-update-for-each-kind-of-change).

---

## 7. Testing in depth

### 7.1 The four kinds of tests

| Kind | Talks to Azure? | Where | Runs in CI | Use for |
|:--|:--|:--|:--|:--|
| **Unit** | No. The service is mocked with NSubstitute. | `tests/.../{Group}/*CommandTests.cs`, `tests/.../Services/*Tests.cs` | Always | Validation, binding, routing, builders, and error mapping |
| **Recorded** | Only while recording; replayed from disk in CI | `tests/.../AzureBackup*CommandTests.cs` (`RecordedCommandTestsBase`) | Always (playback) | Real SDK and HTTP behavior end to end through the MCP server |
| **Live** | Yes, every run | Same recorded tests in `Live` mode; `[LiveTestOnly]` for tests that can't replay | Live pipeline (`/azp run mcp - pullrequest - live`) | Long or timing-dependent E2E flows |
| **Manual** | Yes | `tests/manual-test-*.md` | No | Cross-tenant or human approval flows (for example, MUA) |

### 7.2 Test settings and test resources

- `tests/Azure.Mcp.Tools.AzureBackup.Tests/.testsettings.json` is **gitignored** and
  machine-specific. It holds the tenant, subscription, resource group, base name,
  `DeploymentOutputs`, and **`TestMode`** (`Live` | `Record` | `Playback`).
- It is generated when you deploy test resources:

  ```powershell
  Connect-AzAccount   # target subscription
  ./eng/scripts/Deploy-TestResources.ps1 -Paths AzureBackup
  ```

  This deploys [`test-resources.bicep`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/test-resources.bicep) (an RSV vault
  `{base}-rsv`, a DPP vault `{base}-dpp`, dependencies, and **role assignments**) and runs the
  pre and post scripts. Because it creates a resource group and role assignments, the deploying
  identity needs *Owner*, or *Contributor* plus *User Access Administrator* (or *Role Based Access
  Control Administrator*), on the subscription. *Contributor* or *Backup Contributor* alone fails
  with an authorization error. **Ask your lead before deploying**, because it creates billable
  resources.
- The generated file sets **`"TestMode": "Live"`**. Switch it to `Playback` (see 7.3) before
  running recorded tests offline, or they will call Azure.

### 7.3 Record and play back

1. Set `"TestMode": "Record"` in `.testsettings.json`.
2. Run only your tests:
   `dotnet test --project tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests --filter-method "*BackupTrigger*"`
3. **Inspect the recordings for secrets and customer data:**
   `./.proxy/Azure.Sdk.Tools.TestProxy.exe config locate -a tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/assets.json`
4. Set `"TestMode": "Playback"` and re-run. The tests must pass without Azure access.
5. Push the recordings:
   `./.proxy/Azure.Sdk.Tools.TestProxy.exe push -a tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/assets.json`
6. **Commit the updated `Tag` in [`assets.json`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/assets.json).**
   The recordings live in `Azure/azure-sdk-assets`, not in this repository.

The backup test class already relaxes body matching and sanitizes hostnames, async-operation
tokens, and the resource group name. If your API returns new identifiers that are later used in
URLs, read the comments at the top of
[`AzureBackupCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackupCommandTests.cs)
before adding sanitizers. Full details are in [`docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md).

---

## 8. What to update for each kind of change

✅ = required, ◻ = if applicable, — = not needed.

| File / step | New tool | New option | Bug fix | Description or metadata change | New workload | Rename or remove |
|:--|:-:|:-:|:-:|:-:|:-:|:-:|
| Code: options, command, service, operations | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| `AzureBackupJsonContext.cs` (new types) | ✅ | ◻ | ◻ | — | ◻ | — |
| `AzureBackupSetup.cs` registration | ✅ | — | — | — | — | ✅ |
| Unit tests | ✅ | ✅ | ✅ | ◻ | ✅ | ✅ |
| Recorded tests + `assets.json` tag | ✅ | ◻ (if HTTP changes) | ◻ (if HTTP changes) | — | ✅ | ◻ |
| `test-resources.bicep` / `-post.ps1` | ◻ | ◻ | — | — | ◻ | — |
| [`azmcp-commands.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md) + `./eng/scripts/Update-AzCommandsMetadata.ps1` | ✅ | ✅ | ◻ | ✅ | ◻ | ✅ |
| [`e2eTestPrompts.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/e2eTestPrompts.md) (Azure Backup table, sorted by tool name) | ✅ | ◻ | — | ◻ | ◻ | ✅ |
| [`consolidated-tools.json`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json) | ✅ | — | — | ◻ (if flags change) | — | ✅ |
| [`servers/Azure.Mcp.Server/README.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md) + `./eng/scripts/Process-PackageReadMe.ps1` | ✅ | ◻ | — | — | ◻ | ✅ |
| ToolDescriptionEvaluator score in the PR | ✅ | ◻ | — | ✅ | ◻ | ✅ |
| Changelog entry (`servers/Azure.Mcp.Server/changelog-entries/*.yaml`) | ✅ | ✅ | ✅ | ◻ | ✅ | ✅ (Breaking Changes) |
| Toolset [`README.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/README.md) / [`architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md) / this guide's [inventory](#4-current-backup-commands) | ✅ | ◻ | — | — | ✅ | ✅ |
| [Tool Rename Checklist](https://github.com/microsoft/mcp/blob/main/docs/tool-rename-checklist.md) + `breaking-change` label | — | — | — | — | — | ✅ |
| [`cspell.yaml`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/cspell.yaml) for new terms | ◻ | ◻ | ◻ | ◻ | ◻ | ◻ |

**Consolidated tool groups for backup.** A command can join a group only if **all six**
metadata flags match the group's `toolMetadata` exactly: `Destructive`, `Idempotent`,
`OpenWorld`, `ReadOnly`, `Secret`, and `LocalRequired`. Every command must also belong to a
group. In Debug builds, consolidated tool discovery **throws** if a mapped command's metadata
doesn't match or a command is unmapped. Release builds only log a warning, and consolidated
discovery for that command breaks.

| Consolidated tool | ReadOnly | Destructive | Idempotent | Used for |
|:--|:-:|:-:|:-:|:--|
| `get_azure_backup_details` | ✅ | ❌ | ✅ | All `get`, `list`, and `status` reads |
| `create_azure_backup_resources` | ❌ | ✅ | ❌ | Creating vaults, policies, protection, guards, and endpoints |
| `update_azure_backup_settings` | ❌ | ✅ | ✅ | Updating, configuring, enabling or disabling, deleting, and undeleting |
| `refresh_azure_backup_containers` | ❌ | ❌ | ✅ | Non-destructive, repeatable discovery and registration triggers |

All four groups have `OpenWorld`, `Secret`, and `LocalRequired` set to `false`.

**If no group matches, add a new one.** For example, the illustrative `backup trigger`
command from [section 6](#6-playbook-add-a-new-tool) is `ReadOnly=false`, `Destructive=false`,
and `Idempotent=false`. That matches none of the groups above, so it needs a new entry in
`consolidated-tools.json`. Copy an existing backup entry and set each `toolMetadata.<flag>.value`
to match the command:

```jsonc
{
  "name": "start_azure_backup_operations",            // verb_azure_backup_noun, unique across the file
  "description": "Start on-demand Azure Backup operations, such as an ad hoc backup of a protected item.",
  "toolMetadata": {
    "destructive":   { "value": false, "description": "..." },
    "idempotent":    { "value": false, "description": "..." },
    "openWorld":     { "value": false, "description": "..." },
    "readOnly":      { "value": false, "description": "..." },
    "secret":        { "value": false, "description": "..." },
    "localRequired": { "value": false, "description": "..." }
  },
  "mappedToolList": [ "azurebackup_backup_trigger" ]
}
```

Verify with the server's consolidated discovery tests, which load the real
`consolidated-tools.json` and also run in CI:

```powershell
dotnet test --project servers/Azure.Mcp.Server/tests/Azure.Mcp.Server.Tests --filter-class "*ConsolidatedToolDiscoveryStrategyTests"
```

A metadata mismatch fails with `Command '...' has mismatched ToolMetadata for consolidated tool
'...'`. You can also try the tool in consolidated mode from Copilot Chat (see
[1.8](#18-test-in-other-server-modes)).

**Changelog entry:**

```powershell
./eng/scripts/New-ChangelogEntry.ps1 -ChangelogPath "servers/Azure.Mcp.Server/CHANGELOG.md" `
  -Section "Features Added" -Description "Added Azure Backup ``backup trigger`` tool to start an on-demand backup."
```

The YAML needs a non-empty `changes` array, and each entry needs a valid `section` and a
`description`. See [`docs/changelog-entries.md`](https://github.com/microsoft/mcp/blob/main/docs/changelog-entries.md).

---

## 9. Pull request checklist

Copy this list into your PR description.

**Code and quality**

- [ ] One tool per PR; branch based on `upstream/main`; clean commit history.
- [ ] Sealed command with a primary constructor and `[CommandMetadata]` with a **new unique GUID**.
- [ ] Flat `[Option]` options POCO; `--subscription` / `--resource-group` / `--vault` naming.
- [ ] Every `catch` calls `HandleException` (or `HandleAzureBackupException`); no sensitive logging.
- [ ] Every new result or model type is in `AzureBackupJsonContext`.
- [ ] The command is registered in `AzureBackupSetup.cs`.
- [ ] Stateless and transport-agnostic (works in stdio and remote HTTP).
- [ ] Telemetry tags are added (`AzureBackupTelemetryTags`).
- [ ] URL or URI inputs are hardened (run the `harden-tool-url-inputs` skill if applicable).

**Validation**

- [ ] `dotnet build` succeeds with 0 warnings.
- [ ] `dotnet format --verify-no-changes --include "tools/Azure.Mcp.Tools.AzureBackup/**"` is clean.
- [ ] `./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType All` passes in **Playback** mode (`"TestMode": "Playback"` or no `.testsettings.json`).
- [ ] Recordings are pushed, the `assets.json` tag is committed, and playback is green.
- [ ] `.\eng\common\spelling\Invoke-Cspell.ps1` is clean.
- [ ] `./eng/scripts/Build-Local.ps1 -VerifyNpx` passes. For new SDK dependencies, run
      `./eng/scripts/Build-Local.ps1 -IncludeNative` (AOT) too.
- [ ] ToolDescriptionEvaluator reports ≥ 0.4 and top 3; the score is in the PR body.

**Docs and metadata**

- [ ] Every file from the [change matrix](#8-what-to-update-for-each-kind-of-change) is updated.
- [ ] `Update-AzCommandsMetadata.ps1` has been run.
- [ ] A changelog entry is added.

**Review**

- [ ] Self-review with the `mcp-code-reviewer` skill is done.
- [ ] The PR body follows [`.github/PULL_REQUEST_TEMPLATE.md`](https://github.com/microsoft/mcp/blob/main/.github/PULL_REQUEST_TEMPLATE.md)
      and includes the public Azure Backup docs URL.
- [ ] A maintainer has commented `/azp run mcp - pullrequest - live` to run live tests.
- [ ] CODEOWNERS for `/tools/Azure.Mcp.Tools.AzureBackup/` are requested.

**After merge**

- [ ] Track adoption and errors with the `azurebackup-telemetry-report` skill.

---

## 10. Skills you can use

Skills are step-by-step workflows that Copilot (VS Code Agent mode or Copilot CLI) follows for
you. Name the skill in your request, for example:

> *"Using the azurebackup-add-tool skill, add an `azurebackup backup trigger` command for RSV
> and DPP that starts an on-demand backup."*
>
> *"Using the mcp-code-reviewer skill, review my branch against main."*

Copilot does the scaffolding, but **you** own correctness. Read every diff and run the tests
yourself.

### Azure Backup skills (in this toolset)

| Skill | Use it to |
|:--|:--|
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md) | Add or extend an `azurebackup` command through implementation, validation, tests, recordings, CI gates, docs, and PR. Read [section 13](#13-known-documentation-drift) first, because parts of it are outdated. |
| [`azurebackup-telemetry-report`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-telemetry-report/SKILL.md) | Produce weekly or customer adoption reports for backup tools, including error classification (customer, service, or MCP bug). Use it to measure your feature after release. |

### Repository-wide skills

| Skill | Use it to |
|:--|:--|
| [`add-azure-mcp-tools`](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md) | Follow the **authoritative** guide for any new or changed command. It takes precedence when skills disagree. |
| [`mcp-code-reviewer`](https://github.com/microsoft/mcp/blob/main/.github/skills/mcp-code-reviewer/SKILL.md) | Self-review a branch or PR for security, correctness, architecture, tests, and completeness. |
| [`harden-tool-url-inputs`](https://github.com/microsoft/mcp/blob/main/.github/skills/harden-tool-url-inputs/SKILL.md) | Audit commands that take URLs or endpoints (such as Key Vault key URIs) against SSRF and URL hijacking. |
| [`resilience-management-operations`](https://github.com/microsoft/mcp/blob/main/.github/skills/resilience-management-operations/SKILL.md) | Coordinate with the Azure Resilience Management toolset (goals, drills, recovery readiness). |
| [`agentic-workflows`](https://github.com/microsoft/mcp/blob/main/.github/skills/agentic-workflows/SKILL.md) | Build or debug GitHub Agentic Workflows. Rarely needed for backup features. |

### Agents and instruction files

- [`.github/agents/onboarding.agent.md`](https://github.com/microsoft/mcp/blob/main/.github/agents/onboarding.agent.md): a general
  repository onboarding agent. Ask it about setup, workflow, or where things live.
- [`AGENTS.md`](https://github.com/microsoft/mcp/blob/main/AGENTS.md) and [`.github/copilot-instructions.md`](https://github.com/microsoft/mcp/blob/main/.github/copilot-instructions.md):
  rules Copilot follows in this repository. Read them once, because reviewers enforce them.

---

## 11. Command cheat sheet

```powershell
# Build
dotnet build tools/Azure.Mcp.Tools.AzureBackup/src
dotnet build servers/Azure.Mcp.Server/src

# Try a tool
servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe azurebackup <group> <command> --help

# Format
dotnet format --include="tools/Azure.Mcp.Tools.AzureBackup/**/*.cs"

# Tests
./eng/scripts/Test-Code.ps1 -Paths AzureBackup                       # unit
# -TestType picks tests; .testsettings.json "TestMode" picks playback vs live.
# For offline runs, set "TestMode": "Playback" (or delete the file) first.
./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType Recorded    # recorded (Playback mode)
./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType All         # unit + recorded (Playback mode)
dotnet test --project tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests `
  --filter-class "*PolicyGetCommandTests"                            # one class (xUnit v3 filter syntax)

# Live resources and live tests (ask first; creates Azure resources)
./eng/scripts/Deploy-TestResources.ps1 -Paths AzureBackup          # writes "TestMode": "Live"; needs Owner or UAA/RBAC Admin
./eng/scripts/Test-Code.ps1 -Paths AzureBackup -TestType Live       # Live mode: real Azure calls

# Docs and metadata
./eng/scripts/Update-AzCommandsMetadata.ps1
./eng/scripts/Process-PackageReadMe.ps1
./eng/scripts/New-ChangelogEntry.ps1 -ChangelogPath "servers/Azure.Mcp.Server/CHANGELOG.md" -Section "Features Added" -Description "..."

# Quality gates
.\eng\common\spelling\Invoke-Cspell.ps1
./eng/scripts/Build-Local.ps1 -VerifyNpx
./eng/scripts/Build-Local.ps1 -IncludeNative                         # AOT
```

---

## 12. Troubleshooting and FAQ

| Symptom | Likely cause | Fix |
|:--|:--|:--|
| Build fails on a warning such as CS1998 or a nullable warning | `TreatWarningsAsErrors=true` | Fix the warning; don't suppress it. Remove `async` if nothing is awaited. |
| Build or `dotnet test` fails with `MSB3026`/`MSB3027`: "Could not copy … The process cannot access the file … because it is being used by another process" | A running `azmcp.exe` (usually the local MCP server in VS Code, MCP Inspector, or a CLI run) locks the server's DLLs | Stop the server (**MCP: List Servers** → **Stop**, or close Inspector), or find the `azmcp` process with `Get-Process azmcp` and stop it by ID. Then rebuild. To run tests without rebuilding, add `--no-build`. |
| Consolidated discovery (consolidated mode or `ConsolidatedToolDiscoveryStrategyTests`) fails with `has mismatched ToolMetadata for consolidated tool` or `Found N unmatched commands` (Debug build) | The command's six metadata flags don't match its group in `consolidated-tools.json`, or the command isn't mapped to any group | Map the command to the group whose `toolMetadata` matches all six flags, or add a new group (see [section 8](#8-what-to-update-for-each-kind-of-change)). |
| Runtime error mentioning `JsonTypeInfo` or "not registered" | A type is missing from `AzureBackupJsonContext` | Add `[JsonSerializable(typeof(...))]` for the result **and** nested models. |
| The tool doesn't appear in `azmcp tools list` or Copilot | The command isn't registered, or the server wasn't rebuilt or restarted | Check both lines in `AzureBackupSetup.cs`, rebuild the server, and restart the MCP server in VS Code. |
| The CLI says an option is unknown | The property name doesn't produce the expected kebab-case name | `RetainUntil` → `--retain-until`. Use `[Option(Name = "...")]` only when necessary. |
| An optional option is reported as required | The property is non-nullable or uses `required` | Make it nullable (`string?`, `int?`, `bool?`). |
| Copilot picks a different backup tool | The description is too similar to another tool's | Sharpen the verbs, nouns, and scope, then re-run the evaluator for all backup prompts. |
| Playback fails with "no match for request" | The request changed after recording, or a non-sanitized value differs | Re-record. If a value is unstable, add a sanitizer (see the comments in `AzureBackupCommandTests.cs`). |
| Recording fails with 401/403 | You're signed in to the wrong account or tenant, or lack RBAC | Run `Connect-AzAccount` / `az login` for the subscription in `.testsettings.json`, and check the Backup Contributor role. |
| `Deploy-TestResources.ps1` fails with `AuthorizationFailed` on `Microsoft.Authorization/roleAssignments/write` | The Bicep template creates role assignments, which *Contributor* and *Backup Contributor* can't do | Deploy with an identity that has *Owner*, or *Contributor* plus *User Access Administrator* (or *Role Based Access Control Administrator*), on the test subscription. |
| Tests hang when a stale proxy or server is running | Old `Azure.Sdk.Tools.TestProxy` or `azmcp` processes | Find them with `Get-Process` and stop them by ID (`Stop-Process -Id <pid>`). |
| CI fails the commands metadata check | `azmcp-commands.md` metadata is out of date | Run `./eng/scripts/Update-AzCommandsMetadata.ps1` and commit. |
| cspell flags a backup term | New vocabulary | Add it to [`cspell.yaml`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/cspell.yaml). Cross-cutting terms go in `.vscode/cspell.json`. |

**FAQ**

- **Do I need to know the MCP protocol internals?** No. The core library handles the protocol,
  schema generation, transport, and auth. You write options, a command, and a service method.
- **Should I add a new tool or a new option?** Prefer an option when the user intent and
  resource are the same. Add a tool when the verb or safety profile differs, for example a
  read-only `get` versus a destructive `update`.
- **Can one PR touch two tools?** Only if one is a small consequential change to the other. The
  rule is one tool per PR.
- **Why do I need recorded tests if I have unit tests?** Unit tests mock the service, so only
  recorded tests prove that the real SDK request and response mapping works.
- **Who reviews?** The CODEOWNERS for `/tools/Azure.Mcp.Tools.AzureBackup/` and `@microsoft/azure-mcp`.

---

## 13. Known documentation drift

| Source | Outdated content | Follow instead |
|:--|:--|:--|
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phase 1 | Legacy `RegisterOptions`/`BindOptions`, `OptionDefinitions.Common.*`, and `.AsRequired()` | The `[Option]` POCO pattern in [section 6, step 1](#step-1--options) |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phase 3 | `CommandUnitTestsBase` | `SubscriptionCommandUnitTestsBase<TCommand, IAzureBackupService>` |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phase 4 | `CallToolAsync("azurebackup", "group", "op", …)` with bare `SubscriptionId` and `DeploymentOutputs[...]` | `CallToolAsync("azurebackup_<group>_<command>", new() { { "kebab-option", value } })` with `Settings.SubscriptionId`, and `RegisterOrRetrieveDeploymentOutputVariable("<name>", "<OUTPUTKEY>")` for deployment outputs (direct `Settings.DeploymentOutputs[...]` lookups throw in playback) |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phase 6 | `dotnet run … -- --tool-name` | `--test-single-tool` or `Run-ToolDescriptionEvaluator.ps1` ([step 9](#step-9--make-the-tool-discoverable)) |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phase 8 | `eng/vscode/README.md` | That file no longer exists. Update `servers/Azure.Mcp.Server/README.md` instead. |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md), Phases 3–4 | `dotnet test <path> --filter "FullyQualifiedName~…"` (VSTest syntax, which fails under Microsoft Testing Platform) | `dotnet test --project <path> --filter-class "*ClassName"` or `--filter-method "*Name*"` (xUnit v3), or `Test-Code.ps1` |
| [`architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md) | 15 commands in 9 groups | [Section 4](#4-current-backup-commands) and `AzureBackupSetup.cs` |
| [`.vscode/launch.json`](https://github.com/microsoft/mcp/blob/main/.vscode/launch.json) | Points to the old `core/src/AzureMcp.Cli` path | `servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe` |

---

## 14. Glossary

| Term | Meaning |
|:--|:--|
| **MCP** | Model Context Protocol, the open protocol that lets AI agents discover and call tools. |
| **Tool** | One callable operation exposed to agents, such as `azurebackup_policy_get`. |
| **Namespace / area** | A top-level service grouping, here `azurebackup`, registered by `AzureBackupSetup` (`IAreaSetup`). |
| **Command group** | A sub-grouping such as `policy` or `vault privateendpoint`. |
| **Options POCO** | A flat C# class whose public properties become CLI and tool parameters. |
| **`[CommandMetadata]`** | The attribute holding a command's ID, name, title, description, and safety flags. |
| **Consolidated tool** | A grouped tool (for example `get_azure_backup_details`) that bundles commands with identical metadata. |
| **ToolDescriptionEvaluator** | An embeddings-based scorer that checks whether prompts select the right tool. |
| **RSV** | Recovery Services vault (`Microsoft.RecoveryServices`). |
| **DPP** | Backup vault / Data Protection (`Microsoft.DataProtection`). |
| **Protected item / backup instance** | A datasource under backup, called a protected item in RSV and a backup instance in DPP. |
| **Protectable item** | A discovered item that *can* be protected (RSV workloads such as SQL, HANA, or file shares). |
| **Container** | An RSV registration of a VM, workload host, or storage account. |
| **MUA / Resource Guard** | Multi-User Authorization, enforced by linking a `Microsoft.DataProtection/resourceGuards` resource. |
| **CRR** | Cross-Region Restore. |
| **LRO** | A long-running Azure operation; start with `WaitUntil.Started`, then wait with `WaitForLroCompletionAsync`. |
| **AOT** | Ahead-of-time native compilation, which requires source-generated JSON (`AzureBackupJsonContext`). |
| **Recorded test / test proxy** | A test that captures real HTTP traffic once and replays it in CI through the Azure SDK Test Proxy. |
| **`assets.json`** | A pointer (tag) to this toolset's recordings in `Azure/azure-sdk-assets`. |
| **stdio / remote HTTP** | Local single-user transport versus hosted multi-user transport. Commands must work in both. |
| **OBO** | The On-Behalf-Of auth flow in remote mode; the user's own RBAC applies. |

---

## 15. Reference documents

| Topic | Document |
|:--|:--|
| Toolset architecture | [`docs/architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md) |
| Policy update behavior | [`README.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/README.md) |
| Full command reference | [`servers/Azure.Mcp.Server/docs/azmcp-commands.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md) |
| Test prompts | [`servers/Azure.Mcp.Server/docs/e2eTestPrompts.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/e2eTestPrompts.md) |
| Contribution workflow | [`CONTRIBUTING.md`](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md) |
| Repository rules for code and agents | [`AGENTS.md`](https://github.com/microsoft/mcp/blob/main/AGENTS.md) |
| Recorded tests | [`docs/recorded-tests.md`](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md) |
| Changelog entries | [`docs/changelog-entries.md`](https://github.com/microsoft/mcp/blob/main/docs/changelog-entries.md) |
| AOT compatibility | [`docs/aot-compatibility.md`](https://github.com/microsoft/mcp/blob/main/docs/aot-compatibility.md) |
| Tool pagination | [`docs/tool-pagination.md`](https://github.com/microsoft/mcp/blob/main/docs/tool-pagination.md) |
| Sovereign clouds | [`docs/sovereign-clouds.md`](https://github.com/microsoft/mcp/blob/main/docs/sovereign-clouds.md) |
| Tool renames | [`docs/tool-rename-checklist.md`](https://github.com/microsoft/mcp/blob/main/docs/tool-rename-checklist.md) |
| Authentication and remote mode | [`docs/Authentication.md`](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md) |
| Tool description evaluation | [`eng/tools/ToolDescriptionEvaluator/Quickstart.md`](https://github.com/microsoft/mcp/blob/main/eng/tools/ToolDescriptionEvaluator/Quickstart.md) |
