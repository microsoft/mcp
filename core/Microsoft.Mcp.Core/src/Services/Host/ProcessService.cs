// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;

namespace Microsoft.Mcp.Core.Services.Host;

/// <inheritdoc />
[SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs", Justification = "Guarded IProcessService implementation; process creation checks access before invoking platform APIs.")]
public sealed class ProcessService(IOptions<ServerRuntimeConfiguration> configuration) : IProcessService
{
    public void ThrowIfAccessNotAllowed()
    {
        if (configuration.Value.IsHttpMode)
        {
            throw new HostAccessDeniedException(
                "Tool access to start host processes is not allowed by the server's host-access policy (HTTP transport). " +
                "Use a tool that does not start host processes, or run the tool locally using stdio.");
        }
    }

    public bool Start(Process process)
    {
        ThrowIfAccessNotAllowed();
        return process.Start();
    }
}
