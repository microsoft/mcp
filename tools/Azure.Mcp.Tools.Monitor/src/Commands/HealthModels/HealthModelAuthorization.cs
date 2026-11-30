// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Commands.HealthModels;

internal static class HealthModelAuthorization
{
    /// <summary>
    /// The message for a refused request: the action, a pointer to --tenant for a subscription in another tenant, and the
    /// first line of what ARM said, which names the identity, the action and the scope.
    /// </summary>
    internal static string Message(string action, RequestFailedException ex) =>
        $"Authorization failed {action}. If the subscription is in another tenant, pass --tenant. Details: {ex.Message.Split('\n')[0].Trim()}";
}
