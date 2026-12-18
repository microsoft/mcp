// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace Azure.Mcp.Core;

/// <summary>
/// Reads the Azure subscription that an outgoing MCP <c>tools/call</c> request targets, so the proxy can
/// request a token from the subscription's tenant.
/// </summary>
internal static partial class ToolCallSubscriptionReader
{
    private const int MaxDepth = 32;

    /// <summary>
    /// Returns the subscription ID from a JSON-RPC <c>tools/call</c> body: a GUID-valued <c>subscription</c> or
    /// <c>subscriptionId</c> argument first, otherwise the first <c>/subscriptions/{id}</c> in a string argument.
    /// Returns <see langword="null"/> for any other body.
    /// </summary>
    public static string? GetSubscriptionId(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("method", out var method)
                || method.ValueKind != JsonValueKind.String
                || method.GetString() != "tools/call"
                || !root.TryGetProperty("params", out var parameters)
                || parameters.ValueKind != JsonValueKind.Object
                || !parameters.TryGetProperty("arguments", out var arguments))
            {
                return null;
            }

            return FindNamed(arguments, 0) ?? FindInResourceId(arguments, 0);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FindNamed(JsonElement element, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if ((property.NameEquals("subscription") || property.NameEquals("subscriptionId"))
                    && property.Value.ValueKind == JsonValueKind.String
                    && Guid.TryParse(property.Value.GetString(), out var subscription))
                {
                    return subscription.ToString();
                }
            }

            foreach (var property in element.EnumerateObject())
            {
                if (FindNamed(property.Value, depth + 1) is { } found)
                {
                    return found;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (FindNamed(item, depth + 1) is { } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static string? FindInResourceId(JsonElement element, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var match = SubscriptionSegment().Match(element.GetString()!);
                return match.Success ? Guid.Parse(match.Groups["id"].Value).ToString() : null;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (FindInResourceId(property.Value, depth + 1) is { } found)
                    {
                        return found;
                    }
                }
                return null;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (FindInResourceId(item, depth + 1) is { } found)
                    {
                        return found;
                    }
                }
                return null;
            default:
                return null;
        }
    }

    [GeneratedRegex("/subscriptions/(?<id>[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})(?![0-9a-z_-])", RegexOptions.IgnoreCase)]
    private static partial Regex SubscriptionSegment();
}
