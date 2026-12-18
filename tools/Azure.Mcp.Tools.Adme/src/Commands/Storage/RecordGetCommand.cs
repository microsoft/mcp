// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Adme.Models.Storage;
using Azure.Mcp.Tools.Adme.Options.Storage;
using Azure.Mcp.Tools.Adme.Services;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Adme.Commands.Storage;

/// <summary>
/// Gets a single ADME/OSDU record from a data partition.
/// </summary>
[CommandMetadata(
    Id = "9e14b28e-95bb-4bcb-9d68-46406ccba813",
    Name = "get",
    Title = "Get ADME/OSDU Record",
    Description = """
        Get one ADME/OSDU record by known record ID.
        Returns record content.

        Optional parameters: version (specific numeric version) and attributes (projection, dotted-path fields).
        """,
    OperationPlane = ToolOperationPlane.Data,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    LocalRequired = false,
    Secret = false)]
public sealed class RecordGetCommand(IEndpointValidator endpointValidator, IStorageService storageService)
    : AuthenticatedCommand<RecordGetOptions, StorageRecord>
{
    private readonly IStorageService _storageService = storageService;

    public override void ValidateOptions(RecordGetOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        AdmeServiceValidator.ValidateTarget(endpointValidator, options.Endpoint, options.DataPartition, options.AuthAppId, validationResult);
        AdmeServiceValidator.ValidateRecordId(options.Id, "--id", validationResult);

        if (options.Attributes is not null
            && (options.Attributes.Length == 0 || options.Attributes.Any(string.IsNullOrWhiteSpace)))
        {
            const string message = "--attributes cannot be empty or contain blank fields when specified.";
            validationResult.AddError(message, message);
        }

        if (options.Version is <= 0)
        {
            const string message = "--version must be a positive integer.";
            validationResult.AddError(message, message);
        }
    }

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, RecordGetOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _storageService.GetRecordAsync(
                options.Endpoint, options.DataPartition, options.Id, options.Version,
                options.Attributes, options.Tenant, options.AuthAppId, cancellationToken);
            context.Response.Results = ResponseResult.Create(
                result, AdmeJsonContext.Default.AdmeResponseStorageRecord);
        }
        catch (Exception ex)
        {
            HandleException(context, ex);
        }

        return context.Response;
    }
}
