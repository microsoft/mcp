// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace McpEvalFixture.Services;

/// <summary>
/// Deterministic backend behaviors the fixture can inject behind real MCP commands.
/// </summary>
public enum FixtureScenario
{
    Success,
    Unauthorized,
    Forbidden,
    BadRequest,
    ServiceUnavailable,
    NetworkFailure
}
