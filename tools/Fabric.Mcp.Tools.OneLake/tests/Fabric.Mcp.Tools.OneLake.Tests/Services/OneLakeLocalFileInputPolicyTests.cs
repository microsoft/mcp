// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Fabric.Mcp.Tools.OneLake.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Fabric.Mcp.Tools.OneLake.Tests.Services;

public sealed class OneLakeLocalFileInputPolicyTests()
{
    [Fact]
    public void Resolve_RejectsMissingRuntimeOptionsRegistration()
    {
        var services = new ServiceCollection();
        services.AddSingleton<OneLakeLocalFileInputPolicy>();
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<InvalidOperationException>(() =>
            provider.GetRequiredService<OneLakeLocalFileInputPolicy>());

        Assert.Contains(nameof(ServerRuntimeConfiguration), error.Message);
    }

    [Fact]
    public void Validate_RejectsLocalInputWhenTransportDefaultsToStdioDuringBootstrap()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddSingleton<OneLakeLocalFileInputPolicy>();
        using var provider = services.BuildServiceProvider();

        var policy = provider.GetRequiredService<OneLakeLocalFileInputPolicy>();
        var configuration = provider.GetRequiredService<IOptions<ServerRuntimeConfiguration>>().Value;

        Assert.Equal(TransportTypes.StdIo, configuration.Transport);
        Assert.Throws<ArgumentException>(() => policy.Validate("local-file.txt"));
    }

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

            Assert.Equal("The --local-file-path option is only supported with the stdio transport. Use --content instead.", error.Message);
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
    public void Validate_RejectsBothSourcesOverStdio()
    {
        var error = Assert.Throws<ArgumentException>(() => CreatePolicy(TransportTypes.StdIo).Validate("local-file.txt", "inline"));

        Assert.Equal("Provide only one content source. Specify either --content or --local-file-path, not both.", error.Message);
    }

    [Theory]
    [InlineData("", "inline")]
    [InlineData(" ", "inline")]
    [InlineData("local-file.txt", "")]
    [InlineData("local-file.txt", " ")]
    public void Validate_AllowsEmptyPlaceholderForOtherSourceOverStdio(string localFilePath, string content)
    {
        CreatePolicy(TransportTypes.StdIo).Validate(localFilePath, content);
    }

    [Fact]
    public void Validate_RejectsEmptyLocalPathPlaceholderOverHttp()
    {
        Assert.Throws<ArgumentException>(() => CreatePolicy(TransportTypes.Http).Validate("", "inline"));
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
