// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol.Client;
using Xunit;

namespace Microsoft.Mcp.Tests.Client;

public sealed class LiveServerFixture() : IAsyncLifetime
{
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private Process? _httpServerProcess;
    private McpClient? _mcpClient;
    private string? _serverUrl;
    private bool _started;
    private string? _protectionKeyDirectory;

    public Dictionary<string, string?> EnvironmentVariables { get; set; } = new();
    public bool UseIsolatedProtectionKeys { get; set; }
    public List<string> Arguments { get; set; } = [];
    public ITestOutputHelper? Output { get; set; }
    public LiveTestSettings? Settings { get; set; }
    public McpClientOptions? ClientOptions { get; set; }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async Task EnsureStartedAsync()
    {
        if (_started)
        {
            return;
        }
        await _startLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_started)
            {
                return;
            }

            if (UseIsolatedProtectionKeys && !string.IsNullOrEmpty(Settings?.TestPackage))
            {
                throw new InvalidOperationException("Isolated protection-key testing requires the local server build.");
            }

            if (UseIsolatedProtectionKeys)
            {
                _protectionKeyDirectory ??= Path.Combine(Path.GetTempPath(), $"mcp-live-keys-{Guid.NewGuid():N}");
                Directory.CreateDirectory(_protectionKeyDirectory);
                EnvironmentVariables["AZURE_MCP_DATA_PROTECTION_KEY_DIRECTORY"] = _protectionKeyDirectory;
            }

            bool useNpx = !string.IsNullOrEmpty(Settings?.TestPackage) &&
                !string.Equals(Environment.GetEnvironmentVariable("MCP_TEST_TRANSPORT"), "http", StringComparison.OrdinalIgnoreCase);
            string executablePath = useNpx ? "npx" : McpTestUtilities.GetAzMcpExecutablePath();

            var (client, serverUrl) = await McpTestUtilities.CreateMcpClientAsync(
                executablePath,
                Arguments,
                EnvironmentVariables,
                process => _httpServerProcess = process,
                Output,
                Settings?.TestPackage,
                Settings?.SettingsDirectory,
                clientOptions: ClientOptions);

            _mcpClient = client;
            _serverUrl = serverUrl;
            _started = true;
        }
        finally
        {
            _startLock.Release();
        }
    }

    public McpClient GetMcpClient()
    {
        if (_mcpClient == null)
        {
            throw new InvalidOperationException("MCP Client has not been initialized.");
        }
        return _mcpClient;
    }

    public async ValueTask DisposeAsync()
    {
        if (_mcpClient != null)
        {
            try
            {
                await _mcpClient.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // swallow; continue disposing process
            }
            finally
            {
                _mcpClient = null;
            }
        }

        if (_httpServerProcess != null)
        {
            try
            {
                if (!_httpServerProcess.HasExited)
                {
                    _httpServerProcess.Kill();
                    _httpServerProcess.WaitForExit(2000);
                }
            }
            catch
            {
                // swallow; ensure handle is released
            }

            _httpServerProcess.Dispose();
            _httpServerProcess = null;
        }

        if (_protectionKeyDirectory is not null)
        {
            Directory.Delete(_protectionKeyDirectory, recursive: true);
            _protectionKeyDirectory = null;
        }
    }
}
