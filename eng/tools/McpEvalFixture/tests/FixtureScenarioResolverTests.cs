// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using McpEvalFixture.Services;
using Xunit;

namespace McpEvalFixture.Tests;

public class FixtureScenarioResolverTests
{
    [Theory]
    [InlineData(null, FixtureScenario.Success)]
    [InlineData("", FixtureScenario.Success)]
    [InlineData("401", FixtureScenario.Unauthorized)]
    [InlineData("Unauthorized", FixtureScenario.Unauthorized)]
    [InlineData("403", FixtureScenario.Forbidden)]
    [InlineData("400", FixtureScenario.BadRequest)]
    [InlineData("503", FixtureScenario.ServiceUnavailable)]
    [InlineData("network", FixtureScenario.NetworkFailure)]
    public void Resolve_MapsKnownValues(string? value, FixtureScenario expected)
    {
        Assert.Equal(expected, FixtureScenarioResolver.Resolve(value));
    }

    [Fact]
    public void Resolve_RejectsUnknownValue()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => FixtureScenarioResolver.Resolve("418"));
        Assert.Contains(FixtureScenarioResolver.EnvironmentVariableName, ex.Message);
    }
}
