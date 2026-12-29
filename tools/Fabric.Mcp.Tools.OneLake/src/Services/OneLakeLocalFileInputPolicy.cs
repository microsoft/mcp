// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Options;

namespace Fabric.Mcp.Tools.OneLake.Services;

public sealed class OneLakeLocalFileInputPolicy(IOptions<ServerRuntimeConfiguration> configuration)
{
    private readonly IOptions<ServerRuntimeConfiguration> _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public void Validate(string? localFilePath, string? content = null)
    {
        if (localFilePath is not null && _configuration.Value.Transport != TransportTypes.StdIo)
        {
            throw new ArgumentException("The --local-file-path option is only supported with the stdio transport. Use --content instead.");
        }

        if (localFilePath is not null && content is not null)
        {
            throw new ArgumentException("Provide only one content source. Specify either --content or --local-file-path, not both.");
        }
    }
}
