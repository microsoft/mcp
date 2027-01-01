// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Fabric.Mcp.Tools.OneLake.Services;
using Fabric.Mcp.Tools.OneLake.Tests.TestSupport;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Services;

public sealed class OneLakeServiceRequestEncodingTests()
{
    [Theory]
    [InlineData(false, "dataAccessRoles")]
    [InlineData(true, "shortcuts")]
    public static async Task ItemRequests_EncodeIdentifiersAsPathSegments(bool shortcuts, string route)
    {
        var handler = new CapturingHttpMessageHandler(request =>
        {
            Assert.Equal($"/v1/workspaces/workspace/items/Item%2F..%2F%3F%23%27.Lakehouse/{route}", request.RequestUri!.AbsolutePath);
            Assert.Empty(request.RequestUri.Query);
            Assert.Empty(request.RequestUri.Fragment);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        });
        using var client = new HttpClient(handler);
        var service = new OneLakeService(client, new FakeTokenCredential());
        const string item = "Item/../?#'.Lakehouse";

        if (shortcuts)
        {
            await service.ListShortcutsAsync("workspace", item, cancellationToken: TestContext.Current.CancellationToken);
        }
        else
        {
            await service.ListDataAccessRolesAsync("workspace", item, cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public static async Task ItemRequests_RejectStandaloneDotSegments()
    {
        using var client = new HttpClient(new CapturingHttpMessageHandler(_ => throw new InvalidOperationException("Unexpected HTTP request.")));
        var service = new OneLakeService(client, new FakeTokenCredential());

        await Assert.ThrowsAsync<ArgumentException>("itemId",
            () => service.ListShortcutsAsync("workspace", "..", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public static async Task CreateOrUpdateDataAccessRoleAsync_EncodesGraphMailLiteral()
    {
        bool lookedUpGroup = false;
        var handler = new CapturingHttpMessageHandler(request =>
        {
            Uri uri = request.RequestUri!;
            if (uri.AbsolutePath.StartsWith("/v1.0/users/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (uri.AbsolutePath == "/v1.0/groups")
            {
                lookedUpGroup = true;
                string filter = Uri.UnescapeDataString(uri.Query.Split('&')[0]);
                Assert.Equal("?$filter=mail eq 'o''neil/..?#@example.test'", filter);
                Assert.Empty(uri.Fragment);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"value":[{"id":"00000000-0000-0000-0000-000000000001"}]}""")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        });
        using var client = new HttpClient(handler);
        var service = new OneLakeService(client, new FakeTokenCredential());

        await service.CreateOrUpdateDataAccessRoleAsync("workspace", "item",
            """{"name":"role","members":{"microsoftEntraMembers":[{"tenantId":"tenant","objectId":"o'neil/..?#@example.test"}]}}""",
            TestContext.Current.CancellationToken);
        Assert.True(lookedUpGroup);
    }
}
