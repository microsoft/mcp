// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

internal static class StructuredContentPolicy
{
    internal static bool UsesPerRequestCapabilities(RequestContext<CallToolRequestParams> request) =>
        string.CompareOrdinal(request.JsonRpcRequest.Context?.ProtocolVersion ?? request.Server.NegotiatedProtocolVersion,
            "2026-07-28") >= 0;

    internal static ClientCapabilities? GetClientCapabilities(RequestContext<CallToolRequestParams> request) =>
        UsesPerRequestCapabilities(request)
            ? request.JsonRpcRequest.Context?.ClientCapabilities
            : request.Server.ClientCapabilities;

    internal static JsonObject IncludeErrorSchema(JsonTypeInfo resultTypeInfo) => new()
    {
        ["type"] = "object",
        ["anyOf"] = new JsonArray(OptionSchemaGenerator.CreateOutputSchema(resultTypeInfo, "/anyOf/0"), new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["error"] = OptionSchemaGenerator.CreateOutputSchema(
                    ModelsJsonContext.Default.NormalizedError, "/anyOf/1/properties/error")
            },
            ["required"] = new JsonArray("error")
        })
    };

    internal static CallToolResult? Validate(
        RequestContext<CallToolRequestParams> request,
        IBaseCommand command,
        ServerRuntimeConfiguration configuration)
    {
        if (command is not IStructuredContentCommand contract)
        {
            return null;
        }

        if (configuration.StructuredOutputMode != StructuredOutputMode.Compact)
        {
            return Failure(command, "CompactOutputRequired", "validation",
                "This command requires compact structured output.", "capability");
        }

        // Modern capabilities belong to the message context, not the server instance.
        var capabilities = GetClientCapabilities(request);
        object? settings = null;
        var found = capabilities?.Extensions?.TryGetValue(contract.RequiredExtension, out settings) == true;
        if (!found && !UsesPerRequestCapabilities(request))
        {
            found = capabilities?.Experimental?.TryGetValue(contract.RequiredExtension, out settings) == true;
        }

        var settingsElement = settings switch
        {
            JsonElement element => element,
            JsonObject obj => JsonSerializer.SerializeToElement(obj, ServerJsonContext.Default.JsonObject),
            _ => default
        };
        if (!found || settingsElement.ValueKind != JsonValueKind.Object
            || !settingsElement.TryGetProperty("structuredContentVersion", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetDecimal(out var number) || number != contract.StructuredContentVersion)
        {
            return Failure(command, "StructuredContentCapabilityRequired", "validation",
                "The client must advertise the required structured content version.", "capability");
        }

        if (configuration.ReadOnly && !command.Metadata.ReadOnly)
        {
            return Failure(command, "ReadOnlyMode", "authorization",
                "This command is unavailable in read-only mode.", "validation");
        }

        if (configuration.IsHttpMode && command.Metadata.LocalRequired)
        {
            return Failure(command, "LocalExecutionRequired", "authorization",
                "This command requires local execution.", "validation");
        }

        return null;
    }

    internal static CallToolResult Failure(
        IBaseCommand command, string code, string category, string message, string stage, bool retryable = false)
    {
        var error = new NormalizedError(code, category, retryable, message, Guid.NewGuid().ToString("D"), stage);
        var payload = new JsonObject
        {
            ["error"] = JsonSerializer.SerializeToNode(error, ModelsJsonContext.Default.NormalizedError)
        };
        return McpHelper.InjectToolIdMetadata(StructuredOutputHelper.CreateCallToolResult(
            StructuredOutputMode.Compact,
            () => throw new InvalidOperationException("Structured-only results must not generate text."),
            () => JsonSerializer.SerializeToElement(payload, ServerJsonContext.Default.JsonObject),
            isError: true,
            structuredOnly: true), command.Id);
    }

    internal static CallToolResult CreateResult(IBaseCommand command, CommandResponse response)
    {
        var isError = response.Status < HttpStatusCode.OK || response.Status >= HttpStatusCode.Ambiguous;
        var payload = response.Results?.IsExceptionResult == true
            ? null
            : StructuredOutputHelper.TryBuildStructuredContent(response.Results);
        if (!payload.HasValue)
        {
            var (category, retryable) = response.Status switch
            {
                HttpStatusCode.BadRequest => ("validation", false),
                HttpStatusCode.Unauthorized => ("authentication", false),
                HttpStatusCode.Forbidden => ("authorization", false),
                HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable => ("transient", true),
                _ => ("internal", false)
            };
            return Failure(command, isError ? "CommandFailed" : "StructuredResultRequired",
                category, isError ? "The command failed." : "The command did not return a structured outcome.",
                "execution", retryable);
        }

        // Preserve domain outcomes, including partial/ambiguous failures, without serializing
        // CommandResponse.Message or appending protocol content that could contain message bodies.
        return McpHelper.InjectToolIdMetadata(StructuredOutputHelper.CreateCallToolResult(
            StructuredOutputMode.Compact,
            () => throw new InvalidOperationException("Structured-only results must not generate text."),
            () => payload,
            isError,
            structuredOnly: true), command.Id);
    }
}
