// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Fabric.Mcp.Tools.OneLake.Commands.File;
using Fabric.Mcp.Tools.OneLake.Commands.Settings;
using Fabric.Mcp.Tools.OneLake.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Models;

public sealed class OneLakeJsonContextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlobListResult_OmitsNullsAndPreservesDefaultsAndExplicitNames(bool minimal)
    {
        var typeInfo = minimal
            ? MinimalJsonContext.Default.BlobListCommandResult
            : OneLakeJsonContext.Default.BlobListCommandResult;
        var result = new BlobListCommand.BlobListCommandResult(
            [new OneLakeFileInfo { Name = "empty.txt", Size = 0, ETag = "etag-value" }], "", null);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, typeInfo).Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var output = document.RootElement;
        Assert.Equal(["files", "basePath"], output.EnumerateObject().Select(static property => property.Name));
        var file = output.GetProperty("files")[0];
        Assert.False(file.GetProperty("isDirectory").GetBoolean());
        Assert.Equal(0, file.GetProperty("size").GetInt64());
        Assert.Equal("etag-value", file.GetProperty("etag").GetString());
        Assert.False(file.TryGetProperty("lastModified", out _));
        Assert.False(file.TryGetProperty("contentType", out _));

        var rawOutput = JsonSerializer.SerializeToElement(
            new BlobListCommand.BlobListCommandResult(null, null, "<raw />"), typeInfo);
        Assert.Equal(["rawResponse"], rawOutput.EnumerateObject().Select(static property => property.Name));

        var schema = typeInfo.GetJsonSchemaAsNode();
        Assert.Equal(["files", "basePath", "rawResponse"],
            schema["properties"]!.AsObject().Select(static property => property.Key));
        var fileProperties = schema["properties"]!["files"]!["items"]!["properties"]!.AsObject();
        Assert.Contains("etag", fileProperties.Select(static property => property.Key));
        Assert.DoesNotContain("eTag", fileProperties.Select(static property => property.Key));
    }

    [Fact]
    public void SettingsResult_OmitsNestedNullsButKeepsZeroRetention()
    {
        var result = new SettingsGetCommand.SettingsGetCommandResult(new OneLakeSettings
        {
            ImmutabilityPolicies = [new ImmutabilityPolicy { RetentionDays = 0 }]
        });

        var output = JsonSerializer.SerializeToElement(result, OneLakeJsonContext.Default.SettingsGetCommandResult);

        var settings = output.GetProperty("settings");
        Assert.Equal(["immutabilityPolicies"], settings.EnumerateObject().Select(static property => property.Name));
        var policy = settings.GetProperty("immutabilityPolicies")[0];
        Assert.Equal(["retentionDays"], policy.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(0, policy.GetProperty("retentionDays").GetInt32());
    }
}
