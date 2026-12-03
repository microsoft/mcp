// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.WellArchitectedFramework.Options;
using Azure.Mcp.Tools.WellArchitectedFramework.Options.ServiceGuide;
using Azure.Mcp.Tools.WellArchitectedFramework.Services.ServiceGuide;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.WellArchitectedFramework.Commands.ServiceGuide;

[CommandMetadata(
    Id = "a7d4e9f2-8c3b-4a1e-9f5d-6b2c8e4a7d3f",
    Name = "get",
    Title = "Get Well-Architected Framework Service Guide",
    Description = """
        Get Azure Well-Architected Framework guidance for a specific Azure service, or list all supported services when no service is specified. When a service is provided, returns architectural best practices, design patterns, and recommendations based on the five pillars: reliability, security, cost optimization, operational excellence, and performance efficiency.
        Service name format: case-insensitive; hyphens, underscores, spaces, and name variations allowed; use double quotes (not single quotes) for names with spaces. e.g., cosmos-db, Cosmos_DB, "Cosmos DB", cosmosdb, cosmos-database, cosmosdatabase
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class ServiceGuideGetCommand(ILogger<ServiceGuideGetCommand> logger, IServiceGuideService serviceGuideService)
    : BaseCommand<ServiceGuideGetOptions, ServiceGuideGetCommand.ServiceGuideGetCommandResult>
{
    private readonly ILogger<ServiceGuideGetCommand> _logger = logger;
    private readonly IServiceGuideService _serviceGuideService = serviceGuideService;

    public override Task<CommandResponse> ExecuteAsync(
        CommandContext context,
        ServiceGuideGetOptions options,
        CancellationToken cancellationToken)
    {
        context.Activity?.AddTag("WellArchitectedFramework_Service", options.Service);

        try
        {
            var supportedServicesBulletList = GetSupportedServicesBulletList();

            // If no service is specified, return list of all services
            if (string.IsNullOrWhiteSpace(options.Service))
            {
                var listResponse = GetServiceListResponse(supportedServicesBulletList);
                context.Response.Results = ResponseResult.Create(
                    new([listResponse]),
                    WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);
            }
            else
            {
                // Service is specified, return guidance for that service
                var serviceName = options.Service;
                var serviceGuideUrl = _serviceGuideService.GetServiceGuideUrl(serviceName);

                var guidance = string.IsNullOrWhiteSpace(serviceGuideUrl)
                    ? GetGuidanceNotAvailable(serviceName, supportedServicesBulletList)
                    : GetGuidanceAvailable(serviceName, serviceGuideUrl);

                context.Response.Results = ResponseResult.Create(
                    new([guidance]),
                    WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);
            }
        }
        catch (Exception ex)
        {
            if (string.IsNullOrEmpty(options.Service))
            {
                _logger.LogError(ex, "Error listing services with Well-Architected Framework guidance.");
            }
            else
            {
                _logger.LogError(ex, "Error getting Well-Architected Framework guidance for {Service}.", options.Service);
            }
            HandleException(context, ex);
        }

        return Task.FromResult(context.Response);
    }

    private string GetServiceListResponse(string supportedServicesBulletList)
    {
        var serviceNames = _serviceGuideService.GetAllServiceNames();
        if (serviceNames.Count == 0)
        {
            return "No Azure Well-Architected Framework service guides are currently available.";
        }

        return $"""
            Azure Well-Architected Framework service guides are available for the following services:

            {supportedServicesBulletList}

            To get guidance for a specific service, use this command with the --service <service-name> option.
            """;
    }

    private static string GetGuidanceAvailable(string serviceName, string serviceGuideUrl)
    {
        return $"For detailed Azure Well-Architected Framework guidance on '{serviceName}' service, " +
            $"please refer to the markdown file at this URL: {serviceGuideUrl}";
    }

    private static string GetGuidanceNotAvailable(string serviceName, string supportedServicesBulletList)
    {
        return $"""
            Azure Well-Architected Framework guidance for '{serviceName}' service is not available.

            Please try a different variation of the service name using the following format for the --service option:
            {WellArchitectedFrameworkOptionDescriptions.Service}

            Supported services:
            {supportedServicesBulletList}

            For more information, visit: https://learn.microsoft.com/azure/well-architected/service-guides
            """;
    }

    private string GetSupportedServicesBulletList()
    {
        var serviceNames = _serviceGuideService.GetAllServiceNames();
        var supportedServicesBulletList = string.Join("\n", serviceNames.Select(name => $"- {name}"));

        return supportedServicesBulletList;
    }

    public sealed record ServiceGuideGetCommandResult(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string> Guidance);
}
