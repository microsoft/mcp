// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Microsoft.Mcp.Tests.Client.Helpers;

public static class McpTestUtilities
{
    /// <summary>Gets the first text contents in the list.</summary>
    public static string? GetFirstText(IList<ContentBlock> contents)
    {
        foreach (var c in contents)
        {
            if (c is EmbeddedResourceBlock { Resource: TextResourceContents { MimeType: "application/json" } text })
            {
                return text.Text;
            }
            else if (c is TextContentBlock tc)
            {
                return tc.Text;
            }
        }

        return null;
    }

    /// <summary>Validates a compact outcome without logging or text-parsing its potentially sensitive payload.</summary>
    public static JsonElement GetStructuredContent(CallToolResult result, bool expectedIsError = false)
    {
        Assert.True((result.IsError == true) == expectedIsError, "Unexpected structured outcome status.");
        Assert.True(result.StructuredContent.HasValue, "A structured outcome is required.");
        Assert.True(result.Content.All(content => content is TextContentBlock text
            && text.Text == StructuredOutputHelper.StructuredOnlyContentMessage),
            "Structured-only commands must not duplicate their payload into content.");
        return result.StructuredContent.Value;
    }

    /// <summary>
    /// Gets the path to the azmcp executable, handling OS-specific executable naming.
    /// </summary>
    /// <returns>The full path to the azmcp executable.</returns>
    public static string GetAzMcpExecutablePath() => GetAzMcpExecutablePath(AppContext.BaseDirectory);

    public static string GetAzMcpExecutablePath(string testOutputDirectory)
    {
        string locationFile = Path.Combine(testOutputDirectory, "AzureMcpServer.path");
        if (!File.Exists(locationFile))
        {
            throw new FileNotFoundException(
                "Azure MCP server location is missing. Build the consuming test project before running tests.", locationFile);
        }

        string serverDirectory = File.ReadAllText(locationFile).Trim();
        if (string.IsNullOrWhiteSpace(serverDirectory))
        {
            throw new InvalidDataException($"Azure MCP server location file '{locationFile}' is empty. Rebuild the consuming test project.");
        }

        string executableName = OperatingSystem.IsWindows() ? "azmcp.exe" : "azmcp";
        string executablePath = Path.GetFullPath(Path.Combine(testOutputDirectory, serverDirectory, executableName));
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException(
                "Azure MCP server executable is missing. Build the consuming test project to build its server dependency.", executablePath);
        }

