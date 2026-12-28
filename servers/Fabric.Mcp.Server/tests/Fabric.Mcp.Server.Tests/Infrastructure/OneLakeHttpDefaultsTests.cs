// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Http;
using Microsoft.Security.AntiSSRF;
using Xunit;

namespace Fabric.Mcp.Server.Tests.Infrastructure;

public sealed class OneLakeHttpDefaultsTests()
{
    [Fact]
    public static async Task OneLakeClient_UsesFabricHostHttpDefaults()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var proxy = new TcpListener(IPAddress.Loopback, 0);
        proxy.Start();

        var services = new ServiceCollection();
        Type program = Assembly.Load("fabmcp").GetType("Program", throwOnError: true)!;
        program.GetMethod("ConfigureServices", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [services]);
        services.PostConfigure<HttpClientOptions>(options =>
        {
            options.AllProxy = $"http://{proxy.LocalEndpoint}";
            options.NoProxy = "127.0.0.1";
            options.RecordingProxy = null;
        });

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IEndpointValidator>());
        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(OneLakeService));

        await Assert.ThrowsAsync<AntiSSRFException>(() => client.GetAsync("http://127.0.0.1/", timeout.Token));

        Task reply = ReplyWithRedirectAsync(proxy, timeout.Token);
        using HttpResponseMessage response = await client.GetAsync("http://example.test/", timeout.Token);
        await reply;
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
    }

    private static async Task ReplyWithRedirectAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        using TcpClient connection = await listener.AcceptTcpClientAsync(cancellationToken);
        using NetworkStream stream = connection.GetStream();
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(cancellationToken) is { Length: > 0 })
        {
        }

        await stream.WriteAsync(
            "HTTP/1.1 302 Found\r\nLocation: http://example.test/next\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(),
            cancellationToken);
    }
}
