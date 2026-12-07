// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Models;
using NSubstitute;

namespace Azure.Mcp.Core.Tests;

public static class RegistryDiscoveryStrategyHelper
{
    public static RegistryDiscoveryStrategy CreateStrategy(ServerRuntimeConfiguration? configuration = null)
    {
        var serverConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());
        var logger = Substitute.For<ILogger<RegistryDiscoveryStrategy>>();
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        return new(serverConfiguration, logger, httpClientFactory, CreateRegistry());
    }

    public static RegistryRoot CreateRegistry() => new()
    {
        Servers = new()
        {
            ["documentation"] = new()
            {
                Name = "documentation",
                Url = "https://example.com/mcp",
                Description = "Microsoft documentation test server",
                Title = "Test documentation"
            }
        }
    };
}
