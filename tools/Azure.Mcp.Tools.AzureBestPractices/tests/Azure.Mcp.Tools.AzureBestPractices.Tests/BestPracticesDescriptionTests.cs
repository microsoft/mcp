// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
using Azure.Mcp.Tools.AzureBestPractices;
using Azure.Mcp.Tools.AzureBestPractices.Commands;
using Azure.Mcp.Tools.AzureBestPractices.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Options;
using Xunit;

namespace Azure.Mcp.Tools.AzureBestPractices.Tests;

public sealed class BestPracticesDescriptionTests
{
    [Fact]
    public void Descriptions_OnlyAdvertiseSupportedGuidance()
    {
        var metadata = typeof(BestPracticesCommand).GetCustomAttribute<CommandMetadataAttribute>();
        var actionOption = typeof(BestPracticesOptions).GetProperty(nameof(BestPracticesOptions.Action))!
            .GetCustomAttribute<OptionAttribute>();

        var setup = new AzureBestPracticesSetup();
        var services = new ServiceCollection().AddLogging();
        setup.ConfigureServices(services);
        using var serviceProvider = services.BuildServiceProvider();
        var group = setup.RegisterCommands(serviceProvider);

        Assert.NotNull(metadata);
        Assert.NotNull(actionOption);
        Assert.Contains("code generation", metadata.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("deployment", metadata.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("operations", metadata.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("both code-generation and deployment", actionOption.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("operations", actionOption.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("do not provide operational troubleshooting", group.Description, StringComparison.OrdinalIgnoreCase);
    }
}
