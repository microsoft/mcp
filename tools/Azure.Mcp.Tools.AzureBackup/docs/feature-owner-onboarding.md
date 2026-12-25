# Azure Backup MCP — Feature Owner Onboarding Guide

<!-- cspell:ignore DISKID OUTPUTKEY -->

This guide helps Azure Backup engineers who have **never worked on an MCP tool** modify an
existing backup tool or add a new one.

> [!IMPORTANT]
> **This guide is a backup-specific layer on top of the repository's general guidance. It does
> not replace that guidance.** It links to the general sources for anything that applies to
> every toolset, and covers only what is unique to Azure Backup. **If this guide ever
> disagrees with a general source, the general source wins.** Please report the mismatch so
> this guide can be fixed.
>
> Source: [github.com/microsoft/mcp](https://github.com/microsoft/mcp). Links point to the
> public `main` branch. Paths in code blocks are relative to the root of your clone.

---

## General guidance (authoritative)

Read these when the guide sends you there. They are maintained by the repository owners and
apply to every toolset, including Azure Backup.

| Topic | Authoritative source |
|:--|:--|
| Environment setup, project structure, contribution workflow | [CONTRIBUTING.md › Getting Started](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#getting-started) and [Development Process](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#development-process) |
| Rules for code and agents (do's and don'ts) | [AGENTS.md](https://github.com/microsoft/mcp/blob/main/AGENTS.md) |
| **Adding or changing a command, end to end** (phases, gates, and PR checklist) | [`add-azure-mcp-tools` skill](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md) |
| Deep dive on command patterns, validation, errors, security, testing, and consolidated mode | [new-command.md](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md) |
| Running a local build in VS Code, `mcp.json`, and server modes | [CONTRIBUTING.md › Testing Local Build with VS Code](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#testing-local-build-with-vs-code) |
| Live tests, recording, and playback | [CONTRIBUTING.md › Live Tests](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#live-tests) and [docs/recorded-tests.md](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md) |
| Tool description scoring | [ToolDescriptionEvaluator Quickstart](https://github.com/microsoft/mcp/blob/main/eng/tools/ToolDescriptionEvaluator/Quickstart.md) |
| Changelog entries | [docs/changelog-entries.md](https://github.com/microsoft/mcp/blob/main/docs/changelog-entries.md) |
| Renaming or removing tools | [docs/tool-rename-checklist.md](https://github.com/microsoft/mcp/blob/main/docs/tool-rename-checklist.md) |
| PR template | [.github/PULL_REQUEST_TEMPLATE.md](https://github.com/microsoft/mcp/blob/main/.github/PULL_REQUEST_TEMPLATE.md) |
| Interactive help | In VS Code Copilot Chat, type `@onboarding <your question>` ([onboarding agent](https://github.com/microsoft/mcp/blob/main/.github/agents/onboarding.agent.md)) |

---

## Start here: pick your path

| I want to… | Read |
|:--|:--|
| **First day:** get set up and try the backup tools | [Section 1](#1-get-set-up-and-test-backup-tools) |
| Understand how the backup toolset is built | [Section 2](#2-backup-concepts) → [Section 3](#3-backup-toolset-architecture) |
| **Change an existing backup tool** | [Section 4](#4-current-backup-commands) → [Section 5](#5-playbook-modify-an-existing-backup-tool) → [Section 8](#8-backup-specific-docs-registration-and-pr-checks) |
| **Add a new backup tool** | [Section 6](#6-playbook-add-a-new-backup-tool) → [Section 7](#7-backup-test-infrastructure) → [Section 8](#8-backup-specific-docs-registration-and-pr-checks) |
| Let Copilot do the scaffolding | [Section 9](#9-skills-you-can-use) |
| Fix a backup-specific failure | [Section 10](#10-backup-troubleshooting) |

## Contents

1. [Get set up and test backup tools](#1-get-set-up-and-test-backup-tools)
2. [Backup concepts](#2-backup-concepts)
3. [Backup toolset architecture](#3-backup-toolset-architecture)
4. [Current backup commands](#4-current-backup-commands)
5. [Playbook: modify an existing backup tool](#5-playbook-modify-an-existing-backup-tool)
6. [Playbook: add a new backup tool](#6-playbook-add-a-new-backup-tool)
7. [Backup test infrastructure](#7-backup-test-infrastructure)
8. [Backup-specific docs, registration, and PR checks](#8-backup-specific-docs-registration-and-pr-checks)
9. [Skills you can use](#9-skills-you-can-use)
10. [Backup troubleshooting](#10-backup-troubleshooting)
11. [Where existing backup code differs from current guidance](#11-where-existing-backup-code-differs-from-current-guidance)
12. [Backup glossary](#12-backup-glossary)
13. [Maintaining this guide](#13-maintaining-this-guide)

---

## 1. Get set up and test backup tools

### 1.1 Set up the repository

Follow [CONTRIBUTING.md › Getting Started](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#getting-started)
for prerequisites, NuGet feed access, and the fork-and-branch workflow
([Development Process](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#development-process)).
Microsoft employees should also complete the internal onboarding linked from that section.
Non-Microsoft contributors sign the CLA on their first PR (see the
[README](https://github.com/microsoft/mcp/blob/main/README.md)).

**Additional setup for Azure Backup:**

| What | Why |
|:--|:--|
| **Bicep CLI**, **Azure CLI**, and **Azure PowerShell** (`Az` module) | Deploying backup test infrastructure and signing in for tool runs and live tests |
| A **dedicated test subscription** | Backup tests create vaults, policies, and role assignments. Don't use production subscriptions. |
| **Permissions to run backup tools** | *Backup Reader* for read-only tools and *Backup Contributor* for write tools, on the vaults' resource group. Some operations, such as protecting a VM or registering a storage account, also need permissions on the source resource. |
| **Permissions to deploy backup test infrastructure** | [`test-resources.bicep`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/test-resources.bicep) creates a resource group **and role assignments**. You need *Owner*, or *Contributor* plus *User Access Administrator* (or *Role Based Access Control Administrator*), on the test subscription. |
| A **second subscription** (optional) | Cross-subscription MUA and Resource Guard scenarios |

### 1.2 Build and sanity check

```powershell
dotnet build tools/Azure.Mcp.Tools.AzureBackup/src
dotnet build servers/Azure.Mcp.Server/src
servers/Azure.Mcp.Server/src/bin/Debug/net10.0/azmcp.exe tools list --name-only --namespace azurebackup
```

The last command should list the `azurebackup_*` tools from [Section 4](#4-current-backup-commands).
On macOS or Linux, drop the `.exe` suffix.

### 1.3 Ways to test a backup tool

| Way | How (general guidance) | Backup-specific notes |
|:--|:--|:--|
| **Released server** (current shipped behavior) | [Azure MCP Server README](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md) (VS Code extension or `npx -y @azure/mcp@latest`) | Use it to reproduce customer reports. **Disable it** while testing your local build, or the agent sees two copies of every backup tool. |
| **CLI against your build** | Every tool is also a CLI command; see [azmcp-commands.md](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md) | `azmcp.exe azurebackup <group> <command> --help`. The Azure Backup section there documents every option. |
| **Copilot Chat against your build** | [CONTRIBUTING.md › Configure mcp.json](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#configure-mcpjson) | Use `"args": ["server", "start", "--mode", "all", "--namespace", "azurebackup"]` so only backup tools load, each as its own tool. Stop the server before rebuilding (see [Section 10](#10-backup-troubleshooting)). |
| **MCP Inspector** | [Server modes README](https://github.com/microsoft/mcp/blob/main/core/Microsoft.Mcp.Core/src/Areas/Server/Commands/README.md) and [MCP Inspector](https://github.com/modelcontextprotocol/inspector) | Pass `server start --mode all --namespace azurebackup` to see each backup tool's schema and annotations. |
| **Other server modes** | [CONTRIBUTING.md › Server Modes](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#server-modes) | Check your tool in `namespace` (default) and `consolidated` modes too. Backup consolidated groups are listed in [Section 8](#8-backup-specific-docs-registration-and-pr-checks). |
| **Automated tests** | [`add-azure-mcp-tools` › Phase 6](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-6-final-validation) and [CONTRIBUTING.md › Testing](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#testing) | The backup test project is `tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests`. Read the **TestMode warning** in [Section 7](#7-backup-test-infrastructure) before running recorded or live tests. |

### 1.4 Manual test checklist for a backup tool

[CONTRIBUTING.md › End-to-end Tests](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#end-to-end-tests)
requires manual testing of every tool. For backup tools, cover the following and record the
results in your PR:

**Functional**

- [ ] Happy path on a **Recovery Services vault (RSV)**.
- [ ] Happy path on a **Backup vault (DPP)**, or a clear "not supported" message for RSV-only tools.
- [ ] Vault-type **auto-detection** works when `--vault-type` is omitted.
- [ ] `--vault` given as a **full vault resource ID** works.
- [ ] Long-running operations return a job or operation ID that `azurebackup_job_get` or
      `azurebackup_operation_get` can follow.

**Errors**

- [ ] A missing required option or an invalid value returns **400** with an actionable message.
- [ ] A vault or item that doesn't exist returns **404** with a helpful message.
- [ ] A *Backup Reader* identity on a write tool returns **403** with a clear message.

**Agent experience**

- [ ] Your `e2eTestPrompts.md` prompts select **your** tool in Copilot Chat.
- [ ] Prompts for **neighboring backup tools** still select those tools.
- [ ] Destructive tools trigger client confirmation, and descriptions warn about irreversible effects.

**Hygiene**

- [ ] Never test irreversible settings, such as immutability `Locked` or soft delete
      `AlwaysOn`, on shared or long-lived vaults.

---

## 2. Backup concepts

For MCP itself and how commands become tools, see
[CONTRIBUTING.md › Model Context Protocol (MCP)](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#model-context-protocol-mcp)
and [new-command.md › Command Naming and Group Hierarchy](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#command-naming-and-group-hierarchy).
In backup terms:

- **Namespace:** `azurebackup`. The tool name is `azurebackup_<group>[_<subgroup>]_<command>`,
  for example `azurebackup_vault_privateendpoint_get`. The matching CLI command is
  `azmcp azurebackup vault privateendpoint get`.
- **Safety metadata** follows
  [new-command.md › CommandMetadata Properties and Validation](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#commandmetadata-properties-and-validation).
  For backup, treat anything that **reduces protection** as `Destructive = true`. That includes
  creating or updating policies, disabling MUA, setting soft delete to `AlwaysOn`, locking
  immutability, and deleting.

### Two vault platforms behind one command set

| Short name | Resource provider | Azure SDK | Typical workloads |
|:--|:--|:--|:--|
| **RSV** | Recovery Services vault (`Microsoft.RecoveryServices`) | `Azure.ResourceManager.RecoveryServicesBackup` | Azure VM, SQL in VM, SAP HANA, Azure Files |
| **DPP** | Backup vault (`Microsoft.DataProtection`) | `Azure.ResourceManager.DataProtectionBackup` | Disk, Blob, AKS, PostgreSQL Flexible, ADLS, Elastic SAN, Cosmos DB |

Most commands accept `--vault-type rsv|dpp`. If it's omitted, the service auto-detects by trying
RSV and then DPP.

---

## 3. Backup toolset architecture

The general command pattern (options POCO, two-generic command, service, JSON context, and
registration) is described in
[`add-azure-mcp-tools` › Phase 1](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-1-implement-command).
The backup toolset adds a vault-aware base command and a routing layer between the service and
the two Azure SDKs. For more detail, see
[architecture.md](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md).

```text
 Command (sealed, [CommandMetadata])     : BaseAzureBackupCommand<TOptions, TResult>
     │                                      (vault name or resource ID, --vault-type check)
     ▼
 IAzureBackupService / AzureBackupService  → resolves the vault type (RSV, then DPP) and routes
     ├── IRsvBackupOperations → RsvBackupOperations   (RecoveryServicesBackup SDK)
     │       └── RsvDatasourceRegistry / RsvDatasourceProfile   (workload data)
     └── IDppBackupOperations → DppBackupOperations   (DataProtectionBackup SDK)
             └── DppDatasourceRegistry / DppDatasourceProfile   (workload data)
```

### Key backup files

| Concern | File |
|:--|:--|
| Command and group registration | [`AzureBackupSetup.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/AzureBackupSetup.cs) |
| Vault-scoped base command and error guidance | [`BaseAzureBackupCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/BaseAzureBackupCommand.cs) |
| Base options (`--vault`, `--resource-group`, `--vault-type`, `--subscription`, `--tenant`) | [`BaseAzureBackupOptions.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Options/BaseAzureBackupOptions.cs) |
| Shared option descriptions | [`AzureBackupOptionDefinitions.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Options/AzureBackupOptionDefinitions.cs) |
| Service facade and RSV/DPP routing | [`AzureBackupService.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/AzureBackupService.cs) |
| Workload profiles (data-driven) | [`RsvDatasourceRegistry.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/RsvDatasourceRegistry.cs), [`DppDatasourceRegistry.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/DppDatasourceRegistry.cs) |
| Policy builders and validators | [`Services/Policy/`](https://github.com/microsoft/mcp/tree/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/Policy) |
| AOT JSON context | [`AzureBackupJsonContext.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/AzureBackupJsonContext.cs) |
| Telemetry tags | [`AzureBackupTelemetryTags.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Models/AzureBackupTelemetryTags.cs) |
| Tests | [`tests/Azure.Mcp.Tools.AzureBackup.Tests/`](https://github.com/microsoft/mcp/tree/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests) |

### Read one command end to end

Trace `azurebackup policy get` through the real code. It shows every layer:

1. [`PolicyGetOptions.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Options/Policy/PolicyGetOptions.cs):
   derives from `BaseAzureBackupOptions` and adds only `--policy`.
2. [`PolicyGetCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Policy/PolicyGetCommand.cs):
   `[CommandMetadata]`, `BaseAzureBackupCommand<…>`, `AzureBackupTelemetryTags`, the single-or-list
   behavior, and a `GetErrorMessage` override.
3. `GetPolicyAsync` in [`AzureBackupService.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/AzureBackupService.cs):
   `ResolveVaultTypeAsync`, then `rsvOps` or `dppOps`.
4. `GetPolicyAsync` in `RsvBackupOperations.cs` and `DppBackupOperations.cs`: the SDK calls and
   the mapping to `BackupPolicyInfo`.
5. [`PolicyGetCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/Policy/PolicyGetCommandTests.cs):
   unit tests with a mocked `IAzureBackupService`.

> [!NOTE]
> Some existing backup code predates current general patterns. When you copy from it, apply
> the current patterns described in [Section 11](#11-where-existing-backup-code-differs-from-current-guidance).

### Find the code for any tool

For `azurebackup_<group>_<command>`:

- Command: `src/Commands/<Group>/<Group><Command>Command.cs`, for example
  `azurebackup_protecteditem_update-protection` → `Commands/ProtectedItem/ProtectedItemUpdateProtectionCommand.cs`
- Options: `src/Options/<Group>/<Group><Command>Options.cs`
- Unit tests: `tests/Azure.Mcp.Tools.AzureBackup.Tests/<Group>/<Group><Command>CommandTests.cs`
- Recorded tests: search for the tool name in `tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackup*CommandTests.cs`

---

## 4. Current backup commands

The `azurebackup` namespace exposes **34 tools** in 13 command groups plus the nested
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
| `azurebackup_protecteditem_undelete` | Recover a soft-deleted item and its recovery points. The item returns in *stop protection with retain data* state; scheduled backups **don't resume automatically**, so the datasource isn't protected again until backups are resumed | Both | Destructive | `update_azure_backup_settings` |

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

- **Restore**, **on-demand backup (backup now)**, **stop protection**, and **resume backup** have
  no tools. Without resume, an item recovered by `protecteditem undelete` stays in *stop protection
  with retain data* state (see [Recover a soft-deleted backup item](https://learn.microsoft.com/azure/backup/backup-azure-enhanced-soft-delete-configure-manage#recover-a-soft-deleted-backup-item)).
- DPP support is missing for private endpoints, `policy update`, containers, protectable items,
  `operation get`, and `protecteditem update-protection`.

---

## 5. Playbook: modify an existing backup tool

Most backup feature work extends an existing tool, which keeps the tool list short for agents.
The mechanics of changing options, services, commands, tests, and docs are the same as for a new
command, so follow the
[`add-azure-mcp-tools`](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md)
phases that apply. The scenarios below cover only the backup-specific parts.

### 5.1 Add an option to a backup command

- Put the description text in `AzureBackupOptionDefinitions` and the property on the command's
  options class (see [`add-azure-mcp-tools` › 1a](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1a-options-class)).
  **Make new options optional (nullable)** so existing prompts and callers keep working.
- If the option applies to only one vault type, reject it for the other in `ValidateOptions`
  (see [new-command.md › Telemetry-Safe Validation Errors](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#telemetry-safe-validation-errors)),
  and say so in the option description.
- Thread the value through `IAzureBackupService` → `AzureBackupService` → `Rsv/DppBackupOperations`.

### 5.2 Fix a bug in a backup tool

1. Reproduce it with the CLI or Copilot Chat ([Section 1.3](#13-ways-to-test-a-backup-tool)).
2. Write a failing unit test, either in the command tests or in `tests/.../Services/*Tests.cs`
   if the logic is in the service, builder, or validator.
3. Fix it in the lowest layer that owns it: SDK mapping in `*Operations`, routing in
   `AzureBackupService`, input rules in `ValidateOptions` or `Services/Policy/*Validator`.
4. Re-record any recorded test whose HTTP traffic changed ([Section 7](#7-backup-test-infrastructure)).

### 5.3 Add DPP (or RSV) support to a single-platform command

1. In `AzureBackupService`, replace the RSV-only path or the `NotSupportedException` with the
   `ResolveVaultTypeAsync` → `IsRsv ? rsvOps : dppOps` pattern (see `GetPolicyAsync`).
2. Add the method to `IDppBackupOperations` and `DppBackupOperations`.
3. Return the **same model** from both platforms, adding DPP-only fields as nullable properties.
4. Remove "RSV only" wording from the command description, option descriptions, and
   `azmcp-commands.md`, then re-run the description evaluator.
5. If the command derived from `SubscriptionCommand` only because it was RSV-only, consider
   `BaseAzureBackupCommand`, which handles `--vault-type` and vault resource IDs.
6. Add a **DPP recorded test** against the `{base}-dpp` vault ([Section 7](#7-backup-test-infrastructure)).

### 5.4 Add a new workload or datasource type

Workload support is mostly **data-driven**:

1. **DPP:** add a `DppDatasourceProfile` to `DppDatasourceRegistry.AllProfiles`. Start from the
   existing Disk, Blob, or AKS profile.
2. **RSV:** add an `RsvDatasourceProfile` to `RsvDatasourceRegistry.AllProfiles`.
3. Check the commands with workload logic: `policy create` (builders in `Services/Policy/`),
   `protecteditem protect`, `protectableitem list`, and `governance find-unprotected`.
4. Add registry and builder tests, plus a recorded test for the new workload.
5. Update the workload lists in [Section 2](#2-backup-concepts),
   [architecture.md](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md),
   and any descriptions that enumerate workloads.

### 5.5 Changes that need extra care

| Change | What to do |
|:--|:--|
| Making an optional option required, or removing or renaming an option, command, or group | Treat it as breaking. Follow the [Tool Rename Checklist](https://github.com/microsoft/mcp/blob/main/docs/tool-rename-checklist.md). |
| Changing a response shape | Add fields; don't rename or remove them. Agents and scripts parse the output. |
| Changing `ReadOnly`, `Destructive`, `Idempotent`, or other metadata | Re-map the tool to the matching backup consolidated group ([Section 8](#8-backup-specific-docs-registration-and-pr-checks)). |
| Changing a description | Re-run the evaluator for **all** backup prompts, not just yours. |

---

## 6. Playbook: add a new backup tool

**Follow the [`add-azure-mcp-tools` skill](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md)
phases 1–7 and their gates.** It is the authoritative procedure. Skip Phase 0, because the
backup toolset already exists. The table below lists only what differs for Azure Backup in
each phase.

### 6.1 Design decisions to make first

- [ ] Can an existing backup tool be extended instead ([Section 5](#5-playbook-modify-an-existing-backup-tool))?
- [ ] **Group and name:** reuse an existing group from [Section 4](#4-current-backup-commands)
      where possible.
- [ ] **Vault support:** RSV, DPP, or both, and the actionable error for an unsupported type.
- [ ] **Metadata flags**, and the backup consolidated group whose six flags match
      ([Section 8](#8-backup-specific-docs-registration-and-pr-checks)), or a plan for a new group.
- [ ] **Long-running operation?** Decide whether to return a job or operation ID (which agents can
      follow with `azurebackup_job_get` or `azurebackup_operation_get`) or to wait for completion.
- [ ] **SDK support:** confirm that the `Azure.ResourceManager.RecoveryServicesBackup` or
      `Azure.ResourceManager.DataProtectionBackup` version in
      [`Directory.Packages.props`](https://github.com/microsoft/mcp/blob/main/Directory.Packages.props)
      exposes the API you need.
- [ ] **Public Azure Backup documentation URL** for the PR description.

### 6.2 Backup-specific deltas by phase

| General phase | What's different for Azure Backup |
|:--|:--|
| [1a. Options](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1a-options-class) | Vault-scoped commands derive from `BaseAzureBackupOptions` instead of implementing `ISubscriptionOption` directly. Subscription-scoped commands, such as Resource Guard ones, implement `ISubscriptionOption`. Put descriptions in `AzureBackupOptionDefinitions`. File: `src/Options/<Group>/<Group><Command>Options.cs`. |
| [1b. Service](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1b-service-interface-and-implementation) | Add the method to `IAzureBackupService` and `AzureBackupService`, which resolves the vault type and routes. Implement the SDK calls in `IRsvBackupOperations`/`RsvBackupOperations` and/or `IDppBackupOperations`/`DppBackupOperations`. Put workload differences in the datasource registries, not in branches. |
| [1c. Command](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1c-command-class) | Vault-scoped commands derive from `BaseAzureBackupCommand<TOptions, TResult>`, an [intermediate base command](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#intermediate-base-commands) that parses vault resource IDs and validates `--vault-type`. Call `AzureBackupTelemetryTags.AddSubscriptionTag` and `AddVaultTags`. For Azure `UserErrorInvalidRequestParameter` errors, use `HandleAzureBackupException(...)` to add option-aware guidance. |
| [1d. JSON context](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1d-json-serialization-context) | Register types in `AzureBackupJsonContext`. |
| [1e. Register](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1e-register-command) | Register in `AzureBackupSetup.cs`. A new group's description is shown to agents, so make it explicit. Update `AzureBackupSetupTests` if it asserts the command tree. |
| [2. Unit tests](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-2-unit-tests) | Use `SubscriptionCommandUnitTestsBase<TCommand, IAzureBackupService>`. Cover RSV, DPP, and unsupported vault types. Put service, builder, and validator tests under `tests/.../Services/`. |
| [3. Live tests](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-3-live-tests-azure-service-commands-only) | Follow [Section 7](#7-backup-test-infrastructure): the shared RSV and DPP vaults, the existing sanitizers, deployment outputs, deploy permissions, and the **TestMode warning**. |
| [4. Docs and registration](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-4-documentation-and-registration) | Use the Azure Backup sections of `azmcp-commands.md` and `e2eTestPrompts.md`, and the backup consolidated groups. Also update this guide ([Section 8](#8-backup-specific-docs-registration-and-pr-checks)). |
| [5. Description evaluation](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-5-tool-description-evaluation) | Check that your prompts don't pull neighboring `azurebackup_*` prompts away from their tools. State RSV/DPP limits and the follow-up tool (such as `job get`) in the description. |
| [6. Final validation](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-6-final-validation) | Use `-Paths AzureBackup` and the backup test project. Run recorded tests in **Playback** ([Section 7](#7-backup-test-infrastructure)). |
| [7. PR readiness](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-7-pr-readiness-checklist) | Add the backup items in [Section 8](#8-backup-specific-docs-registration-and-pr-checks). |

### 6.3 Backup examples to study

Use these for backup-specific structure, and apply current general patterns where they differ
([Section 11](#11-where-existing-backup-code-differs-from-current-guidance)).

| Pattern | Example |
|:--|:--|
| Read with single-or-list behavior | [`PolicyGetCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Policy/PolicyGetCommand.cs) |
| Create with rich validation | [`PolicyCreateCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Policy/PolicyCreateCommand.cs) and [`PolicyCreateValidator.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Services/Policy/PolicyCreateValidator.cs) |
| Vault setting toggle | [`GovernanceSoftDeleteCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Governance/GovernanceSoftDeleteCommand.cs) |
| RSV-only command with clear DPP rejection | [`PrivateEndpointCreateCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/Vault/PrivateEndpoint/PrivateEndpointCreateCommand.cs) |
| Subscription-scoped (not vault-scoped) | [`ResourceGuardGetCommand.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/src/Commands/ResourceGuard/ResourceGuardGetCommand.cs) |
| Unit tests | [`PolicyGetCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/Policy/PolicyGetCommandTests.cs), [`GovernanceSoftDeleteCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/Governance/GovernanceSoftDeleteCommandTests.cs) |
| Recorded tests | [`AzureBackupCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackupCommandTests.cs) |

---

## 7. Backup test infrastructure

The general recording workflow is in
[docs/recorded-tests.md › Recording Workflow](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md#recording-workflow),
and the pitfalls are in
[new-command.md › Recorded Test Lifecycle and Pitfalls](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#recorded-test-lifecycle-and-pitfalls).
Read both. This section covers what is specific to Azure Backup.

### 7.1 Resources and deployment

- [`test-resources.bicep`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/test-resources.bicep)
  deploys an RSV vault `{base}-rsv`, a DPP vault `{base}-dpp`, supporting resources such as a
  disk and a storage account, and **role assignments**.
  [`test-resources-pre.ps1`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/test-resources-pre.ps1)
  and [`test-resources-post.ps1`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/test-resources-post.ps1)
  handle setup that Bicep can't do.
- Deploy to your **test** subscription explicitly. Without `-SubscriptionId`, the script uses
  whatever subscription your current Azure PowerShell context points to, so billable resources
  can land in the wrong subscription:

  ```powershell
  Connect-AzAccount -Tenant <test-tenant-id>
  ./eng/scripts/Deploy-TestResources.ps1 -Paths AzureBackup -SubscriptionId <test-subscription-id>
  ```

  Because of the role assignments, this needs the deploy permissions in
  [Section 1.1](#11-set-up-the-repository). **Ask your lead first**, because it creates billable
  resources.
- Bicep `output` values become upper-case keys in the test settings (`output diskId` → `DISKID`).
  In recorded tests, read them with `RegisterOrRetrieveDeploymentOutputVariable("<name>", "<OUTPUTKEY>")`.
  **Don't index `Settings.DeploymentOutputs` directly**, because it's empty in playback.

### 7.2 TestMode warning

> [!WARNING]
> `Test-Code.ps1 -TestType` selects **which** tests run, not whether they replay. The mode
> comes from `"TestMode"` in `tests/Azure.Mcp.Tools.AzureBackup.Tests/.testsettings.json`.
> `Deploy-TestResources.ps1` writes **`"Live"`**, and in `Live` (or `Record`) mode recorded
> backup tests make **real Azure calls, including vault and policy writes**. Before any offline
> run with `-TestType Recorded` or `All`, set `"TestMode": "Playback"` or delete the file.

### 7.3 Backup recorded test conventions

- Add tests to [`AzureBackupCommandTests.cs`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackupCommandTests.cs),
  or to a focused `AzureBackup*CommandTests.cs` that reuses its matcher and sanitizers.
- The backup test class already relaxes body matching, sanitizes hostnames, async-operation
  tokens, and the custom resource group name, and disables default sanitizers that would break
  vault discovery. **Read the comments at the top of that file before adding sanitizers.**
- Target vaults as `$"{Settings.ResourceBaseName}-rsv"` and `$"{Settings.ResourceBaseName}-dpp"`.
- The recordings tag is in
  [`assets.json`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests/assets.json).
  Commit it after pushing recordings.
- Put flows that can't be automated, such as cross-tenant MUA approval, in a
  `tests/manual-test-*.md` file, following
  [`manual-test-mua.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/tests/manual-test-mua.md).

---

## 8. Backup-specific docs, registration, and PR checks

The required documentation and registration steps are in
[`add-azure-mcp-tools` › Phase 4](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-4-documentation-and-registration),
and the PR checklist is in
[Phase 7](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#phase-7-pr-readiness-checklist)
plus the [PR template](https://github.com/microsoft/mcp/blob/main/.github/PULL_REQUEST_TEMPLATE.md).
**Complete all of those.** Azure Backup adds the following.

### 8.1 Where backup content goes

| General step | Backup location |
|:--|:--|
| Command reference | The **Azure Backup Operations** section of [`azmcp-commands.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md) |
| Test prompts | The **Azure Backup** table in [`e2eTestPrompts.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/e2eTestPrompts.md) |
| Package README | The **Azure Backup** section of [`servers/Azure.Mcp.Server/README.md`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/README.md) |
| Consolidated tools | One of the backup groups below in [`consolidated-tools.json`](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/src/Resources/consolidated-tools.json) |
| Spelling | Backup terms go in [`cspell.yaml`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/cspell.yaml) |

### 8.2 Backup consolidated groups

The matching rules (all six metadata flags must match, and Debug builds throw on a mismatch or
an unmapped tool) are in
[new-command.md › Consolidated Mode Requirements](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#consolidated-mode-requirements).
The current backup groups are:

| Consolidated tool | ReadOnly | Destructive | Idempotent | Used for |
|:--|:-:|:-:|:-:|:--|
| `get_azure_backup_details` | ✅ | ❌ | ✅ | `get`, `list`, and `status` reads |
| `create_azure_backup_resources` | ❌ | ✅ | ❌ | Creating vaults, policies, protection, guards, and endpoints |
| `update_azure_backup_settings` | ❌ | ✅ | ✅ | Updating, configuring, enabling or disabling, deleting, and undeleting |
| `refresh_azure_backup_containers` | ❌ | ❌ | ✅ | Non-destructive, repeatable discovery and registration triggers |

All four groups have `OpenWorld`, `Secret`, and `LocalRequired` set to `false`. If your
command's flags match none of them, add a new backup group (for example, a non-idempotent,
non-destructive "start an on-demand backup" tool would need one). Name it in the same
`verb_azure_backup_noun` style, and update this table.

### 8.3 Backup-specific additions to the PR checklist

- [ ] **This guide updated:** the tool's row in [Section 4](#4-current-backup-commands), the tool
      and group counts, the "Not covered yet" list, and any backup-specific section your change
      affects ([Section 13](#13-maintaining-this-guide)).
- [ ] Toolset [`README.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/README.md)
      and [`architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md)
      updated where behavior or architecture changed.
- [ ] RSV **and** DPP (or the unsupported-type error) are covered by unit tests, recorded tests,
      and the [manual checklist](#14-manual-test-checklist-for-a-backup-tool).
- [ ] Recorded tests pass in **Playback** ([Section 7.2](#72-testmode-warning)).
- [ ] After merge, track adoption and errors with the `azurebackup-telemetry-report` skill.

---

## 9. Skills you can use

Name a skill in Copilot Chat (Agent mode) or Copilot CLI, for example:
*"Using the azurebackup-add-tool skill, add an `azurebackup backup trigger` command"*.
Copilot does the scaffolding, but **you** own correctness.

| Skill | Scope | Use it to |
|:--|:--|:--|
| [`add-azure-mcp-tools`](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md) | All toolsets (**authoritative**) | Add or change any command, phase by phase with gates |
| [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md) | Azure Backup | Apply the backup-specific deltas on top of `add-azure-mcp-tools`, including updating this guide |
| [`azurebackup-telemetry-report`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-telemetry-report/SKILL.md) | Azure Backup | Report adoption and errors for backup tools after release |
| [`mcp-code-reviewer`](https://github.com/microsoft/mcp/blob/main/.github/skills/mcp-code-reviewer/SKILL.md) | All toolsets | Self-review a branch or PR before requesting review |
| [`harden-tool-url-inputs`](https://github.com/microsoft/mcp/blob/main/.github/skills/harden-tool-url-inputs/SKILL.md) | All toolsets | Audit tools that take URLs or URIs (such as Key Vault key URIs for CMK) |
| [`resilience-management-operations`](https://github.com/microsoft/mcp/blob/main/.github/skills/resilience-management-operations/SKILL.md) | Resilience Management | Coordinate when a backup feature touches resilience goals, drills, or recovery readiness |

---

## 10. Backup troubleshooting

For general build, test, recording, and AOT problems, see
[docs/recorded-tests.md › Troubleshooting Tips](https://github.com/microsoft/mcp/blob/main/docs/recorded-tests.md#troubleshooting-tips),
[new-command.md › Code Quality, AOT, and Troubleshooting](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#code-quality-aot-and-troubleshooting),
and [CONTRIBUTING.md › Debugging Live Tests](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md#debugging-live-tests).

| Symptom | Likely cause | Fix |
|:--|:--|:--|
| `Deploy-TestResources.ps1 -Paths AzureBackup` fails with `AuthorizationFailed` on `Microsoft.Authorization/roleAssignments/write` | The backup Bicep template creates role assignments | Deploy with *Owner*, or *Contributor* plus *User Access Administrator* (or *Role Based Access Control Administrator*) ([Section 1.1](#11-set-up-the-repository)). |
| Recorded backup tests create or change real vaults or policies | `.testsettings.json` has `"TestMode": "Live"` (written by `Deploy-TestResources.ps1`) | Set `"Playback"` for offline runs ([Section 7.2](#72-testmode-warning)). |
| A recorded test throws `KeyNotFoundException` in playback | It indexes `Settings.DeploymentOutputs`, which is empty in playback | Use `RegisterOrRetrieveDeploymentOutputVariable` ([Section 7.1](#71-resources-and-deployment)). |
| Playback fails with "no match for request" on vault or resource group names | A value used in URLs was sanitized differently | Read the sanitizer comments in `AzureBackupCommandTests.cs` before adding or disabling sanitizers. |
| Build fails with `MSB3026`/`MSB3027` "file is being used by another process" | The local `azurebackup` MCP server (or Inspector) is still running `azmcp.exe` | Stop it (**MCP: List Servers** → **Stop**), rebuild, then start it again. |
| `Vault '<name>' not found in resource group '<rg>'` or `Authorization failed for vault '<name>'` when `--vault-type` is omitted | Auto-detection tried RSV and then DPP and found neither, or was denied | Check the vault name, resource group, and RBAC, or pass `--vault-type` to skip auto-detection. |
| Consolidated discovery fails for a backup tool | Its metadata doesn't match its backup group, or it's unmapped | Re-map it using [Section 8.2](#82-backup-consolidated-groups). |

---

## 11. Where existing backup code differs from current guidance

Parts of the backup toolset predate current general patterns. **For new or changed code,
follow the general guidance**, even if neighboring backup code doesn't. As of this writing:

| Existing backup code | Current general guidance |
|:--|:--|
| Some `ValidateOptions` overrides add to `validationResult.Errors` directly | Use `validationResult.AddError(message, telemetrySafeMessage)` ([new-command.md › Telemetry-Safe Validation Errors](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md#telemetry-safe-validation-errors)) |
| Commands set results with `ResponseResult.Create(...)` | Use `ResultTypeInfo` and `SetResult(...)` ([`add-azure-mcp-tools` › 1c](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md#1c-command-class)) |
| [`architecture.md`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/architecture.md) lists 15 commands in 9 groups | [Section 4](#4-current-backup-commands) and `AzureBackupSetup.cs` are current |

---

## 12. Backup glossary

For general terms (MCP, tool, AOT, recorded test, OBO), see
[CONTRIBUTING.md](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md) and
[new-command.md](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md).

| Term | Meaning |
|:--|:--|
| **RSV** | Recovery Services vault (`Microsoft.RecoveryServices`) |
| **DPP** | Backup vault / Data Protection (`Microsoft.DataProtection`) |
| **Protected item / backup instance** | A datasource under backup, called a protected item in RSV and a backup instance in DPP |
| **Protectable item** | A discovered item that *can* be protected (RSV workloads such as SQL, HANA, or file shares) |
| **Container** | An RSV registration of a VM, workload host, or storage account |
| **MUA / Resource Guard** | Multi-User Authorization, enforced by linking a `Microsoft.DataProtection/resourceGuards` resource |
| **CRR** | Cross-Region Restore |
| **Datasource profile / registry** | Data records (`RsvDatasourceProfile`, `DppDatasourceProfile`) that describe how each workload is protected |

---

## 13. Maintaining this guide

- **Link, don't copy.** For anything that applies to every toolset, link to the general source
  (ideally to the exact heading) instead of restating it. Keep this guide limited to Azure
  Backup specifics.
- **Use real files as examples.** Link to backup source files instead of pasting code, so
  examples can't drift from the code.
- **Keep the inventory current.** Every PR that adds, renames, removes, or changes the
  vault support, mode, or consolidated group of a backup tool updates
  [Section 4](#4-current-backup-commands). The
  [`azurebackup-add-tool`](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/skills/azurebackup-add-tool/SKILL.md)
  skill enforces this.
- **Keep links absolute.** The guide is shared outside the repository, so use
  `https://github.com/microsoft/mcp/blob/main/...` links.
- **On conflict, fix this guide.** If a general source changes and contradicts this guide,
  update or remove the conflicting text here.
