// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

// cSpell:ignore advisorresources

using System.Text.RegularExpressions;
using Azure.Mcp.Tools.Optimization.Services;
using Microsoft.Mcp.Core.Helpers;
using Xunit;

namespace Azure.Mcp.Tools.Optimization.Tests.Services;

public class OptimizationKqlQueriesTests
{
    private const string ServiceGroupFilter = "| where isempty(properties.serviceGroupId)";
    private const string ResourceId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm";

    public static TheoryData<string, string> AdvisorQueries => new()
    {
        { nameof(OptimizationKqlQueries.TopCostSavingsQuery), OptimizationKqlQueries.TopCostSavingsQuery },
        { nameof(OptimizationKqlQueries.UnattachedDiskSummaryQuery), OptimizationKqlQueries.UnattachedDiskSummaryQuery },
        { nameof(OptimizationKqlQueries.BuildAlternativesQuery), OptimizationKqlQueries.BuildAlternativesQuery(ResourceId) },
        { nameof(OptimizationKqlQueries.BuildAdvisorRecommendationQuery), OptimizationKqlQueries.BuildAdvisorRecommendationQuery(ResourceId) },
    };

    [Theory]
    [MemberData(nameof(AdvisorQueries))]
    public void AdvisorQueries_FilterOutServiceGroupRecords_OnEveryAdvisorTable(string name, string query)
    {
        // Each advisorresources table read must be immediately narrowed by type and then by the service-group filter.
        var tableReads = Regex.Matches(query, @"advisorresources\s*\|\s*where type =~ '[^']+'\s*(?<next>\|[^\r\n|]*)");

        Assert.NotEmpty(tableReads);
        Assert.Equal(Regex.Matches(query, @"\badvisorresources\b").Count, tableReads.Count);
        Assert.All(tableReads, read => Assert.True(
            read.Groups["next"].Value.Trim() == ServiceGroupFilter,
            $"{name}: advisorresources read is missing '{ServiceGroupFilter}' right after its type filter: '{read.Value}'"));
    }

    [Theory]
    [InlineData("a'b", @"a\'b")]
    [InlineData(@"a\b", @"a\\b")]
    [InlineData(@"a\'b", @"a\\\'b")]
    [InlineData(@"test\", @"test\\")]
    public static void BuildSubscriptionIdByNameQuery_EscapesKqlStringLiteral(string input, string expectedEscaped)
    {
        var query = OptimizationKqlQueries.BuildSubscriptionIdByNameQuery(input);

        Assert.Contains($"| where name contains '{expectedEscaped}' | project subscriptionId, tenantId, name", query, StringComparison.Ordinal);
        Assert.Equal(query, KqlSanitizer.SanitizeStringLiterals(query));
    }

    [Theory]
    [InlineData("vm'name", @"vm\'name")]
    [InlineData(@"vm\name", @"vm\\name")]
    [InlineData(@"vm\'name", @"vm\\\'name")]
    [InlineData(@"vm\", @"vm\\")]
    public static void BuildAlternativesQuery_EscapesKqlStringLiteral(string suffix, string expectedEscapedSuffix)
    {
        var resourceId = $"{ResourceId}-{suffix}";
        var expectedEscaped = $"{ResourceId}-{expectedEscapedSuffix}";

        var query = OptimizationKqlQueries.BuildAlternativesQuery(resourceId);

        Assert.Contains($"| where properties.resourceMetadata.resourceId =~ '{expectedEscaped}' | where properties.category == 'Cost'", query, StringComparison.Ordinal);
        Assert.Equal(query, KqlSanitizer.SanitizeStringLiterals(query));
    }

    [Theory]
    [InlineData("vm'name", @"vm\'name")]
    [InlineData(@"vm\name", @"vm\\name")]
    [InlineData(@"vm\'name", @"vm\\\'name")]
    [InlineData(@"vm\", @"vm\\")]
    public static void BuildAdvisorRecommendationQuery_EscapesKqlStringLiteral(string suffix, string expectedEscapedSuffix)
    {
        var resourceId = $"{ResourceId}-{suffix}";
        var expectedEscaped = $"{ResourceId}-{expectedEscapedSuffix}";

        var query = OptimizationKqlQueries.BuildAdvisorRecommendationQuery(resourceId);

        Assert.Contains($"| where properties.resourceMetadata.resourceId == '{expectedEscaped}' | where properties.category == 'Cost'", query, StringComparison.Ordinal);
        Assert.Equal(query, KqlSanitizer.SanitizeStringLiterals(query));
    }
}
