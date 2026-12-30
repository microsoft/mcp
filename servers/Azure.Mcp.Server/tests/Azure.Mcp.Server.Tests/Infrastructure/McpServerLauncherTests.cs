// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Tests.Client.Helpers;
using Xunit;

namespace Azure.Mcp.Server.Tests.Infrastructure;

public sealed class McpServerLauncherTests(ITestOutputHelper output)
{
    [Fact]
    public void GetAzMcpExecutablePath_UsesEvaluatedServerOutput()
    {
        string path = McpTestUtilities.GetAzMcpExecutablePath();
        string location = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AzureMcpServer.path")).Trim();
        string expectedDirectory = Path.GetFullPath(location, AppContext.BaseDirectory);
        string executableName = OperatingSystem.IsWindows() ? "azmcp.exe" : "azmcp";

        Assert.True(File.Exists(path));
        Assert.Equal(Path.Combine(expectedDirectory, executableName), path);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task HttpLauncher_UsesSelectedCredentialStrategyAndPreservesIncomingAuthentication(
        bool useOnBehalfOf, bool disableAuthentication)
    {
        int port;
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        var serverUrl = $"http://localhost:{port}";
        var arguments = new List<string>
        {
            "server", "start", "--namespace", "servicebus", "--mode", "all", "--read-only", "--disable-proxy-tools"
        };
        var environment = new Dictionary<string, string?>
        {
            ["ASPNETCORE_URLS"] = serverUrl,
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["AzureAd__Instance"] = "https://login.microsoftonline.com/",
            ["AzureAd__TenantId"] = "11111111-1111-1111-1111-111111111111",
            ["AzureAd__ClientId"] = "22222222-2222-2222-2222-222222222222",
            ["AZURE_MCP_DANGEROUSLY_DISABLE_HTTPS_REDIRECTION"] = "true",
            ["AZURE_MCP_COLLECT_TELEMETRY"] = "false",
            ["AZURE_TOKEN_CREDENTIALS"] = "PlaybackTokenCredential"
        };
        using var process = useOnBehalfOf
            ? await McpTestUtilities.StartHttpServerProcessAndWaitForReadinessAsync(
                McpTestUtilities.GetAzMcpExecutablePath(), arguments, environment, serverUrl, output,
                disableAuthentication: disableAuthentication, outgoingAuthStrategy: OutgoingAuthStrategy.UseOnBehalfOf)
            : await McpTestUtilities.StartHttpServerProcessAndWaitForReadinessAsync(
                McpTestUtilities.GetAzMcpExecutablePath(), arguments, environment, serverUrl, output,
                disableAuthentication: disableAuthentication);
        try
        {
            var strategy = useOnBehalfOf ? "UseOnBehalfOf" : "UseHostingEnvironmentIdentity";
            Assert.Contains($"--outgoing-auth-strategy {strategy}", process.StartInfo.Arguments);
            Assert.Equal(disableAuthentication,
                process.StartInfo.Arguments.Contains("--dangerously-disable-http-incoming-auth", StringComparison.Ordinal));
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = new Uri(serverUrl),
                Timeout = TimeSpan.FromSeconds(10)
            };
            http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            http.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
            using var response = await http.PostAsJsonAsync("/", new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2026-07-28",
                    capabilities = new { },
                    clientInfo = new { name = "http-launcher-qualification", version = "1.0" }
                }
            }, TestContext.Current.CancellationToken);
            Assert.Equal(disableAuthentication ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
            if (!disableAuthentication)
            {
                var challenge = Assert.Single(response.Headers.WwwAuthenticate);
                Assert.Equal("Bearer", challenge.Scheme);
                Assert.Contains("resource_metadata=", challenge.Parameter);
            }
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
        Assert.True(process.HasExited);
    }
}
