// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Xunit;

namespace Azure.Mcp.Core.Tests;

public class ToolCallSubscriptionReaderTests
{
    private const string Subscription = "0000000a-000b-000c-000d-00000000000e";

    [Theory]
    [InlineData("""{"method":"tools/call","params":{"name":"execute_query","arguments":{"query":"Resources","subscription":"0000000A-000B-000C-000D-00000000000E"}}}""")]
    [InlineData("""{"method":"tools/call","params":{"arguments":{"options":{"subscriptionId":"0000000a-000b-000c-000d-00000000000e"}}}}""")]
    [InlineData("""{"method":"tools/call","params":{"arguments":{"resourceId":"/subscriptions/0000000a-000b-000c-000d-00000000000e/resourceGroups/rg/providers/Microsoft.Network/routeTables/rt"}}}""")]
    [InlineData("""{"method":"tools/call","params":{"arguments":{"ids":["/SUBSCRIPTIONS/0000000a-000b-000c-000d-00000000000e"]}}}""")]
    public void GetSubscriptionId_FindsSubscription(string json) =>
        Assert.Equal(Subscription, ToolCallSubscriptionReader.GetSubscriptionId(json));

    [Fact]
    public void GetSubscriptionId_PrefersNamedArgumentOverResourceId() =>
        Assert.Equal(Subscription, ToolCallSubscriptionReader.GetSubscriptionId(
            """{"method":"tools/call","params":{"arguments":{"resourceId":"/subscriptions/00000000-0000-0000-0000-000000000001/rg","subscription":"0000000a-000b-000c-000d-00000000000e"}}}"""));

    [Theory]
    [InlineData("""{"method":"initialize","params":{"arguments":{"subscription":"0000000a-000b-000c-000d-00000000000e"}}}""")]
    [InlineData("""{"method":"tools/call","params":{"arguments":{"subscription":"my-subscription-name"}}}""")]
    [InlineData("""{"method":"tools/call","params":{"arguments":{"resourceId":"/subscriptions/0000000a-000b-000c-000d-00000000000ex"}}}""")]
    [InlineData("""{"method":"tools/call","params":{"name":"list"}}""")]
    [InlineData("""[{"method":"tools/call"}]""")]
    [InlineData("not json")]
    public void GetSubscriptionId_ReturnsNullWithoutSubscription(string json) =>
        Assert.Null(ToolCallSubscriptionReader.GetSubscriptionId(json));
}
