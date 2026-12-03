// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Azure.Mcp.Core.Commands.Subscription;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Compute.Options.Disk;
using Azure.Mcp.Tools.Compute.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Compute.Commands.Disk;

/// <summary>
/// Command to get details of an Azure managed disk.
/// </summary>
[CommandMetadata(
    Id = "01ab6f7e-2b27-4d6e-b0cc-b29043efac8e",
    Name = "get",
    Title = "Get Disk Details",
    Description = "Lists available Azure managed disks or retrieves detailed information about a specific disk. Shows all disks in a subscription or resource group, including disk size, SKU, provisioning state, and OS type. Supports wildcard patterns in disk names (e.g., 'win_OsDisk*'). When disk name is provided without resource group, searches across the entire subscription. When resource group is specified, scopes the search to that resource group. Both parameters are optional.",
    OperationPlane = ToolOperationPlane.Control,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class DiskGetCommand(ILogger<DiskGetCommand> logger, IComputeService computeService, ISubscriptionResolver subscriptionResolver)
    : SubscriptionCommand<DiskGetOptions, DiskGetCommand.DiskGetCommandResult>(subscriptionResolver)
{
    private readonly ILogger<DiskGetCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IComputeService _computeService = computeService;

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, DiskGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var diskNamePattern = options.DiskName;
            var hasWildcard = !string.IsNullOrEmpty(diskNamePattern) && (diskNamePattern.Contains('*') || diskNamePattern.Contains('?'));
            var hasResourceGroup = !string.IsNullOrEmpty(options.ResourceGroup);

            if (!string.IsNullOrEmpty(diskNamePattern) && !hasWildcard && hasResourceGroup)
            {
                // Get specific disk by exact name and resource group
                _logger.LogInformation("Getting disk {DiskName} in resource group {ResourceGroup}", diskNamePattern, options.ResourceGroup!);

                var disk = await _computeService.GetDiskAsync(
                    diskNamePattern,
                    options.ResourceGroup!,
                    options.Subscription!,
                    options.Tenant,
                    cancellationToken);

                context.Response.Results = ResponseResult.Create(new([disk]), ComputeJsonContext.Default.DiskGetCommandResult);
            }
            else
            {
                // List disks (all, or filtered by pattern/resource group)
                _logger.LogInformation("Listing disks in subscription {Subscription}, resource group {ResourceGroup}, pattern {Pattern}",
                    options.Subscription, options.ResourceGroup, diskNamePattern);

                var disks = await _computeService.ListDisksAsync(
                    options.Subscription!,
                    options.ResourceGroup,
                    options.Tenant,
                    cancellationToken);

                // Apply wildcard filtering if disk name pattern is provided
                if (!string.IsNullOrEmpty(diskNamePattern))
                {
                    var pattern = ConvertWildcardToRegex(diskNamePattern);
                    disks = disks?.Where(d => Regex.IsMatch(d.Name ?? string.Empty, pattern, RegexOptions.IgnoreCase)).ToList();
                }

                context.Response.Results = ResponseResult.Create(new(disks ?? []), ComputeJsonContext.Default.DiskGetCommandResult);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting disks. Disk: {Disk}, ResourceGroup: {ResourceGroup}.", options.DiskName, options.ResourceGroup);
            HandleException(context, ex);
        }

        return context.Response;
    }

    /// <summary>
    /// Converts a wildcard pattern to a regex pattern.
    /// </summary>
    private static string ConvertWildcardToRegex(string wildcard)
    {
        // Escape special regex characters except * and ?
        var pattern = Regex.Escape(wildcard)
            .Replace("\\*", ".*")
            .Replace("\\?", ".");
        return $"^{pattern}$";
    }

    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        RequestFailedException reqEx when reqEx.Status == 404 =>
            "Disk not found. Verify the disk name and resource group are correct and you have access.",
        RequestFailedException reqEx when reqEx.Status == 403 =>
            $"Authorization failed accessing the disk. Details: {reqEx.Message}",
        Identity.AuthenticationFailedException =>
            "Authentication failed. Please run 'az login' to sign in.",
        ArgumentException argEx =>
            $"Invalid parameter: {argEx.Message}",
        _ => base.GetErrorMessage(ex)
    };

    /// <summary>
    /// Result record for the disk get command.
    /// </summary>
    public sealed record DiskGetCommandResult([property: JsonPropertyName("Disks"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<Models.DiskInfo> Disks);
}
