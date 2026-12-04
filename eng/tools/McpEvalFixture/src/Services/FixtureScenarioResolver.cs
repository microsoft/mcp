// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace McpEvalFixture.Services;

/// <summary>
/// Resolves the injected <see cref="FixtureScenario"/> from the environment.
/// </summary>
public static class FixtureScenarioResolver
{
    public const string EnvironmentVariableName = "MCP_FIXTURE_SCENARIO";

    public static FixtureScenario Resolve(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" or "success" => FixtureScenario.Success,
        "401" or "unauthorized" => FixtureScenario.Unauthorized,
        "403" or "forbidden" => FixtureScenario.Forbidden,
        "400" or "bad-request" => FixtureScenario.BadRequest,
        "503" or "service-unavailable" => FixtureScenario.ServiceUnavailable,
        "network" or "network-failure" => FixtureScenario.NetworkFailure,
        _ => throw new InvalidOperationException(
            $"Unknown {EnvironmentVariableName} value '{value}'. Supported: success, 401, 403, 400, 503, network.")
    };

    public static FixtureScenario FromEnvironment() =>
        Resolve(Environment.GetEnvironmentVariable(EnvironmentVariableName));
}
