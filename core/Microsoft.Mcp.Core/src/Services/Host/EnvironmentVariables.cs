// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;

namespace Microsoft.Mcp.Core.Services.Host;

/// <inheritdoc />
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "Guarded IEnvironmentVariables implementation; each host operation checks access before invoking platform APIs.")]
public sealed class EnvironmentVariables(IOptions<ServerRuntimeConfiguration> configuration) : IEnvironmentVariables
{
    public bool IsAccessAllowed => !configuration.Value.IsHttpMode;

    public string? GetEnvironmentVariable(string name)
    {
        ThrowIfAccessNotAllowed();
        return Environment.GetEnvironmentVariable(name);
    }

    public string GetSpecialEnvironmentPath(Environment.SpecialFolder folder)
    {
        ThrowIfAccessNotAllowed();
        return Environment.GetFolderPath(folder);
    }

    private void ThrowIfAccessNotAllowed()
    {
        if (!IsAccessAllowed)
        {
            throw new HostAccessDeniedException(
                "Tool access to host environment information is not allowed by the server's host-access policy (HTTP transport). " +
                "Provide the required value explicitly, or run the tool locally using stdio.");
        }
    }
}
