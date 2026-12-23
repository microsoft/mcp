// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure.Helpers;
using Xunit;

namespace Azure.Mcp.Core.Tests.Services.Azure.Helpers;

public class AzureResourceNameValidationTests
{
    [Theory]
    [InlineData("rg1")]
    [InlineData("a")]
    [InlineData("(")]
    [InlineData("my-rg_(test).v2")]
    [InlineData("rg.with.periods")]
    [InlineData("资源组")]
    [InlineData("rgǅ")] // Title case letter (Unicode category Lt)
    [InlineData("rgʰ")] // Modifier letter
    [InlineData("rg٣")] // Decimal digit outside ASCII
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
    [InlineData("rg\u0301")] // Combining mark, not a letter
    [InlineData("rg‿")] // Connector punctuation other than underscore
    [InlineData("rg²")] // OtherNumber, not DecimalDigitNumber
    [InlineData("rg-\U0001D7CE")] // Mathematical bold digit zero, outside the Basic Multilingual Plane
    [InlineData("rg\uD840")] // Lone high surrogate
    [InlineData("\uDC00rg")] // Lone low surrogate
    public void IsValidResourceGroupName_RejectsInvalidCharacters(string resourceGroup)
    {
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(resourceGroup));
    }

    [Fact]
    public void IsValidResourceGroupName_RejectsSupplementaryPlaneLetters()
    {
        // Azure defines valid letters with char.IsLetterOrDigit, which operates on UTF-16 code units. A letter outside
        // the Basic Multilingual Plane is a surrogate pair, and neither half is a letter or digit.
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName("\U00020000rg"));
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName("\U00020000"));
    }

    [Fact]
    public void IsValidResourceGroupName_EnforcesArmLengthLimit()
    {
        Assert.True(AzureResourceNameValidation.IsValidResourceGroupName(new string('a', 90)));
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(new string('a', 91)));
    }

    [Fact]
    public void IsValidResourceGroupName_CountsLengthInUtf16CodeUnits()
    {
        var ninetyLetters = string.Concat(Enumerable.Repeat("资", 90));
        var ninetyOneLetters = ninetyLetters + "资";

        Assert.Equal(90, ninetyLetters.Length);
        Assert.True(AzureResourceNameValidation.IsValidResourceGroupName(ninetyLetters));
        Assert.False(AzureResourceNameValidation.IsValidResourceGroupName(ninetyOneLetters));
    }
}
