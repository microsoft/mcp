// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.AzureTerraform.Services;
using Xunit;

namespace Azure.Mcp.Tools.AzureTerraform.Tests;

public class AzureTerraformJsonContextTests
{
    [Fact]
    public void GitHubReleases_DeserializeExternalPropertyNames()
    {
        const string json = """
            [{"tag_name":"v1.0.0","created_at":"2026-01-01T00:00:00Z","tarball_url":"https://api.github.com/repos/Azure/example/tarball/v1.0.0"}]
            """;

        var releases = JsonSerializer.Deserialize(json, AvmJsonContext.Default.ListGitHubRelease);

        var release = Assert.Single(Assert.IsType<List<Models.GitHubRelease>>(releases));
        Assert.Equal("v1.0.0", release.TagName);
        Assert.Equal("2026-01-01T00:00:00Z", release.CreatedAt);
        Assert.Equal("https://api.github.com/repos/Azure/example/tarball/v1.0.0", release.TarballUrl);
    }

    [Fact]
    public void Remarks_DeserializeExternalPropertyNames()
    {
        const string json = """
            {"TerraformSamples":[{"ResourceType":"Microsoft.Storage/storageAccounts","Path":"storage/main.tf","Description":"Storage account example"}]}
            """;

        var remarks = JsonSerializer.Deserialize(json, AzApiExamplesJsonContext.Default.RemarksJson);

        Assert.NotNull(remarks);
        var sample = Assert.Single(remarks.TerraformSamples);
        Assert.Equal("Microsoft.Storage/storageAccounts", sample.ResourceType);
        Assert.Equal("storage/main.tf", sample.Path);
        Assert.Equal("Storage account example", sample.Description);
    }
}
