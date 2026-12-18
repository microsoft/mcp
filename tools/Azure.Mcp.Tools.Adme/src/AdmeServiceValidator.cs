// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.ResourceManager;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.Adme;

internal static class AdmeServiceValidator
{
    public static void ValidateTarget(
        IEndpointValidator endpointValidator,
        string endpoint,
        string dataPartition,
        string? authAppId,
        ValidationResult validationResult)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri))
        {
            const string message = "--endpoint must be an absolute HTTPS Azure Data Manager for Energy endpoint.";
            validationResult.AddError(message, message);
        }
        else
        {
            try
            {
                ValidateEndpoint(endpointValidator, endpointUri);
            }
            catch (Exception)
            {
                const string message = "--endpoint must be an HTTPS Azure Data Manager for Energy endpoint hosted on an allowed domain.";
                validationResult.AddError(message, message);
            }
        }

        if (string.IsNullOrWhiteSpace(dataPartition))
        {
            const string message = "--data-partition must not be empty.";
            validationResult.AddError(message, message);
        }

        try
        {
            AdmeServiceHelper.GetAuthScope(authAppId);
        }
        catch (ArgumentException ex)
        {
            validationResult.AddError($"--auth-app-id is invalid. {ex.Message}", "Invalid --auth-app-id.");
        }
    }

    // ADME handles detailed kind validation, which is complicated and should not be duplicated here.
    public static void ValidateKind(string kind, ValidationResult validationResult)
    {
        var components = kind.Split(':');
        var hasValidComponents = components.Length == 4
            && components.All(component => !string.IsNullOrWhiteSpace(component))
            && components.All(component => !component.Any(char.IsWhiteSpace));

        if (!hasValidComponents)
        {
            const string message = "--kind must contain four non-empty colon-separated components without whitespace.";
            validationResult.AddError(message, message);
        }
    }

    public static void ValidateSearch(
        IReadOnlyList<string>? kinds,
        int limit,
        string? sort,
        string? spatialFilter,
        ValidationResult validationResult,
        int? offset = null)
    {
        if (kinds is not { Count: > 0 })
        {
            const string message = "--kind must contain at least one non-empty OSDU kind selector.";
            validationResult.AddError(message, message);
        }
        else
        {
            foreach (var kind in kinds)
            {
                ValidateKind(kind, validationResult);
            }
        }

        if (limit is < 1 or > 1000)
        {
            const string message = "--limit must be between 1 and 1000.";
            validationResult.AddError(message, message);
        }

        if (offset is < 0)
        {
            const string message = "--offset must not be negative.";
            validationResult.AddError(message, message);
        }
        else if (offset is not null && (long)offset.Value + limit > 10000)
        {
            const string message = "--offset plus --limit must not exceed 10000.";
            validationResult.AddError(message, message);
        }

        if (!string.IsNullOrWhiteSpace(sort))
        {
            try
            {
                var criteria = AdmeServiceHelper.ParseSort(sort);
                if (criteria is null
                    || criteria.Field is not { Count: > 0 }
                    || criteria.Order is not { Count: > 0 }
                    || criteria.Field.Any(string.IsNullOrWhiteSpace)
                    || criteria.Order.Any(order =>
                        !string.Equals(order, "ASC", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(order, "DESC", StringComparison.OrdinalIgnoreCase)))
                {
                    const string message = "--sort must contain non-empty field and order arrays using ASC or DESC order values.";
                    validationResult.AddError(message, message);
                }
                else if (criteria.Field.Count != criteria.Order.Count)
                {
                    const string message = "--sort field and order arrays must have the same length.";
                    validationResult.AddError(message, message);
                }
            }
            catch (JsonException)
            {
                const string message = "--sort must be a JSON object containing field and order string arrays.";
                validationResult.AddError(message, message);
            }
        }

        if (!string.IsNullOrWhiteSpace(spatialFilter))
        {
            try
            {
                using var document = JsonDocument.Parse(spatialFilter);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    const string message = "--spatial-filter must be a JSON object.";
                    validationResult.AddError(message, message);
                }
            }
            catch (JsonException)
            {
                const string message = "--spatial-filter must be a JSON object.";
                validationResult.AddError(message, message);
            }
        }
    }

    public static void ValidateRecordId(
        string? id,
        string optionName,
        ValidationResult validationResult)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            var message = $"{optionName} must not be empty.";
            validationResult.AddError(message, message);
            return;
        }

        var partitionSeparator = id.IndexOf(':');
        var entitySeparator = partitionSeparator < 0
            ? -1
            : id.IndexOf(':', partitionSeparator + 1);
        var hasValidFormat = partitionSeparator > 0
            && entitySeparator > partitionSeparator + 1
            && entitySeparator < id.Length - 1
            && !id.Any(char.IsWhiteSpace);

        if (!hasValidFormat)
        {
            var message = $"{optionName} must contain fully-qualified record ids in the format "
                + "'{partition}:{object-type}:{unique-id}'. ";
            validationResult.AddError(message, message);
        }
    }

    public static Uri ValidateEndpoint(IEndpointValidator endpointValidator, Uri endpoint)
    {
        endpointValidator.ValidateAzureServiceEndpoint(
            endpoint.AbsoluteUri,
            serviceType: "adme",
            ArmEnvironment.AzurePublicCloud);
        return endpoint;
    }
}
