// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Options.Container;
using Azure.Mcp.Tools.AzureBackup.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureBackup.Commands.Container;

[CommandMetadata(
    Id = "c7e9f4a2-3b6d-4e8f-9a1c-2d5e7b9f0a34",
    Name = "register",
    Title = "Register Backup Container",
    Description = """
        Registers a backup container in a Recovery Services vault. This is the first step to
        protect Azure File shares or in-guest workloads such as SQL Server in an Azure VM.
        For Azure Files, pass --storage-account (bare name in the vault resource group, or a full
        ARM resource ID); by default a management lock is acquired on the storage account to
        prevent accidental deletion (pass --acquire-lock false to skip it). For SQL Server
        databases running in an Azure VM, pass --vm (VM name or full ARM resource ID) and
        --workload-type SQL; the tool discovers the VM and registers it as a workload
        container. The VM must be in the same subscription and region as the vault. For SQL
        Server Always On availability groups, register each node VM separately with --vm (see
        https://learn.microsoft.com/azure/backup/backup-sql-server-on-availability-groups); on
        SQL Server 2022 and earlier, register the primary replica (and a secondary when the
        backup preference is Secondary Only). Availability-group-level configuration is not
        handled by this tool. Provide exactly one
        of --storage-account or --vm. Registration is idempotent: an already registered container
        is returned without re-registering; re-registering an existing container is not supported
        yet. Next, run
        'azurebackup protectableitem inquire' to discover file shares or databases, then
        'azurebackup protectableitem list' and 'azurebackup protecteditem protect'. Only supported
        for Recovery Services vaults (RSV); Backup vaults (DPP) are not supported. Run
        'azurebackup container refresh' first if the vault has not yet picked up the caller's
        Storage Account List Keys permission.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = false,
    Secret = false,
    LocalRequired = false)]
public sealed class ContainerRegisterCommand(ILogger<ContainerRegisterCommand> logger, IAzureBackupService azureBackupService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<ContainerRegisterOptions, ContainerRegisterCommand.ContainerRegisterCommandResult>(subscriptionResolver)
{
    private readonly ILogger<ContainerRegisterCommand> _logger = logger;
    private readonly IAzureBackupService _azureBackupService = azureBackupService;

    public override void PostBindOptions(ContainerRegisterOptions options)
    {
        options.Subscription = BackupVaultReferenceParser.ResolveSubscription(options.Subscription, options.Vault, options.ResourceGroup);
        base.PostBindOptions(options);
    }

    public override void ValidateOptions(ContainerRegisterOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        var reference = BackupVaultReferenceParser.Normalize(
            options.Subscription, options.ResourceGroup, options.Vault, vaultType: null, rsvOnly: true, validationResult);
        options.ResourceGroup = reference.ResourceGroup ?? options.ResourceGroup;
        options.Vault = reference.Vault ?? options.Vault;

        if (options.StorageAccount is { Length: > 2048 })
        {
            const string message = "The --storage-account value must not exceed 2048 characters.";
            validationResult.AddError(message, message);
        }

        var hasStorageAccount = !string.IsNullOrWhiteSpace(options.StorageAccount);
        var hasVm = !string.IsNullOrWhiteSpace(options.Vm);
        if (hasStorageAccount == hasVm)
        {
            const string message = "Provide exactly one of --storage-account (Azure File shares) or --vm (in-guest workloads such as SQL Server in an Azure VM).";
            validationResult.AddError(message, message);
            return;
        }

        if (hasStorageAccount)
        {
            if (!string.IsNullOrWhiteSpace(options.WorkloadType))
            {
                const string message = "The --workload-type option is only valid with --vm.";
                validationResult.AddError(message, message);
            }

            return;
        }

        if (options.AcquireLock is not null)
        {
            const string message = "The --acquire-lock option only applies to --storage-account registrations.";
            validationResult.AddError(message, message);
        }

        // Supported type names come from the static registry, so they are telemetry-safe.
        var supportedTypes = string.Join(", ", RsvDatasourceRegistry.ContainerRegistrationTypeNames);
        if (string.IsNullOrWhiteSpace(options.WorkloadType))
        {
            var message = $"The --workload-type option is required with --vm. Supported values: {supportedTypes}.";
            validationResult.AddError(message, message);
        }
        else if (RsvDatasourceRegistry.ResolveForContainerRegistration(options.WorkloadType) is null)
        {
            validationResult.AddError(
                $"Workload type '{options.WorkloadType}' does not support VM container registration. Supported values: {supportedTypes}.",
                $"The --workload-type value does not support VM container registration. Supported values: {supportedTypes}.");
        }

        if (options.Vm!.Length > 2048)
        {
            const string message = "The --vm value must not exceed 2048 characters.";
            validationResult.AddError(message, message);
        }
        else if (options.Vm.StartsWith('/'))
        {
            var vmResourceId = TryParseVirtualMachineResourceId(options.Vm);
            if (vmResourceId is null)
            {
                const string message = "The --vm value must be a VM name or a fully qualified ARM resource ID of type 'Microsoft.Compute/virtualMachines'.";
                validationResult.AddError(message, message);
            }
            else if (Guid.TryParse(options.Subscription, out _)
                && !string.Equals(vmResourceId.SubscriptionId, options.Subscription, StringComparison.OrdinalIgnoreCase))
            {
                const string message = "The --vm resource ID must be in the same subscription as the Recovery Services vault (--subscription).";
                validationResult.AddError(message, message);
            }
        }
    }

    private static ResourceIdentifier? TryParseVirtualMachineResourceId(string value)
    {
        try
        {
            var id = new ResourceIdentifier(value);
            return string.Equals(id.ResourceType.ToString(), "Microsoft.Compute/virtualMachines", StringComparison.OrdinalIgnoreCase) ? id : null;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return null;
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, ContainerRegisterOptions options, CancellationToken cancellationToken)
    {
        AzureBackupTelemetryTags.AddSubscriptionTag(context.Activity, options.Subscription);
        var workloadType = string.IsNullOrWhiteSpace(options.Vm)
            ? RsvDatasourceRegistry.AzureFileShare.FriendlyName
            : RsvDatasourceRegistry.ResolveForContainerRegistration(options.WorkloadType)?.FriendlyName;
        AzureBackupTelemetryTags.AddVaultAndWorkloadTags(context.Activity, VaultTypeResolver.Rsv, workloadType);

        var acquireLock = options.AcquireLock ?? true;

        try
        {
            var result = await _azureBackupService.RegisterContainerAsync(
                options.Vault,
                options.ResourceGroup,
                options.Subscription!,
                options.StorageAccount,
                options.Vm,
                options.WorkloadType,
                acquireLock,
                options.Tenant,
                cancellationToken);

            context.Response.Results = ResponseResult.Create(
                new ContainerRegisterCommandResult(result),
                AzureBackupJsonContext.Default.ContainerRegisterCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error registering backup container. Vault: {Vault}, StorageAccount: {StorageAccount}, Vm: {Vm}", options.Vault, options.StorageAccount, options.Vm);
            HandleException(context, ex);
        }

        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        ArgumentException argEx => argEx.Message,
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Forbidden =>
            $"Authorization failed registering the container. Ensure the caller has the 'Backup Contributor' role on the vault. For Azure File shares, the vault system-assigned managed identity also needs 'Storage Account Backup Contributor' on the storage account; for VM workloads, the caller also needs 'Virtual Machine Contributor' on the VM. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.Conflict =>
            $"The storage account or VM is already registered with a different vault, or a conflicting operation is in progress. Details: {reqEx.Message}",
        RequestFailedException reqEx when reqEx.Status == (int)HttpStatusCode.NotFound =>
            $"The specified vault, storage account, or VM was not found. Verify --vault, --resource-group, --storage-account or --vm, and --subscription. Details: {reqEx.Message}",
        RequestFailedException reqEx => reqEx.Message,
        _ => base.GetErrorMessage(ex)
    };

    public sealed record ContainerRegisterCommandResult(ContainerRegisterResult Registration);
}
