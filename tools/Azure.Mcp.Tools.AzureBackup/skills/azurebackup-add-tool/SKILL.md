---
name: azurebackup-add-tool
description: 'Add a new tool/command to the Azure Backup MCP toolset or extend an existing one. Backup-specific layer over the add-azure-mcp-tools skill: RSV/DPP routing, BaseAzureBackupCommand, backup test infrastructure and TestMode safety, backup consolidated groups, and the feature owner onboarding guide. USE WHEN: add new backup command, create backup tool, implement backup operation, new azurebackup command, add MCP tool for backup, new vault operation, new policy command, new governance command, extend azurebackup command.'
argument-hint: 'Describe the Azure Backup tool to add or change (e.g., "add backup trigger command for RSV and DPP")'
---

# Add or Change a Tool in Azure Backup MCP

<!-- cspell:ignore DISKID OUTPUTKEY -->

## Purpose

This skill is a **thin, backup-specific layer**. The authoritative procedure is the
[`add-azure-mcp-tools`](https://github.com/microsoft/mcp/blob/main/.github/skills/add-azure-mcp-tools/SKILL.md)
skill:

1. Run `add-azure-mcp-tools` **Phases 1–7 and their gates**. Skip Phase 0, because the
   `tools/Azure.Mcp.Tools.AzureBackup/` toolset already exists.
2. At each phase, apply the **Azure Backup deltas** below.
3. If this skill conflicts with `add-azure-mcp-tools` or
   [new-command.md](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/new-command.md),
   **the general guidance wins**. Don't restate general rules here; link to them.

For background (backup architecture, the command inventory, and testing), read the
[Feature Owner Onboarding Guide](https://github.com/microsoft/mcp/blob/main/tools/Azure.Mcp.Tools.AzureBackup/docs/feature-owner-onboarding.md).

## When to Use

- Adding a new `azmcp azurebackup <group> <command>` tool
- Extending an existing backup tool (a new option, workload, or vault type)
- Adding a new backup command group

## Before Phase 1: Backup Design Decisions

Record these in the issue or PR before coding:

- **Extend or add?** Prefer extending an existing tool (see guide Section 4, "Current backup commands").
- **Vault support:** RSV, DPP, or both, and the actionable error for an unsupported vault type.
- **Metadata flags** and the backup consolidated group whose six flags match (see Phase 4), or a
  new group.
- **Long-running operation?** Decide whether to return a job or operation ID (followed with
  `azurebackup_job_get` or `azurebackup_operation_get`) or to wait for completion.
- **SDK support** in `Azure.ResourceManager.RecoveryServicesBackup` or
  `Azure.ResourceManager.DataProtectionBackup` (versions in `Directory.Packages.props`).
- **Public Azure Backup docs URL** for the PR description.

## Azure Backup Deltas by Phase

### Phase 1: Implement Command

| Step | Backup delta |
|:--|:--|
| 1a. Options | Vault-scoped options derive from `BaseAzureBackupOptions` (`--vault`, `--resource-group`, `--vault-type`, `--subscription`, `--tenant`). Subscription-scoped options (for example, Resource Guard) implement `ISubscriptionOption`. Put descriptions in `AzureBackupOptionDefinitions`. File: `src/Options/<Group>/<Group><Command>Options.cs`. |
| 1b. Service | Add the facade method to `IAzureBackupService` and `AzureBackupService`, which resolves the vault type (`ResolveVaultTypeAsync`) and routes to `rsvOps` or `dppOps`. Implement SDK calls in `IRsvBackupOperations`/`RsvBackupOperations` and/or `IDppBackupOperations`/`DppBackupOperations`. Express workload differences as data in `RsvDatasourceRegistry` or `DppDatasourceRegistry`, not as branches. |
| 1c. Command | Vault-scoped commands derive from `BaseAzureBackupCommand<TOptions, TResult>`, which parses vault resource IDs and validates `--vault-type`. Call `AzureBackupTelemetryTags.AddSubscriptionTag` and `AddVaultTags`. For Azure `UserErrorInvalidRequestParameter` errors, use `HandleAzureBackupException(...)`. Use the current general patterns (`AddError`, `ResultTypeInfo`/`SetResult`) even where older backup commands don't. |
| 1d. JSON context | Register every new result and model type in `src/Commands/AzureBackupJsonContext.cs`. |
| 1e. Register | Register in `src/AzureBackupSetup.cs`. A new group's description is shown to agents, so make it explicit. Update `AzureBackupSetupTests` if it asserts the command tree. |

### Phase 2: Unit Tests

- Use `SubscriptionCommandUnitTestsBase<TCommand, IAzureBackupService>`.
- Cover RSV, DPP, and the unsupported-vault-type path.
- Put service, builder, and validator tests under `tests/Azure.Mcp.Tools.AzureBackup.Tests/Services/`.

### Phase 3: Live Tests

- Add tests to `tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackupCommandTests.cs`, or to a
  focused `AzureBackup*CommandTests.cs` that reuses its matcher and sanitizers. Read the
  sanitizer comments at the top of that file before adding or disabling sanitizers.
- Target the shared vaults `$"{Settings.ResourceBaseName}-rsv"` and `$"{Settings.ResourceBaseName}-dpp"`.
- New resources go in `tests/test-resources.bicep` as Bicep `output`s (`output diskId` →
  `DISKID`). Read them with `RegisterOrRetrieveDeploymentOutputVariable("<name>", "<OUTPUTKEY>")`,
  never `Settings.DeploymentOutputs[...]` (empty in playback).
- **Deploying** (`./eng/scripts/Deploy-TestResources.ps1 -Paths AzureBackup -SubscriptionId <test-subscription-id>`)
  creates role assignments, so it needs *Owner*, or *Contributor* plus *User Access Administrator*
  (or *Role Based Access Control Administrator*). Always pass `-SubscriptionId`; otherwise the
  script deploys billable resources to the current Azure PowerShell context's subscription.
- **TestMode safety:** `Deploy-TestResources.ps1` writes `"TestMode": "Live"` to
  `.testsettings.json`. `-TestType` doesn't override it. Set `"Playback"` (or delete the file)
  before any offline run, or recorded backup tests will write to real vaults.
- Put flows that can't be automated, such as cross-tenant MUA, in `tests/manual-test-*.md`.

### Phase 4: Documentation and Registration

Complete every step in the general Phase 4, using these backup locations:

- `azmcp-commands.md`: the **Azure Backup Operations** section.
- `e2eTestPrompts.md`: the **Azure Backup** table.
- `servers/Azure.Mcp.Server/README.md`: the **Azure Backup** section.
- `consolidated-tools.json`: one of the backup groups whose six flags match exactly. Current
  groups: `get_azure_backup_details`, `create_azure_backup_resources`,
  `update_azure_backup_settings`, and `refresh_azure_backup_containers`. If none matches, add a
  new `verb_azure_backup_noun` group, and update guide Section 8.2.
- New spelling terms go in `tools/Azure.Mcp.Tools.AzureBackup/cspell.yaml`.

#### Update the Feature Owner Onboarding Guide (required)

File: `tools/Azure.Mcp.Tools.AzureBackup/docs/feature-owner-onboarding.md`

This guide is shared on its own with new Azure Backup feature owners, so it must match the
toolset. Update it in the same PR as any command change:

- **Section 4 (Current backup commands):** add, update, or remove the tool's row with its MCP tool
  name, purpose, vault support (`RSV`, `DPP`, `Both`, or `Sub`), mode (`RO`, `Write`, or
  `Destructive`, from `[CommandMetadata]`), and consolidated tool. Add a group table if you
  added a command group.
- **Tool count:** update the totals at the top of Section 4.
- **"Not covered yet" list:** remove any gap your change closes.
- **Backup-specific sections:** update any your change affects, such as the consolidated groups
  (8.2), test infrastructure (7), architecture (3), or the patterns table (11).
- Follow the guide's **"Maintaining this guide"** rules: link to general guidance instead of
  copying it, keep every link an absolute `https://github.com/microsoft/mcp/blob/main/...` URL,
  and run `.\eng\common\spelling\Invoke-Cspell.ps1`.

Also update the toolset `README.md` and `docs/architecture.md` when behavior or architecture
changes.

### Phase 5: Tool Description Evaluation

- Also check that your prompts don't pull neighboring `azurebackup_*` prompts away from their
  tools.
- In the description, state RSV/DPP limits and the follow-up tool (for example, `job get`).

### Phase 6: Final Validation

- Use `AzureBackup` for `{Toolset}`. The test project is
  `tools/Azure.Mcp.Tools.AzureBackup/tests/Azure.Mcp.Tools.AzureBackup.Tests`.
- Run recorded tests in **Playback** (see the Phase 3 TestMode note).

### Phase 7: PR Readiness

In addition to the general checklist:

- [ ] Feature Owner Onboarding Guide updated (Phase 4)
- [ ] RSV **and** DPP (or the unsupported-type error) covered by unit tests, recorded tests, and the
      guide's manual test checklist (Section 1.4), with results in the PR
- [ ] Recorded tests pass in Playback
- [ ] After merge: track adoption and errors with the `azurebackup-telemetry-report` skill

## Reference: Backup File Locations

```
tools/Azure.Mcp.Tools.AzureBackup/
├── src/
│   ├── AzureBackupSetup.cs                       # Register commands and groups
│   ├── Commands/
│   │   ├── BaseAzureBackupCommand.cs             # Vault-scoped base command
│   │   ├── AzureBackupJsonContext.cs             # AOT registration
│   │   └── {Group}/{Group}{Command}Command.cs
│   ├── Options/
│   │   ├── BaseAzureBackupOptions.cs             # Vault-scoped base options
│   │   ├── AzureBackupOptionDefinitions.cs       # Shared option descriptions
│   │   └── {Group}/{Group}{Command}Options.cs
│   ├── Services/
│   │   ├── IAzureBackupService.cs / AzureBackupService.cs   # Facade + RSV/DPP routing
│   │   ├── *RsvBackupOperations*.cs / *DppBackupOperations*.cs
│   │   ├── RsvDatasourceRegistry.cs / DppDatasourceRegistry.cs
│   │   └── Policy/                               # Policy builders and validators
│   └── Models/                                   # Result records, AzureBackupTelemetryTags
├── docs/
│   └── feature-owner-onboarding.md               # Update the inventory (Phase 4)
└── tests/
    ├── Azure.Mcp.Tools.AzureBackup.Tests/
    │   ├── {Group}/{Group}{Command}CommandTests.cs
    │   ├── Services/
    │   ├── AzureBackupCommandTests.cs            # Recorded tests
    │   └── assets.json                           # Recordings tag
    ├── test-resources.bicep / test-resources-pre.ps1 / test-resources-post.ps1
    └── manual-test-*.md
```

## Reference: Backup Examples

Use these for backup-specific structure, and apply current general patterns where they differ:

- **Read (single or list):** `Commands/Policy/PolicyGetCommand.cs`
- **Create with validation:** `Commands/Policy/PolicyCreateCommand.cs` and `Services/Policy/PolicyCreateValidator.cs`
- **Vault setting toggle:** `Commands/Governance/GovernanceSoftDeleteCommand.cs`
- **RSV-only with DPP rejection:** `Commands/Vault/PrivateEndpoint/PrivateEndpointCreateCommand.cs`
- **Subscription-scoped:** `Commands/ResourceGuard/ResourceGuardGetCommand.cs`
- **Unit tests:** `tests/Azure.Mcp.Tools.AzureBackup.Tests/Policy/PolicyGetCommandTests.cs`
- **Recorded tests:** `tests/Azure.Mcp.Tools.AzureBackup.Tests/AzureBackupCommandTests.cs`
