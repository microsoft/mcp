// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Tests.Client;
using Microsoft.Mcp.Tests.Client.Helpers;

namespace Azure.Mcp.Server.Tests.CoreIntegration;

internal sealed class LegacyCoreRecordingPathResolver() : IRecordingPathResolver
{
    private readonly RecordingPathResolver _inner = new();

    public string RepositoryRoot => _inner.RepositoryRoot;

    // The existing assets tag stores these recordings under their original Core project path.
    public string GetSessionDirectory(Type testType, string? variantSuffix = null) =>
        "core/Azure.Mcp.Core/tests/Azure.Mcp.Core.Tests/SessionRecords";

    public string GetAssetsJson(Type testType) => Path.Combine(
        RepositoryRoot, "core", "Azure.Mcp.Core", "tests", "Azure.Mcp.Core.Tests", "assets.json");

    public static TestProxyFixture Configure(TestProxyFixture fixture)
    {
        fixture.ConfigurePathResolver(new LegacyCoreRecordingPathResolver());
        return fixture;
    }
}
