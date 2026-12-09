// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Advisor.Commands;
using Azure.Mcp.Tools.Advisor.Commands.Remediation;
using Azure.Mcp.Tools.Advisor.Services;
using Azure.ResourceManager;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Advisor.Tests.Services;

public class RemediationServiceTests
{
    private const string RecommendationTypeId = "18745007-438b-4c68-bfa3-b6576d85a831";
    private const string FakeToken = "fake-arm-token";

    [Fact]
    public void RemediationPackage_PreservesNestedWireNamesAndNullOmission()
    {
        var package = JsonSerializer.Deserialize(FullPackageJson, AdvisorJsonContext.Default.RemediationPackage);
        Assert.NotNull(package);

        using var expected = JsonDocument.Parse(FullPackageJson);
        using var actual = JsonDocument.Parse(JsonSerializer.Serialize(package, AdvisorJsonContext.Default.RemediationPackage));
        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement));

        var minimal = JsonSerializer.Deserialize(MinimalPackageJson, AdvisorJsonContext.Default.RemediationPackage);
        using var minimalExpected = JsonDocument.Parse(MinimalPackageJson);
        using var minimalActual = JsonDocument.Parse(JsonSerializer.Serialize(minimal, AdvisorJsonContext.Default.RemediationPackage));
        Assert.True(JsonElement.DeepEquals(minimalExpected.RootElement, minimalActual.RootElement));
    }

    [Fact]
    public async Task GetRemediationAsync_BuildsExpectedRequestUri()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, MinimalPackageJson));
        var service = CreateService(handler);

        await service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Equal(
            $"https://management.azure.com/providers/Microsoft.Advisor/remediations/{RecommendationTypeId}?api-version=2026-09-01-preview",
            handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public void BuildRemediationUrl_IncludesApiVersionAndEscapesId()
    {
        var url = RemediationService.BuildRemediationUrl("https://management.azure.com", "a b/c");

        Assert.Equal(
            "https://management.azure.com/providers/Microsoft.Advisor/remediations/a%20b%2Fc?api-version=2026-09-01-preview",
            url);
    }

    [Fact]
    public async Task GetRemediationAsync_AttachesBearerToken()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, MinimalPackageJson));
        var service = CreateService(handler);

        await service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken);

        Assert.NotNull(handler.LastRequest);
        Assert.True(handler.LastRequest!.Headers.TryGetValues("Authorization", out var authValues));
        Assert.Equal($"Bearer {FakeToken}", Assert.Single(authValues!));
    }

    [Fact]
    public async Task GetRemediationAsync_DeserializesSuccessResponse()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, FullPackageJson));
        var service = CreateService(handler);

        var package = await service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken);

        Assert.Equal(RecommendationTypeId, package.Name);
        Assert.Equal("Microsoft.Advisor/remediations", package.Type);
        Assert.NotNull(package.Properties);
        Assert.Equal("executable", package.Properties!.OutputType);
        Assert.NotNull(package.Properties.Destructive);
        Assert.False(package.Properties.Destructive!.Value);

        var artifact = Assert.Single(package.Properties.Artifacts!);
        Assert.Equal("cli", artifact.ArtifactType);

        var method = Assert.Single(package.Properties.Methods!);
        Assert.Equal("Azure CLI", method.Heading);
        Assert.Equal("medium", method.Confidence);
        var step = Assert.Single(method.Steps!);
        Assert.Equal("1", step.Number);
        Assert.Equal("https://learn.microsoft.com/azure/app-service/configure-common", step.SourceUrl);
        var check = Assert.Single(method.Checks!);
        Assert.Equal("Confirm the setting was applied.", check.Text);
        Assert.Equal("az webapp config show --name <app-name>", check.Command);
    }

    [Theory]
    [InlineData("6", 6d)]
    [InlineData("13", 13d)]
    [InlineData("6.0", 6d)]
    [InlineData("6.5", 6.5d)]
    public async Task GetRemediationAsync_DeserializesNonIntegerVersion(string versionLiteral, double expected)
    {
        // The Advisor API may return properties.version as an integer or a
        // decimal (e.g. 6.0). Inject the raw JSON literal so an integral value
        // retains its decimal notation and exercises the production deserializer.
        var json = MinimalPackageJson.Replace(
            "\"recommendationTypeId\": \"18745007-438b-4c68-bfa3-b6576d85a831\"",
            $"\"recommendationTypeId\": \"18745007-438b-4c68-bfa3-b6576d85a831\", \"version\": {versionLiteral}");
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, json));
        var service = CreateService(handler);

        var package = await service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken);

        Assert.NotNull(package.Properties);
        Assert.Equal(expected, package.Properties!.Version);
    }

    [Theory]
    [InlineData("6", "\"version\":6")]
    [InlineData("13", "\"version\":13")]
    [InlineData("6.0", "\"version\":6")]
    [InlineData("6.5", "\"version\":6.5")]
    public async Task GetRemediationAsync_SerializesVersionInToolOutput(string versionLiteral, string expectedInOutput)
    {
        // Verifies the JSON the tool actually returns (RemediationGetCommand line 58).
        // A whole-number double serializes without a trailing zero (6.0 -> 6), while a
        // real decimal is preserved (6.5 -> 6.5).
        var json = MinimalPackageJson.Replace(
            "\"recommendationTypeId\": \"18745007-438b-4c68-bfa3-b6576d85a831\"",
            $"\"recommendationTypeId\": \"18745007-438b-4c68-bfa3-b6576d85a831\", \"version\": {versionLiteral}");
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, json));
        var service = CreateService(handler);

        var package = await service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken);

        var output = JsonSerializer.Serialize(
            new RemediationGetCommand.RemediationGetResult(package),
            AdvisorJsonContext.Default.RemediationGetResult);

        Console.WriteLine($"[VERSION TEST] ARM sent version={versionLiteral} -> tool output={output}");
        Assert.Contains(expectedInOutput, output);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task GetRemediationAsync_ErrorStatus_ThrowsHttpRequestException(HttpStatusCode status)
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(status, "{}"));
        var service = CreateService(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken));

        Assert.Equal(status, exception.StatusCode);
    }

    [Fact]
    public async Task GetRemediationAsync_ErrorStatus_SurfacesArmErrorBody()
    {
        const string armError =
            "{\"error\":{\"code\":\"RemediationNotFound\",\"message\":\"No remediation found for recommendation type '18745007-438b-4c68-bfa3-b6576d85a831'.\",\"target\":\"recommendationTypeId\"}}";
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.NotFound, armError));
        var service = CreateService(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.GetRemediationAsync(RecommendationTypeId, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
        Assert.Equal(armError, exception.Message);
    }

    private static RemediationService CreateService(HttpMessageHandler handler)
    {
        var azureService = Substitute.For<IAzureService>();

        var cloudConfiguration = Substitute.For<IAzureCloudConfiguration>();
        cloudConfiguration.ArmEnvironment.Returns(ArmEnvironment.AzurePublicCloud);
        azureService.CloudConfiguration.Returns(cloudConfiguration);

        azureService.GetClient(Arg.Any<string?>()).Returns(new HttpClient(handler));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new FakeTokenCredential(FakeToken));

        return new RemediationService(azureService);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private const string MinimalPackageJson = """
        {
          "id": "/providers/Microsoft.Advisor/remediations/18745007-438b-4c68-bfa3-b6576d85a831",
          "name": "18745007-438b-4c68-bfa3-b6576d85a831",
          "type": "Microsoft.Advisor/remediations",
          "properties": { "recommendationTypeId": "18745007-438b-4c68-bfa3-b6576d85a831" }
        }
        """;

    private const string FullPackageJson = """
        {
          "id": "/providers/Microsoft.Advisor/remediations/18745007-438b-4c68-bfa3-b6576d85a831",
          "name": "18745007-438b-4c68-bfa3-b6576d85a831",
          "type": "Microsoft.Advisor/remediations",
          "properties": {
            "recommendationTypeId": "18745007-438b-4c68-bfa3-b6576d85a831",
            "outputType": "executable",
            "destructive": false,
            "reversible": true,
            "grounded": true,
            "confidence": "medium",
            "version": 1,
            "artifacts": [
              {
                "artifactType": "cli",
                "contentType": "text/x-shellscript",
                "confidence": "high",
                "content": "az webapp config set --name <app-name> --resource-group <resource-group>"
              }
            ],
            "methods": [
              {
                "heading": "Azure CLI",
                "method": "cli",
                "relation": "alternative",
                "executable": true,
                "parameters": [
                  { "name": "app-name", "description": "The App Service name.", "example": "my-web-app", "required": true }
                ],
                "steps": [
                  { "number": "1", "text": "Apply the remediation command.", "kind": "command", "command": "az webapp config set", "sourceUrl": "https://learn.microsoft.com/azure/app-service/configure-common" }
                ],
                "verification": "az webapp config show --name <app-name> --resource-group <resource-group>",
                "confidence": "medium",
                "checks": [
                  { "text": "Confirm the setting was applied.", "command": "az webapp config show --name <app-name>" }
                ]
              }
            ]
          }
        }
        """;

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(responder(request));
        }
    }

    private sealed class FakeTokenCredential(string token) : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new(token, DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new(GetToken(requestContext, cancellationToken));
    }
}
