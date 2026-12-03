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
}
