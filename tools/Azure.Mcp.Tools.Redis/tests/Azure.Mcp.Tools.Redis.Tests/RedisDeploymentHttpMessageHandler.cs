// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Xunit;

namespace Azure.Mcp.Tools.Redis.Tests;

internal sealed class RedisDeploymentHttpMessageHandler : HttpMessageHandler
{
    public int RequestCount { get; private set; }
    public string? DeploymentBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;
        Assert.NotNull(request.RequestUri);
        if (request.Method == HttpMethod.Get)
        {
            Assert.EndsWith("/resourcegroups/rg1", request.RequestUri.AbsolutePath, StringComparison.OrdinalIgnoreCase);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"id":"/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg1","name":"rg1","location":"eastus","properties":{"provisioningState":"Succeeded"}}
                    """)
            };
        }

        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Contains("/providers/Microsoft.Resources/deployments/redis-cache1-", request.RequestUri.AbsolutePath);
        Assert.NotNull(request.Content);
        DeploymentBody = await request.Content.ReadAsStringAsync(cancellationToken);
        return new(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"properties":{"provisioningState":"Succeeded"}}""")
        };
    }
}
