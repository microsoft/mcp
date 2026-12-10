// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.SreAgent.Models;
using Azure.Mcp.Tools.SreAgent.Options;
using Azure.Mcp.Tools.SreAgent.Services;
using Microsoft.Mcp.Core.Services.Host;

namespace Azure.Mcp.Tools.SreAgent.Commands;

internal static class SreAgentCommandHelpers
{
    public static async Task<string> ResolveAgentEndpointAsync(
        ISreAgentService sreAgentService,
        string subscription,
        string? resourceGroup,
        string agentName,
        string? tenant,
        CancellationToken cancellationToken)
    {
        var agent = await sreAgentService.GetAgentAsync(
            subscription,
            resourceGroup,
            agentName,
            tenant,
            cancellationToken);

        if (agent is null)
        {
            throw new InvalidOperationException($"SRE Agent resource '{agentName}' was not found in the selected subscription and resource group.");
        }

        if (string.IsNullOrWhiteSpace(agent.Endpoint))
        {
            throw new InvalidOperationException($"SRE Agent resource '{agentName}' does not expose a data-plane endpoint.");
        }

        return agent.Endpoint;
    }

    public static Task<string> ResolveAgentEndpointAsync(
        ISreAgentService sreAgentService,
        BaseSreAgentOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Subscription);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Agent);

        return ResolveAgentEndpointAsync(
            sreAgentService,
            options.Subscription,
            options.ResourceGroup,
            options.Agent,
            options.Tenant,
            cancellationToken);
    }

    /// <summary>
    /// Returns the resource group containing the agent, falling back to a Resource Graph lookup
    /// when the caller did not supply <c>--resource-group</c>. Used by ARM-based connector
    /// commands which need the RG as part of the resource path.
    /// </summary>
    public static async Task<string> ResolveAgentResourceGroupAsync(
        ISreAgentService sreAgentService,
        BaseSreAgentOptions options,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(options.ResourceGroup))
        {
            return options.ResourceGroup!;
        }

        return await sreAgentService.ResolveAgentResourceGroupAsync(
            options.Subscription!,
            options.Agent,
            options.Tenant,
            cancellationToken);
    }

    public static Dictionary<string, object>? ParseJsonObject(string? json, string optionName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        var value = JsonSerializer.Deserialize(json, SreAgentJsonContext.Default.DictionaryStringObject)
            ?? throw new ArgumentException($"The --{optionName} value must be a JSON object.");
        return value;
    }

    public static Dictionary<string, string>? ParseJsonStringMap(string? json, string optionName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        var value = JsonSerializer.Deserialize(json, SreAgentJsonContext.Default.DictionaryStringString)
            ?? throw new ArgumentException($"The --{optionName} value must be a JSON object with string values.");
        return value;
    }

    /// <summary>
    /// Determines whether <paramref name="value"/> is an absolute <c>https</c> URI with a host and no
    /// embedded user info (which would otherwise be persisted and echoed back in plain text).
    /// </summary>
    /// <param name="value">The URI string to check.</param>
    /// <param name="allowQueryAndFragment">Whether a query string or fragment is permitted.</param>
    internal static bool IsValidHttpsUri(string? value, bool allowQueryAndFragment)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            !string.IsNullOrEmpty(uri.Host) &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            (allowQueryAndFragment || (string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)));
    }

    internal static SreAgentThreadCreateRequest CreateThreadRequest(IEnvironmentVariables environmentVariables, string message, string agentName)
    {
        var (userId, displayName) = GetUser(environmentVariables);
        return new(new(message, userId, displayName, agentName));
    }

    internal static SreAgentThreadMessageRequest CreateMessageRequest(IEnvironmentVariables environmentVariables, string message, string? agentName = null)
    {
        var (userId, displayName) = GetUser(environmentVariables);
        return new(message, userId, displayName, agentName);
    }

    internal static (string UserId, string DisplayName) GetUser(IEnvironmentVariables environmentVariables, string fallback = "mcp-user")
    {
        var user = environmentVariables.IsAccessAllowed
            ? environmentVariables.GetEnvironmentVariable("USER") ?? environmentVariables.GetEnvironmentVariable("USERNAME") ?? fallback
            : fallback;
        return (user, user == fallback ? "MCP User" : user);
    }
}
