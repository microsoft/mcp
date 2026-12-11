// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using NSubstitute;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildExecutorTests
{
    private static Task<HealthModelBuildResult> Run(List<HealthModelBuildStep> plan, IHealthModelBuildClient client, int maxParallel = 8, CancellationToken cancellationToken = default) =>
        HealthModelBuildExecutor.RunAsync(plan, client, maxParallel, cancellationToken);

    [Fact]
    public async Task RunAsync_WritesInKindOrder_AndReportsEveryResource()
    {
        var client = new FakeHealthModelBuildClient();

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Equal(55, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Created));
        Assert.Equal(["model", "authenticationSettings", "entities", "relationships"], client.Made("put").Select(call => call[..call.IndexOf('/')]).Distinct());
        Assert.Contains(new HealthModelBuildSuccess(HealthModelResourceType.Entities, EntityName("flow-1"), HealthModelBuildAction.Created), result.Succeeded);
    }

    [Fact]
    public async Task RunAsync_DoesNotWriteWhatIsUnchanged()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(Plan(Manifest().ToJsonString(), client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Equal(54, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Unchanged));
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task RunAsync_StopsAfterAKindWithAFailure_AndSaysWhatTheRestWaitedFor()
    {
        var failing = EntityName("component-1-2");
        var client = new FakeHealthModelBuildClient(null, Key(HealthModelResourceType.Entities, failing));

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(55 - 1 - 26, result.Succeeded.Count);
        var failed = Assert.Single(result.Errors, error => error.Kind == HealthModelResourceType.Entities);
        Assert.Equal(failing, failed.Name);
        Assert.Contains("Invalid property", failed.Message, StringComparison.Ordinal);
        var skipped = result.Errors.Where(error => error.Kind == HealthModelResourceType.Relationships).ToList();
        Assert.Equal(26, skipped.Count);
        Assert.All(skipped, error => Assert.Equal("The build does not try this resource, because the write of entities fails.", error.Message));
        Assert.DoesNotContain(client.Made("put"), call => call.StartsWith("relationships/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_DeletesOnlyAfterEveryWriteSucceeded(bool writeFails)
    {
        const string manifest = """{"relationships":[{"name":"moved","properties":{"parentEntityName":"hm-test-component-1-1","childEntityName":"hm-test-resource-2"}}],"delete":{"relationships":["link-hm-test-resource-2"]}}""";
        string[] refused = writeFails ? [Key(HealthModelResourceType.Relationships, "moved")] : [];
        var client = new FakeHealthModelBuildClient(LiveModel(), refused);

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(writeFails, client.Live.ContainsKey(Key(HealthModelResourceType.Relationships, "link-hm-test-resource-2")));
        if (writeFails)
        {
            Assert.Equal(("moved", "link-hm-test-resource-2"), (result.Errors[0].Name, result.Errors[1].Name));
            Assert.Equal("The build does not try this resource, because the write of relationships fails.", result.Errors[1].Message);
            Assert.Empty(result.Succeeded);
        }
        else
        {
            Assert.Equal([HealthModelBuildAction.Created, HealthModelBuildAction.Deleted], result.Succeeded.Select(item => item.Action));
            Assert.Empty(result.Errors);
        }
    }

    [Fact]
    public async Task RunAsync_DeletesInReverseKindOrder()
    {
        const string manifest = """{"delete":{"authenticationSettings":["auth-system"],"entities":["hm-test-resource-1"],"relationships":["link-hm-test-resource-2"]}}""";
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["relationships", "entities", "authenticationSettings"], client.Made("delete").Select(call => call[..call.IndexOf('/')]));
        Assert.Equal(3, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Deleted));
    }

    [Fact]
    public async Task RunAsync_StopsDeletingAfterAKindWithAFailure()
    {
        const string manifest = """{"delete":{"entities":["hm-test-resource-1"],"relationships":["link-hm-test-resource-2"]}}""";
        var client = new FakeHealthModelBuildClient(LiveModel(), Key(HealthModelResourceType.Relationships, "link-hm-test-resource-2"));

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["hm-test-resource-1", "link-hm-test-resource-2"], result.Errors.Select(error => error.Name));
        Assert.Equal("The build does not try this resource, because the delete of relationships fails.", result.Errors[0].Message);
        Assert.DoesNotContain(client.Made("delete"), call => call.StartsWith("entities/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_ReportsTheMessageOfTheApi()
    {
        var response = Substitute.For<Response>();
        response.Status.Returns(400);
        response.Content.Returns(BinaryData.FromString("""{"error":{"code":"InvalidPayload","message":"Payload validation error","details":[{"message":"'Unit' is required."}]}}"""));
        var client = new FakeHealthModelBuildClient { OnPut = (_, _, _) => throw new RequestFailedException(response) };

        var result = await Run(Plan(Manifest().ToJsonString()).Take(1).ToList(), client, cancellationToken: TestContext.Current.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal((HealthModelResourceType.HealthModel, Model), (error.Kind, error.Name));
        Assert.Equal("HTTP 400 InvalidPayload: Payload validation error: 'Unit' is required.", error.Message);
    }

    // An authorization failure is also an error of one resource. Thus the result still shows the resources that the build changes.
    [Theory]
    [InlineData("timeout")]
    [InlineData("unexpected")]
    [InlineData("unauthorized")]
    [InlineData("forbidden")]
    [InlineData("credential")]
    public async Task RunAsync_ReportsAWriteFailure_AsAnError(string failure)
    {
        Exception thrown = failure switch
        {
            "timeout" => new TaskCanceledException("The request timed out."),
            "unauthorized" => new RequestFailedException(401, "Unauthorized\nStatus: 401", "Unauthorized", null),
            "forbidden" => new RequestFailedException(403, "Forbidden\nStatus: 403", "AuthorizationFailed", null),
            "credential" => new Azure.Identity.AuthenticationFailedException("The token expired."),
            _ => new NotSupportedException("Not expected."),
        };
        var client = new FakeHealthModelBuildClient { OnPut = (type, _, _) => type == HealthModelResourceType.Entities ? throw thrown : Task.CompletedTask };

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1 + 1, result.Succeeded.Count);
        Assert.Equal(27 + 26, result.Errors.Count);
        Assert.Contains(thrown.Message.Split('\n')[0], result.Errors.First(error => error.Kind == HealthModelResourceType.Entities).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_EndsWhenTheCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        var client = new FakeHealthModelBuildClient
        {
            OnPut = (_, _, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Plan(Manifest().ToJsonString()), client, 1, cancellation.Token));
    }

    [Fact]
    public async Task RunAsync_WritesAKindSideBySide_ButNoMoreThanTheBound()
    {
        var (running, peak) = (0, 0);
        var client = new FakeHealthModelBuildClient
        {
            OnPut = async (_, _, token) =>
            {
                var now = Interlocked.Increment(ref running);
                int seen;
                while ((seen = Volatile.Read(ref peak)) < now && Interlocked.CompareExchange(ref peak, now, seen) != seen)
                {
                }
                await Task.Delay(5, token);
                Interlocked.Decrement(ref running);
            },
        };

        await Run(Plan(Manifest().ToJsonString()), client, 4, TestContext.Current.CancellationToken);

        Assert.InRange(peak, 2, 4);
    }
}
