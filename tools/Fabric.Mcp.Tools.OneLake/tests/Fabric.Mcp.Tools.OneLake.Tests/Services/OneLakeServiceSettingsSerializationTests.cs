// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json;
using Fabric.Mcp.Tools.OneLake.Models;
using Fabric.Mcp.Tools.OneLake.Services;
using Fabric.Mcp.Tools.OneLake.Tests.TestSupport;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Services;

public sealed class OneLakeServiceSettingsSerializationTests
{
    [Fact]
    public async Task ModifyImmutabilityPolicyAsync_PreservesWireNullsAndZero()
    {
        string? body = null;
        var handler = new CapturingHttpMessageHandler(request =>
        {
            body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
        });
        using var client = new HttpClient(handler);
        var service = new OneLakeService(client, new FakeTokenCredential());

        await service.ModifyImmutabilityPolicyAsync(
            "workspace", new ImmutabilityPolicy { RetentionDays = 0 }, TestContext.Current.CancellationToken);

        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("scope").ValueKind);
        Assert.Equal(0, document.RootElement.GetProperty("retentionDays").GetInt32());
    }

    [Fact]
    public void WireDiagnostics_PreservesPropertyLevelNullOmission()
    {
        var output = JsonSerializer.SerializeToElement(
            new OneLakeDiagnosticSettings { Status = "Disabled" },
            OneLakeWireJsonContext.Default.OneLakeDiagnosticSettings);

        Assert.Equal("Disabled", output.GetProperty("status").GetString());
        Assert.False(output.TryGetProperty("destination", out _));
    }
}
