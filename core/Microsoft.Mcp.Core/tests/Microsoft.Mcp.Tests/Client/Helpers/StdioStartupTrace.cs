// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Microsoft.Mcp.Tests.Client.Helpers;

internal sealed class StdioStartupTrace(ITestOutputHelper output) : ILoggerProvider, ILogger
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly object _gate = new();
    private Process? _child;
    private int _stderrCount;
    private bool _disposed;

    public ILogger CreateLogger(string categoryName) => this;

    public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Debug and < LogLevel.None;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool TryWriteHostMarker(string line)
    {
        if (line is not ("[MCP startup host] enter" or "[MCP startup host] built"
            or "[MCP startup host] services-ready" or "[MCP startup host] started"))
        {
            return false;
        }

        lock (_gate)
        {
            if (!_disposed)
            {
                Write(line);
            }
        }

        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var fields = state as IReadOnlyList<KeyValuePair<string, object?>>;
            switch (eventId.Name)
            {
                case "LogCreateProcessForTransport":
                case "LogTransportProcessStartFailed":
                case "LogTransportConnectFailed":
                    Write($"{eventId.Name} exception={exception?.GetType().Name ?? "none"}");
                    break;
                case "LogTransportProcessStarted" when Field(fields, "ProcessId") is int pid:
                    Write($"child-started pid={pid}");
                    try
                    {
                        _child = Process.GetProcessById(pid);
                        _ = _child.SafeHandle;
                    }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        Write($"child-snapshot-unavailable exception={ex.GetType().Name}");
                        _child?.Dispose();
                        _child = null;
                    }
                    break;
                case "LogSendingRequest":
                case "LogRequestSentAwaitingResponse":
                case "LogRequestResponseReceived":
                    if (Field(fields, "Method") is "server/discover")
                    {
                        Write(eventId.Name);
                    }
                    break;
                case "LogReadStderr":
                    _stderrCount++;
                    break;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            using var child = _child;
            var summary = $"startup-finished stderr-events={_stderrCount}";
            try
            {
                if (child is not null)
                {
                    summary += child.HasExited
                        ? $" child-exit={child.ExitCode}"
                        : $" child-cpu-ms={child.TotalProcessorTime.TotalMilliseconds:F0} child-working-set-bytes={child.WorkingSet64}";
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                summary += $" child-snapshot-unavailable={ex.GetType().Name}";
            }
            Write(summary);
        }
    }

    private void Write(string message) =>
        output.WriteLine($"[MCP startup] utc={DateTimeOffset.UtcNow:O} elapsed-ms={_clock.Elapsed.TotalMilliseconds:F0} {message}");

    private static object? Field(IReadOnlyList<KeyValuePair<string, object?>>? fields, string name) =>
        fields?.FirstOrDefault(x => string.Equals(x.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
}
