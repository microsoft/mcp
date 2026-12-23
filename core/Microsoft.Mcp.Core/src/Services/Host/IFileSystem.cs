// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Win32.SafeHandles;

namespace Microsoft.Mcp.Core.Services.Host;

/// <summary>
/// Tool-time access to the host filesystem. Host reads and writes are denied in HTTP mode.
/// Process startup and embedded assembly resources do not use this service.
/// </summary>
/// <remarks>
/// Every operation other than <see cref="IsAccessAllowed"/> checks host-access policy before
/// validating arguments or accessing the host. Allowed operations retain the corresponding
/// <see cref="File"/>, <see cref="Directory"/>, or stream API's argument, I/O, and permission exceptions.
/// A policy denial is distinct from an operating-system <see cref="UnauthorizedAccessException"/>.
/// </remarks>
public interface IFileSystem
{
    /// <summary>
    /// Gets whether tool-time access to the host filesystem is permitted.
    /// Checking this property does not access the filesystem.
    /// </summary>
    bool IsAccessAllowed { get; }

    /// <summary>
    /// Throws if the server's host-access policy denies filesystem access.
    /// </summary>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    void ThrowIfAccessNotAllowed();

    /// <summary>
    /// Determines whether a file exists at the specified path.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> if the file exists; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    bool FileExists(string? path);

    /// <summary>
    /// Determines whether a directory exists at the specified path.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> if the directory exists; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    bool DirectoryExists(string? path);

    /// <summary>
    /// Reads all text from the specified file.
    /// </summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The file contents.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred, including a missing file or directory.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the file.</exception>
    string ReadAllText(string path);

    /// <summary>
    /// Asynchronously reads all bytes from the specified file.
    /// </summary>
    /// <param name="path">The file to read.</param>
    /// <param name="cancellationToken">A token that can cancel the read.</param>
    /// <returns>The file contents.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred, including a missing file or directory.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the file.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Asynchronously writes bytes to the specified file, replacing its contents.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="bytes">The contents to write.</param>
    /// <param name="cancellationToken">A token that can cancel the write.</param>
    /// <returns>A task that represents the asynchronous write operation.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while writing the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the file.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    Task WriteAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken);

    /// <summary>
    /// Opens the specified file for reading.
    /// </summary>
    /// <param name="path">The file to open.</param>
    /// <returns>A read-only stream for the file.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while opening the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the file.</exception>
    FileStream OpenRead(string path);

    /// <summary>
    /// Opens a file stream with the specified access and sharing options.
    /// </summary>
    /// <param name="path">The file to open.</param>
    /// <param name="mode">How the operating system should open or create the file.</param>
    /// <param name="access">The access to the file.</param>
    /// <param name="share">The sharing permission for other operations on the file.</param>
    /// <param name="bufferSize">The buffer size, in bytes.</param>
    /// <param name="useAsync"><see langword="true"/> to enable asynchronous I/O.</param>
    /// <returns>A stream for the file.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while opening the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies the requested file access.</exception>
    FileStream Open(string path, FileMode mode, FileAccess access, FileShare share,
        int bufferSize = 4096, bool useAsync = false);

    /// <summary>
    /// Opens the specified file and returns its operating-system handle.
    /// </summary>
    /// <param name="path">The file to open.</param>
    /// <param name="mode">How the operating system should open or create the file.</param>
    /// <param name="access">The access to the file.</param>
    /// <param name="share">The sharing permission for other operations on the file.</param>
    /// <param name="options">File-opening options.</param>
    /// <returns>A safe handle for the opened file.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while opening the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies the requested file access.</exception>
    SafeFileHandle OpenHandle(string path, FileMode mode, FileAccess access, FileShare share, FileOptions options);

    /// <summary>
    /// Creates a <see cref="FileInfo"/> for the specified path.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <returns>Information about the file.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    FileInfo GetFileInfo(string path);

    /// <summary>
    /// Creates a <see cref="DriveInfo"/> for the specified path.
    /// </summary>
    /// <param name="path">A path on the drive.</param>
    /// <returns>Information about the drive containing the path.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    DriveInfo GetDriveInfo(string path);

    /// <summary>
    /// Gets the attributes of the specified file or directory.
    /// </summary>
    /// <param name="path">The file or directory path.</param>
    /// <returns>The attributes of the specified path.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while reading the attributes.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the path.</exception>
    FileAttributes GetAttributes(string path);

    /// <summary>
    /// Gets the last-write time, in UTC, of the specified file or directory.
    /// </summary>
    /// <param name="path">The file or directory path.</param>
    /// <returns>The last-write time in UTC.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while reading the timestamp.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to the path.</exception>
    DateTime GetLastWriteTimeUtc(string path);

    /// <summary>
    /// Deletes the specified file.
    /// </summary>
    /// <param name="path">The file to delete.</param>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while deleting the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies deletion of the file.</exception>
    void DeleteFile(string path);

    /// <summary>
    /// Creates the specified directory and any missing parent directories.
    /// </summary>
    /// <param name="path">The directory to create.</param>
    /// <returns>Information about the created directory.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while creating the directory.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies creation of the directory.</exception>
    DirectoryInfo CreateDirectory(string path);

    /// <summary>
    /// Deletes the specified directory.
    /// </summary>
    /// <param name="path">The directory to delete.</param>
    /// <param name="recursive"><see langword="true"/> to delete the directory and its contents.</param>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while deleting the directory.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies deletion of the directory.</exception>
    void DeleteDirectory(string path, bool recursive);

    /// <summary>
    /// Moves a directory and its contents to a new path.
    /// </summary>
    /// <param name="source">The directory to move.</param>
    /// <param name="destination">The destination path.</param>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while moving the directory.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies moving the directory.</exception>
    void MoveDirectory(string source, string destination);

    /// <summary>
    /// Gets the paths of files in a directory that match a search pattern.
    /// </summary>
    /// <param name="path">The directory to search.</param>
    /// <param name="searchPattern">The search pattern to match against file names.</param>
    /// <param name="searchOption">Whether to search only the directory or all subdirectories.</param>
    /// <returns>The paths of matching files.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while listing files.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to a directory.</exception>
    string[] GetFiles(string path, string searchPattern = "*", SearchOption searchOption = SearchOption.TopDirectoryOnly);

    /// <summary>
    /// Enumerates the paths of files in a directory that match a search pattern.
    /// </summary>
    /// <param name="path">The directory to search.</param>
    /// <param name="searchPattern">The search pattern to match against file names.</param>
    /// <param name="searchOption">Whether to search only the directory or all subdirectories.</param>
    /// <returns>An enumerable collection of matching file paths.</returns>
    /// <remarks>Filesystem errors may also be raised while enumerating the returned collection.</remarks>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while enumerating files.</exception>
    /// <exception cref="UnauthorizedAccessException">The operating system denies access to a directory.</exception>
    IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption);

    /// <summary>
    /// Gets the current working directory.
    /// </summary>
    /// <returns>The current working directory path.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    /// <exception cref="IOException">An I/O error occurred while reading the current directory.</exception>
    string GetCurrentDirectory();

    /// <summary>
    /// Gets the path of the system temporary directory.
    /// </summary>
    /// <returns>The system temporary directory path.</returns>
    /// <exception cref="HostAccessDeniedException">The server's host-access policy denies filesystem access.</exception>
    string GetTempPath();
}
