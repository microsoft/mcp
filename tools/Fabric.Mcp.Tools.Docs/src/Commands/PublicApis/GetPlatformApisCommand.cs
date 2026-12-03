// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Fabric.Mcp.Tools.Docs.Models;
using Fabric.Mcp.Tools.Docs.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Fabric.Mcp.Tools.Docs.Commands.PublicApis;

[CommandMetadata(
    Id = "2338df97-d6d9-4f1d-9e92-e118efe9c643",
    Name = "platform-api-spec",
    Title = "Platform API Specification",
    Description = "Retrieves the OpenAPI specification for core Fabric platform APIs. Use this when the user needs documentation for cross-cutting platform APIs like workspace management. Returns complete platform API specification.",
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    LocalRequired = false,
    Secret = false)]
public sealed class GetPlatformApisCommand(IFabricPublicApiService service, ILogger<GetPlatformApisCommand> logger)
    : AuthenticatedCommand<EmptyOptions, GetPlatformApisCommand.GetPlatformApisCommandResult>
{
    private readonly ILogger<GetPlatformApisCommand> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IFabricPublicApiService _service = service ?? throw new ArgumentNullException(nameof(service));

    public override async Task<CommandResponse> ExecuteAsync(CommandContext context, EmptyOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var apis = await _service.GetPublicApis("platform", cancellationToken);

            context.Response.Results = ResponseResult.Create(
                new(apis),
                FabricJsonContext.Default.GetPlatformApisCommandResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Fabric platform public APIs");
            HandleException(context, ex);
        }

        return context.Response;
    }

    public sealed record GetPlatformApisCommandResult(
        [property: JsonPropertyName("publicApi"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] FabricPublicApi PublicApi);
}
