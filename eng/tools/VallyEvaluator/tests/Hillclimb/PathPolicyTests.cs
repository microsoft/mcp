// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using Xunit;
using static VallyEvaluator.Tests.Hillclimb.HillclimbTestData;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class PathPolicyTests
{
    [Theory]
    [InlineData("core/**", "core/a/b.cs", true)]
    [InlineData("core/**", "corex/a.cs", false)]
    [InlineData("tools/*/src/**", "tools/Azure.Mcp.Tools.X/src/A.cs", true)]
    [InlineData("tools/*/src/**", "tools/Azure.Mcp.Tools.X/tests/A.cs", false)]
    [InlineData("**/eval.yaml", "tools/a/tests/eval.yaml", true)]
    [InlineData("**/eval.yaml", "eval.yaml", true)]
    [InlineData("docs/?.md", "docs/a.md", true)]
    public void ToRegex_MatchesRepositoryGlobs(string glob, string path, bool expected)
    {
        Assert.Equal(expected, PathPolicy.ToRegex(glob).IsMatch(path));
    }

    [Fact]
    public void Check_ReportsFrozenAndOutsideEditableFilesSeparately()
    {
        var result = PathPolicy.Check(
            [@"core\Microsoft.Mcp.Core\src\A.cs", "eng/tools/McpEvalFixture/src/B.cs", "README.md", "README.md"],
            Experiment());

        Assert.Equal(["README.md", "core/Microsoft.Mcp.Core/src/A.cs", "eng/tools/McpEvalFixture/src/B.cs"], result.ChangedFiles);
        Assert.Equal(["eng/tools/McpEvalFixture/src/B.cs"], result.FrozenViolations);
        Assert.Equal(["README.md"], result.OutsideEditable);
        Assert.True(result.HasViolations);
    }

    [Fact]
    public void Check_ToolsetOnlyChangeUsesScopedTier()
    {
        var result = PathPolicy.Check(["tools/Azure.Mcp.Tools.Extension/src/A.cs"], Experiment());

        Assert.Equal(PathPolicy.ScopedTier, result.Tier);
        Assert.Equal(["Azure.Mcp.Tools.Extension"], result.Toolsets);
        Assert.False(result.HasViolations);
    }

    [Fact]
    public void Check_CoreChangeUsesFullTier()
    {
        Assert.Equal(PathPolicy.FullTier, PathPolicy.Check(["core/Microsoft.Mcp.Core/src/A.cs", "tools/Azure.Mcp.Tools.Extension/src/A.cs"], Experiment()).Tier);
    }
}
