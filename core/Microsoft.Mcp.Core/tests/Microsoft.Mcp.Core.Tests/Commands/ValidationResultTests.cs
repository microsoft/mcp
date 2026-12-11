// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Commands;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Commands;

public sealed class ValidationResultTests
{
    [Fact]
    public void AddError_PreservesUserMessageAndTracksTelemetryMessage()
    {
        var result = new ValidationResult();

        result.AddError("Invalid value 'private input'.", "Invalid value.");

        Assert.False(result.IsValid);
        Assert.Equal(["Invalid value 'private input'."], result.Errors);
        Assert.Equal("Invalid value.", result.TelemetrySafeMessage);
    }

    [Fact]
    public void AddError_MultipleErrors_JoinsTelemetryMessagesInOrder()
    {
        var result = new ValidationResult();

        result.AddError("First 'private input'.", "First error.");
        result.AddError("Second 'private input'.", "Second error.");

        Assert.Equal(["First 'private input'.", "Second 'private input'."], result.Errors);
        Assert.Equal("First error.\nSecond error.", result.TelemetrySafeMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddError_BlankTelemetryMessage_Throws(string? telemetrySafeMessage)
    {
        var result = new ValidationResult();

        Assert.ThrowsAny<ArgumentException>(() => result.AddError("Invalid value.", telemetrySafeMessage!));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Errors_CannotBeMutatedOrExposeUnderlyingCollection()
    {
        var result = new ValidationResult();
        var errors = result.Errors;

        Assert.False(errors is IList<string>);
        Assert.False(errors is ICollection<string>);
        Assert.False(errors is System.Collections.ICollection);

        result.AddError("Invalid value.", "Invalid value.");

        Assert.Equal(["Invalid value."], errors);
        Assert.False(result.IsValid);
        Assert.Equal("Invalid value.", result.TelemetrySafeMessage);
    }
}
