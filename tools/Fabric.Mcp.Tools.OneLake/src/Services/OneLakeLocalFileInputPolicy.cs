// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;

namespace Fabric.Mcp.Tools.OneLake.Services;

public sealed class OneLakeLocalFileInputPolicy(IOptions<ServerRuntimeConfiguration> configuration)
{
    private readonly IOptions<ServerRuntimeConfiguration> _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public void Validate(string? localFilePath, string? content = null)
    {
        if (localFilePath is not null && !_configuration.Value.IsStdioTransportConfigured)
        {
            throw new ArgumentException("The --local-file-path option is only supported with the stdio transport. Use --content instead.");
        }

        // Empty or whitespace values are placeholders, not a second content source.
        if (!string.IsNullOrWhiteSpace(localFilePath) && !string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Provide only one content source. Specify either --content or --local-file-path, not both.");
        }
    }
}
