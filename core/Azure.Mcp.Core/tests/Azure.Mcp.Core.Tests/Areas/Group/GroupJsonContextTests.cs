// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Core.Areas.Group.Commands;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Group;

public class GroupJsonContextTests
{
    [Fact]
    public void Serialize_OmitsNullButRetainsFalseAndZero()
    {
        // Group's current result models contain only strings; reuse its options for a value-type probe.
        var context = new GroupSerializationSampleJsonContext(new JsonSerializerOptions(GroupJsonContext.Default.Options));
        var payload = JsonSerializer.SerializeToElement(
            new GroupSerializationSample(null, false, 0), context.GroupSerializationSample);

        Assert.False(payload.TryGetProperty("optionalValue", out _));
        Assert.False(payload.GetProperty("enabled").GetBoolean());
        Assert.Equal(0, payload.GetProperty("count").GetInt32());
    }
}
