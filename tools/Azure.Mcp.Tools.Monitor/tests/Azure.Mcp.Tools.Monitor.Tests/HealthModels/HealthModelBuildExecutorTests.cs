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

    // The writes go in kind order: the model, authentication settings, signal definitions, entities, discovery rules, relationships.
    [Fact]
    public async Task RunAsync_WritesInKindOrder_AndReportsEveryResource()
    {
        var client = new FakeHealthModelBuildClient();

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Equal(55, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Created));
        Assert.Equal(["healthModel", "authenticationSettings", "entities", "relationships"], client.Made("put").Select(call => call[..call.IndexOf('/')]).Distinct());
        Assert.Contains(new HealthModelBuildSuccess("entities", EntityName("flow-1"), HealthModelBuildAction.Created), result.Succeeded);
    }

    // What is already as asked is reported and not written.
    [Fact]
    public async Task RunAsync_DoesNotWriteWhatIsUnchanged()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(Plan(Manifest().ToJsonString(), client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(result.Errors);
        Assert.Equal(55, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Unchanged));
        Assert.Empty(client.Calls);
    }

    // The service refuses one entity. The other entities are written, the relationships wait for the entities and are not
    // tried, and each says what it waited for.
    [Fact]
    public async Task RunAsync_StopsAfterAKindWithAFailure_AndSaysWhatTheRestWaitedFor()
    {
        var failing = EntityName("component-1-2");
        var client = new FakeHealthModelBuildClient(null, Key(HealthModelKind.Entities, failing));

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(55 - 1 - 26, result.Succeeded.Count);
        var failed = Assert.Single(result.Errors, error => error.Kind == "entities");
        Assert.Equal(failing, failed.Name);
        Assert.Contains("Invalid property", failed.Message, StringComparison.Ordinal);
        var skipped = result.Errors.Where(error => error.Kind == "relationships").ToList();
        Assert.Equal(26, skipped.Count);
        Assert.All(skipped, error => Assert.Equal("Skipped: it waits for the write of entities, which failed.", error.Message));
        Assert.DoesNotContain(client.Made("put"), call => call.StartsWith("relationships/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_DeletesOnlyAfterEveryWriteSucceeded(bool writeFails)
    {
        const string manifest = """{"relationships":[{"name":"moved","properties":{"parentEntityName":"hm-test-component-1-1","childEntityName":"hm-test-resource-2"}}],"delete":{"relationships":["link-hm-test-resource-2"]}}""";
        string[] refused = writeFails ? [Key(HealthModelKind.Relationships, "moved")] : [];
        var client = new FakeHealthModelBuildClient(LiveModel(), refused);

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(writeFails, client.Live.ContainsKey(Key(HealthModelKind.Relationships, "link-hm-test-resource-2")));
        if (writeFails)
        {
            Assert.Equal(("moved", "link-hm-test-resource-2"), (result.Errors[0].Name, result.Errors[1].Name));
            Assert.Equal("Skipped: it waits for the write of relationships, which failed.", result.Errors[1].Message);
            Assert.Empty(result.Succeeded);
        }
        else
        {
            Assert.Equal([HealthModelBuildAction.Created, HealthModelBuildAction.Deleted], result.Succeeded.Select(item => item.Action));
            Assert.Empty(result.Errors);
        }
    }

    // Deletes go the other way: what refers to a resource is deleted before it.
    [Fact]
    public async Task RunAsync_DeletesInReverseKindOrder()
    {
        const string manifest = """{"delete":{"authenticationSettings":["auth-system"],"entities":["hm-test-resource-1"],"relationships":["link-hm-test-resource-2"]}}""";
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["relationships", "entities", "authenticationSettings"], client.Made("delete").Select(call => call[..call.IndexOf('/')]));
        Assert.Equal(3, result.Succeeded.Count(item => item.Action == HealthModelBuildAction.Deleted));
    }

    // A failed delete stops the deletes of the kinds after it too.
    [Fact]
    public async Task RunAsync_StopsDeletingAfterAKindWithAFailure()
    {
        const string manifest = """{"delete":{"entities":["hm-test-resource-1"],"relationships":["link-hm-test-resource-2"]}}""";
        var client = new FakeHealthModelBuildClient(LiveModel(), Key(HealthModelKind.Relationships, "link-hm-test-resource-2"));

        var result = await Run(Plan(manifest, client.Live), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["hm-test-resource-1", "link-hm-test-resource-2"], result.Errors.Select(error => error.Name));
        Assert.Equal("Skipped: it waits for the delete of relationships, which failed.", result.Errors[0].Message);
        Assert.DoesNotContain(client.Made("delete"), call => call.StartsWith("entities/", StringComparison.Ordinal));
    }

    // The service's own words come back for the resource: the SDK message wraps them in headers, which say nothing about the fix.
    [Fact]
    public async Task RunAsync_ReportsTheMessageOfTheApi()
    {
        var response = Substitute.For<Response>();
        response.Status.Returns(400);
        response.Content.Returns(BinaryData.FromString("""{"error":{"code":"InvalidPayload","message":"Payload validation error","details":[{"message":"'Unit' is required."}]}}"""));
        var client = new FakeHealthModelBuildClient { OnPut = (_, _, _) => throw new RequestFailedException(response) };

        var result = await Run(Plan(Manifest().ToJsonString()).Take(1).ToList(), client, cancellationToken: TestContext.Current.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal(("healthModel", Model), (error.Kind, error.Name));
        Assert.Equal("HTTP 400 InvalidPayload: Payload validation error: 'Unit' is required.", error.Message);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("unexpected")]
    public async Task RunAsync_ReportsANonAuthorizationWriteFailure_AsAnError(string failure)
    {
        Exception thrown = failure switch
        {
            "timeout" => new TaskCanceledException("The request timed out."),
            _ => new NotSupportedException("Not expected."),
        };
        var client = new FakeHealthModelBuildClient { OnPut = (kind, _, _) => kind == HealthModelKind.Entities ? throw thrown : Task.CompletedTask };

        var result = await Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1 + 1, result.Succeeded.Count);
        Assert.Equal(27 + 26, result.Errors.Count);
        Assert.Equal(thrown.Message, result.Errors.First(error => error.Kind == "entities").Message);
    }

    [Theory]
    [InlineData("unauthorized")]
    [InlineData("forbidden")]
    [InlineData("credential")]
    public async Task RunAsync_PreservesAuthorizationFailures(string failure)
    {
        Exception thrown = failure switch
        {
            "unauthorized" => new RequestFailedException(401, "Unauthorized\nStatus: 401", "Unauthorized", null),
            "forbidden" => new RequestFailedException(403, "Forbidden\nStatus: 403", "AuthorizationFailed", null),
            _ => new Azure.Identity.AuthenticationFailedException("The token expired."),
        };
        var client = new FakeHealthModelBuildClient { OnPut = (kind, _, _) => kind == HealthModelKind.Entities ? throw thrown : Task.CompletedTask };

        var error = await Assert.ThrowsAnyAsync<Exception>(
            () => Run(Plan(Manifest().ToJsonString()), client, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(thrown, error);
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

    // The resources of a kind go side by side, but never more than the bound.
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
