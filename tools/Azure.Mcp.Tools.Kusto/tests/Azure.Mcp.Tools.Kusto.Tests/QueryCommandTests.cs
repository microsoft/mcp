// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Reflection;
using System.Text.Json;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Kusto.Commands;
using Azure.Mcp.Tools.Kusto.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Kusto.Tests;

public sealed class QueryCommandTests : SubscriptionCommandUnitTestsBase<QueryCommand, IKustoService>
{
    [Fact]
    public void CommandDescription_ExplainsKqlSafetyRestrictions()
    {
        var description = typeof(QueryCommand).GetCustomAttribute<CommandMetadataAttribute>()!.Description;

        Assert.Contains("read-only", description);
        Assert.Contains("10,000 characters", description);
        Assert.Contains("tautology", description);
        Assert.Contains(".drop", description);
        Assert.DoesNotContain("perform management operations", description);
    }

    public static IEnumerable<object[]> QueryArgumentMatrix()
    {
        yield return new object[] { "--subscription sub1 --cluster mycluster --database db1 --query \"StormEvents | take 1\"", false };
        yield return new object[] { "--cluster-uri https://mycluster.kusto.windows.net --database db1 --query \"StormEvents | take 1\"", true };
    }

    [Theory]
    [MemberData(nameof(QueryArgumentMatrix))]
    public async Task ExecuteAsync_ReturnsQueryResults(string cliArgs, bool useClusterUri)
    {
        // Arrange
        var expectedJson = JsonDocument.Parse("[{\"foo\":42}]").RootElement.EnumerateArray().Select(e => e.Clone()).ToList();
        if (useClusterUri)
        {
            Service.QueryItemsAsync(
                "https://mycluster.kusto.windows.net",
                "db1",
                "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(expectedJson);
        }
        else
        {
            Service.QueryItemsAsync(
                "sub1", "mycluster", "db1", "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(expectedJson);
        }

        // Act
        var response = await ExecuteCommandAsync(cliArgs);

        // Assert
        var result = ValidateAndDeserializeResponse(response, KustoJsonContext.Default.QueryCommandResult);

        Assert.NotNull(result.Items);
        Assert.Single(result.Items);
        var actualJson = result.Items[0].ToString();
        var expectedJsonText = expectedJson[0].ToString();
        Assert.Equal(expectedJsonText, actualJson);
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_ClusterUriWithoutSubscription_ExecutesQuery()
    {
        UseHttpSubscriptionResolver();
        const string clusterUri = "https://mycluster.kusto.windows.net";
        const string query = "StormEvents | take 1";
        Service.QueryItemsAsync(clusterUri, "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync("--cluster-uri", clusterUri, "--database", "db1", "--query", query);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).QueryItemsAsync(
            clusterUri, "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_ClusterNameWithSubscription_ExecutesQuery()
    {
        UseHttpSubscriptionResolver();
        const string query = "StormEvents | take 1";
        Service.QueryItemsAsync("sub1", "mycluster", "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync(
            "--subscription", "sub1", "--cluster", "mycluster", "--database", "db1", "--query", query);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).QueryItemsAsync(
            "sub1", "mycluster", "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_HttpMode_ClusterNameWithoutSubscription_ReturnsBadRequest()
    {
        UseHttpSubscriptionResolver();

        var response = await ExecuteCommandAsync(
            "--cluster", "mycluster", "--database", "db1", "--query", "StormEvents | take 1");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("subscription", response.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cluster-uri", response.Message, StringComparison.OrdinalIgnoreCase);
        await Service.DidNotReceiveWithAnyArgs().QueryItemsAsync(
            default!, default!, default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_LocalMode_ClusterNameWithoutSubscription_UsesDefaultSubscription()
    {
        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.IsAccessAllowed.Returns(true);
        var environment = Substitute.For<IEnvironmentVariables>();
        environment.IsAccessAllowed.Returns(true);
        environment.GetEnvironmentVariable("AZURE_SUBSCRIPTION_ID").Returns("local-sub");
        Services.AddSingleton<ISubscriptionResolver>(new SubscriptionResolver(fileSystem, environment));
        const string query = "StormEvents | take 1";
        Service.QueryItemsAsync("local-sub", "mycluster", "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await ExecuteCommandAsync(
            "--cluster", "mycluster", "--database", "db1", "--query", query);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).QueryItemsAsync(
            "local-sub", "mycluster", "db1", query, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(QueryArgumentMatrix))]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoResults(string cliArgs, bool useClusterUri)
    {
        if (useClusterUri)
        {
            Service.QueryItemsAsync(
                "https://mycluster.kusto.windows.net",
                "db1",
                "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns([]);
        }
        else
        {
            Service.QueryItemsAsync(
                "sub1", "mycluster", "db1", "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns([]);
        }

        var response = await ExecuteCommandAsync(cliArgs);

        var result = ValidateAndDeserializeResponse(response, KustoJsonContext.Default.QueryCommandResult);
        Assert.Empty(result.Items);
    }

    [Theory]
    [MemberData(nameof(QueryArgumentMatrix))]
    public async Task ExecuteAsync_HandlesException_AndSetsException(string cliArgs, bool useClusterUri)
    {
        var expectedError = "Test error. To mitigate this issue, please refer to the troubleshooting guidelines here at https://aka.ms/azmcp/troubleshooting.";
        if (useClusterUri)
        {
            Service.QueryItemsAsync(
                "https://mycluster.kusto.windows.net",
                "db1",
                "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new Exception("Test error"));
        }
        else
        {
            Service.QueryItemsAsync(
                "sub1", "mycluster", "db1", "StormEvents | take 1",
                Arg.Any<string>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new Exception("Test error"));
        }

        var response = await ExecuteCommandAsync(cliArgs);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Equal(expectedError, response.Message);

        var logCall = Assert.Single(Logger.ReceivedCalls(), call =>
            call.GetMethodInfo().Name == nameof(ILogger.Log) &&
            call.GetArguments()[0] is LogLevel.Error);
        var logArguments = logCall.GetArguments();
        var logMessage = logArguments[2]?.ToString();
        var expectedCluster = useClusterUri ? "https://mycluster.kusto.windows.net" : "mycluster";

        Assert.Equal(
            $"An exception occurred querying Kusto. Cluster: {expectedCluster}, Database: db1, ExceptionType: Exception",
            logMessage);
        Assert.Null(logArguments[3]);
        Assert.DoesNotContain("StormEvents | take 1", logMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("Test error", logMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsBadRequest_WhenMissingRequiredOptions()
    {
        var response = await ExecuteCommandAsync("");

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("Missing Required options:", response.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsManagementCommandBeforeServiceCall()
    {
        var response = await ExecuteCommandAsync(
            "--cluster-uri https://mycluster.kusto.windows.net --database db1 --query \"StormEvents | .drop table T\"");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("Management command '.drop' is not allowed in queries for security reasons.", response.Message);
        await Service.DidNotReceive().QueryItemsAsync(
            "https://mycluster.kusto.windows.net", "db1", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private void UseHttpSubscriptionResolver()
    {
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = "http" });
        Services.AddSingleton<ISubscriptionResolver>(
            new SubscriptionResolver(new FileSystem(configuration), new EnvironmentVariables(configuration)));
    }
}
