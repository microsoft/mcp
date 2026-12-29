// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol.Protocol;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

internal static class StructuredOutputHelper
{
    internal const string CommandPropertyName = "command";
    internal const string KindPropertyName = "kind";
    internal const string MessagePropertyName = "message";
    internal const string ResultPropertyName = "result";
    internal const string ToolPropertyName = "tool";
    internal const string ToolsPropertyName = "tools";
    internal const string ValuePropertyName = "value";

    internal const string MessageKind = "message";
    internal const string ToolListKind = "tool-list";
    internal const string ToolResultKind = "tool-result";

    internal const string CompactContentMessage = "Response successful. See structuredContent for details.";
    internal const string StructuredOnlyContentMessage = "See structuredContent for the command outcome.";

    internal static bool IsObjectRoot(JsonObject schema) =>
        schema["type"] is JsonValue typeValue
        && typeValue.TryGetValue<string>(out var typeName)
        && typeName == "object";

    internal static JsonObject WrapValue(JsonNode? value) =>
        new() { [ValuePropertyName] = value?.DeepClone() };

    /// <summary>
    /// Extracts and shapes a command result payload.
    /// Object payloads are used as-is; arrays and scalars are wrapped under <c>value</c>.
    /// </summary>
    internal static JsonElement? TryBuildStructuredContent(ResponseResult? result)
    {
        var resultNode = result?.ToJsonNode();
        if (resultNode is null)
        {
            return null;
        }

        var structuredContent = resultNode as JsonObject
            ?? WrapValue(resultNode);
        return JsonSerializer.SerializeToElement(structuredContent, ServerJsonContext.Default.JsonObject);
    }

    internal static CallToolResult CreateCallToolResult(
        StructuredOutputMode? mode,
        Func<string> contentFactory,
        Func<JsonElement?>? structuredContentFactory = null,
        bool? isError = null,
        string? compactContentText = null,
        bool structuredOnly = false)
    {
        var structuredContent = mode is not null && (isError != true || structuredOnly)
            ? structuredContentFactory?.Invoke()
            : null;
        if (structuredOnly)
        {
            if (mode != StructuredOutputMode.Compact || !structuredContent.HasValue)
            {
                throw new InvalidOperationException("Structured-only results require compact output and a structured payload.");
            }

            return new CallToolResult
            {
                Content = [new TextContentBlock { Text = StructuredOnlyContentMessage }],
                StructuredContent = structuredContent,
                IsError = isError
            };
        }
        var contentText = structuredContent.HasValue && mode == StructuredOutputMode.Compact
            ? compactContentText ?? CompactContentMessage
            : contentFactory();

        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = contentText }],
            StructuredContent = structuredContent,
            IsError = isError
        };
    }
}
