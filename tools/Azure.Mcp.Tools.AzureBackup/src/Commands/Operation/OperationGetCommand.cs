// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json.Serialization;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Options.Operation;
using Azure.Mcp.Tools.AzureBackup.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureBackup.Commands.Operation;

[CommandMetadata(
    Id = "29a73ac9-f8ea-45ed-ae6c-ddbd9d9ec713",
    Name = "get",
    Title = "Get RSV Backup Operation Status",
    Description = """
        Gets asynchronous operation status for a Recovery Services vault (RSV only; not DPP).
        Requires --operation, --vault, --resource-group and --subscription. Reads vault
        backupOperations/{id}, or protected-item operationsStatus/{id} when --container and
        --protected-item are supplied together (--fabric defaults to Azure). Returns operation
        identity, scope, status, timestamps, safe error codes and actual jobId/jobIds when Azure
        supplies them. An operation ID is not a job ID; no job is a valid result. Use job get only
        for returned job IDs. Accepts an opaque operation ID, never a URL. Does not poll or modify backup.
        """,
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false, Idempotent = true, OpenWorld = false,
    ReadOnly = true, Secret = false, LocalRequired = false)]
public sealed class OperationGetCommand(
    ILogger<OperationGetCommand> logger,
    IRsvBackupOperations service,
    ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<OperationGetOptions, OperationGetCommand.OperationGetCommandResult>(subscriptionResolver)
{
    public override void PostBindOptions(OperationGetOptions options)
    {
        options.Subscription = BackupVaultReferenceParser.ResolveSubscription(options.Subscription, options.Vault, options.ResourceGroup);
        base.PostBindOptions(options);
    }

    public override void ValidateOptions(OperationGetOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);

        var reference = BackupVaultReferenceParser.Normalize(
            options.Subscription, options.ResourceGroup, options.Vault, vaultType: null, rsvOnly: true, validationResult);
        options.ResourceGroup = reference.ResourceGroup ?? options.ResourceGroup;
        options.Vault = reference.Vault ?? options.Vault;
        RsvOperationInputValidator.Validate(
            options.Operation, options.Vault, options.ResourceGroup, options.Container, options.ProtectedItem, options.Fabric, validationResult);
    }

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, OperationGetOptions options, CancellationToken cancellationToken)
    {
        AzureBackupTelemetryTags.AddSubscriptionTag(context.Activity, options.Subscription);
        AzureBackupTelemetryTags.AddVaultTags(context.Activity, "rsv");
        context.Activity?.AddTag(AzureBackupTelemetryTags.OperationScope, options.Container is null ? "vault" : "protectedItem");
        try
        {
            var result = await service.GetOperationAsync(options.Operation, options.Vault, options.ResourceGroup,
                options.Subscription, options.Container, options.ProtectedItem, options.Fabric, options.Tenant, cancellationToken);
            context.Response.Results = ResponseResult.Create(new(result), AzureBackupJsonContext.Default.OperationGetCommandResult);
        }
        catch (Exception ex)
        {
            // Do not attach the exception: SDK/authentication exception messages may contain response bodies.
            logger.LogError("Error reading RSV operation status. Vault: {Vault}, ResourceGroup: {ResourceGroup}", options.Vault, options.ResourceGroup);
            HandleException(context, ex);
        }
        return context.Response;
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        RequestFailedException { Status: 404 } => "RSV operation not found. Verify the operation ID, vault and scope; operation records can expire.",
        RequestFailedException { Status: 401 or 403 } => "Access denied. Verify tenant, subscription and permission to read RSV operation status.",
        ArgumentException => "Invalid RSV operation parameters. Check the operation ID and paired container/protected-item scope.",
        _ => base.GetErrorMessage(ex)
    };

    protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
    {
        // Map every cancellation (including TaskCanceledException) to 504 so the status matches
        // a canceled read; the base mapping would otherwise return 500.
        OperationCanceledException => HttpStatusCode.GatewayTimeout,
        _ => base.GetStatusCode(ex)
    };

    public sealed record OperationGetCommandResult(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] BackupOperationInfo Operation);
}
