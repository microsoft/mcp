// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;

namespace Microsoft.Mcp.Core.Services.Host;

/// <summary>
/// Tool-time access to host process creation. Starting processes is denied in HTTP mode.
/// Process-startup infrastructure does not use this service.
/// </summary>
/// <remarks>
/// This low-level service guards process creation while leaving process configuration, I/O,
/// and lifetime management to the caller. Use
/// <see cref="Microsoft.Mcp.Core.Services.ProcessExecution.IExternalProcessService"/> when executing
/// a command with output capture, timeouts, and cancellation.
/// </remarks>
public interface IProcessService
{
    /// <summary>
    /// Throws if the server's host-access policy denies process creation.
    /// </summary>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies process creation.</exception>
    void ThrowIfAccessNotAllowed();

    /// <summary>
    /// Starts a configured process when host process creation is permitted.
    /// The caller retains ownership of the process and is responsible for disposing it.
    /// </summary>
    /// <param name="process">The process to start, including its start information and event handlers.</param>
    /// <returns><see langword="true"/> if a process resource was started; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies process creation.</exception>
    /// <exception cref="InvalidOperationException">The process has no executable configured or cannot be started in its current state.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">The operating system could not start the process.</exception>
    bool Start(Process process);
}
