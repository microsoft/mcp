// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure.Helpers;
using Xunit;

namespace Azure.Mcp.Core.Tests.Services.Azure.Helpers;

public sealed class ResourceGroupNameValidatorTests()
{
    [Theory]
    [InlineData("rg1")]
    [InlineData("a")]
    [InlineData("my-rg_(test).v2")]
    [InlineData("资源组")]
    [InlineData("\U00020000rg")]
    [InlineData("rg\U0001D7CE")]
    public void IsValid_AcceptsArmResourceGroupNames(string resourceGroup)
    {
        Assert.True(ResourceGroupNameValidator.IsValid(resourceGroup));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rg1/../rg2")]
    [InlineData(@"rg1\..\rg2")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("rg.")]
    [InlineData("rg1%2F..%2Frg2")]
    [InlineData("rg?x")]
    [InlineData("rg#x")]
    [InlineData("rg x")]
    [InlineData("rg1\n")]
    [InlineData("rg\u0301")]
    [InlineData("rg\u203F")]
    [InlineData("rg\U0001F600")]
    public void IsValid_RejectsValuesOutsideArmNamingRules(string? resourceGroup)
    {
        Assert.False(ResourceGroupNameValidator.IsValid(resourceGroup));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("\U00020000")]
    public void IsValid_CountsUnicodeScalarsAtLengthLimit(string character)
    {
        var name = string.Concat(Enumerable.Repeat(character, 90));
        Assert.True(ResourceGroupNameValidator.IsValid(name));
        Assert.False(ResourceGroupNameValidator.IsValid(name + character));
    }

    [Fact]
    public void IsValid_RejectsUnpairedSurrogates()
    {
        Assert.False(ResourceGroupNameValidator.IsValid("rg\uD800"));
        Assert.False(ResourceGroupNameValidator.IsValid("rg\uDC00"));
    }
}
