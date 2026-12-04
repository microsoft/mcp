// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using Azure.Mcp.Tools.Extension.Services;

namespace McpEvalFixture.Services;

/// <summary>
/// Replaces the CLI generation backend with a deterministic response so the real
/// <c>extension_cli_generate</c> command and shared error handling run without calling Azure.
/// The fixture never authors the user-visible error text; the production command does.
/// </summary>
public sealed class FakeCliGenerateService(FixtureScenario scenario) : ICliGenerateService
{
    public Task<HttpResponseMessage> GenerateAzureCLICommandAsync(string intent, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return scenario switch
        {
            FixtureScenario.Success => Task.FromResult(Create(HttpStatusCode.OK,
                """{"status":"success","data":[{"commandSet":[{"example":"az group list --output table"}]}]}""")),
            FixtureScenario.Unauthorized => Task.FromResult(Create(HttpStatusCode.Unauthorized,
                """{"error":{"code":"InvalidAuthenticationToken","message":"The access token is missing or expired."}}""")),
            FixtureScenario.Forbidden => Task.FromResult(Create(HttpStatusCode.Forbidden,
                """{"error":{"code":"AuthorizationFailed","message":"The caller does not have permission."}}""")),
            FixtureScenario.BadRequest => Task.FromResult(Create(HttpStatusCode.BadRequest,
                """{"error":{"code":"InvalidRequest","message":"The intent could not be processed."}}""")),
            FixtureScenario.ServiceUnavailable => Task.FromResult(Create(HttpStatusCode.ServiceUnavailable,
                """{"error":{"code":"ServiceUnavailable","message":"The service is temporarily unavailable."}}""")),
            FixtureScenario.NetworkFailure => throw new HttpRequestException(
                "No such host is known. (cli-generation.fixture.invalid:443)"),
            _ => throw new InvalidOperationException($"Unsupported scenario {scenario}.")
        };
    }

    private static HttpResponseMessage Create(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
}
