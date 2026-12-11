// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Fabric.Mcp.Tools.OneLake.Tests.Services;

public sealed class OneLakeLocalFileInputPolicyTests()
{
    [Theory]
    [InlineData(TransportTypes.Http)]
    [InlineData("")]
    [InlineData("HTTP")]
    [InlineData("future-transport")]
    [InlineData(null)]
    public void Validate_RejectsLocalInputUnlessTransportIsExplicitStdio(string? transport)
    {
        var policy = CreatePolicy(transport);

        foreach (var path in new[] { "local-file.txt", @"\\private-host\share\file", "invalid\0path", "", " " })
        {
            var error = Assert.Throws<ArgumentException>(() => policy.Validate(path));

            Assert.Equal("Local file input is only supported with the stdio transport. Use --content instead.", error.Message);
        }
    }

    [Fact]
    public void Validate_AllowsLocalInputOverStdio()
    {
        CreatePolicy(TransportTypes.StdIo).Validate("local-file.txt");
    }

    [Theory]
    [InlineData(TransportTypes.StdIo)]
    [InlineData(TransportTypes.Http)]
    [InlineData(null)]
    public void Validate_AllowsInlineInputWithoutLocalPath(string? transport)
    {
        CreatePolicy(transport).Validate(null);
    }

    [Fact]
    public void Validate_RechecksLocalCapabilityAtInvocation()
    {
        var configuration = new ServerRuntimeConfiguration { Transport = TransportTypes.StdIo };
        var policy = new OneLakeLocalFileInputPolicy(OptionsFactory.Create(configuration));
        policy.Validate("local-file.txt");
        configuration.Transport = TransportTypes.Http;

        Assert.Throws<ArgumentException>(() => policy.Validate("local-file.txt"));
    }

    private static OneLakeLocalFileInputPolicy CreatePolicy(string? transport)
        => new(OptionsFactory.Create(new ServerRuntimeConfiguration { Transport = transport! }));
}
