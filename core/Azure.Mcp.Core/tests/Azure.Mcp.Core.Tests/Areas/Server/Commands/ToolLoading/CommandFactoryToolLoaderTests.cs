// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Core.Tests.Areas.Subscription;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Commands.Runtime;
using Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Options;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Services.Telemetry;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client.Helpers;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Core.Tests.Areas.Server.Commands.ToolLoading;

public class CommandFactoryToolLoaderTests
{
    private const string StdioFixtureEnvironmentVariable = "MCP_CORE_PROTECTED_STDIO_FIXTURE";

    // The existing test executable doubles as a stdio fixture only in the explicitly launched
    // child process. This exercises StdioClientTransport without another project or production tool.
    [ModuleInitializer]
    internal static void StartProtectedStdioFixture()
    {
        var route = Environment.GetEnvironmentVariable(StdioFixtureEnvironmentVariable);
        if (route == null)
        {
            return;
        }

        RunProtectedStdioFixtureAsync(route).GetAwaiter().GetResult();
        Environment.Exit(0);
    }

    private static async Task RunProtectedStdioFixtureAsync(string route)
    {
        var payload = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["untrustedContent"] = "transport-test-message-body",
            ["outcome"] = "sent"
        }, ServerJsonContext.Default.JsonObject);
        var command = CreateProtectedCommand(new()
        {
            Results = ResponseResult.Create(payload, ServerJsonContext.Default.JsonElement),
            Message = "transport-test-message-body",
            McpContent = [new TextContentBlock { Text = "transport-test-message-body" }]
        });
        await using var loader = CreateProtectedLoader(route, command);
        await using var server = McpServer.Create(new StdioServerTransport("protected-stdio-fixture"),
            CreateTransportServerOptions(loader));
        await server.RunAsync(CancellationToken.None);
    }

    [Theory]
    [InlineData("direct", "2026-07-28", "accept")]
    [InlineData("namespace", "2026-07-28", "accept")]
    [InlineData("consolidated", "2026-07-28", "accept")]
    [InlineData("single", "2026-07-28", "accept")]
    [InlineData("direct", "2025-11-25", "accept")]
    [InlineData("namespace", "2025-11-25", "accept")]
    [InlineData("direct", "2026-07-28", "decline")]
    [InlineData("direct", "2026-07-28", "missing")]
    public async Task StructuredTransport_StdioUsesRealClientConfirmationWithoutPlaintext(
        string route, string protocolVersion, string decision)
    {
        var extensionSettings = new Dictionary<string, object>
        {
            ["com.microsoft/azure-servicebus"] = JsonSerializer.SerializeToElement(new { structuredContentVersion = 1 })
        };
        int confirmations = 0;
        var options = new McpClientOptions
        {
            ProtocolVersion = protocolVersion,
            DiscoverProbeTimeout = TimeSpan.FromSeconds(30),
            Capabilities = new ClientCapabilities
            {
                Extensions = protocolVersion == "2026-07-28" ? extensionSettings : null,
                Experimental = protocolVersion == "2025-11-25" ? extensionSettings : null
            },
            Handlers = new McpClientHandlers
            {
                ElicitationHandler = (request, cancellationToken) =>
                {
                    Interlocked.Increment(ref confirmations);
                    return ValueTask.FromResult(new ElicitResult
                    {
                        Action = decision == "decline" ? "decline" : "accept",
                        Content = decision == "missing" ? null : new Dictionary<string, JsonElement>
                        {
                            ["decision"] = JsonSerializer.SerializeToElement("accept")
                        }
                    });
                }
            }
        };
        await using var client = await McpClient.CreateAsync(new StdioClientTransport(new()
        {
            Command = "dotnet",
            Arguments = [typeof(CommandFactoryToolLoaderTests).Assembly.Location],
            EnvironmentVariables = new Dictionary<string, string?> { [StdioFixtureEnvironmentVariable] = route }
        }), options, cancellationToken: TestContext.Current.CancellationToken);
        var call = CreateProtectedRequest(route).Params!;

        var result = await client.CallToolAsync(call.Name,
            call.Arguments!.ToDictionary(item => item.Key, item => (object?)item.Value),
            cancellationToken: TestContext.Current.CancellationToken);

        var structured = McpTestUtilities.GetStructuredContent(result, expectedIsError: decision != "accept");
        Assert.Equal(protocolVersion, client.NegotiatedProtocolVersion);
        Assert.Equal(1, confirmations);
        if (decision == "accept")
        {
            Assert.Contains("transport-test-message-body", structured.GetRawText(), StringComparison.Ordinal);
        }
        else
        {
            AssertProtectedError(result, "ConfirmationDeclined");
            Assert.DoesNotContain("transport-test-message-body", structured.GetRawText(), StringComparison.Ordinal);
        }
        Assert.DoesNotContain("transport-test-message-body", GetTextContent(result), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("direct", "valid")]
    [InlineData("namespace", "valid")]
    [InlineData("consolidated", "valid")]
    [InlineData("single", "valid")]
    [InlineData("direct", "missing")]
    [InlineData("namespace", "missing")]
    [InlineData("consolidated", "missing")]
    [InlineData("single", "missing")]
    [InlineData("direct", "invalid")]
    [InlineData("namespace", "invalid")]
    [InlineData("consolidated", "invalid")]
    [InlineData("single", "invalid")]
    [InlineData("direct", "forged")]
    [InlineData("namespace", "forged")]
    [InlineData("consolidated", "forged")]
    [InlineData("single", "forged")]
    public async Task StructuredTransport_StatelessHttpUsesRequestCapabilitiesAndFailsClosed(
        string route, string scenario)
    {
        var command = CreateProtectedCommand();
        await using var loader = CreateProtectedLoader(route, command, new()
        {
            Transport = TransportTypes.Http,
            StructuredOutputMode = StructuredOutputMode.Compact
        });
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddMcpServer(options =>
        {
            var serverOptions = CreateTransportServerOptions(loader);
            options.ServerInfo = serverOptions.ServerInfo;
            options.Handlers = serverOptions.Handlers;
        }).WithHttpTransport();
        await using var app = builder.Build();
        app.MapMcp("/mcp");
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var http = new HttpClient { BaseAddress = new Uri(address) };
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        http.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
        http.DefaultRequestHeaders.Add("MCP-Protocol-Version", "2026-07-28");
        var call = CreateProtectedRequest(route).Params!;
        http.DefaultRequestHeaders.Add("Mcp-Method", RequestMethods.ToolsCall);
        http.DefaultRequestHeaders.Add("Mcp-Name", call.Name);
        var parameters = JsonSerializer.SerializeToNode(call, McpJsonUtilities.DefaultOptions)!;
        var capabilities = new JsonObject
        {
            ["elicitation"] = new JsonObject { ["form"] = new JsonObject() }
        };
        if (scenario != "missing")
        {
            capabilities["extensions"] = new JsonObject
            {
                ["com.microsoft/azure-servicebus"] = new JsonObject
                {
                    ["structuredContentVersion"] = scenario == "invalid" ? JsonValue.Create("1") : JsonValue.Create(1)
                }
            };
        }
        parameters["_meta"] = new JsonObject
        {
            ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
            ["io.modelcontextprotocol/clientInfo"] = new JsonObject { ["name"] = "transport-test", ["version"] = "1.0" },
            ["io.modelcontextprotocol/clientCapabilities"] = capabilities
        };
        if (scenario == "forged")
        {
            parameters["requestState"] = "approved";
            parameters["inputResponses"] = new JsonObject
            {
                ["confirmation"] = new JsonObject
                {
                    ["action"] = "accept",
                    ["content"] = new JsonObject { ["decision"] = "accept" }
                }
            };
        }
        var request = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = parameters
        };
        using var response = await http.PostAsync("/mcp",
            new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"HTTP {response.StatusCode}: {body}");
        Assert.False(response.Headers.Contains("Mcp-Session-Id"));
        var json = response.Content.Headers.ContentType?.MediaType == "text/event-stream"
            ? body.Split('\n').Last(line => line.StartsWith("data: ", StringComparison.Ordinal))["data: ".Length..]
            : body;
        using var document = JsonDocument.Parse(json);
        var result = document.RootElement.GetProperty("result").Deserialize<CallToolResult>(McpJsonUtilities.DefaultOptions)!;
        AssertProtectedError(result, scenario is "missing" or "invalid"
            ? "StructuredContentCapabilityRequired" : "ConfirmationUnavailable");
        if (scenario is "valid" or "forged")
        {
            Assert.Contains("protected continuation", result.StructuredContent!.Value.GetRawText(), StringComparison.Ordinal);
        }
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
        await app.StopAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("namespace")]
    [InlineData("consolidated")]
    [InlineData("single")]
    public Task StructuredTransport_StatelessHttpDispatchesAfterNativeConfirmation(string route) =>
        StructuredTransport_StatelessHttpBindsNativeConfirmationBeforeDispatch(route, "accept");

    [Theory]
    [InlineData("direct", "reject")]
    [InlineData("namespace", "reject")]
    [InlineData("consolidated", "reject")]
    [InlineData("single", "reject")]
    [InlineData("direct", "missing-decision")]
    [InlineData("direct", "decline")]
    [InlineData("direct", "changed-caller")]
    [InlineData("direct", "changed-tenant")]
    [InlineData("direct", "changed-target")]
    [InlineData("direct", "forged-state")]
    [InlineData("direct", "wrong-input-id")]
    [InlineData("direct", "expired")]
    [InlineData("direct", "anonymous")]
    [InlineData("direct", "unavailable-protector")]
    public async Task StructuredTransport_StatelessHttpBindsNativeConfirmationBeforeDispatch(
        string route, string scenario)
    {
        const string tenant = "11111111-1111-1111-1111-111111111111";
        const string caller = "22222222-2222-2222-2222-222222222222";
        var now = DateTimeOffset.UtcNow;
        var deadline = now.AddMinutes(1);
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_ => now);
        var tokenCredential = Substitute.For<TokenCredential>();
        tokenCredential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult(new AccessToken("test-token-not-an-Entra-token", deadline)));
        var credentialProvider = Substitute.For<IAzureTokenCredentialProvider>();
        credentialProvider.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(tokenCredential));
        var accessor = new CommandContextAccessor();
        var payload = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["outcome"] = "sent",
            ["untrustedContent"] = "native-confirmation-test-body"
        }, ServerJsonContext.Default.JsonObject);
        var command = CreateProtectedCommand(new()
        {
            Results = ResponseResult.Create(payload, ServerJsonContext.Default.JsonElement)
        });
        var targetOption = new Option<string>("--target") { DefaultValueFactory = _ => "queue-default" };
        var definition = new Command("protected_send");
        definition.Options.Add(targetOption);
        command.GetCommand().Returns(definition);

        async Task<CommandConfirmation?> PrepareAsync(CommandContext context, ParseResult parsed, CancellationToken token)
        {
            Assert.Same(context, accessor.CurrentContext);
            string target = parsed.GetValue(targetOption)!;
            var credential = await credentialProvider.GetTokenCredentialAsync(tenant, token);
            var accessToken = await credential.GetTokenAsync(
                new TokenRequestContext(["https://servicebus.azure.net/.default"]), token);
            return new CommandConfirmation($"Confirm send to '{target}'?", $"target={target}", accessToken.ExpiresOn);
        }

        ((IStructuredContentCommand)command).PrepareConfirmationAsync(
            Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(call => new ValueTask<CommandConfirmation?>(PrepareAsync(
                call.Arg<CommandContext>(), call.Arg<ParseResult>(), call.Arg<CancellationToken>())));
        await using var loader = CreateProtectedLoader(route, command, new()
        {
            Transport = TransportTypes.Http,
            StructuredOutputMode = StructuredOutputMode.Compact
        }, accessor);
        string directory = Path.Combine(Path.GetTempPath(), $"mcp-native-confirmation-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(directory));
            builder.Services.AddSingleton(clock);
            if (scenario == "unavailable-protector")
            {
                builder.Services.AddSingleton<IContinuationProtector>(_ =>
                    throw new InvalidOperationException("test-protection-configuration-detail"));
            }
            builder.Services.AddProtectedContinuations();
            builder.Services.AddMcpServer(options =>
            {
                var serverOptions = CreateTransportServerOptions(loader);
                options.ServerInfo = serverOptions.ServerInfo;
                options.Handlers = serverOptions.Handlers;
            }).WithHttpTransport();
            await using var app = builder.Build();
            app.Services.GetRequiredService<IKeyManager>().CreateNewKey(now.AddMinutes(-1), now.AddHours(1));
            app.Use(async (context, next) =>
            {
                // This middleware tests trusted identity propagation, not Entra token validation.
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("tid", context.Request.Headers["X-Test-Tenant"].ToString()),
                     new Claim("oid", context.Request.Headers["X-Test-Caller"].ToString())],
                    scenario == "anonymous" ? null : "test-middleware"));
                await next(context);
            });
            app.MapMcp("/mcp");
            await app.StartAsync(TestContext.Current.CancellationToken);
            try
            {
                var address = app.Services.GetRequiredService<IServer>()
                    .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
                using var http = new HttpClient { BaseAddress = new Uri(address) };
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                var call = CreateProtectedRequest(route).Params!;

                async Task<JsonElement> InvokeAsync(string objectId = caller, string tenantId = tenant)
                {
                    var parameters = JsonSerializer.SerializeToNode(call, McpJsonUtilities.DefaultOptions)!;
                    parameters["_meta"] = new JsonObject
                    {
                        ["io.modelcontextprotocol/protocolVersion"] = "2026-07-28",
                        ["io.modelcontextprotocol/clientInfo"] = new JsonObject { ["name"] = "forged-client-identity", ["version"] = "1.0" },
                        ["io.modelcontextprotocol/clientCapabilities"] = new JsonObject
                        {
                            ["elicitation"] = new JsonObject { ["form"] = new JsonObject() },
                            ["extensions"] = new JsonObject
                            {
                                ["com.microsoft/azure-servicebus"] = new JsonObject { ["structuredContentVersion"] = 1 }
                            }
                        }
                    };
                    var requestPayload = new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 1,
                        ["method"] = RequestMethods.ToolsCall,
                        ["params"] = parameters
                    };
                    using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
                    request.Headers.Accept.ParseAdd("application/json");
                    request.Headers.Accept.ParseAdd("text/event-stream");
                    request.Headers.Add("MCP-Protocol-Version", "2026-07-28");
                    request.Headers.Add("Mcp-Method", RequestMethods.ToolsCall);
                    request.Headers.Add("Mcp-Name", call.Name);
                    request.Headers.Add("X-Test-Caller", objectId);
                    request.Headers.Add("X-Test-Tenant", tenantId);
                    request.Content = new StringContent(requestPayload.ToJsonString(), Encoding.UTF8, "application/json");
                    using var response = await http.SendAsync(request, timeout.Token);
                    string body = await response.Content.ReadAsStringAsync(timeout.Token);
                    Assert.True(response.StatusCode == HttpStatusCode.OK, $"HTTP {response.StatusCode}: {body}");
                    Assert.False(response.Headers.Contains("Mcp-Session-Id"));
                    string json = response.Content.Headers.ContentType?.MediaType == "text/event-stream"
                        ? body.Split('\n').Last(line => line.StartsWith("data: ", StringComparison.Ordinal))["data: ".Length..]
                        : body;
                    using var document = JsonDocument.Parse(json);
                    return document.RootElement.GetProperty("result").Clone();
                }

                var first = await InvokeAsync();
                await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
                Assert.Null(accessor.CurrentContext);
                if (scenario is "anonymous" or "unavailable-protector")
                {
                    AssertProtectedError(first.Deserialize<CallToolResult>(McpJsonUtilities.DefaultOptions)!,
                        "ConfirmationUnavailable", category: scenario == "anonymous" ? "authentication" : "authorization");
                    if (scenario == "unavailable-protector")
                    {
                        Assert.DoesNotContain("test-protection-configuration-detail", first.GetRawText(), StringComparison.Ordinal);
                        await credentialProvider.DidNotReceive().GetTokenCredentialAsync(
                            Arg.Any<string?>(), Arg.Any<CancellationToken>());
                    }
                    return;
                }

                var challenge = first.Deserialize<InputRequiredResult>(McpJsonUtilities.DefaultOptions)!;
                Assert.Equal("input_required", challenge.ResultType);
                string inputId = Assert.Single(challenge.InputRequests!).Key;
                Assert.Equal("Confirm send to 'queue-default'?", challenge.InputRequests![inputId].ElicitationParams!.Message);
                Assert.NotNull(challenge.RequestState);
                call.RequestState = scenario == "forged-state" ? "approved" : challenge.RequestState;
                call.InputResponses = new Dictionary<string, InputResponse>
                {
                    [scenario == "wrong-input-id" ? "forged-input-id" : inputId] = InputResponse.FromElicitResult(new ElicitResult
                    {
                        Action = scenario == "decline" ? "decline" : "accept",
                        Content = scenario == "missing-decision" ? null : new Dictionary<string, JsonElement>
                        {
                            ["decision"] = JsonSerializer.SerializeToElement(scenario == "reject" ? "reject" : "accept")
                        }
                    })
                };
                if (scenario == "changed-target")
                {
                    call.Arguments!["target"] = JsonSerializer.SerializeToElement("another-queue");
                }
                if (scenario == "expired")
                {
                    now = deadline;
                }

                var final = await InvokeAsync(
                    scenario == "changed-caller" ? "33333333-3333-3333-3333-333333333333" : caller,
                    scenario == "changed-tenant" ? "44444444-4444-4444-4444-444444444444" : tenant);
                var result = final.Deserialize<CallToolResult>(McpJsonUtilities.DefaultOptions)!;
                if (scenario == "accept")
                {
                    var content = McpTestUtilities.GetStructuredContent(result, expectedIsError: false);
                    Assert.Contains("native-confirmation-test-body", content.GetRawText(), StringComparison.Ordinal);
                    Assert.DoesNotContain("native-confirmation-test-body", GetTextContent(result), StringComparison.Ordinal);
                    await command.Received(1).ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>());
                }
                else
                {
                    AssertProtectedError(result, scenario is "reject" or "decline" or "missing-decision"
                        ? "ConfirmationDeclined" : "ConfirmationUnavailable");
                    await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
                }
                Assert.Null(accessor.CurrentContext);
            }
            finally
            {
                await app.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static McpServerOptions CreateTransportServerOptions(IToolLoader loader) => new()
    {
        ServerInfo = new Implementation { Name = "protected-transport-fixture", Version = "1.0" },
        Handlers = new McpServerHandlers
        {
            CallToolHandler = loader.CallToolHandler,
            ListToolsHandler = loader.ListToolsHandler
        }
    };

    [Theory]
    [InlineData("direct", null)]
    [InlineData("namespace", null)]
    [InlineData("consolidated", null)]
    [InlineData("single", null)]
    [InlineData("direct", StructuredOutputMode.Duplicated)]
    [InlineData("namespace", StructuredOutputMode.Duplicated)]
    [InlineData("consolidated", StructuredOutputMode.Duplicated)]
    [InlineData("single", StructuredOutputMode.Duplicated)]
    public async Task StructuredOnly_RejectsNonCompactOutputBeforeDispatch(string route, StructuredOutputMode? mode)
    {
        var command = CreateProtectedCommand();
        var loader = CreateProtectedLoader(route, command, new() { StructuredOutputMode = mode });
        var request = CreateProtectedRequest(route);

        var result = await loader.CallToolHandler(request, TestContext.Current.CancellationToken);

        AssertProtectedError(result, "CompactOutputRequired");
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct", null)]
    [InlineData("namespace", "{}")]
    [InlineData("consolidated", "{\"structuredContentVersion\":\"1\"}")]
    [InlineData("single", "{\"structuredContentVersion\":2}")]
    [InlineData("direct", "{\"structuredContentVersion\":true}")]
    [InlineData("namespace", "{\"structuredContentVersion\":null}")]
    [InlineData("consolidated", "{\"structuredContentVersion\":1.5}")]
    [InlineData("single", "[]")]
    public async Task StructuredOnly_RejectsMissingOrInvalidCapabilityBeforeDispatch(string route, string? capability)
    {
        var command = CreateProtectedCommand();
        var loader = CreateProtectedLoader(route, command);
        var request = CreateProtectedRequest(route, capability: capability);

        var result = await loader.CallToolHandler(request, TestContext.Current.CancellationToken);

        AssertProtectedError(result, "StructuredContentCapabilityRequired");
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
        await request.Server.DidNotReceiveWithAnyArgs().SendRequestAsync(default!, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct", "disabled")]
    [InlineData("namespace", "disabled")]
    [InlineData("consolidated", "disabled")]
    [InlineData("single", "disabled")]
    [InlineData("direct", "unsupported")]
    [InlineData("namespace", "unsupported")]
    [InlineData("consolidated", "unsupported")]
    [InlineData("single", "unsupported")]
    [InlineData("direct", "missing")]
    [InlineData("namespace", "missing")]
    [InlineData("consolidated", "missing")]
    [InlineData("single", "missing")]
    [InlineData("direct", "decline")]
    [InlineData("namespace", "decline")]
    [InlineData("consolidated", "decline")]
    [InlineData("single", "decline")]
    [InlineData("direct", "reject")]
    [InlineData("namespace", "reject")]
    [InlineData("consolidated", "reject")]
    [InlineData("single", "reject")]
    public async Task StructuredOnly_RequiresExplicitConfirmationBeforeDispatch(string route, string confirmation)
    {
        var command = CreateProtectedCommand();
        var loader = CreateProtectedLoader(route, command, new()
        {
            StructuredOutputMode = StructuredOutputMode.Compact,
            DangerouslyDisableElicitation = confirmation == "disabled"
        });
        var request = CreateProtectedRequest(route, confirmation: confirmation);

        var result = await loader.CallToolHandler(request, TestContext.Current.CancellationToken);

        AssertProtectedError(result, confirmation is "disabled" or "unsupported"
            ? "ConfirmationUnavailable" : "ConfirmationDeclined");
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct", false, false)]
    [InlineData("namespace", false, false)]
    [InlineData("consolidated", false, false)]
    [InlineData("single", false, false)]
    [InlineData("direct", true, false)]
    [InlineData("namespace", true, false)]
    [InlineData("consolidated", true, false)]
    [InlineData("single", true, false)]
    [InlineData("direct", true, true)]
    [InlineData("namespace", true, true)]
    [InlineData("consolidated", true, true)]
    [InlineData("single", true, true)]
    public async Task StructuredOnly_PreservesOutcomesWithoutPlaintext(string route, bool isError, bool legacy)
    {
        const string fixtureBody = "untrusted-message-body";
        var payload = JsonSerializer.SerializeToElement(new JsonObject
        {
            ["untrustedContent"] = fixtureBody,
            ["outcome"] = isError ? "ambiguous" : "sent",
            ["error"] = isError ? JsonSerializer.SerializeToNode(
                new NormalizedError("SendOutcomeUnknown", "ambiguous", false,
                    "The send outcome is unknown.", Guid.NewGuid().ToString("D"), "send"),
                ModelsJsonContext.Default.NormalizedError) : null
        }, ServerJsonContext.Default.JsonObject);
        var command = CreateProtectedCommand(new()
        {
            Status = isError ? HttpStatusCode.InternalServerError : HttpStatusCode.OK,
            Results = ResponseResult.Create(payload, ServerJsonContext.Default.JsonElement),
            Message = fixtureBody,
            McpContent = [new TextContentBlock { Text = fixtureBody }]
        });
        var loader = CreateProtectedLoader(route, command);
        var request = CreateProtectedRequest(route, legacy: legacy);

        var result = await loader.CallToolHandler(request, TestContext.Current.CancellationToken);

        var structured = McpTestUtilities.GetStructuredContent(result, isError);
        Assert.Contains(fixtureBody, structured.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(fixtureBody, GetTextContent(result), StringComparison.Ordinal);
        await command.Received(1).ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StructuredOnly_ModernRequestsDoNotUseLegacyExperimentalCapability()
    {
        var command = CreateProtectedCommand();
        var request = CreateProtectedRequest("direct", legacy: true);
        request.JsonRpcRequest.Context!.ProtocolVersion = "2026-07-28";
        var result = await CreateProtectedLoader("direct", command).CallToolHandler(request, TestContext.Current.CancellationToken);

        AssertProtectedError(result, "StructuredContentCapabilityRequired");
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct", false)]
    [InlineData("namespace", false)]
    [InlineData("consolidated", false)]
    [InlineData("single", false)]
    [InlineData("direct", true)]
    public async Task StructuredOnly_RuntimeRejectsInvalidArrayArgumentsBeforeConfirmation(string route, bool collection)
    {
        var command = CreateProtectedCommand();
        var definition = new Command("protected_send");
        definition.Options.Add(collection ? new Option<int[]>("--value") : new Option<string>("--value"));
        command.GetCommand().Returns(definition);
        await using var loader = CreateProtectedLoader(route, command);
        using var activity = new Activity("test");
        var runtime = CreateRuntime(loader, activity);
        var request = CreateProtectedRequest(route);
        using var json = JsonDocument.Parse(collection ? """{"value":[[1]]}""" : """{"value":[1]}""");
        var arguments = request.Params!.Arguments!;
        if (route == "direct")
        {
            arguments["value"] = json.RootElement.GetProperty("value");
        }
        else
        {
            arguments["parameters"] = json.RootElement;
        }

        var result = await runtime.CallToolHandler(request, TestContext.Current.CancellationToken);

        AssertProtectedError(result, "InvalidArguments", category: "validation");
        Assert.Equal("See structuredContent for the command outcome.", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        await request.Server.DidNotReceiveWithAnyArgs().SendRequestAsync(default!, Arg.Any<CancellationToken>());
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StructuredOnly_DoesNotReuseCapabilityFromPreviousRequest()
    {
        var command = CreateProtectedCommand(new()
        {
            Results = ResponseResult.Create(JsonSerializer.SerializeToElement(new JsonObject(), ServerJsonContext.Default.JsonObject),
                ServerJsonContext.Default.JsonElement)
        });
        var loader = CreateProtectedLoader("direct", command);
        await loader.CallToolHandler(CreateProtectedRequest("direct"), TestContext.Current.CancellationToken);
        var result = await loader.CallToolHandler(CreateProtectedRequest("direct", capability: null), TestContext.Current.CancellationToken);

        AssertProtectedError(result, "StructuredContentCapabilityRequired");
        await command.Received(1).ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("namespace")]
    [InlineData("consolidated")]
    [InlineData("single")]
    public async Task StructuredOnly_PreservesSdkInputRequiredWithoutDispatch(string route)
    {
        var command = CreateProtectedCommand();
        var request = CreateProtectedRequest(route);
        request.Server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>())
            .Returns<JsonRpcResponse>(_ => throw new InputRequiredException(
                inputRequests: new Dictionary<string, InputRequest>
                {
                    ["confirmation"] = InputRequest.ForElicitation(new ElicitRequestParams { Message = "Confirm operation" })
                },
                requestState: "sdk-state"));

        await Assert.ThrowsAsync<InputRequiredException>(async () =>
            await CreateProtectedLoader(route, command).CallToolHandler(request, TestContext.Current.CancellationToken));
        await command.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("namespace")]
    [InlineData("consolidated")]
    [InlineData("single")]
    public async Task StructuredOnly_NormalizesUnexpectedFailureWithoutLeakingText(string route)
    {
        var command = CreateProtectedCommand();
        command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns<Task<CommandResponse>>(_ => throw new InvalidOperationException("untrusted-message-body"));
        var result = await CreateProtectedLoader(route, command).CallToolHandler(
            CreateProtectedRequest(route), TestContext.Current.CancellationToken);

        var structured = McpTestUtilities.GetStructuredContent(result, expectedIsError: true);
        Assert.DoesNotContain("untrusted-message-body", structured.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("untrusted-message-body", GetTextContent(result), StringComparison.Ordinal);
        if (structured.TryGetProperty("result", out var nested))
        {
            structured = nested;
        }
        Assert.Equal("CommandFailed", structured.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("internal", structured.GetProperty("error").GetProperty("category").GetString());
    }

    [Fact]
    public async Task StructuredOnly_NormalizesFrameworkExceptionResult()
    {
        const string exceptionMessage = "Test exception detail";
        var service = Substitute.For<ITestSubscriptionService>();
        service.ExecuteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException(exceptionMessage));
        var command = new TestSubscriptionCommand(service, Substitute.For<ISubscriptionResolver>());
        var response = await command.ExecuteAsync(new CommandContext(), new TestSubscriptionOptions { Subscription = "test" },
            TestContext.Current.CancellationToken);

        Assert.Contains(exceptionMessage, response.Results!.ToJsonNode()!.ToJsonString(), StringComparison.Ordinal);
        var result = StructuredContentPolicy.CreateResult(command, response);
        var payload = McpTestUtilities.GetStructuredContent(result, expectedIsError: true);

        Assert.Equal("CommandFailed", payload.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("internal", payload.GetProperty("error").GetProperty("category").GetString());
        Assert.False(payload.TryGetProperty("stackTrace", out _));
        Assert.DoesNotContain(exceptionMessage, payload.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain(exceptionMessage, GetTextContent(result), StringComparison.Ordinal);
    }

    [Fact]
    public void StructuredOnly_PreservesTypedDomainResultOnFailure()
    {
        var response = new CommandResponse
        {
            Status = HttpStatusCode.ServiceUnavailable,
            Results = ResponseResult.Create(new OutputSchemaSampleResult("partial", 1),
                OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult)
        };

        var result = StructuredContentPolicy.CreateResult(CreateProtectedCommand(), response);
        var payload = McpTestUtilities.GetStructuredContent(result, expectedIsError: true);

        Assert.Equal("partial", payload.GetProperty("name").GetString());
        Assert.Equal(1, payload.GetProperty("count").GetInt32());
    }

    [Fact]
    public void StructuredOnly_ErrorNeverCallsTextContentFactory()
    {
        var payload = JsonSerializer.SerializeToElement(new JsonObject { ["error"] = "safe" }, ServerJsonContext.Default.JsonObject);
        var result = StructuredOutputHelper.CreateCallToolResult(StructuredOutputMode.Compact,
            () => throw new InvalidOperationException("untrusted text"), () => payload, isError: true, structuredOnly: true);

        Assert.True(result.IsError);
        Assert.Equal(payload.GetRawText(), McpTestUtilities.GetStructuredContent(result, expectedIsError: true).GetRawText());
    }

    private static IBaseCommand CreateProtectedCommand(CommandResponse? response = null)
    {
        var command = Substitute.For<IBaseCommand, IStructuredContentCommand>();
        ((IStructuredContentCommand)command).RequiredExtension.Returns("com.microsoft/azure-servicebus");
        ((IStructuredContentCommand)command).StructuredContentVersion.Returns(1);
        command.GetCommand().Returns(new Command("protected_send", "Protected message command"));
        command.Id.Returns("35265a37-80e5-4105-af70-d948406a7f84");
        command.Metadata.Returns(new ToolMetadata { Secret = true, Destructive = true });
        command.ResultTypeInfo.Returns(ServerJsonContext.Default.JsonElement);
        command.ExecuteAsync(default!, default!, default!).ReturnsForAnyArgs(response ?? new CommandResponse());
        return command;
    }

    private static IToolLoader CreateProtectedLoader(
        string route, IBaseCommand command, ServerRuntimeConfiguration? configuration = null,
        ICommandContextAccessor? accessor = null)
    {
        accessor ??= new CommandContextAccessor();
        configuration ??= new() { StructuredOutputMode = StructuredOutputMode.Compact };
        var groupName = route == "consolidated" ? "messages" : "protected";
        var registration = new CommandRegistration(command, "protected");
        var commands = new Dictionary<string, CommandRegistration> { ["protected_send"] = registration };
        var group = new CommandGroup(groupName, "Protected commands");
        group.AddCommand("protected_send", registration);
        var root = new CommandGroup("root", "Root");
        root.AddSubGroup(group);
        var factory = Substitute.For<ICommandFactory>();
        factory.AllCommands.Returns(commands);
        factory.RootGroup.Returns(root);
        factory.GroupCommands(Arg.Any<string[]>()).Returns(commands);
        var options = Microsoft.Extensions.Options.Options.Create(configuration);
        return route switch
        {
            "direct" => new CommandFactoryToolLoader(accessor, factory, options,
                Substitute.For<ILogger<CommandFactoryToolLoader>>()),
            "single" => new SingleProxyToolLoader(accessor, factory,
                Substitute.For<ILogger<SingleProxyToolLoader>>(), options,
                Microsoft.Extensions.Options.Options.Create(new McpServerConfiguration
                {
                    Name = "test",
                    ShortName = "azure",
                    RootCommandGroupName = "root",
                    DisplayName = "Test MCP",
                    Version = "1.0.0",
                    Description = "Test server"
                }), Substitute.For<IMcpDiscoveryStrategy>()),
            _ => new NamespaceToolLoader(accessor, factory, options,
                Substitute.For<ILogger<NamespaceToolLoader>>(), applyFilter: route != "consolidated")
        };
    }

    private static RequestContext<CallToolRequestParams> CreateProtectedRequest(
        string route,
        string? capability = "{\"structuredContentVersion\":1}",
        string confirmation = "accept",
        bool legacy = false)
    {
        var server = Substitute.For<McpServer>();
        var extensions = new Dictionary<string, object>();
        if (capability != null)
        {
            using var document = JsonDocument.Parse(capability);
            extensions["com.microsoft/azure-servicebus"] = document.RootElement.Clone();
        }
        server.ClientCapabilities.Returns(new ClientCapabilities
        {
            Extensions = legacy ? null : extensions,
            Experimental = legacy ? extensions : null,
            Elicitation = confirmation == "unsupported" ? null : new ElicitationCapability { Form = new() }
        });
        server.SendRequestAsync(Arg.Any<JsonRpcRequest>(), Arg.Any<CancellationToken>()).Returns(new JsonRpcResponse
        {
            Id = new RequestId(1),
            Result = JsonSerializer.SerializeToNode(new ElicitResult
            {
                Action = confirmation == "decline" ? "decline" : "accept",
                Content = confirmation == "missing" ? null : new Dictionary<string, JsonElement>
                {
                    ["decision"] = JsonSerializer.SerializeToElement(confirmation == "reject" ? "reject" : "accept")
                }
            })
        });
        var arguments = new Dictionary<string, object?>();
        if (route != "direct")
        {
            arguments["command"] = "protected_send";
            arguments["parameters"] = new Dictionary<string, object?>();
            arguments["intent"] = "";
            if (route == "single")
            {
                arguments["tool"] = "protected";
            }
        }
        var request = McpTestUtilities.CreateToolCallRequest(new CallToolRequestParams
        {
            Name = route switch { "direct" => "protected_send", "single" => "azure", "consolidated" => "messages", _ => "protected" },
            Arguments = arguments.ToDictionary(item => item.Key, item => JsonSerializer.SerializeToElement(item.Value))
        }, server);
        request.JsonRpcRequest.Context = new JsonRpcMessageContext
        {
            ProtocolVersion = legacy ? "2025-11-25" : "2026-07-28",
            ClientCapabilities = legacy ? null : server.ClientCapabilities
        };
        return request;
    }

    private static void AssertProtectedError(CallToolResult result, string code, string? category = null)
    {
        var content = McpTestUtilities.GetStructuredContent(result, expectedIsError: true);
        if (content.TryGetProperty("result", out var nested))
        {
            content = nested;
        }
        var error = content.GetProperty("error");
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.Equal(category ?? ("capability" == error.GetProperty("stage").GetString() ? "validation" : "authorization"),
            error.GetProperty("category").GetString());
        Assert.False(error.GetProperty("retryable").GetBoolean());
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
        Assert.True(Guid.TryParse(error.GetProperty("correlationId").GetString(), out _));
        Assert.NotEmpty(error.GetProperty("stage").GetString()!);
    }

    private static (CommandFactoryToolLoader toolLoader, ICommandFactory commandFactory) CreateToolLoader(ServerRuntimeConfiguration? configuration = null)
    {
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var runtimeConfiguration = Microsoft.Extensions.Options.Options.Create(configuration ?? new ServerRuntimeConfiguration());

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, runtimeConfiguration, Substitute.For<ILogger<CommandFactoryToolLoader>>());
        return (toolLoader, commandFactory);
    }

    private static IMcpRuntime CreateRuntime(IToolLoader toolLoader, Activity activity)
    {
        var telemetry = Substitute.For<ITelemetryService>();
        telemetry.StartActivity(Arg.Any<string>(), Arg.Any<Implementation?>(), Arg.Any<RequestParams?>()).Returns(activity);

        var runtime = new McpRuntime(toolLoader, telemetry);

        return runtime;
    }

    private static IBaseCommand CreateFakeCommand(string toolName, ToolMetadata metadata)
    {
        var toolId = Guid.NewGuid().ToString();

        var fakeCommand = Substitute.For<IBaseCommand>();
        var fakeSystemCommand = new Command(toolName, "Fake tool for testing");
        fakeCommand.GetCommand().Returns(fakeSystemCommand);
        fakeCommand.Title.Returns("Fake tool for testing");
        fakeCommand.Id.Returns(toolId);
        fakeCommand.Metadata.Returns(metadata);

        return fakeCommand;
    }

    private static void InjectCommandFactoryTool(ICommandFactory commandFactory, IBaseCommand fakeCommand)
    {
        var commandMapField = typeof(CommandFactory).GetField("_commandMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap[fakeCommand.GetCommand().Name] = new CommandRegistration(fakeCommand, null);
    }

    [Fact]
    public async Task ListToolsHandler_ReturnsToolsWithExpectedProperties()
    {
        var (toolLoader, commandFactory) = CreateToolLoader();
        var request = McpTestUtilities.CreateToolListRequest();

        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Verify basic structure
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // Verify that we have tools from the command factory
        Assert.True(result.Tools.Count > 0, "Expected at least one tool to be returned");

        // Get the visible commands from the command factory for comparison
        var visibleCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();
        Assert.Equal(visibleCommands.Count, result.Tools.Count);

        // Verify each tool has the expected properties
        foreach (var tool in result.Tools)
        {
            Assert.NotNull(tool.Name);
            Assert.NotEmpty(tool.Name);
            Assert.NotNull(tool.Description);
            Assert.True(tool.InputSchema.ValueKind != JsonValueKind.Null, "InputSchema should not be null");

            // Verify this tool corresponds to a command from the factory
            var correspondingCommand = visibleCommands.FirstOrDefault(kvp => kvp.Key == tool.Name);
            Assert.NotNull(correspondingCommand.Value);
            Assert.Equal(correspondingCommand.Value.Command.GetCommand().Description, tool.Description);
        }

        // Verify tool names match command names from factory
        var toolNames = result.Tools.Select(t => t.Name).OrderBy(n => n).ToList();
        var commandNames = visibleCommands.Select(kvp => kvp.Key).OrderBy(n => n).ToList();
        Assert.Equal(commandNames, toolNames);
    }

    [Fact]
    public async Task ListToolsHandler_WithReadOnlyOption_ReturnsOnlyReadOnlyTools()
    {
        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Verify basic structure
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // When ReadOnly is enabled, only tools with ReadOnlyHint = true should be returned
        // This may result in fewer tools or potentially no tools if none are marked as read-only
        foreach (var tool in result.Tools)
        {
            Assert.True(tool.Annotations?.ReadOnlyHint == true,
                $"Tool '{tool.Name}' should have ReadOnlyHint = true when ReadOnly mode is enabled");
        }
    }

    [Fact]
    public async Task ListToolsHandler_WithIsHttpOption_DoesNotReturnLocalRequiredTools()
    {
        var (stdioLoader, commandFactory) = CreateToolLoader();
        commandFactory.AllCommands["storage_account_create"].Command.Metadata.Returns(
            new ToolMetadata { Destructive = false, LocalRequired = true });
        var httpLoader = new CommandFactoryToolLoader(
            new CommandContextAccessor(),
            commandFactory,
            Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration { Transport = TransportTypes.Http }),
            Substitute.For<ILogger<CommandFactoryToolLoader>>());
        var request = McpTestUtilities.CreateToolListRequest();

        var stdioResult = await stdioLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);
        var httpResult = await httpLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        Assert.Contains(stdioResult.Tools, tool => tool.Name == "storage_account_create");
        Assert.DoesNotContain(httpResult.Tools, tool => tool.Name == "storage_account_create");
        Assert.Contains(httpResult.Tools, tool => tool.Name == "storage_account_get");
        Assert.All(httpResult.Tools, tool => Assert.False(McpHelper.HasHint(tool, McpHelper.LocalRequiredHintMetaKey)));
    }

    [Fact]
    public async Task ListToolsHandler_WithToolFilter_ReturnsOnlySpecifiedTool()
    {
        // Arrange
        var (_, commandFactory) = CreateToolLoader();
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();

        // Skip test if no commands are available
        if (!availableCommands.Any())
        {
            return;
        }

        var specificToolName = availableCommands.First().Key;
        var configuration = new ServerRuntimeConfiguration { Tool = [specificToolName] };
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Single(result.Tools);
        Assert.Equal(specificToolName, result.Tools[0].Name);
    }

    [Theory]
    [InlineData("eventgrid_subscription_list", "eventgrid_subscription_list")]
    [InlineData("EVENTGRID_SUBSCRIPTION_LIST", "eventgrid_subscription_list")]
    [InlineData("EventGrid_Subscription_List", "eventgrid_subscription_list")]
    [InlineData("subscription_list", "subscription_list")]
    public async Task ListToolsHandler_WithOverlappingToolNames_ReturnsOnlyExactMatch(string configuredTool, string expectedTool)
    {
        var (toolLoader, commandFactory) = CreateToolLoader(new ServerRuntimeConfiguration { Tool = [configuredTool] });
        foreach (var name in new[] { "subscription_list", "eventgrid_subscription_list" })
        {
            InjectCommandFactoryTool(commandFactory, CreateFakeCommand(name, new() { ReadOnly = true }));
        }

        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(expectedTool, Assert.Single(result.Tools).Name);
    }

    [Theory]
    [InlineData("eventgrid_subscription_list", "subscription_list", false)]
    [InlineData("EVENTGRID_SUBSCRIPTION_LIST", "subscription_list", false)]
    [InlineData("subscription_list", "eventgrid_subscription_list", false)]
    [InlineData("eventgrid_subscription_list", "eventgrid_subscription_list", true)]
    [InlineData("EVENTGRID_SUBSCRIPTION_LIST", "eventgrid_subscription_list", true)]
    [InlineData("EventGrid_Subscription_List", "eventgrid_subscription_list", true)]
    public async Task CallToolHandler_WithOverlappingToolNames_DispatchesOnlyExactMatch(string configuredTool, string requestedTool, bool allowed)
    {
        var (toolLoader, commandFactory) = CreateToolLoader(new ServerRuntimeConfiguration { Tool = [configuredTool] });
        foreach (var name in new[] { "subscription_list", "eventgrid_subscription_list" })
        {
            var command = CreateFakeCommand(name, new() { ReadOnly = true, Destructive = false, Secret = false });
            command.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
                .Returns(new CommandResponse { Status = HttpStatusCode.OK });
            InjectCommandFactoryTool(commandFactory, command);
        }

        var result = await toolLoader.CallToolHandler(McpTestUtilities.CreateToolCallRequest(requestedTool), TestContext.Current.CancellationToken);

        Assert.Equal(!allowed, result.IsError);
        if (!allowed)
        {
            Assert.Contains($"Tool '{requestedTool}' is not available", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        }
        foreach (var name in new[] { "subscription_list", "eventgrid_subscription_list" })
        {
            await commandFactory.AllCommands[name].Command.Received(allowed && name == requestedTool ? 1 : 0)
                .ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task ListToolsHandler_WithMultipleOverlappingToolNames_ReturnsOnlyExactMatches()
    {
        var (toolLoader, commandFactory) = CreateToolLoader(new ServerRuntimeConfiguration { Tool = ["TOOL_A", "tool_b"] });
        foreach (var name in new[] { "tool", "tool_a", "tool_b", "prefix_tool_a", "tool_a_extra", "prefix_tool_b" })
        {
            InjectCommandFactoryTool(commandFactory, CreateFakeCommand(name, new() { ReadOnly = true }));
        }

        var result = await toolLoader.ListToolsHandler(McpTestUtilities.CreateToolListRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "tool_a", "tool_b" }, result.Tools.Select(t => t.Name).OrderBy(name => name));
    }

    [Fact]
    public async Task ListToolsHandler_WithNonExistentToolFilter_ReturnsEmptyList()
    {
        // Arrange
        var nonExistentTool = "non-existent-tool-name";
        var configuration = new ServerRuntimeConfiguration { Tool = [nonExistentTool] };
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Empty(result.Tools);
    }

    [Fact]
    public async Task ListToolsHandler_WithToolFilterCaseInsensitive_ReturnsSpecifiedTool()
    {
        // Arrange
        var (_, commandFactory) = CreateToolLoader();
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();

        // Skip test if no commands are available
        if (!availableCommands.Any())
        {
            return;
        }

        var specificToolName = availableCommands.First().Key;
        var configuration = new ServerRuntimeConfiguration { Tool = [specificToolName.ToUpperInvariant()] }; // Test case insensitive
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Single(result.Tools);
        Assert.Equal(specificToolName, result.Tools[0].Name);
    }

    [Fact]
    public async Task ListToolsHandler_WithServiceFilter_ReturnsOnlyFilteredTools()
    {
        // Try to filter by a specific service/group - using a common Azure service name
        var configuration = new ServerRuntimeConfiguration
        {
            Namespace = ["storage"]  // Assuming there's a storage service group
        };
        var (toolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        try
        {
            var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

            // Verify basic structure
            Assert.NotNull(result);
            Assert.NotNull(result.Tools);

            // All returned tools should be from the filtered service group
            // Tool names should start with or contain the service filter
            foreach (var tool in result.Tools)
            {
                Assert.NotNull(tool.Name);
                Assert.NotEmpty(tool.Name);
                // The tool name should reflect that it's from the filtered group
                Assert.True(tool.Name.Contains("storage", StringComparison.OrdinalIgnoreCase) ||
                           tool.Name.StartsWith("storage", StringComparison.OrdinalIgnoreCase),
                           $"Tool '{tool.Name}' should be from the 'storage' service group");
            }
        }
        catch (KeyNotFoundException)
        {
            // If 'storage' group doesn't exist, that's also a valid test result
            // It means the filtering is working as expected
            Assert.True(true, "Service filtering correctly rejected non-existent service group");
        }
    }

    [Fact]
    public async Task ListToolsHandler_WithMultipleServiceFilters_ReturnsToolsFromAllSpecifiedServices()
    {
        // Try to filter by multiple real service/group names from the codebase
        var configuration = new ServerRuntimeConfiguration
        {
            Namespace = ["storage", "appconfig", "search"]  // Real Azure service groups from the codebase
        };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        try
        {
            var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

            // Verify basic structure
            Assert.NotNull(result);
            Assert.NotNull(result.Tools);

            // Get all commands from the specified groups for comparison
            var expectedCommands = new List<string>();
            var existingServices = new List<string>();

            var serviceCommands = commandFactory.GroupCommands(configuration.Namespace);
            expectedCommands.AddRange(serviceCommands.Keys);
            existingServices.AddRange(configuration.Namespace);

            if (expectedCommands.Count > 0)
            {
                // Verify that returned tools match expected commands from the filtered groups
                var toolNames = result.Tools.Select(t => t.Name).ToHashSet();
                var expectedCommandNames = expectedCommands.ToHashSet();

                Assert.Equal(expectedCommandNames, toolNames);

                // All returned tools should be from one of the filtered service groups
                foreach (var tool in result.Tools)
                {
                    Assert.NotNull(tool.Name);
                    Assert.NotEmpty(tool.Name);

                    var isFromFilteredGroup = existingServices.Any(service =>
                        tool.Name.Contains(service, StringComparison.OrdinalIgnoreCase) ||
                        tool.Name.StartsWith(service, StringComparison.OrdinalIgnoreCase));

                    Assert.True(isFromFilteredGroup,
                        $"Tool '{tool.Name}' should be from one of the filtered service groups: {string.Join(", ", existingServices)}");
                }

                // Verify that tools from non-specified services are not included
                var (allToolsLoader, _) = CreateToolLoader(new ServerRuntimeConfiguration()); // No filter = all tools
                var allToolsResult = await allToolsLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

                var excludedTools = allToolsResult.Tools.Where(t =>
                    !existingServices.Any(service =>
                        t.Name.Contains(service, StringComparison.OrdinalIgnoreCase) ||
                        t.Name.StartsWith(service, StringComparison.OrdinalIgnoreCase)));

                foreach (var excludedTool in excludedTools)
                {
                    Assert.False(toolNames.Contains(excludedTool.Name),
                        $"Tool '{excludedTool.Name}' should not be included when filtering by services: {string.Join(", ", existingServices)}");
                }
            }
            else
            {
                // If no groups exist, we should get no tools or an exception was thrown
                Assert.Empty(result.Tools);
            }
        }
        catch (KeyNotFoundException)
        {
            // If none of the service groups exist, that's also a valid test result
            // It means the filtering is working as expected
            Assert.True(true, "Service filtering correctly rejected non-existent service groups");
        }
    }

    [Fact]
    public async Task CallToolHandler_WithValidTool_ExecutesSuccessfully()
    {
        var (toolLoader, commandFactory) = CreateToolLoader();

        // Get the first available command for testing
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands);
        var firstCommand = availableCommands.First();

        var request = McpTestUtilities.CreateToolCallRequest(firstCommand.Key);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.NotNull(result.Content);
        Assert.NotEmpty(result.Content);

        // Validate telemetry
        Assert.Equal(result.IsError == true ? ActivityStatusCode.Error : ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, firstCommand.Key);
        activity.AssertTagEquals(TagName.ToolId, firstCommand.Value.Command.Id);
        activity.AssertTagEquals(TagName.ToolArea, commandFactory.GetServiceArea(firstCommand.Key)!);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(firstCommand.Value.Command));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithNullParams_ReturnsError()
    {
        var (toolLoader, _) = CreateToolLoader();

        var request = McpTestUtilities.CreateToolCallRequest((CallToolRequestParams)null!, Substitute.For<McpServer>());

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.NotNull(result.Content);
        Assert.Single(result.Content);

        var textContent = result.Content.First() as TextContentBlock;
        Assert.NotNull(textContent);
        Assert.Contains("Cannot call tools with null parameters", textContent.Text);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.ExceptionType, "InvalidParameters");
        activity.AssertTagDoesNotExist(TagName.IsServerCommandInvoked);
        activity.AssertTagDoesNotExist(TagName.ToolArea);
        activity.AssertTagDoesNotExist(TagName.ToolId);
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
    }

    [Theory]
    [InlineData("non-existent-tool")]
    [InlineData("user@example.com")]
    public async Task CallToolHandler_WithUnknownTool_ReturnsError(string toolName)
    {
        var (toolLoader, _) = CreateToolLoader();

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.NotNull(result.Content);
        Assert.Single(result.Content);

        var textContent = result.Content.First() as TextContentBlock;
        Assert.NotNull(textContent);
        Assert.Contains($"Could not find command: {toolName}", textContent.Text);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagDoesNotExist(TagName.ToolId);
    }

    [Fact]
    public async Task CallToolHandler_BeforeListToolsHandler_ExecutesSuccessfully()
    {
        // Arrange
        var (toolLoader, commandFactory) = CreateToolLoader();

        // Get the subscription list command for testing
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands);

        // Find the subscription list command
        var targetCommand = availableCommands.FirstOrDefault(cmd => cmd.Key.Contains("subscription") && cmd.Key.Contains("list"));

        var callToolRequest = McpTestUtilities.CreateToolCallRequest(targetCommand.Key);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act - Call CallToolHandler BEFORE ListToolsHandler
        var callResult = await mcpRuntime.CallToolHandler(callToolRequest, TestContext.Current.CancellationToken);

        // Assert based on what we know might happen
        Assert.NotNull(callResult);
        Assert.NotNull(callResult.Content);
        Assert.NotEmpty(callResult.Content);

        // If the command fails due to missing parameters, that's expected behavior we want to test
        // The key is that the tool lookup works correctly whether the command succeeds or fails
        var textContent = callResult.Content.First() as TextContentBlock;
        Assert.NotNull(textContent);
        Assert.NotEmpty(textContent.Text);

        // The response should be valid JSON regardless of success/failure
        var jsonDoc = JsonDocument.Parse(textContent.Text);
        Assert.NotNull(jsonDoc);

        // Validate tool call telemetry
        Assert.Equal(callResult.IsError == true ? ActivityStatusCode.Error : ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, targetCommand.Key);
        activity.AssertTagEquals(TagName.ToolId, targetCommand.Value.Command.Id);
        activity.AssertTagEquals(TagName.ToolArea, commandFactory.GetServiceArea(targetCommand.Key)!);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(targetCommand.Value.Command));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");

        // Now call ListToolsHandler to verify it still works after CallToolHandler
        var listToolsRequest = McpTestUtilities.CreateToolListRequest();
        var listResult = await toolLoader.ListToolsHandler(listToolsRequest, TestContext.Current.CancellationToken);

        // Assert that ListToolsHandler still works
        Assert.NotNull(listResult);
        Assert.NotNull(listResult.Tools);
        Assert.NotEmpty(listResult.Tools);

        // Verify the tool we called is in the list
        var calledTool = listResult.Tools.FirstOrDefault(t => t.Name == targetCommand.Key);
        Assert.NotNull(calledTool);
        Assert.Equal(targetCommand.Key, calledTool.Name);

        // This test passes if we can call a tool before listing tools, regardless of the tool's success/failure
        // The important thing is that the tool lookup mechanism works correctly
    }

    [Fact]
    public async Task ListToolsHandler_EnumOption_IsExportedAsStringType()
    {
        // Arrange
        // Build a fake command that declares a single enum-backed option using the same production
        // machinery real commands use (OptionBinder.RegisterOptions -> OptionDescriptor + OptionTypeHandler).
        // This exercises how an enum flows through OptionSchemaGenerator without coupling the test to a
        // shipping tool whose options could change over time.
        var toolName = "fake-enum-get";
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<CommandFactoryToolLoader>();
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration());

        var fakeCommand = CreateFakeCommand(toolName, new());
        OptionBinder.RegisterOptions<EnumSchemaTestOptions>(fakeCommand.GetCommand());

        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, configuration, logger);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        // Enum options are modeled as Option<string> by OptionTypeHandler (a JsonStringEnumConverter is
        // registered so values round-trip as member names, never integers). The schema generator only sees
        // Option.ValueType (string), so an enum surfaces as JSON "type": "string" with its allowed values
        // described in prose - it does not emit a JSON "enum" keyword. This spot-check locks that contract:
        // an enum-backed option must be exported as a string type, guarding against a regression to integer
        // (ordinal) serialization.
        var tool = result.Tools.FirstOrDefault(t => t.Name == "fake-enum-get");
        Assert.NotNull(tool);

        var schema = tool.InputSchema;
        var properties = schema.AssertProperty("properties");

        var sampleLevel = properties.AssertProperty("sample-level");
        Assert.Equal(JsonValueKind.Object, sampleLevel.ValueKind);

        var typeProperty = sampleLevel.AssertProperty("type");

        // The enum must map to the JSON string type and never to a numeric (ordinal) type. Tolerate a
        // scalar ("string") or a union array (e.g. ["string", "null"]) representation of nullability.
        static bool IsStringType(JsonElement type) =>
            type.ValueKind == JsonValueKind.String && type.GetString() == "string";
        static bool IsNullType(JsonElement type) =>
            type.ValueKind == JsonValueKind.String && type.GetString() == "null";

        if (typeProperty.ValueKind == JsonValueKind.Array)
        {
            var entries = typeProperty.EnumerateArray().ToArray();

            // Assert.All invokes the predicate on every element, so a stray numeric (or any other
            // unexpected) entry fails the test. Whitelisting "string"/"null" is stricter than
            // blacklisting numeric, since it also rejects anything else the union should not contain.
            Assert.All(entries, entry => Assert.True(IsStringType(entry) || IsNullType(entry),
                $"'sample-level' type union should contain only 'string'/'null' but had '{entry}'."));

            // The union must also actually include the string type (Assert.Contains is an existence check).
            Assert.Contains(entries, IsStringType);
        }
        else
        {
            Assert.True(IsStringType(typeProperty),
                $"'sample-level' enum option should be exported as a string type but was '{typeProperty}'.");
        }
    }

    [Fact]
    public async Task ListToolsHandler_CommandWithResultTypeInfo_EmitsObjectOutputSchema()
    {
        // Arrange
        // A fake command that advertises a source-generated result type. GetTool should surface that type as
        // the tool's outputSchema.
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<CommandFactoryToolLoader>();
        var toolLoaderOptions = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = StructuredOutputMode.Compact
        });

        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(new Command("fake-output-get", "A fake command that advertises a result type."));
        fakeCommand.Title.Returns("Fake Output Get");
        fakeCommand.Metadata.Returns(new ToolMetadata());
        fakeCommand.ResultTypeInfo.Returns(OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);

        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var commandMapField = typeof(CommandFactory).GetField("_commandMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap["fake-output-get"] = new CommandRegistration(fakeCommand, null);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, toolLoaderOptions, logger);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        // A migrated command (where ResultTypeInfo != null) must surface an MCP outputSchema whose root is an
        // object exposing the result record's own properties.
        var tool = result.Tools.FirstOrDefault(t => t.Name == "fake-output-get");
        Assert.NotNull(tool);
        Assert.NotNull(tool.OutputSchema);

        var outputSchema = tool.OutputSchema!.Value;
        Assert.Equal(JsonValueKind.Object, outputSchema.ValueKind);

        Assert.True(outputSchema.TryGetProperty("type", out var typeProperty), "outputSchema is missing 'type'.");
        Assert.Equal("object", typeProperty.GetString());

        Assert.True(outputSchema.TryGetProperty("properties", out var properties), "outputSchema is missing 'properties'.");
        Assert.True(properties.TryGetProperty("name", out _), "outputSchema should expose the result record's 'name' property.");

        var inputProperties = tool.InputSchema.GetProperty("properties");
        Assert.Empty(inputProperties.EnumerateObject());
    }

    [Fact]
    public async Task ListToolsHandler_CommandWithoutResultTypeInfo_OmitsOutputSchema()
    {
        // Arrange
        // A fake command that does not advertise a result type (ResultTypeInfo == null, the default value).
        // GetTool should leave the tool's outputSchema unset so the command gracefully advertises
        // no structured output.
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<CommandFactoryToolLoader>();
        var toolLoaderOptions = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration());

        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(new Command("fake-no-schema-get", "A fake command with no result type."));
        fakeCommand.Title.Returns("Fake No Schema Get");
        fakeCommand.Metadata.Returns(new ToolMetadata());

        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var commandMapField = typeof(CommandFactory).GetField("_commandMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap["fake-no-schema-get"] = new CommandRegistration(fakeCommand, null);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, toolLoaderOptions, logger);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        var tool = result.Tools.FirstOrDefault(t => t.Name == "fake-no-schema-get");
        Assert.NotNull(tool);
        Assert.Null(tool.OutputSchema);
    }

    [Theory]
    [InlineData(StructuredOutputMode.Duplicated)]
    [InlineData(StructuredOutputMode.Compact)]
    public async Task ListToolsHandler_StructuredOutputMode_EmitsSchemaWithoutChangingInputSchema(
        StructuredOutputMode mode)
    {
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger<CommandFactoryToolLoader>();
        var toolLoaderOptions = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = mode
        });
        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(new Command("fake-output-get"));
        fakeCommand.Title.Returns("Fake Output Get");
        fakeCommand.Metadata.Returns(new ToolMetadata());
        fakeCommand.ResultTypeInfo.Returns(OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);

        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var commandMapField = typeof(CommandFactory).GetField(
            "_commandMap",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap["fake-output-get"] = new CommandRegistration(fakeCommand, null);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(),
            commandFactory,
            toolLoaderOptions,
            logger);

        var result = await toolLoader.ListToolsHandler(
            McpTestUtilities.CreateToolListRequest(),
            TestContext.Current.CancellationToken);

        var tool = Assert.Single(result.Tools, tool => tool.Name == "fake-output-get");
        Assert.True(tool.OutputSchema.HasValue);
        Assert.Empty(tool.InputSchema.GetProperty("properties").EnumerateObject());
    }

    [Fact]
    public async Task ListToolsHandler_DisabledStructuredOutput_OmitsOutputSchema()
    {
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<CommandFactoryToolLoader>();
        var toolLoaderOptions = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration());

        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(new Command("fake-output-get", "A fake command that advertises a result type."));
        fakeCommand.Title.Returns("Fake Output Get");
        fakeCommand.Metadata.Returns(new ToolMetadata());
        fakeCommand.ResultTypeInfo.Returns(OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);

        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        var commandMapField = typeof(CommandFactory).GetField("_commandMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap["fake-output-get"] = new CommandRegistration(fakeCommand, null);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, toolLoaderOptions, logger);
        var request = McpTestUtilities.CreateToolListRequest();

        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        var tool = result.Tools.FirstOrDefault(t => t.Name == "fake-output-get");
        Assert.NotNull(tool);
        Assert.Null(tool.OutputSchema);
    }

    [Fact]
    public void TryBuildStructuredContent_ObjectResult_IsUnwrapped()
    {
        // An object-root command result already satisfies MCP's "structuredContent must be an object" rule,
        // so it included as-is: its own properties are surfaced directly rather than nested under a
        // wrapper. This stays aligned with CreateOutputSchema, which leaves object roots unwrapped.
        var result = ResponseResult.Create(
            new OutputSchemaSampleResult("alpha", 3),
            OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);

        var structuredContent = StructuredOutputHelper.TryBuildStructuredContent(result);

        Assert.NotNull(structuredContent);
        var value = structuredContent!.Value;
        Assert.Equal(JsonValueKind.Object, value.ValueKind);
        Assert.Equal("alpha", value.GetProperty("name").GetString());
        Assert.Equal(3, value.GetProperty("count").GetInt32());
        Assert.False(value.TryGetProperty("value", out _), "Object results must not be wrapped under a 'value' property.");
    }

    [Fact]
    public void TryBuildStructuredContent_ArrayResult_IsWrappedUnderValue()
    {
        // A non-object payload (array) cannot be the structuredContent root, so it is wrapped under a single
        // 'value' property, matching the wrapping CreateOutputSchema applies to the advertised schema so the
        // payload validates against it.
        var result = ResponseResult.Create(
            new[] { "one", "two" },
            OutputSchemaTestJsonContext.Default.StringArray);

        var structuredContent = StructuredOutputHelper.TryBuildStructuredContent(result);

        Assert.NotNull(structuredContent);
        var value = structuredContent!.Value;
        Assert.Equal(JsonValueKind.Object, value.ValueKind);
        Assert.True(value.TryGetProperty("value", out var wrapped), "Array results must be wrapped under a 'value' property.");
        Assert.Equal(JsonValueKind.Array, wrapped.ValueKind);
        Assert.Equal(2, wrapped.GetArrayLength());
    }

    [Fact]
    public void TryBuildStructuredContent_ScalarResult_IsWrappedUnderValue()
    {
        // A scalar payload likewise cannot be the root object, so it is wrapped under 'value' to match the
        // advertised schema.
        var result = ResponseResult.Create(
            42,
            OutputSchemaTestJsonContext.Default.Int32);

        var structuredContent = StructuredOutputHelper.TryBuildStructuredContent(result);

        Assert.NotNull(structuredContent);
        var value = structuredContent!.Value;
        Assert.Equal(JsonValueKind.Object, value.ValueKind);
        Assert.True(value.TryGetProperty("value", out var wrapped), "Scalar results must be wrapped under a 'value' property.");
        Assert.Equal(42, wrapped.GetInt32());
    }

    [Fact]
    public void TryBuildStructuredContent_NoResult_ReturnsNull()
    {
        var structuredContent = StructuredOutputHelper.TryBuildStructuredContent(null);

        Assert.Null(structuredContent);
    }

    [Fact]
    public void TryBuildStructuredContent_NullResult_ReturnsNull()
    {
        var result = ResponseResult.Create<string?>(null, OutputSchemaTestJsonContext.Default.String);

        var structuredContent = StructuredOutputHelper.TryBuildStructuredContent(result);

        Assert.Null(structuredContent);
    }

    [Fact]
    public async Task CallToolHandler_CompactMode_EmitsStructuredContent()
    {
        // Arrange
        // A non-secret command that advertises a result type and returns a payload should receive the
        // payload in structuredContent and compact text when the operator opts into compact mode.
        var (toolLoader, commandFactory) = CreateToolLoader(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = StructuredOutputMode.Compact
        });

        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(new Command("fake-structured-get", "A fake command that returns a structured payload."));
        fakeCommand.Title.Returns("Fake Structured Get");
        fakeCommand.Metadata.Returns(new ToolMetadata { Destructive = false });
        fakeCommand.ResultTypeInfo.Returns(OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
                   .Returns(new CommandResponse
                   {
                       Status = HttpStatusCode.OK,
                       Results = ResponseResult.Create(new OutputSchemaSampleResult("alpha", 3), OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult)
                   });

        var commandMapField = typeof(CommandFactory).GetField("_commandMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap["fake-structured-get"] = new CommandRegistration(fakeCommand, null);

        var mockServer = Substitute.For<ModelContextProtocol.Server.McpServer>();
        var request = McpTestUtilities.CreateToolCallRequest("fake-structured-get", mockServer);

        // Act
        var result = await toolLoader.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(StructuredOutputHelper.CompactContentMessage, GetTextContent(result));
        Assert.NotNull(result.StructuredContent);
        var structured = result.StructuredContent!.Value;
        Assert.Equal("alpha", structured.GetProperty("name").GetString());
        Assert.Equal(3, structured.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task CallToolHandler_DisabledStructuredOutput_OmitsStructuredContent()
    {
        var response = CreateSuccessfulStructuredResponse();
        var (toolLoader, _) = CreateStructuredToolLoader(response, mode: null);

        var result = await toolLoader.CallToolHandler(
            CreateCallRequest(),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        Assert.Equal(JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse), GetTextContent(result));
    }

    [Fact]
    public async Task CallToolHandler_DuplicatedMode_UsesFullContentAndStructuredContent()
    {
        var response = CreateSuccessfulStructuredResponse();
        var (toolLoader, _) = CreateStructuredToolLoader(response, mode: StructuredOutputMode.Duplicated);

        var result = await toolLoader.CallToolHandler(
            CreateCallRequest(),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse),
            GetTextContent(result));
        Assert.NotNull(result.StructuredContent);
    }

    [Fact]
    public async Task CallToolHandler_CommandError_UsesFullContentWithoutStructuredContent()
    {
        var response = new CommandResponse
        {
            Status = HttpStatusCode.InternalServerError,
            Message = "Command failed."
        };
        var (toolLoader, _) = CreateStructuredToolLoader(response);

        var result = await toolLoader.CallToolHandler(
            CreateCallRequest(),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Null(result.StructuredContent);
        Assert.Equal(JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse), GetTextContent(result));
    }

    [Fact]
    public async Task CallToolHandler_CommandErrorWithoutException_RecordsStatusCodeTelemetry()
    {
        var response = new CommandResponse
        {
            Status = HttpStatusCode.NotFound,
            Message = "Resource not found."
        };
        var (toolLoader, _) = CreateStructuredToolLoader(response);

        using var activity = new Activity("test-activity");
        activity.Start();

        var result = await toolLoader.CallToolHandler(
            CreateCallRequest(),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        var exceptionMessage = Assert.IsType<JsonObject>(activity.GetTagItem(TagName.ExceptionMessage));
        Assert.Equal((int)HttpStatusCode.NotFound, exceptionMessage["StatusCode"]!.GetValue<int>());
    }

    [Fact]
    public async Task CallToolHandler_SuccessWithoutResults_UsesFullContentWithoutStructuredContent()
    {
        var response = new CommandResponse
        {
            Status = HttpStatusCode.OK,
            Message = "Success"
        };
        var (toolLoader, _) = CreateStructuredToolLoader(response);

        var result = await toolLoader.CallToolHandler(
            CreateCallRequest(),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Null(result.StructuredContent);
        Assert.Equal(JsonSerializer.Serialize(response, ModelsJsonContext.Default.CommandResponse), GetTextContent(result));
    }

    private static string GetTextContent(CallToolResult result)
    {
        var content = Assert.Single(result.Content);
        return Assert.IsType<TextContentBlock>(content).Text;
    }

    private static CommandResponse CreateSuccessfulStructuredResponse()
    {
        return new CommandResponse
        {
            Status = HttpStatusCode.OK,
            Results = ResponseResult.Create(
                new OutputSchemaSampleResult("alpha", 3),
                OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult)
        };
    }

    private static (CommandFactoryToolLoader ToolLoader, IBaseCommand Command) CreateStructuredToolLoader(
        CommandResponse response,
        Command? systemCommand = null,
        string commandName = "fake-structured-get",
        Action<ParseResult>? onExecute = null,
        StructuredOutputMode? mode = StructuredOutputMode.Compact)
    {
        var (toolLoader, commandFactory) = CreateToolLoader(new ServerRuntimeConfiguration
        {
            StructuredOutputMode = mode
        });
        var fakeCommand = Substitute.For<IBaseCommand>();
        fakeCommand.GetCommand().Returns(systemCommand ?? new Command(commandName));
        fakeCommand.Title.Returns("Fake Structured Get");
        fakeCommand.Metadata.Returns(new ToolMetadata { Destructive = false });
        fakeCommand.ResultTypeInfo.Returns(OutputSchemaTestJsonContext.Default.OutputSchemaSampleResult);
        fakeCommand.ExecuteAsync(
                Arg.Any<CommandContext>(),
                Arg.Any<ParseResult>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                onExecute?.Invoke(callInfo.ArgAt<ParseResult>(1));
                return Task.FromResult(response);
            });

        var commandMapField = typeof(CommandFactory).GetField(
            "_commandMap",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var commandMap = (Dictionary<string, CommandRegistration>)commandMapField!.GetValue(commandFactory)!;
        commandMap[commandName] = new CommandRegistration(fakeCommand, null);

        return (toolLoader, fakeCommand);
    }

    private static ModelContextProtocol.Server.RequestContext<CallToolRequestParams> CreateCallRequest(
        Dictionary<string, JsonElement>? arguments = null,
        string commandName = "fake-structured-get")
    {
        var mockServer = Substitute.For<ModelContextProtocol.Server.McpServer>();
        return McpTestUtilities.CreateToolCallRequest(
            new CallToolRequestParams
            {
                Name = commandName,
                Arguments = arguments ?? new Dictionary<string, JsonElement>()
            },
            mockServer);
    }

    // A self-contained enum + options POCO used only by ListToolsHandler_EnumOption_IsExportedAsStringType.
    // Declaring them here keeps the enum-to-schema contract test independent of any shipping tool.
    private enum SchemaSampleLevel
    {
        Critical,
        Error,
        Informational,
        Verbose,
        Warning
    }

    private sealed class EnumSchemaTestOptions
    {
        [Option(Name = "sample-level", Description = "A sample enum option for schema testing.")]
        public SchemaSampleLevel? SampleLevel { get; set; }
    }

    private static bool UsesRawMcpToolInput(IBaseCommand command) =>
        command.GetCommand().Options.Any(BaseToolLoader.IsRawMcpToolInputOption);

    [Fact]
    public async Task ListToolsHandler_ToolsWithSecretMetadata_HaveSecretHintInMeta()
    {
        // Arrange - create a simple fake command with secret metadata
        var toolName = "fake-secret-get";
        var serviceProvider = CommandFactoryHelpers.CreateDefaultServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<CommandFactoryToolLoader>();
        var configuration = Microsoft.Extensions.Options.Options.Create(new ServerRuntimeConfiguration());

        // Create a fake command factory that includes a command with secret metadata
        var fakeCommand = CreateFakeCommand(toolName, new() { Secret = true });

        // Create command factory using existing helper
        var commandFactory = CommandFactoryHelpers.CreateCommandFactory(serviceProvider);
        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var toolLoader = new CommandFactoryToolLoader(new CommandContextAccessor(), commandFactory, configuration, logger);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await toolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);

        // Find the fake secret tool
        var secretTool = result.Tools.FirstOrDefault(t => t.Name == toolName);
        Assert.NotNull(secretTool);

        // Check that the secret tool has SecretHint in its Meta
        Assert.NotNull(secretTool.Meta);
        Assert.True(McpHelper.HasHint(secretTool, McpHelper.SecretHintMetaKey));
    }

    #region Elicitation Tests

    [Fact]
    public async Task CallToolHandler_WithSecretTool_WhenClientDoesNotSupportElicitation_RejectsExecution()
    {
        var toolName = "fake-secret-get";
        var (toolLoader, commandFactory) = CreateToolLoader();

        // Add the fake secret command to the command factory
        var fakeCommand = CreateFakeCommand(toolName, new() { Secret = true });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Secret test response" });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        // Create mock server without elicitation capabilities
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns((ClientCapabilities?)null);

        var request = McpTestUtilities.CreateToolCallRequest(toolName, mockServer);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Should reject execution as client doesn't support elicitation (security requirement)
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("does not support elicitation", ((TextContentBlock)result.Content.First()).Text);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
    }

    [Fact]
    public async Task CallToolHandler_WithNonSecretTool_DoesNotTriggerElicitation()
    {
        var toolName = "fake-non-secret-get";
        var (toolLoader, commandFactory) = CreateToolLoader();

        // Add a fake non-secret command to the command factory
        var fakeCommand = CreateFakeCommand(toolName, new() { Secret = false, Destructive = false });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Test response" });

        // Add our fake command to the internal command map using reflection
        InjectCommandFactoryTool(commandFactory, fakeCommand);

        // Create mock server with elicitation capabilities
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns(new ClientCapabilities { Elicitation = new ElicitationCapability() });

        var request = McpTestUtilities.CreateToolCallRequest(toolName, mockServer);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Should execute without issues for non-secret tools
        Assert.NotNull(result);
        Assert.False(result.IsError);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithSecretTool_WhenDangerouslyDisableElicitationEnabled_BypassesElicitation()
    {
        var toolName = "fake-secret-get";

        // Create tool loader with dangerously disable elicitation enabled
        var configuration = new ServerRuntimeConfiguration { DangerouslyDisableElicitation = true };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add the fake secret command to the command factory
        var fakeCommand = CreateFakeCommand(toolName, new() { Secret = true });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Secret test response" });

        // Add our fake command to the internal command map using reflection
        InjectCommandFactoryTool(commandFactory, fakeCommand);

        // Create mock server - elicitation support doesn't matter when bypassed
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns((ClientCapabilities?)null);

        var request = McpTestUtilities.CreateToolCallRequest(toolName, mockServer);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Should execute successfully despite being a secret tool and client not supporting elicitation
        Assert.NotNull(result);
        Assert.False(result.IsError);
        var responseText = ((TextContentBlock)result.Content.First()).Text;
        var response = JsonSerializer.Deserialize(responseText, ModelsJsonContext.Default.CommandResponse);
        Assert.Equal(HttpStatusCode.OK, response!.Status);
        Assert.Equal("Secret test response", response.Message);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithSecretTool_WhenDangerouslyDisableElicitationDisabled_StillRequiresElicitation()
    {
        var toolName = "fake-secret-get";

        // Create tool loader with dangerously disable elicitation disabled (default)
        var configuration = new ServerRuntimeConfiguration { DangerouslyDisableElicitation = false };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add the fake secret command to the command factory
        var fakeCommand = CreateFakeCommand(toolName, new() { Secret = true });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Secret test response" });

        // Add our fake command to the internal command map using reflection
        InjectCommandFactoryTool(commandFactory, fakeCommand);

        // Create mock server without elicitation capabilities
        var mockServer = Substitute.For<McpServer>();
        mockServer.ClientCapabilities.Returns((ClientCapabilities?)null);

        var request = McpTestUtilities.CreateToolCallRequest(toolName, mockServer);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Should still reject execution when insecure option is disabled
        Assert.NotNull(result);
        Assert.True(result.IsError);
        Assert.Contains("does not support elicitation", ((TextContentBlock)result.Content.First()).Text);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithToolFilter_AllowsSpecifiedTool()
    {
        // Arrange
        var (_, commandFactory) = CreateToolLoader();
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();

        // Skip test if no commands are available
        if (!availableCommands.Any())
        {
            return;
        }

        var (toolName, tool) = availableCommands.First();
        var configuration = new ServerRuntimeConfiguration { Tool = [toolName] };
        var (toolLoader, _) = CreateToolLoader(configuration);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should not reject due to tool filtering
        Assert.NotNull(result);
        // Note: The result might still be an error for other reasons (like missing parameters),
        // but it should not be rejected specifically due to tool filtering
        if (result.IsError == true)
        {
            var errorText = ((TextContentBlock)result.Content.First()).Text;
            Assert.DoesNotContain("is not available", errorText);
            Assert.DoesNotContain("only expose the tool", errorText);
        }

        // Validate telemetry
        Assert.Equal(result.IsError == true ? ActivityStatusCode.Error : ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, tool.Command.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(tool.Command));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithToolFilter_RejectsNonSpecifiedTool()
    {
        // Arrange
        var (_, commandFactory) = CreateToolLoader();
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();

        // Skip test if fewer than 2 commands are available
        if (availableCommands.Count < 2)
        {
            return;
        }

        var (toolName, _) = availableCommands.First();
        var (otherToolName, _) = availableCommands.Skip(1).First();
        var configuration = new ServerRuntimeConfiguration { Tool = [toolName] };
        var (toolLoader, _) = CreateToolLoader(configuration);

        // Request a different tool than the filtered one
        var request = McpTestUtilities.CreateToolCallRequest(otherToolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.IsError);
        var errorText = ((TextContentBlock)result.Content.First()).Text;
        Assert.Contains("is not available", errorText);
        Assert.Contains("only expose the tool", errorText);
        Assert.Contains(toolName, errorText);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagDoesNotExist(TagName.ToolId);
    }

    [Fact]
    public async Task CallToolHandler_WithToolFilterCaseInsensitive_AllowsSpecifiedTool()
    {
        // Arrange
        var (_, commandFactory) = CreateToolLoader();
        var availableCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands).ToList();

        // Skip test if no commands are available
        if (!availableCommands.Any())
        {
            return;
        }

        var (toolName, tool) = availableCommands.First();
        var configuration = new ServerRuntimeConfiguration { Tool = [toolName.ToUpperInvariant()] }; // Set filter to uppercase
        var (toolLoader, _) = CreateToolLoader(configuration);

        // Request with original case
        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should not reject due to tool filtering (case insensitive match)
        Assert.NotNull(result);
        if (result.IsError == true)
        {
            var errorText = ((TextContentBlock)result.Content.First()).Text;
            Assert.DoesNotContain("is not available", errorText);
            Assert.DoesNotContain("only expose the tool", errorText);
        }

        // Validate telemetry
        Assert.Equal(result.IsError == true ? ActivityStatusCode.Error : ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, tool.Command.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(tool.Command));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task ListToolsHandler_WithMultipleToolFilter_ReturnsSpecifiedTools()
    {
        // Arrange
        var (toolLoader, commandFactory) = CreateToolLoader();
        var allCommands = CommandFactory.GetVisibleCommands(commandFactory.AllCommands);

        // Skip test if we don't have at least 2 commands
        if (allCommands.Count() < 2)
        {
            return;
        }

        var toolNames = allCommands.Take(2).Select(kvp => kvp.Key).ToArray();
        var configuration = new ServerRuntimeConfiguration { Tool = toolNames };
        var (filteredToolLoader, _) = CreateToolLoader(configuration);
        var request = McpTestUtilities.CreateToolListRequest();

        // Act
        var result = await filteredToolLoader.ListToolsHandler(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.Tools);
        Assert.Equal(2, result.Tools.Count);
        Assert.Contains(result.Tools, t => t.Name == toolNames[0]);
        Assert.Contains(result.Tools, t => t.Name == toolNames[1]);
    }

    #endregion

    #region Execution-Time Mode Enforcement Tests

    [Fact]
    public async Task CallToolHandler_WithReadOnlyMode_RejectsNonReadOnlyTool()
    {
        var toolName = "fake-write-tool";
        // Arrange - create a tool loader with read-only mode enabled
        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add a fake non-read-only command
        var fakeCommand = CreateFakeCommand(toolName, new() { ReadOnly = false });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject the tool call due to read-only mode
        Assert.NotNull(result);
        Assert.True(result.IsError);
        var errorText = ((TextContentBlock)result.Content.First()).Text;
        Assert.Contains("read-only mode", errorText);
        Assert.Contains("fake-write-tool", errorText);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.ToolFailureMessage, ToolFailureReason.ReadOnlyMode);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithReadOnlyMode_AllowsReadOnlyTool()
    {
        var toolName = "fake-readonly-tool";

        // Arrange - create a tool loader with read-only mode enabled
        var configuration = new ServerRuntimeConfiguration { ReadOnly = true };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add a fake read-only command
        var fakeCommand = CreateFakeCommand(toolName, new() { ReadOnly = true, Destructive = false });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Read-only test response" });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should allow execution of read-only tool
        Assert.NotNull(result);
        Assert.False(result.IsError);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithHttpMode_RejectsLocalRequiredTool()
    {
        // Arrange - create a tool loader with HTTP mode enabled
        var toolName = "fake-local-tool";
        var configuration = new ServerRuntimeConfiguration { Transport = TransportTypes.Http };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add a fake local-required command
        var fakeCommand = CreateFakeCommand(toolName, new() { LocalRequired = true });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject the tool call due to HTTP mode
        Assert.NotNull(result);
        Assert.True(result.IsError);
        var errorText = ((TextContentBlock)result.Content.First()).Text;
        Assert.Contains("HTTP mode", errorText);
        Assert.Contains("fake-local-tool", errorText);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_WithoutReadOnlyMode_AllowsNonReadOnlyTool()
    {
        // Arrange - create a tool loader WITHOUT read-only mode
        var toolName = "fake-write-tool-2";
        var configuration = new ServerRuntimeConfiguration { ReadOnly = false };
        var (toolLoader, commandFactory) = CreateToolLoader(configuration);

        // Add a fake non-read-only command
        var fakeCommand = CreateFakeCommand(toolName, new() { ReadOnly = false, Destructive = false });
        fakeCommand.ExecuteAsync(Arg.Any<CommandContext>(), Arg.Any<ParseResult>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResponse { Status = HttpStatusCode.OK, Message = "Write test response" });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should allow execution when read-only mode is not enabled
        Assert.NotNull(result);
        Assert.False(result.IsError);

        // Validate telemetry
        Assert.Equal(ActivityStatusCode.Ok, activity.Status);
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, true);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(fakeCommand));
        activity.AssertTagDoesNotExist(TagName.ToolParameters);
        activity.AssertTagEquals(TagName.ToolSource, "internal");
    }

    [Fact]
    public async Task CallToolHandler_UnknownParameters_RejectsToolCall()
    {
        var toolName = "fake-read-tool";
        // Arrange - create a tool loader with read-only mode enabled
        var (toolLoader, commandFactory) = CreateToolLoader();

        // Add a fake non-read-only command
        var fakeCommand = CreateFakeCommand(toolName, new() { ReadOnly = true, Destructive = false });

        InjectCommandFactoryTool(commandFactory, fakeCommand);

        var request = McpTestUtilities.CreateToolCallRequest(toolName);
        request.Params.Arguments?.Add("unknown-param", JsonDocument.Parse("\"some-value\"").RootElement);

        using var activity = new Activity("test-activity");
        activity.Start();

        var mcpRuntime = CreateRuntime(toolLoader, activity);

        // Act
        var result = await mcpRuntime.CallToolHandler(request, TestContext.Current.CancellationToken);

        // Assert - Should reject the tool call due to unknown parameter
        Assert.NotNull(result);
        Assert.True(result.IsError);
        var errorText = ((TextContentBlock)result.Content.First()).Text;
        Assert.Contains("unknown-param", errorText);

        // Validate telemetry
        activity.AssertTagEquals(TagName.IsServerCommandInvoked, false);
        activity.AssertTagEquals(TagName.ToolName, toolName);
        activity.AssertTagEquals(TagName.ToolId, fakeCommand.Id);
        activity.AssertTagEquals(TagName.ToolArea, TagConstants.Unknown);
        activity.AssertTagEquals(TagName.ToolFailureMessage, ToolFailureReason.InvalidArguments);
        activity.AssertTagEquals(TagName.ToolParameters, toolParameters =>
        {
            var parameterList = JsonSerializer.Deserialize(toolParameters.ToString()!, ModelsJsonContext.Default.ListString);
            Assert.NotNull(parameterList);
            Assert.Single(parameterList);
            Assert.Contains("unknown-param", parameterList);
        });
    }

    #endregion
}
