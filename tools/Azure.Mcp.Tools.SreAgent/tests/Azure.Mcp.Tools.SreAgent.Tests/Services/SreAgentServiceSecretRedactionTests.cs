// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.SreAgent.Commands;
using Azure.Mcp.Tools.SreAgent.Models;
using Azure.Mcp.Tools.SreAgent.Services;
using Xunit;

namespace Azure.Mcp.Tools.SreAgent.Tests.Services;

/// <summary>
/// Verifies that <see cref="SreAgentService.RedactSecretsInPlace"/> and
/// <see cref="SreAgentService.SanitizeForErrorMessage"/> strip credentials before
/// connector ExtendedProperties or upstream error bodies leave the service.
/// </summary>
public class SreAgentServiceSecretRedactionTests
{
    [Fact]
    public void RedactSecretsInPlace_RedactsTopLevelBearerToken()
    {
        var properties = new Dictionary<string, object>
        {
            ["type"] = "http",
            ["endpoint"] = "https://example.com/mcp",
            ["bearerToken"] = "supersecret-token-value",
        };

        SreAgentService.RedactSecretsInPlace(properties);

        Assert.Equal("***", properties["bearerToken"]);
        Assert.Equal("https://example.com/mcp", properties["endpoint"]);
        Assert.Equal("http", properties["type"]);
    }

    [Theory]
    [InlineData("apiKey")]
    [InlineData("ApiKey")]
    [InlineData("APIKEY")]
    [InlineData("api_key")]
    [InlineData("x-api-key")]
    [InlineData("X-API-KEY")]
    [InlineData("bearer_token")]
    [InlineData("password")]
    [InlineData("secret")]
    [InlineData("clientSecret")]
    [InlineData("client_secret")]
    [InlineData("accessToken")]
    [InlineData("access_token")]
    [InlineData("refreshToken")]
    [InlineData("refresh_token")]
    [InlineData("token")]
    [InlineData("authorization")]
    public void RedactSecretsInPlace_RedactsCommonSecretKeys(string key)
    {
        var properties = new Dictionary<string, object> { [key] = "the-secret" };

        SreAgentService.RedactSecretsInPlace(properties);

        Assert.Equal("***", properties[key]);
    }

    [Fact]
    public void RedactSecretsInPlace_RedactsSecretsInsideStringMap()
    {
        // Mirrors ConnectorsCreateMcpCommand, where --headers/--envs are parsed into Dictionary<string, string>.
        var headers = new Dictionary<string, string>
        {
            ["Authorization"] = "Bearer supersecret",
            ["x-api-key"] = "key-value",
            ["X-Trace"] = "abc",
        };
        var properties = new Dictionary<string, object>
        {
            ["headers"] = headers,
            ["envs"] = new Dictionary<string, string> { ["API_KEY"] = "env-secret", ["REGION"] = "eastus" },
        };

        SreAgentService.RedactSecretsInPlace(properties);

        var redactedHeaders = Assert.IsType<Dictionary<string, string>>(properties["headers"]);
        Assert.Equal("***", redactedHeaders["Authorization"]);
        Assert.Equal("***", redactedHeaders["x-api-key"]);
        Assert.Equal("abc", redactedHeaders["X-Trace"]);
        var redactedEnvs = Assert.IsType<Dictionary<string, string>>(properties["envs"]);
        Assert.Equal("***", redactedEnvs["API_KEY"]);
        Assert.Equal("eastus", redactedEnvs["REGION"]);
        // The caller-owned map is left untouched.
        Assert.Equal("Bearer supersecret", headers["Authorization"]);
    }

    [Fact]
    public void RedactSecretsInPlace_RedactsSecretsInsideJsonArrays()
    {
        var json = """
        {
          "servers": [ { "name": "a", "apiKey": "k1" }, [ { "client_secret": "k2" } ] ],
          "args": [ "--verbose", "--port", "8080" ]
        }
        """;
        var root = JsonDocument.Parse(json).RootElement;
        var properties = new Dictionary<string, object>
        {
            ["servers"] = root.GetProperty("servers"),
            ["args"] = root.GetProperty("args"),
        };

        SreAgentService.RedactSecretsInPlace(properties);

        var servers = Assert.IsType<List<object>>(properties["servers"]);
        var first = Assert.IsType<Dictionary<string, object>>(servers[0]);
        Assert.Equal("***", first["apiKey"]);
        Assert.Equal("a", first["name"].ToString());
        var nested = Assert.IsType<List<object>>(servers[1]);
        Assert.Equal("***", Assert.IsType<Dictionary<string, object>>(nested[0])["client_secret"]);

        // Arrays of primitives are returned unchanged.
        Assert.IsType<JsonElement>(properties["args"]);
    }

    [Fact]
    public void RedactSecretsInPlace_RedactedConnector_SerializesWithSourceGeneratedContext()
    {
        var root = JsonDocument.Parse("""{ "items": [ { "token": "t", "id": 1 } ] }""").RootElement;
        var connector = new AgentConnector
        {
            Name = "c1",
            ExtendedProperties = new Dictionary<string, object>
            {
                ["headers"] = new Dictionary<string, string> { ["Authorization"] = "Bearer secret" },
                ["items"] = root.GetProperty("items"),
            },
        };

        SreAgentService.RedactSecretsInPlace(connector.ExtendedProperties);
        var serialized = JsonSerializer.Serialize(connector, SreAgentJsonContext.Default.AgentConnector);

        Assert.DoesNotContain("secret", serialized);
        Assert.DoesNotContain("\"t\"", serialized);
        Assert.Contains("\"id\":1", serialized);
    }

