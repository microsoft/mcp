// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Services.Host;

/// <summary>
/// Tool-time access to host environment information. Host reads are denied in HTTP mode.
/// Process startup configuration and authentication infrastructure do not use this service.
/// </summary>
public interface IEnvironmentVariables
{
    /// <summary>
    /// Gets whether tool-time access to host environment variables is permitted.
    /// Checking this property does not read environment variables.
    /// </summary>
    bool IsAccessAllowed { get; }

    /// <summary>
    /// Gets the value of an environment variable.
    /// </summary>
    /// <param name="name">The name of the environment variable.</param>
    /// <returns>The variable value, or <see langword="null"/> if it is not defined.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies environment access.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.Security.SecurityException">The caller lacks permission to read the variable.</exception>
    string? GetEnvironmentVariable(string name);

    /// <summary>
    /// Gets the path of a special system folder.
    /// </summary>
    /// <param name="folder">The special folder whose path is requested.</param>
    /// <returns>The path of the folder, or an empty string if no path is available.</returns>
    /// <remarks>
    /// Special folder paths describe the host's environment and user profile. This wraps
    /// <see cref="Environment.GetFolderPath(Environment.SpecialFolder)"/>; it does not read folder contents.
    /// Filesystem operations on the returned path belong to <see cref="IFileSystem"/>.
    /// </remarks>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies environment access.</exception>
    /// <exception cref="ArgumentException"><paramref name="folder"/> is not a valid special folder.</exception>
    string GetSpecialEnvironmentPath(Environment.SpecialFolder folder);
}
