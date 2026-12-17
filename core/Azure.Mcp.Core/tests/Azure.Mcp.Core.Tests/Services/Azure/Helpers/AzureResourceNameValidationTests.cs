// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure.Helpers;
using Xunit;

namespace Azure.Mcp.Core.Tests.Services.Azure.Helpers;

public class AzureResourceNameValidationTests
{
    // A letter outside the Basic Multilingual Plane. It is one rune but two UTF-16 code units.
    private const string SupplementaryPlaneLetter = "\U00020000";

    [Theory]
    [InlineData("rg1")]
    [InlineData("a")]
    [InlineData("(")]
    [InlineData("my-rg_(test).v2")]
    [InlineData("rg.with.periods")]
    [InlineData("资源组")]
    [InlineData("\U00020000rg")]
    public void IsValidResourceGroupName_AcceptsArmResourceGroupNames(string resourceGroup)
    {
        Assert.True(AzureResourceNameValidation.IsValidResourceGroupName(resourceGroup));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("rg.")]
    [InlineData("\U00020000.")]
    public void IsValidResourceGroupName_RejectsEmptyOrTrailingPeriod(string? resourceGroup)
    {
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(resourceGroup));
    }

    [Theory]
    [InlineData("rg1/../rg2")]
    [InlineData(@"rg1\..\rg2")]
    [InlineData("rg1%2F..%2Frg2")]
    [InlineData("rg?x")]
    [InlineData("rg#x")]
    [InlineData("rg x")]
    [InlineData("rg1\n")]
    [InlineData("rǵ")]
    [InlineData("rg‿")]
    [InlineData("rg\uD840")]
    [InlineData("\uDC00rg")]
    public void IsValidResourceGroupName_RejectsInvalidCharacters(string resourceGroup)
    {
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(resourceGroup));
    }

    [Fact]
    public void IsValidResourceGroupName_EnforcesArmLengthLimit()
    {
        Assert.True(AzureResourceNameValidation.IsValidResourceGroupName(new string('a', 90)));
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(new string('a', 91)));
    }

    [Fact]
    public void IsValidResourceGroupName_CountsLengthInRunes()
    {
        var ninetyRunes = string.Concat(Enumerable.Repeat(SupplementaryPlaneLetter, 90));
        var ninetyOneRunes = ninetyRunes + SupplementaryPlaneLetter;

        Assert.Equal(180, ninetyRunes.Length);
        Assert.True(AzureResourceNameValidation.IsValidResourceGroupName(ninetyRunes));
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(ninetyOneRunes));
    }
}
