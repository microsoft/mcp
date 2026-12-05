// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Tools.AzureBestPractices.Options;

public sealed class BestPracticesOptions
{
    [Option(Description = "The Azure resource type for which to get best practices. Options: 'general' (general Azure), 'azurefunctions' (Azure Functions), 'static-web-app' (Azure Static Web Apps), 'coding-agent' (Coding Agent).")]
    public required string Resource { get; set; }

    [Option(Description = "The best-practices action. Options: 'all' (both code-generation and deployment for 'general' and 'azurefunctions'), 'code-generation', or 'deployment'. The 'static-web-app' and 'coding-agent' resources only support 'all'.")]
    public required string Action { get; set; }
}
