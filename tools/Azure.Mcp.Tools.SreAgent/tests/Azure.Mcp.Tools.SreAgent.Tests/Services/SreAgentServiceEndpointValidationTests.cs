// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Security;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.SreAgent.Services;
using Azure.ResourceManager;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.SreAgent.Tests.Services;

/// <summary>
/// Verifies that <see cref="SreAgentService.ValidateDataPlaneEndpoint"/> only accepts SRE Agent
/// data-plane endpoints on the trusted <c>*.azuresre.ai</c> domain, preventing SSRF.
/// </summary>
public class SreAgentServiceEndpointValidationTests
{
    [Theory]
    [InlineData("https://agent1.azuresre.ai")]
    [InlineData("https://my-agent--abc.def.eastus2.azuresre.ai")]
    public void ValidateDataPlaneEndpoint_ValidHost_DoesNotThrow(string endpoint)
    {
        var exception = Record.Exception(() =>
            SreAgentService.ValidateDataPlaneEndpoint(AzureServiceTestHelpers.CreateAzureService(armEnvironment: ArmEnvironment.AzurePublicCloud), new Uri(endpoint)));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("https://agent1.azuresre.ai.evil.example")]
    [InlineData("http://agent1.azuresre.ai")]
    [InlineData("https://127.0.0.1")]
    public void ValidateDataPlaneEndpoint_InvalidHost_ThrowsSecurityException(string endpoint)
    {
        Assert.Throws<SecurityException>(() =>
            SreAgentService.ValidateDataPlaneEndpoint(AzureServiceTestHelpers.CreateAzureService(armEnvironment: ArmEnvironment.AzurePublicCloud), new Uri(endpoint)));
    }

    [Theory]
    [InlineData("china")]
    [InlineData("government")]
    public void ValidateDataPlaneEndpoint_SovereignCloud_ThrowsSecurityException(string cloud)
    {
        // SRE Agent is only offered in the public cloud, so the allow-list is empty for sovereign
        // clouds and validation must fail closed there.
        var armEnvironment = cloud == "china" ? ArmEnvironment.AzureChina : ArmEnvironment.AzureGovernment;

        Assert.Throws<SecurityException>(() =>
            SreAgentService.ValidateDataPlaneEndpoint(AzureServiceTestHelpers.CreateAzureService(armEnvironment: armEnvironment), new Uri("https://agent1.azuresre.ai")));
    }

    [Theory]
    [InlineData("/api/v1/threads", "https://agent1.azuresre.ai/api/v1/threads")]
    [InlineData("/api/v1/AgentMemory/documents?query=a%20b&k=5", "https://agent1.azuresre.ai/api/v1/AgentMemory/documents?query=a%20b&k=5")]
    public void BuildDataPlaneRequestUri_TrustedEndpoint_ReturnsResolvedUri(string path, string expected)
    {
        var service = CreateService(AzureServiceTestHelpers.CreateAzureService());

        var requestUri = service.BuildDataPlaneRequestUri("https://agent1.azuresre.ai", path);

        Assert.Equal(expected, requestUri.AbsoluteUri);
    }

    [Fact]
    public void BuildDataPlaneRequestUri_PathChangesAuthority_ThrowsSecurityException()
    {
        var service = CreateService(AzureServiceTestHelpers.CreateAzureService());

        Assert.Throws<SecurityException>(() =>
            service.BuildDataPlaneRequestUri("https://agent1.azuresre.ai", "//evil.example/api/v1/threads"));
    }

    [Theory]
    [InlineData("https://evil.example", typeof(SecurityException))]
    [InlineData("https://agent1.azuresre.ai.evil.example", typeof(SecurityException))]
    [InlineData("http://agent1.azuresre.ai", typeof(ArgumentException))]
    [InlineData("agent1.azuresre.ai", typeof(ArgumentException))]
    public async Task UploadMemoryAsync_UntrustedEndpoint_ThrowsBeforeAcquiringToken(string endpoint, Type expectedException)
    {
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        var service = CreateService(azureService);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
            service.UploadMemoryAsync(endpoint, "notes.md", "content", cancellationToken: TestContext.Current.CancellationToken));

        Assert.IsType(expectedException, exception);
        await azureService.DidNotReceive().GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
        azureService.DidNotReceiveWithAnyArgs().GetClient();
    }

    [Fact]
    public async Task CallDataPlaneAsync_UntrustedEndpoint_ThrowsBeforeAcquiringToken()
    {
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        var service = CreateService(azureService);

        await Assert.ThrowsAsync<SecurityException>(() =>
            service.CallDataPlaneAsync("https://evil.example", "/api/v1/threads", HttpMethod.Get, cancellationToken: TestContext.Current.CancellationToken));

        await azureService.DidNotReceive().GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
        azureService.DidNotReceiveWithAnyArgs().GetClient();
    }

    private static SreAgentService CreateService(IAzureService azureService) =>
        new(azureService, NullLogger<SreAgentService>.Instance, Substitute.For<IEnvironmentVariables>());
}
