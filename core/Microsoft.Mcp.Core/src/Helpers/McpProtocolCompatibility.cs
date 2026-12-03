// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Mcp.Core.Areas.Server;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Helpers;

/// <summary>
/// Compatibility helpers for MCP protocol requests.
/// </summary>
public static class McpProtocolCompatibility
{
    // MCP 2.4's content converter needs a resolver distinct from the SDK's own context.
    private static readonly JsonSerializerOptions s_protocolOptions = CreateProtocolOptions();

    private static JsonSerializerOptions CreateProtocolOptions()
    {
        var options = new JsonSerializerOptions(McpJsonUtilities.ProtocolOptions)
        {
            TypeInfoResolver = JsonTypeInfoResolver.Combine(ServerJsonContext.Default, McpJsonUtilities.ProtocolOptions.TypeInfoResolver)
        };
        options.MakeReadOnly();
        return options;
    }

#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
    /// <summary>
    /// Requests a sampling response using a server whose client advertises sampling.
    /// </summary>
    /// <remarks>
    /// Unlike the SDK's sampling method, this requires the advertised capability even when an
    /// outgoing-request interceptor is present.
    /// </remarks>
    public static ValueTask<CreateMessageResult> SampleAsync(
        McpServer server, CreateMessageRequestParams request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(request);
        if (server.ClientCapabilities?.Sampling is null)
        {
            throw new InvalidOperationException("Client does not support sampling.");
        }

        return server.SendRequestAsync<CreateMessageRequestParams, CreateMessageResult>(
            RequestMethods.SamplingCreateMessage, request, s_protocolOptions, cancellationToken: cancellationToken);
    }
#pragma warning restore MCP9005

    internal static ValueTask<CallToolResult> CallToolAsync(
        McpClient client, string toolName, IReadOnlyDictionary<string, object?>? arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(toolName);

        var serializedArguments = arguments?.ToDictionary(
            pair => pair.Key,
            pair => pair.Value is JsonElement element
                ? element
                : JsonSerializer.SerializeToElement(pair.Value, McpJsonUtilities.DefaultOptions.GetTypeInfo<object?>()));

        return client.SendRequestAsync<CallToolRequestParams, CallToolResult>(
            RequestMethods.ToolsCall,
            new CallToolRequestParams { Name = toolName, Arguments = serializedArguments },
            s_protocolOptions,
            cancellationToken: cancellationToken);
    }

#pragma warning disable MCPEXP002 // Use the SDK's alternate-result hook to select a safe response contract.
    internal static async ValueTask<ResultOrAlternate<CallToolResult>> SerializeToolResultAsync(
        RequestContext<CallToolRequestParams> request,
        McpRequestHandler<CallToolRequestParams, ResultOrAlternate<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        var result = await next(request, cancellationToken);
        if (result.IsAlternate || result.Result!.Content?.Any(RequiresCompatibleSerialization) != true)
        {
            return result;
        }

        var toolResult = result.Result;
        var protocolVersion = request.JsonRpcRequest.Context?.ProtocolVersion ?? request.Server.NegotiatedProtocolVersion;
        // The SDK stamps ordinary results after filters, but does not stamp alternate results.
        if (toolResult.ResultType is null && !string.IsNullOrEmpty(protocolVersion)
            && StringComparer.Ordinal.Compare(protocolVersion, "2026-07-28") >= 0)
        {
            toolResult.ResultType = "complete";
        }

        return ResultOrAlternate<CallToolResult>.FromAlternate(
            toolResult, s_protocolOptions.GetTypeInfo<CallToolResult>());
    }
#pragma warning restore MCPEXP002

#pragma warning disable MCP9005 // Nested tool results remain supported by the SDK.
    private static bool RequiresCompatibleSerialization(ContentBlock? content) =>
        content is not null
        && (content.Annotations is not null
            || content is ResourceLinkBlock { Icons.Count: > 0 }
            || content is ToolResultContentBlock nested && nested.Content?.Any(RequiresCompatibleSerialization) == true);
#pragma warning restore MCP9005
}
