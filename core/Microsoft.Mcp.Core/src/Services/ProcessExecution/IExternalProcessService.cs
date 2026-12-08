// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Mcp.Core.Services.Host;

namespace Microsoft.Mcp.Core.Services.ProcessExecution;

public record ProcessResult(
    int ExitCode,
    string Output,
    string Error,
    string Command);

/// <summary>
/// Executes commands with output capture, timeouts, and cancellation.
/// </summary>
/// <remarks>
/// Uses <see cref="IProcessService"/> to enforce host-access policy when creating processes.
/// Prefer this service over starting a process directly when command execution and output capture are needed.
/// </remarks>
public interface IExternalProcessService
{
    /// <summary>
    /// Executes an external process and captures its standard output and error streams.
    /// </summary>
    /// <param name="executablePath">Full path to the executable to run.</param>
    /// <param name="arguments">Command-line arguments to pass to the executable.</param>
    /// <param name="environmentVariables">
    /// Optional environment variables to set for the process. If null or not provided, no additional
    /// environment variables will be set beyond those inherited from the parent process.
    /// </param>
    /// <param name="operationTimeoutSeconds">
    /// Total timeout in seconds for the entire operation, including process execution and output capture.
    /// Defaults to 300 seconds (5 minutes). Must be greater than zero.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancellation token to abort the operation. The process will be terminated if cancellation is requested.
    /// </param>
    /// <returns>
    /// A <see cref="ProcessResult"/> containing the exit code, standard output, standard error, and command string.
    /// </returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies process creation.</exception>
    /// <exception cref="ArgumentException"><paramref name="executablePath"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="operationTimeoutSeconds"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">The process could not be started.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">The operating system could not start the process.</exception>
    /// <exception cref="TimeoutException">The operation exceeded <paramref name="operationTimeoutSeconds"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    Task<ProcessResult> ExecuteAsync(
        string executablePath,
        string arguments,
        IDictionary<string, string>? environmentVariables = default,
        int operationTimeoutSeconds = 300,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries to parse the process output as JSON and return it as JsonElement
    /// </summary>
    /// <param name="result">Process execution result</param>
    /// <returns>Parsed JSON element or formatted error object if parsing fails</returns>
    JsonElement ParseJsonOutput(ProcessResult result);
}
