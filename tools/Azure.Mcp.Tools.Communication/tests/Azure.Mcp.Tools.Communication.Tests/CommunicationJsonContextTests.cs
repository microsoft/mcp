// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Schema;
using Xunit;

namespace Azure.Mcp.Tools.Communication.Tests;

public sealed class CommunicationJsonContextTests
{
    [Fact]
    public void SmsSchema_UsesCamelCaseAndPreservesValueTypes()
    {
        var schema = CommunicationJsonContext.Default.SmsSendCommandResult.GetJsonSchemaAsNode();
        var result = schema["properties"]!["results"]!["items"]!;
        Assert.Equal(["messageId", "to", "successful", "httpStatusCode", "errorMessage"],
            result["properties"]!.AsObject().Select(static property => property.Key));
        Assert.Equal("boolean", result["properties"]!["successful"]!["type"]!.GetValue<string>());
        Assert.Equal("integer", result["properties"]!["httpStatusCode"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public void EmailSchema_PreservesResultWrapperAndCamelCaseProperties()
    {
        var schema = CommunicationJsonContext.Default.EmailSendCommandResult.GetJsonSchemaAsNode();
        Assert.Equal(["result"], schema["properties"]!.AsObject().Select(static property => property.Key));
        Assert.Equal(["messageId", "status"],
            schema["properties"]!["result"]!["properties"]!.AsObject().Select(static property => property.Key));
    }
}
