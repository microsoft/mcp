// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Buffers;
using System.Text.Json;
using Azure.Mcp.Tools.AppLens.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;
using Xunit;

namespace Azure.Mcp.Tools.AppLens.Tests.Services;

public class AppLensSignalRSerializationTests
{
    [Fact]
    public void SendMessage_PreservesRequestWireContract()
    {
        var request = new ChatMessageRequestBody
        {
            SessionId = "session",
            ResourceId = "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Web/sites/app",
            UserId = "user",
            Message = "Why is my app slow?",
            ResourceKind = "app",
            StartTime = "",
            EndTime = "",
            IsDiagnosticsCall = true,
            ClientName = "AzureMCP"
        };
        var serializedRequest = JsonSerializer.Serialize(request, AppLensSignalRJsonContext.Default.ChatMessageRequestBody);
        var options = new JsonHubProtocolOptions();
        options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, AppLensSignalRJsonContext.Default);
        var protocol = new JsonHubProtocol(Microsoft.Extensions.Options.Options.Create(options));
        var output = new ArrayBufferWriter<byte>();

        protocol.WriteMessage(new InvocationMessage("sendMessage", [serializedRequest]), output);

        // SignalR frames end in a record separator; the argument remains a JSON string.
        using var invocation = JsonDocument.Parse(output.WrittenMemory[..^1]);
        Assert.Equal("sendMessage", invocation.RootElement.GetProperty("target").GetString());
        var argument = Assert.Single(invocation.RootElement.GetProperty("arguments").EnumerateArray());
        using var payload = JsonDocument.Parse(argument.GetString()!);
        Assert.Equal(
            ["sessionId", "resourceId", "resourceKind", "userId", "message", "isClearChatRequest",
                "startTime", "endTime", "isDiagnosticsCall", "isCaseSubmission", "workflowUserInputs",
                "clientName", "userPreferredLocale"],
            payload.RootElement.EnumerateObject().Select(property => property.Name));
        Assert.Equal(request.ResourceId, payload.RootElement.GetProperty("resourceId").GetString());
        Assert.Equal(request.Message, payload.RootElement.GetProperty("message").GetString());
        Assert.False(payload.RootElement.GetProperty("isClearChatRequest").GetBoolean());
        Assert.False(payload.RootElement.GetProperty("isCaseSubmission").GetBoolean());
        Assert.True(payload.RootElement.GetProperty("isDiagnosticsCall").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("workflowUserInputs").ValueKind);
        Assert.Equal(JsonValueKind.Null, payload.RootElement.GetProperty("userPreferredLocale").ValueKind);

        using var resolvedPayload = JsonDocument.Parse(JsonSerializer.Serialize(request, options.PayloadSerializerOptions));
        Assert.Equal(JsonValueKind.Null, resolvedPayload.RootElement.GetProperty("workflowUserInputs").ValueKind);
        Assert.False(resolvedPayload.RootElement.GetProperty("isCaseSubmission").GetBoolean());
    }

    [Fact]
    public void MessageReceived_DeserializesNullsAndDefaultValues()
    {
        const string response = """
            {
                "sessionId": "session",
                "message": {
                    "id": "message",
                    "displayMessage": "Diagnostic insight",
                    "message": "Diagnostic insight",
                    "messageSource": 0,
                    "timestamp": 0,
                    "messageDisplayDate": "",
                    "renderingType": 0,
                    "userFeedback": null,
                    "status": 0
                },
                "responseStatus": 0,
                "suggestedPrompts": [],
                "debugTrace": null,
                "responseType": 1,
                "error": null
            }
            """;

        var result = ChatMessageResponseBody.FromJson(response);

        Assert.Equal("session", result.SessionId);
        Assert.Equal("Diagnostic insight", result.Message.Message);
        Assert.Equal(MessageSource.User, result.Message.MessageSource);
        Assert.Equal(0, result.Message.Timestamp);
        Assert.Equal(QueryResponseStatus.InProgress, result.ResponseStatus);
        Assert.Equal(MessageResponseType.SystemMessage, result.ResponseType);
        Assert.Null(result.Error);
        Assert.Null(result.DebugTrace);
        Assert.Null(result.Message.UserFeedback);
        Assert.Empty(result.SuggestedPrompts);

        using var serialized = JsonDocument.Parse(
            JsonSerializer.Serialize(result, AppLensSignalRJsonContext.Default.ChatMessageResponseBody));
        Assert.Equal(JsonValueKind.Null, serialized.RootElement.GetProperty("error").ValueKind);
        Assert.Equal(0, serialized.RootElement.GetProperty("message").GetProperty("timestamp").GetInt64());
        Assert.Equal(0, serialized.RootElement.GetProperty("responseStatus").GetInt32());
    }
}