    [Fact]
    public void RedactSecretsInPlace_RedactsAuthorizationInsideHeadersDictionary()
    {
        var properties = new Dictionary<string, object>
        {
            ["type"] = "http",
            ["headers"] = new Dictionary<string, object>
            {
                ["Authorization"] = "Basic dXNlcjpwYXNz",
                ["X-Trace"] = "abc",
            },
        };

        SreAgentService.RedactSecretsInPlace(properties);

        var headers = Assert.IsType<Dictionary<string, object>>(properties["headers"]);
        Assert.Equal("***", headers["Authorization"]);
        Assert.Equal("abc", headers["X-Trace"]);
    }

    [Fact]
    public void RedactSecretsInPlace_RedactsAuthorizationInsideHeadersJsonElement()
    {
        // Simulates the deserialized shape coming back from ARM, where nested objects
        // arrive as JsonElement values rather than Dictionary<string, object>.
        var json = """
        {
          "type": "http",
          "headers": { "Authorization": "Bearer supersecret", "X-Trace": "abc" }
        }
        """;
        var element = JsonDocument.Parse(json).RootElement;
        var properties = new Dictionary<string, object>
        {
            ["type"] = element.GetProperty("type").GetString()!,
            ["headers"] = element.GetProperty("headers"),
        };

        SreAgentService.RedactSecretsInPlace(properties);

        var headers = Assert.IsType<Dictionary<string, object>>(properties["headers"]);
        Assert.Equal("***", headers["Authorization"]);
        Assert.Equal("abc", headers["X-Trace"]?.ToString());
    }

    [Fact]
    public void RedactSecretsInPlace_NullOrEmpty_NoOp()
    {
        SreAgentService.RedactSecretsInPlace(null);
        var empty = new Dictionary<string, object>();
        SreAgentService.RedactSecretsInPlace(empty);
        Assert.Empty(empty);
    }

    [Fact]
    public void SanitizeForErrorMessage_RedactsBearerTokenInJsonBody()
    {
        var body = """{"error":{"code":"BadRequest","message":"invalid"},"properties":{"bearerToken":"supersecret-token-value","endpoint":"https://x"}}""";

        var scrubbed = SreAgentService.SanitizeForErrorMessage(body, 1000);

        Assert.DoesNotContain("supersecret-token-value", scrubbed);
        Assert.Contains("\"bearerToken\":\"***\"", scrubbed);
        Assert.Contains("\"endpoint\":\"https://x\"", scrubbed);
    }

    [Theory]
    [InlineData("\"password\":\"hunter2\"")]
    [InlineData("\"apiKey\":\"pd-abcdef\"")]
    [InlineData("\"clientSecret\":\"abc.def.ghi\"")]
    [InlineData("\"accessToken\":\"eyJ.payload.sig\"")]
    [InlineData("\"refreshToken\":\"rt-12345\"")]
    [InlineData("\"bearer_token\":\"bt-12345\"")]
    [InlineData("\"x-api-key\":\"xk-12345\"")]
    public void SanitizeForErrorMessage_RedactsAssortedSecretJsonValues(string snippet)
    {
        var body = "{\"properties\":{" + snippet + "}}";

        var scrubbed = SreAgentService.SanitizeForErrorMessage(body, 1000);

        Assert.DoesNotContain(snippet, scrubbed);
        Assert.Contains("\"***\"", scrubbed);
    }

    [Fact]
    public void SanitizeForErrorMessage_RedactsAuthorizationHeaderInJson()
    {
        var body = """{"headers":{"Authorization":"Bearer eyJabc.def.ghi"}}""";

        var scrubbed = SreAgentService.SanitizeForErrorMessage(body, 1000);

        Assert.DoesNotContain("eyJabc.def.ghi", scrubbed);
        Assert.Contains("\"Authorization\":\"***\"", scrubbed);
    }

    [Fact]
    public void SanitizeForErrorMessage_RedactsRawAuthorizationHeaderForm()
    {
        var body = "Authorization: Bearer eyJabc.def.ghi";

        var scrubbed = SreAgentService.SanitizeForErrorMessage(body, 1000);

        Assert.DoesNotContain("eyJabc.def.ghi", scrubbed);
        Assert.Contains("***", scrubbed);
    }

    [Fact]
    public void SanitizeForErrorMessage_TruncatesAfterRedaction()
    {
        var body = new string('a', 500) + "\"bearerToken\":\"supersecret\"";

        var scrubbed = SreAgentService.SanitizeForErrorMessage(body, 100);

        Assert.True(scrubbed.Length <= 103); // 100 + "..."
        Assert.DoesNotContain("supersecret", scrubbed);
    }

    [Fact]
    public void SanitizeForErrorMessage_EmptyOrNull_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, SreAgentService.SanitizeForErrorMessage(null, 100));
        Assert.Equal(string.Empty, SreAgentService.SanitizeForErrorMessage(string.Empty, 100));
    }
}
