// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Tests.Client.Helpers;
using Xunit;

namespace Azure.Mcp.Server.Tests.CoreIntegration.Helpers;

public class ServerOutputTests()
{
    [Fact]
    public void GetAzMcpExecutablePath_UsesEvaluatedServerOutput()
    {
        string path = McpTestUtilities.GetAzMcpExecutablePath();
        string location = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AzureMcpServer.path")).Trim();
        string expectedDirectory = Path.GetFullPath(location, AppContext.BaseDirectory);
        string executableName = OperatingSystem.IsWindows() ? "azmcp.exe" : "azmcp";

        Assert.True(File.Exists(path));
        Assert.Equal(Path.Combine(expectedDirectory, executableName), path);
    }
}