        return executablePath;
    }

    /// <summary>
    /// Creates and initializes an MCP client based on the configured transport type.
    /// Supports both HTTP and STDIO transports.
    /// </summary>
    /// <param name="executablePath">The path to the azmcp executable.</param>
    /// <param name="arguments">Command-line arguments for the server process.</param>
    /// <param name="environmentVariables">Environment variables to set for the server process.</param>
    /// <param name="storeHttpServerProcess">Optional callback to store the HTTP server process instance for cleanup.</param>
    /// <param name="output">Optional test output helper for logging.</param>
    /// <param name="testPackage">Optional NPM test package name for STDIO mode.</param>
    /// <param name="settingsDirectory">Optional settings directory for NPM test package.</param>
    /// <param name="outgoingAuthStrategy">HTTP server credential strategy. Existing tests default to the hosting identity.</param>
    /// <returns>A tuple containing the initialized MCP client and optional server URL (for HTTP transport).</returns>
    public static async Task<(McpClient? Client, string? ServerUrl)> CreateMcpClientAsync(
        string executablePath,
        List<string> arguments,
        Dictionary<string, string?> environmentVariables,
        Action<Process>? storeHttpServerProcess = null,
        ITestOutputHelper? output = null,
        string? testPackage = null,
        string? settingsDirectory = null,
        bool disableAuthentication = true,
        McpClientOptions? clientOptions = null,
        OutgoingAuthStrategy outgoingAuthStrategy = OutgoingAuthStrategy.UseHostingEnvironmentIdentity)
    {
        bool useHttp = string.Equals(
            Environment.GetEnvironmentVariable("MCP_TEST_TRANSPORT"),
            "http",
            StringComparison.OrdinalIgnoreCase);

        if (useHttp)
        {
            string serverUrl = await StartHttpServerAsync(
                executablePath,
                arguments,
                environmentVariables,
                storeHttpServerProcess,
                output, disableAuthentication, outgoingAuthStrategy);

            var transport = new HttpClientTransport(new()
            {
                Endpoint = new Uri(serverUrl),
                TransportMode = HttpTransportMode.StreamableHttp
            });

            McpClient? client = null;
            if (disableAuthentication)
            {
                // Authenticated sessions should use HttpClient
                client = await McpClient.CreateAsync(transport, clientOptions);
            }

            output?.WriteLine($"HTTP test client initialized at {serverUrl}");

            return (client, serverUrl);
        }
        else
        {
            using var startupTrace = OperatingSystem.IsWindows()
                && output is not null && string.IsNullOrEmpty(testPackage)
                && string.Equals(Environment.GetEnvironmentVariable("MCP_TEST_TRACE_STDIO_STARTUP"), "1", StringComparison.Ordinal)
                ? new StdioStartupTrace(output)
                : null;
            using var startupLogger = startupTrace is not null
                ? LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(startupTrace))
                : null;
            var clientTransport = CreateStdioTransport(
                executablePath,
                arguments,
                environmentVariables,
                output,
                testPackage,
                settingsDirectory,
                startupLogger,
                startupTrace);
            output?.WriteLine("Attempting to start MCP Client");

            var client = await McpClient.CreateAsync(clientTransport, clientOptions ?? new McpClientOptions
            {
                // The local server supports discovery; avoid racing a slow probe with initialize.
                // External packages may require the existing fallback to initialize.
                DiscoverProbeTimeout = string.IsNullOrEmpty(testPackage)
                    ? Timeout.InfiniteTimeSpan
                    : TimeSpan.FromSeconds(30)
            }, startupLogger);
            output?.WriteLine("MCP client initialized successfully");

            return (client, null);
        }
    }

    /// <summary>
    /// Starts an HTTP server and returns the server URL.
    /// </summary>
    /// <param name="executablePath">The path to the azmcp executable.</param>
    /// <param name="arguments">Command-line arguments for the server process.</param>
    /// <param name="environmentVariables">Environment variables to set for the server process.</param>
    /// <param name="startHttpServerProcess">Callback to store the started process instance.</param>
    /// <param name="output">Optional test output helper for logging.</param>
    /// <returns>The server URL.</returns>
    private static async Task<string> StartHttpServerAsync(
        string executablePath,
        List<string> arguments,
        Dictionary<string, string?> environmentVariables,
        Action<Process>? startHttpServerProcess,
        ITestOutputHelper? output, bool disableAuthentication = true,
        OutgoingAuthStrategy outgoingAuthStrategy = OutgoingAuthStrategy.UseHostingEnvironmentIdentity)
    {
        var port = GetAvailablePort();
        var serverUrl = $"http://localhost:{port}";
        environmentVariables["ASPNETCORE_URLS"] = serverUrl;

        var process = await StartHttpServerProcessAndWaitForReadinessAsync(
            executablePath,
            arguments,
            environmentVariables,
            serverUrl,
            output,
            disableAuthentication: disableAuthentication,
            outgoingAuthStrategy: outgoingAuthStrategy);

        startHttpServerProcess?.Invoke(process);

        return serverUrl;
    }

    /// <summary>
    /// Creates a STDIO transport for the MCP client.
    /// </summary>
    /// <param name="executablePath">The path to the azmcp executable.</param>
    /// <param name="arguments">Command-line arguments for the server process.</param>
    /// <param name="environmentVariables">Environment variables to set for the server process.</param>
    /// <param name="output">Optional test output helper for logging.</param>
    /// <param name="testPackage">Optional NPM test package name.</param>
    /// <param name="settingsDirectory">Optional settings directory for NPM test package.</param>
    /// <returns>A configured STDIO client transport.</returns>
    private static IClientTransport CreateStdioTransport(
        string executablePath,
        List<string> arguments,
        Dictionary<string, string?> environmentVariables,
        ITestOutputHelper? output = null,
        string? testPackage = null,
        string? settingsDirectory = null,
        ILoggerFactory? loggerFactory = null,
        StdioStartupTrace? startupTrace = null)
    {
        StdioClientTransportOptions transportOptions = new()
        {
            Name = "Test Server",
            Command = executablePath,
            Arguments = arguments.ToArray(),
            StandardErrorLines = line =>
            {
                if (startupTrace?.TryWriteHostMarker(line) == true)
                {
                    return;
                }

                try
                {
                    output?.WriteLine($"[MCP Server] {line}");
                }
                catch
                {
                    // Ignore, probably writing after test has finished.
                }
            },
            EnvironmentVariables = environmentVariables
        };

        if (startupTrace is not null)
        {
            transportOptions.EnvironmentVariables = new Dictionary<string, string?>(environmentVariables)
            {
                ["MCP_TEST_TRACE_STDIO_HOST"] = "1"
            };
        }

        if (!string.IsNullOrEmpty(testPackage))
        {
            if (!string.IsNullOrEmpty(settingsDirectory))
            {
                Environment.CurrentDirectory = settingsDirectory;
            }
            transportOptions.Command = "npx";
            transportOptions.Arguments = ["-y", testPackage, .. arguments];
        }

        return new StdioClientTransport(transportOptions, loggerFactory);
    }

    /// <summary>
    /// Gets an available TCP port by binding to port 0 and releasing it.
    /// </summary>
    /// <returns>An available port number.</returns>
    private static int GetAvailablePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>
    /// Starts an HTTP server process and waits for it to be ready.
    /// </summary>
    /// <param name="executablePath">The path to the azmcp executable.</param>
    /// <param name="processArguments">Command-line arguments for the server process.</param>
    /// <param name="environmentVariables">Environment variables to set for the server process.</param>
    /// <param name="serverUrl">The server URL to check for readiness.</param>
    /// <param name="output">Optional test output helper for logging.</param>
    /// <param name="timeoutSeconds">Timeout in seconds to wait for server readiness.</param>
    /// <param name="pollIntervalMs">Poll interval in milliseconds.</param>
    /// <param name="disableAuthentication">Whether authentication is disabled.</param>
    /// <param name="outgoingAuthStrategy">HTTP server credential strategy.</param>
    /// <returns>The started Process instance.</returns>
    public static async Task<Process> StartHttpServerProcessAndWaitForReadinessAsync(
        string executablePath,
        List<string> processArguments,
        Dictionary<string, string?> environmentVariables,
        string serverUrl,
        ITestOutputHelper? output = null,
        int timeoutSeconds = 30,
        int pollIntervalMs = 500,
        bool disableAuthentication = true,
        OutgoingAuthStrategy outgoingAuthStrategy = OutgoingAuthStrategy.UseHostingEnvironmentIdentity)
    {
        var process = StartHttpServerProcess(
            executablePath,
            processArguments,
            environmentVariables,
            output,
            disableAuthentication,
            outgoingAuthStrategy);

        CancellationToken testCancellationToken = TestContext.Current.CancellationToken;
        using var readinessCancellation = CancellationTokenSource.CreateLinkedTokenSource(testCancellationToken);
        try
        {
            var readinessTask = WaitForServerReadinessAsync(
                serverUrl,
                timeoutSeconds,
                pollIntervalMs,
                authenticationEnabled: !disableAuthentication,
                readinessCancellation.Token);
            var processExitTask = process.WaitForExitAsync(testCancellationToken);

            if (await Task.WhenAny(readinessTask, processExitTask) == processExitTask)
            {
                testCancellationToken.ThrowIfCancellationRequested();
                await readinessCancellation.CancelAsync();
                try
                {
                    await readinessTask;
                }
                catch (OperationCanceledException)
                {
                }

                throw new ClientTransportClosedException(new ClientCompletionDetails
                {
                    Exception = new InvalidOperationException($"HTTP server process exited with code {process.ExitCode} before becoming ready.")
                });
            }

            await readinessTask;

            return process;
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(CancellationToken.None);
                }
            }
            catch
            {
                // Preserve the startup or test cancellation exception.
            }
            finally
            {
                process.Dispose();
            }

            throw;
        }
    }

    /// <summary>
    /// Waits for an HTTP server to become ready by polling the tools/list endpoint.
    /// </summary>
    /// <param name="serverUrl">The server URL to check for readiness.</param>
    /// <param name="timeoutSeconds">Timeout in seconds to wait for server readiness.</param>
    /// <param name="pollIntervalMs">Poll interval in milliseconds.</param>
    /// <param name="authenticationEnabled">Whether authentication is enabled on the server.</param>
    public static async Task WaitForServerReadinessAsync(
        string serverUrl,
        int timeoutSeconds = 30,
        int pollIntervalMs = 500,
        bool authenticationEnabled = false,
        CancellationToken cancellationToken = default)
    {
        using var httpClient = new HttpClient();
        var timeout = TimeSpan.FromSeconds(timeoutSeconds);
        var stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                var request = new
                {
                    jsonrpc = "2.0",
                    method = RequestMethods.ToolsList,
                    @params = new { },
                    id = Guid.NewGuid().ToString()
                };

                var content = JsonContent.Create(request, MediaTypeHeaderValue.Parse("application/json"));
                using var requestMessage = new HttpRequestMessage(HttpMethod.Post, serverUrl)
                {
                    Content = content
                };
                requestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                requestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
                using var resp = await httpClient.SendAsync(requestMessage, cancellationToken);

                // If authentication is enabled, 401 Unauthorized means server is ready
                // If authentication is disabled, we need a success status code
                if (resp.IsSuccessStatusCode || (authenticationEnabled &&
                    (resp.StatusCode == HttpStatusCode.Unauthorized || resp.StatusCode == HttpStatusCode.Forbidden)))
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Server not yet available, continue polling
            }
            await Task.Delay(pollIntervalMs, cancellationToken);
        }

        throw new TimeoutException($"Server at {serverUrl} did not become ready within {timeoutSeconds} seconds");
    }

    /// <summary>
    /// Starts an HTTP server process with the specified configuration.
    /// </summary>
    /// <param name="executablePath">The path to the azmcp executable.</param>
    /// <param name="processArguments">Command-line arguments for the server process.</param>
    /// <param name="environmentVariables">Environment variables to set for the server process.</param>
    /// <param name="output">Optional test output helper for logging.</param>
    /// <param name="outgoingAuthStrategy">HTTP server credential strategy.</param>
    /// <returns>The started Process instance.</returns>
    public static Process StartHttpServerProcess(
        string executablePath,
        List<string> processArguments,
        Dictionary<string, string?> environmentVariables,
        ITestOutputHelper? output = null, bool disableAuthentication = true,
        OutgoingAuthStrategy outgoingAuthStrategy = OutgoingAuthStrategy.UseHostingEnvironmentIdentity)
    {
        processArguments.AddRange(["--transport", "http", "--outgoing-auth-strategy", outgoingAuthStrategy.ToString()]);
        if (disableAuthentication)
        {
            processArguments.Add("--dangerously-disable-http-incoming-auth");
        }

        var processStartInfo = new ProcessStartInfo(executablePath, string.Join(" ", processArguments))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var kvp in environmentVariables)
        {
            if (kvp.Value != null)
            {
                processStartInfo.Environment[kvp.Key] = kvp.Value;
            }
        }

        var process = Process.Start(processStartInfo);

        if (process == null)
        {
            throw new InvalidOperationException("Failed to start HTTP server process.");
        }

        process.OutputDataReceived += (sender, e) =>
        {
            if (e.Data != null)
            {
                try
                {
                    output?.WriteLine($"[HTTP Server stdout] {e.Data}");
                }
                catch (InvalidOperationException)
                {
                    // Test has completed; ignore output
                }
            }
        };
        process.ErrorDataReceived += (sender, e) =>
        {
            if (e.Data != null)
            {
                try
                {
                    output?.WriteLine($"[HTTP Server stderr] {e.Data}");
                }
                catch (InvalidOperationException)
                {
                    // Test has completed; ignore output
                }
            }
        };

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        return process;
    }

    /// <summary>
    /// Creates a RequestContext for a tools/list request, which can be used in tests to simulate a client request to the MCP server.
    /// </summary>
    /// <returns>The mocked tools/list request.</returns>
    public static RequestContext<ListToolsRequestParams> CreateToolListRequest() =>
        new(Substitute.For<McpServer>(), new JsonRpcRequest() { Method = RequestMethods.ToolsList }, new ListToolsRequestParams());

    /// <summary>
    /// Creates a RequestContext for a tools/call request, which can be used in tests to simulate a client request to the MCP server.
    /// </summary>
    /// <param name="toolName">The name of the tool being called.</param>
    /// <returns>The mocked tools/call request.</returns>
    public static RequestContext<CallToolRequestParams> CreateToolCallRequest(string toolName) =>
        CreateToolCallRequest(toolName, Substitute.For<McpServer>());

    /// <summary>
    /// Creates a RequestContext for a tools/call request, which can be used in tests to simulate a client request to the MCP server.
    /// </summary>
    /// <param name="toolName">The name of the tool being called.</param>
    /// <param name="server">An McpServer associated with the tools/call request.</param>
    /// <returns>The mocked tools/call request.</returns>
    public static RequestContext<CallToolRequestParams> CreateToolCallRequest(string toolName, McpServer server) =>
        CreateToolCallRequest(new CallToolRequestParams()
        {
            Name = toolName,
            Arguments = new Dictionary<string, JsonElement>()
        }, server);

    /// <summary>
    /// Creates a RequestContext for a tools/call request, which can be used in tests to simulate a client request to the MCP server.
    /// </summary>
    /// <param name="toolName">The name of the tool being called.</param>
    /// <param name="arguments">The arguments for the tool being called.</param>
    /// <returns>The mocked tools/call request.</returns>
    public static RequestContext<CallToolRequestParams> CreateToolCallRequest(string toolName, IDictionary<string, object?> arguments) =>
        CreateToolCallRequest(new CallToolRequestParams()
        {
            Name = toolName,
            Arguments = arguments.ToDictionary(kvp => kvp.Key, kvp => JsonDocument.Parse(JsonSerializer.Serialize(kvp.Value)).RootElement)
        }, Substitute.For<McpServer>());

    /// <summary>
    /// Creates a RequestContext for a tools/call request, which can be used in tests to simulate a client request to the MCP server.
    /// </summary>
    /// <param name="callToolRequestParams">The full tools/call request parameters.</param>
    /// <param name="server">The McpServer associated with the tools/call request.</param>
    /// <returns>The mocked tools/call request.</returns>
    public static RequestContext<CallToolRequestParams> CreateToolCallRequest(CallToolRequestParams callToolRequestParams, McpServer server) =>
        new(server, new JsonRpcRequest() { Method = RequestMethods.ToolsCall }, callToolRequestParams);
}
