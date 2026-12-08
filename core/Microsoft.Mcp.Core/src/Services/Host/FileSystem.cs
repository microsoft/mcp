// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Win32.SafeHandles;

namespace Microsoft.Mcp.Core.Services.Host;

/// <inheritdoc />
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "Guarded IFileSystem implementation; each host operation checks access before invoking platform APIs.")]
public sealed class FileSystem(IOptions<ServerRuntimeConfiguration> configuration) : IFileSystem
{
    public bool IsAccessAllowed => !configuration.Value.IsHttpMode;

    public void ThrowIfAccessNotAllowed()
    {
        if (!IsAccessAllowed)
        {
            throw new HostAccessDeniedException(
                "Tool access to the host filesystem is not allowed by the server's host-access policy (HTTP transport). " +
                "Use a tool that does not require host filesystem access, or run the tool locally using stdio.");
        }
    }

    public bool FileExists(string? path)
    {
        ThrowIfAccessNotAllowed();
        return File.Exists(path);
    }

    public bool DirectoryExists(string? path)
    {
        ThrowIfAccessNotAllowed();
        return Directory.Exists(path);
    }

    public string ReadAllText(string path)
    {
        ThrowIfAccessNotAllowed();
        return File.ReadAllText(path);
    }

    public Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
    {
        ThrowIfAccessNotAllowed();
        return File.ReadAllBytesAsync(path, cancellationToken);
    }

    public Task WriteAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        ThrowIfAccessNotAllowed();
        return File.WriteAllBytesAsync(path, bytes, cancellationToken);
    }

    public FileStream OpenRead(string path)
    {
        ThrowIfAccessNotAllowed();
        return File.OpenRead(path);
    }

    public FileStream Open(string path, FileMode mode, FileAccess access, FileShare share,
        int bufferSize = 4096, bool useAsync = false)
    {
        ThrowIfAccessNotAllowed();
        return new FileStream(path, mode, access, share, bufferSize, useAsync);
    }

    public SafeFileHandle OpenHandle(string path, FileMode mode, FileAccess access, FileShare share, FileOptions options)
    {
        ThrowIfAccessNotAllowed();
        return File.OpenHandle(path, mode, access, share, options);
    }

    public FileInfo GetFileInfo(string path)
    {
        ThrowIfAccessNotAllowed();
        return new FileInfo(path);
    }

    public DriveInfo GetDriveInfo(string path)
    {
        ThrowIfAccessNotAllowed();
        return new DriveInfo(path);
    }

    public FileAttributes GetAttributes(string path)
    {
        ThrowIfAccessNotAllowed();
        return File.GetAttributes(path);
    }

    public DateTime GetLastWriteTimeUtc(string path)
    {
        ThrowIfAccessNotAllowed();
        return File.GetLastWriteTimeUtc(path);
    }

    public void DeleteFile(string path)
    {
        ThrowIfAccessNotAllowed();
        File.Delete(path);
    }

    public DirectoryInfo CreateDirectory(string path)
    {
        ThrowIfAccessNotAllowed();
        return Directory.CreateDirectory(path);
    }

    public void DeleteDirectory(string path, bool recursive)
    {
        ThrowIfAccessNotAllowed();
        Directory.Delete(path, recursive);
    }

    public void MoveDirectory(string source, string destination)
    {
        ThrowIfAccessNotAllowed();
        Directory.Move(source, destination);
    }

    public string[] GetFiles(string path, string searchPattern = "*", SearchOption searchOption = SearchOption.TopDirectoryOnly)
    {
        ThrowIfAccessNotAllowed();
        return Directory.GetFiles(path, searchPattern, searchOption);
    }

    public IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption)
    {
        ThrowIfAccessNotAllowed();
        return Directory.EnumerateFiles(path, searchPattern, searchOption);
    }

    public string GetCurrentDirectory()
    {
        ThrowIfAccessNotAllowed();
        return Directory.GetCurrentDirectory();
    }

    public string GetTempPath()
    {
        ThrowIfAccessNotAllowed();
        return Path.GetTempPath();
    }
}
