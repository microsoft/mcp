// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Commands.HealthModels;

internal static class HealthModelAuthorization
{
    internal static string Message(string action, RequestFailedException ex) =>
        $"The command cannot {action} because the caller lacks authorization. If the subscription belongs to another tenant, specify --tenant. ARM reports: {ex.Message.Split('\n')[0].Trim()}";
}
