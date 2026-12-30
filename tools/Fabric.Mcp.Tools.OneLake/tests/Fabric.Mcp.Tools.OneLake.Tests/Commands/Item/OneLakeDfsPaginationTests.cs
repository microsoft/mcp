// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Fabric.Mcp.Tools.OneLake.Commands.Item;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Services;
using Fabric.Mcp.Tools.OneLake.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Commands.Item;

public sealed class OneLakeDfsPaginationTests
{
    [Fact]
    public async Task ExecuteAsync_FollowsAnEmptyPageWithTheExactDfsHeaderToken()
    {
        const string marker = "opaque+/=%token";
        const string empty = """{"paths":[]}""";
        const string final = """{"paths":[{"name":"item.Lakehouse"}]}""";
        int requests = 0;
        using var handler = new CapturingHttpMessageHandler(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("onelake.dfs.fabric.microsoft.com", request.RequestUri?.Host);
            Assert.Equal("/workspace%20name", request.RequestUri?.AbsolutePath);
            Assert.Equal("fake-token", request.Headers.Authorization?.Parameter);

            var first = requests++ == 0;
            string query = first
                ? "?resource=filesystem&recursive=true"
                : "?resource=filesystem&recursive=true&continuation=opaque%2B%2F%3D%25token";
            Assert.Equal(query, request.RequestUri?.Query);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(first ? empty : final) };
            if (first)
            {
                response.Headers.Add("x-ms-continuation", marker);
            }

            return response;
        });
        using var httpClient = new HttpClient(handler);
        var command = new OneLakeItemDataListCommand(NullLogger<OneLakeItemDataListCommand>.Instance,
            new OneLakeService(httpClient, new FakeTokenCredential()));
        string[] args = ["--workspace", "workspace name", "--recursive", "true"];

        var firstPage = await ExecuteAsync(command, args);
        Assert.Equal(HttpStatusCode.OK, firstPage.Status);
        using var firstJson = JsonDocument.Parse(JsonSerializer.Serialize(firstPage.Results));
        Assert.Equal(empty, firstJson.RootElement.GetProperty("jsonResponse").GetString());
        var cursor = firstJson.RootElement.GetProperty("nextCursor").GetString();
        Assert.NotNull(cursor);
        Assert.Equal(1, requests);

        var lastPage = await ExecuteAsync(command, [.. args, "--cursor", cursor]);
        Assert.Equal(HttpStatusCode.OK, lastPage.Status);
        using var lastJson = JsonDocument.Parse(JsonSerializer.Serialize(lastPage.Results));
        Assert.Equal(final, lastJson.RootElement.GetProperty("jsonResponse").GetString());
        Assert.False(lastJson.RootElement.TryGetProperty("nextCursor", out _));
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task ExecuteAsync_PreservesLegacyInputAndRejectsChangedCursorArguments()
    {
        const string marker = "raw+/=";
        var service = Substitute.For<IOneLakeService>();
        service.ListOneLakeItemPathsPageAsync("workspace", false, marker, Arg.Any<CancellationToken>())
            .Returns(new OneLakeItemPathsPage("{}", marker));
        var command = new OneLakeItemDataListCommand(NullLogger<OneLakeItemDataListCommand>.Instance, service);
        string[] args = ["--workspace", "workspace"];

        var firstPage = await ExecuteAsync(command, [.. args, "--continuation-token", marker]);
        Assert.Equal(HttpStatusCode.OK, firstPage.Status);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(firstPage.Results));
        var cursor = json.RootElement.GetProperty("nextCursor").GetString();
        Assert.NotNull(cursor);
        await service.Received(1).ListOneLakeItemPathsPageAsync("workspace", false, marker, Arg.Any<CancellationToken>());
        service.ClearReceivedCalls();

        foreach (var invalidArgs in new string[][]
        {
            ["--workspace", "other", "--cursor", cursor],
            [.. args, "--recursive", "true", "--cursor", cursor],
            [.. args, "--cursor", cursor, "--continuation-token", marker],
            [.. args, "--cursor", "invalid"],
        })
        {
            var response = await ExecuteAsync(command, invalidArgs);
            Assert.Equal(HttpStatusCode.BadRequest, response.Status);
            Assert.Contains("--cursor", response.Message);
        }

        Assert.Empty(service.ReceivedCalls());
    }

    private static Task<CommandResponse> ExecuteAsync(IBaseCommand command, string[] args) =>
        command.ExecuteAsync(new CommandContext(), command.GetCommand().Parse(args), TestContext.Current.CancellationToken);
}
