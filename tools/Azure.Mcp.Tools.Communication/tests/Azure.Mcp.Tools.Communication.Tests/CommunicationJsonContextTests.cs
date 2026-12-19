// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.Communication.Models;
using Xunit;

namespace Azure.Mcp.Tools.Communication.Tests;

public sealed class CommunicationJsonContextTests
{
    [Fact]
    public void SmsSerialization_PreservesNullNullableFields()
    {
        var smsPayload = JsonSerializer.SerializeToElement(
            new SmsResult(null, null, false, 0, null),
            CommunicationJsonContext.Default.SmsResult);

        Assert.Equal(["messageId", "to", "successful", "httpStatusCode", "errorMessage"],
            smsPayload.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(JsonValueKind.Null, smsPayload.GetProperty("messageId").ValueKind);
        Assert.Equal(JsonValueKind.Null, smsPayload.GetProperty("to").ValueKind);
        Assert.Equal(JsonValueKind.Null, smsPayload.GetProperty("errorMessage").ValueKind);
        Assert.False(smsPayload.GetProperty("successful").GetBoolean());
        Assert.Equal(0, smsPayload.GetProperty("httpStatusCode").GetInt32());
    }

    [Fact]
    public void EmailSerialization_PreservesDefaultEmptyFields()
    {
        var emptyPayload = JsonSerializer.SerializeToElement(new EmailSendResult(), CommunicationJsonContext.Default.EmailSendResult);
        Assert.Equal("", emptyPayload.GetProperty("messageId").GetString());
        Assert.Equal("", emptyPayload.GetProperty("status").GetString());
    }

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
