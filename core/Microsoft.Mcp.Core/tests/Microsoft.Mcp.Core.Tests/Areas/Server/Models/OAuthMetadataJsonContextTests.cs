// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Areas.Server.Models;

public sealed class OAuthMetadataJsonContextTests()
{
    [Fact]
    public void Serialize_PreservesOAuthMetadataNames()
    {
        var metadata = new OAuthProtectedResourceMetadata
        {
            Resource = "https://example.com",
            AuthorizationServers = ["https://example.com/auth"],
            ScopesSupported = ["tools.read"],
            BearerMethodsSupported = ["header"],
            ResourceDocumentation = "https://example.com/docs"
        };

        var json = JsonSerializer.SerializeToElement(metadata, OAuthMetadataJsonContext.Default.OAuthProtectedResourceMetadata);

        Assert.Equal(metadata.Resource, json.GetProperty("resource").GetString());
        Assert.Equal(metadata.AuthorizationServers[0], json.GetProperty("authorization_servers")[0].GetString());
        Assert.Equal(metadata.ScopesSupported[0], json.GetProperty("scopes_supported")[0].GetString());
        Assert.Equal(metadata.BearerMethodsSupported[0], json.GetProperty("bearer_methods_supported")[0].GetString());
        Assert.Equal(metadata.ResourceDocumentation, json.GetProperty("resource_documentation").GetString());
        Assert.False(json.TryGetProperty("authorizationServers", out _));
    }
}
