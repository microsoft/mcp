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
    public void Serialization_PreservesNullResultReferences()
    {
        var sms = JsonSerializer.Deserialize("""{"results":null}""", CommunicationJsonContext.Default.SmsSendCommandResult);
        Assert.NotNull(sms);
        var smsPayload = JsonSerializer.SerializeToElement(sms, CommunicationJsonContext.Default.SmsSendCommandResult);
        Assert.Equal(JsonValueKind.Null, smsPayload.GetProperty("results").ValueKind);

        var email = JsonSerializer.Deserialize("""{"result":null}""", CommunicationJsonContext.Default.EmailSendCommandResult);
        Assert.NotNull(email);
        var emailPayload = JsonSerializer.SerializeToElement(email, CommunicationJsonContext.Default.EmailSendCommandResult);
        Assert.Equal(JsonValueKind.Null, emailPayload.GetProperty("result").ValueKind);
    }

    [Fact]
    public void EmailSerialization_PreservesNullAndEmptyFields()
    {
        var email = JsonSerializer.Deserialize("""{"messageId":null,"status":null}""", CommunicationJsonContext.Default.EmailSendResult);
        Assert.NotNull(email);
        var nullPayload = JsonSerializer.SerializeToElement(email, CommunicationJsonContext.Default.EmailSendResult);
        Assert.Equal(JsonValueKind.Null, nullPayload.GetProperty("messageId").ValueKind);
        Assert.Equal(JsonValueKind.Null, nullPayload.GetProperty("status").ValueKind);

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
