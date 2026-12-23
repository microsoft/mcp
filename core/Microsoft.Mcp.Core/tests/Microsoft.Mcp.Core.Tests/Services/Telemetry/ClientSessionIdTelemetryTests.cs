// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Services.Telemetry;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Services.Telemetry;

public class ClientSessionIdTelemetryTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(512)]
    public void Validate_WithinLimit_PreservesValue(int length)
    {
        var value = new string('a', length);

        Assert.Equal(value, ClientSessionIdTelemetry.Validate(value));
    }

    [Fact]
    public void Validate_OpaqueValue_PreservesValue()
    {
        const string value = " session:/opaque?\u03b1=value ";

        Assert.Equal(value, ClientSessionIdTelemetry.Validate(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("session\nid")]
    [InlineData("session\tid")]
    [InlineData("session\0id")]
    [InlineData("session\u007fid")]
    public void Validate_InvalidValue_IsOmitted(string? value)
    {
        Assert.Null(ClientSessionIdTelemetry.Validate(value));
    }

    [Fact]
    public void Validate_OverLimit_IsOmitted()
    {
        Assert.Null(ClientSessionIdTelemetry.Validate(new string('a', 513)));
    }
}
