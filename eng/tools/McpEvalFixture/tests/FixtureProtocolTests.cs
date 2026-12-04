// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using McpEvalFixture.Services;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace McpEvalFixture.Tests;

/// <summary>
/// Starts the fixture over stdio and calls the real <c>extension_cli_generate</c> tool, proving that
/// injected backend statuses flow through production command and error handling unchanged.
/// </summary>
public class FixtureProtocolTests
{
    private const string ToolName = "extension_cli_generate";

    [Theory]
    [InlineData("success", 200, null)]
    [InlineData("401", 401, "Authentication failed")]
    [InlineData("403", 403, "Authorization failed")]
    [InlineData("400", 400, "rejected the request")]
    [InlineData("503", 503, "Service unavailable")]
    [InlineData("network", 503, "Service unavailable")]
    public async Task CallTool_ReturnsInjectedStatus(string scenario, int expectedStatus, string? expectedMessage)
    {
        await using var client = await StartAsync(scenario);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(tools, t => t.Name == ToolName);

        var result = await client.CallToolAsync(
            ToolName,
            new Dictionary<string, object?> { ["intent"] = "list my resource groups", ["cli-type"] = "az" },
            cancellationToken: TestContext.Current.CancellationToken);

        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        using var json = JsonDocument.Parse(text);
        Assert.Equal(expectedStatus, json.RootElement.GetProperty("status").GetInt32());
        var message = json.RootElement.GetProperty("message").GetString();
        Assert.False(string.IsNullOrWhiteSpace(message));
        if (expectedMessage is not null)
        {
            Assert.Contains(expectedMessage, message);
        }
    }

    private static async Task<McpClient> StartAsync(string scenario)
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "mcpevalfixture.dll");
        Assert.True(File.Exists(dll), $"Fixture binary not found at {dll}.");

        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "McpEvalFixture",
            Command = "dotnet",
            Arguments = [dll, "server", "start", "--mode", "all"],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                [FixtureScenarioResolver.EnvironmentVariableName] = scenario,
                ["AZURE_MCP_COLLECT_TELEMETRY"] = "false"
            }
        });

        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }
}
