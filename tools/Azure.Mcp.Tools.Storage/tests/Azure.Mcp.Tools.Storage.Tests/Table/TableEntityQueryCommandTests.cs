// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using System.Net;
using System.Text.Json;
using Azure;
using Azure.Identity;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Models;
using Azure.Mcp.Tools.Storage.Options.Table;
using Azure.Mcp.Tools.Storage.Services;
using Azure.Mcp.Tools.Storage.Table.Commands;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Core.Options;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Storage.Tests.Table;

public class TableEntityQueryCommandTests : CommandUnitTestsBase<TableEntityQueryCommand, IStorageService>
{
    private const string Secret = "sensitive-backend-secret";
    private const string InnerSecret = "sensitive-inner-secret";

    [Fact]
    public void Constructor_InitializesMetadataAndSourceGeneratedResultType()
    {
        Assert.Equal("8c717929-9bb2-4f36-96ac-7c099b97e47d", Command.Id);
        Assert.Equal("query", CommandDefinition.Name);
        Assert.Equal("Query Entities in Azure Storage Tables", Command.Title);
        Assert.False(string.IsNullOrWhiteSpace(CommandDefinition.Description));
        Assert.Equal(ToolOperationPlane.Data, Command.Metadata.OperationPlane);
        Assert.True(Command.Metadata.ReadOnly);
        Assert.True(Command.Metadata.Idempotent);
        Assert.False(Command.Metadata.Destructive);
        Assert.False(Command.Metadata.OpenWorld);
        Assert.False(Command.Metadata.Secret);
        Assert.False(Command.Metadata.LocalRequired);
        Assert.Same(StorageJsonContext.Default.TableEntityQueryCommandResult, Command.ResultTypeInfo);
        Assert.Same(Command.ResultTypeInfo, ((IBaseCommand)Command).ResultTypeInfo);

        string[] names = ["--account", "--table", "--filter", "--select", "--top", "--cursor", "--tenant"];
        Assert.Equal(names.Order(), CommandDefinition.Options.Select(option => option.Name).Order());
        var cursor = Assert.Single(CommandDefinition.Options, option => option.Name == "--cursor");
        Assert.Contains(ICursorOption.CursorDescription, cursor.Description);
        Assert.IsAssignableFrom<ICursorOption>(CreateOptions());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_ForwardsAllOptionsAndRawTokenAcrossPages(bool emptyFirstPage)
    {
        const string rawToken = " opaque+/=%&? token:雪 'quoted' ";
        var options = CreateOptions();
        options.Filter = "PartitionKey eq 'customers' and Age gt 30";
        options.Select = ["PartitionKey", "RowKey", "Age"];
        options.Top = 10;
        options.Tenant = "tenant123";
        using var document = JsonDocument.Parse("{\"PartitionKey\":\"customers\",\"RowKey\":\"1\",\"Age\":42}");
        var entity = document.RootElement.Clone();
        Service.QueryTableEntities(options.Account, options.Table, options.Filter,
                Arg.Is<string[]>(select => select.SequenceEqual(options.Select)), 10, null, options.Tenant,
                TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult(emptyFirstPage ? [] : [entity], rawToken));
        Service.QueryTableEntities(options.Account, options.Table, options.Filter,
                Arg.Is<string[]>(select => select.SequenceEqual(options.Select)), 10, rawToken, options.Tenant,
                TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult([entity], null));

        var firstResponse = await ExecuteCommandAsync(CreateArguments(options));
        var first = ValidateAndDeserializeResponse(firstResponse, StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.Equal(emptyFirstPage ? 0 : 1, first.Entities.Count);
        Assert.NotNull(first.NextCursor);
        Assert.NotEqual(rawToken, first.NextCursor);
        Assert.Equal(rawToken, CreateCursor(options).Decode(first.NextCursor));
        var firstPayload = JsonSerializer.SerializeToElement(first, StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.Equal(first.NextCursor, firstPayload.GetProperty("nextCursor").GetString());
        Assert.False(firstPayload.TryGetProperty("continuationToken", out _));

        options.Cursor = first.NextCursor;
        var lastResponse = await ExecuteCommandAsync(CreateArguments(options));
        var last = ValidateAndDeserializeResponse(lastResponse, StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.Equal(42, Assert.Single(last.Entities).GetProperty("Age").GetInt32());
        Assert.Null(last.NextCursor);
        var lastPayload = JsonSerializer.SerializeToElement(last, StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.False(lastPayload.TryGetProperty("nextCursor", out _));
        await Service.Received(1).QueryTableEntities(options.Account, options.Table, options.Filter,
            Arg.Is<string[]>(select => select.SequenceEqual(options.Select)), 10, null, options.Tenant,
            TestContext.Current.CancellationToken);
        await Service.Received(1).QueryTableEntities(options.Account, options.Table, options.Filter,
            Arg.Is<string[]>(select => select.SequenceEqual(options.Select)), 10, rawToken, options.Tenant,
            TestContext.Current.CancellationToken);
        Assert.Equal(2, Service.ReceivedCalls().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_ReturnsEmptyTerminalPage(bool continued)
    {
        var options = CreateOptions();
        options.Cursor = continued ? CreateCursor(options).Encode("previous") : null;
        Service.QueryTableEntities(options.Account, options.Table, null, null, 100, continued ? "previous" : null,
                null, TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult([], null));

        var response = await ExecuteCommandAsync(CreateArguments(options));
        var result = ValidateAndDeserializeResponse(response, StorageJsonContext.Default.TableEntityQueryCommandResult);

        Assert.Empty(result.Entities);
        Assert.Null(result.NextCursor);
        Assert.Single(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData("--account", "storage123")]
    [InlineData("--table", "Customers")]
    public async Task ExecuteAsync_RejectsMissingRequiredOptions(string option, string value)
    {
        var response = await ExecuteCommandAsync(option, value);
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("required", response.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("not-a-cursor")]
    [InlineData("v2.invalid.payload")]
    public async Task ExecuteAsync_RejectsBlankOrMalformedCursorBeforeDispatch(string cursor)
    {
        var options = CreateOptions();
        options.Cursor = cursor;
        var validation = new ValidationResult();
        Command.ValidateOptions(options, validation);
        Assert.False(validation.IsValid);
        Assert.Equal("Invalid storage table entity query cursor.", validation.TelemetrySafeMessage);

        var response = await ExecuteCommandAsync("--account", "storage123", "--table", "Customers", "--cursor", cursor);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--cursor", response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_DecodesAndRejectsCursorWhenValidationIsBypassed()
    {
        var options = CreateOptions();
        options.Cursor = Secret;

        var response = await Command.ExecuteAsync(new CommandContext(), options, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("--cursor is invalid", response.Message);
        Assert.DoesNotContain(Secret, response.Message);
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(response.Results));
        Assert.Null(response.Results);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData("wrong-tool")]
    [InlineData("invalid-payload")]
    [InlineData("blank-payload")]
    [InlineData("whitespace")]
    public async Task ExecuteAsync_RejectsInvalidEncodedCursorBeforeDispatch(string kind)
    {
        var options = CreateOptions();
        var valid = CreateCursor(options).Encode("previous")!;
        options.Cursor = kind switch
        {
            "wrong-tool" => new PaginationCursor("another-tool", options.Account, options.Table, null, null, "100", null).Encode("previous"),
            "invalid-payload" => valid[..(valid.LastIndexOf('.') + 1)] + "!",
            "blank-payload" => valid[..(valid.LastIndexOf('.') + 1)],
            _ => valid + " "
        };

        var validation = new ValidationResult();
        Command.ValidateOptions(options, validation);
        Assert.False(validation.IsValid);
        Assert.Equal("Invalid storage table entity query cursor.", validation.TelemetrySafeMessage);
        var response = await ExecuteCommandAsync(CreateArguments(options));
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData("account", false)]
    [InlineData("account", true)]
    [InlineData("table", false)]
    [InlineData("table", true)]
    [InlineData("filter", false)]
    [InlineData("filter", true)]
    [InlineData("select", false)]
    [InlineData("select", true)]
    [InlineData("top", false)]
    [InlineData("top", true)]
    [InlineData("tenant", false)]
    [InlineData("tenant", true)]
    public async Task ExecuteAsync_RejectsChangedOrRemovedFixedArgumentBeforeDispatch(string argument, bool remove)
    {
        var options = CreateOptions();
        options.Filter = "Age gt 30";
        options.Select = ["PartitionKey", "Age"];
        options.Top = 10;
        options.Tenant = "tenant123";
        options.Cursor = CreateCursor(options).Encode("previous");
        var args = CreateArguments(options).ToList();
        var index = args.IndexOf($"--{argument}");
        var count = argument == "select" ? 3 : 2;
        if (remove)
        {
            args.RemoveRange(index, count);
        }
        else
        {
            args[index + 1] = argument switch
            {
                "account" => "storage456",
                "table" => "customers",
                "filter" => "Age gt 31",
                "select" => "RowKey",
                "top" => "11",
                _ => "tenant456"
            };
        }

        var response = await ExecuteCommandAsync(args.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains(remove && (argument is "account" or "table") ? "required" : "does not match the original request",
            response.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Fact]
    public async Task ExecuteAsync_RejectsReorderedSelectBeforeDispatch()
    {
        var options = CreateOptions();
        options.Select = ["PartitionKey", "RowKey"];
        options.Cursor = CreateCursor(options).Encode("previous");
        options.Select = ["RowKey", "PartitionKey"];

        var response = await ExecuteCommandAsync(CreateArguments(options));

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Contains("does not match the original request", response.Message);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_DefaultAndExplicitTop100UseSameCursor(bool explicitFirst)
    {
        var options = CreateOptions();
        options.Top = explicitFirst ? 100 : null;
        Service.QueryTableEntities(options.Account, options.Table, null, null, 100, null, null, TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult([], "previous"));
        Service.QueryTableEntities(options.Account, options.Table, null, null, 100, "previous", null, TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult([], null));

        var first = ValidateAndDeserializeResponse(await ExecuteCommandAsync(CreateArguments(options)),
            StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.NotNull(first.NextCursor);
        options.Top = explicitFirst ? null : 100;
        options.Cursor = first.NextCursor;
        var last = ValidateAndDeserializeResponse(await ExecuteCommandAsync(CreateArguments(options)),
            StorageJsonContext.Default.TableEntityQueryCommandResult);

        Assert.Null(last.NextCursor);
        await Service.Received(1).QueryTableEntities(options.Account, options.Table, null, null, 100, "previous", null,
            TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("account-blank")]
    [InlineData("account-short")]
    [InlineData("account-long")]
    [InlineData("account-uppercase")]
    [InlineData("account-unicode")]
    [InlineData("table-short")]
    [InlineData("table-long")]
    [InlineData("table-digit")]
    [InlineData("table-reserved")]
    [InlineData("table-unicode")]
    [InlineData("top-low")]
    [InlineData("top-high")]
    [InlineData("filter-blank")]
    [InlineData("filter-long")]
    [InlineData("filter-control")]
    [InlineData("select-comma")]
    [InlineData("select-digit")]
    [InlineData("select-long")]
    [InlineData("select-many")]
    [InlineData("token-long")]
    [InlineData("token-control")]
    public async Task ValidateOptions_RejectsInputBoundsWithSafeTelemetryBeforeDispatch(string kind)
    {
        var options = CreateOptions();
        switch (kind)
        {
            case "account-blank":
                options.Account = " ";
                break;
            case "account-short":
                options.Account = "ab";
                break;
            case "account-long":
                options.Account = new string('a', 25);
                break;
            case "account-uppercase":
                options.Account = "Secret";
                break;
            case "account-unicode":
                options.Account = "storage\u00e9";
                break;
            case "table-short":
                options.Table = "Ab";
                break;
            case "table-long":
                options.Table = new string('A', 64);
                break;
            case "table-digit":
                options.Table = "1Secret";
                break;
            case "table-reserved":
                options.Table = "TaBlEs";
                break;
            case "table-unicode":
                options.Table = "Table\u00e9";
                break;
            case "top-low":
                options.Top = 0;
                break;
            case "top-high":
                options.Top = 1001;
                break;
            case "filter-blank":
                options.Filter = " ";
                break;
            case "filter-long":
                options.Filter = new string('x', 8193);
                break;
            case "filter-control":
                options.Filter = Secret + "\n";
                break;
            case "select-comma":
                options.Select = [Secret + ",Name"];
                break;
            case "select-digit":
                options.Select = ["1Secret"];
                break;
            case "select-long":
                options.Select = [new string('A', 256)];
                break;
            case "select-many":
                options.Select = Enumerable.Range(0, 256).Select(i => $"Property{i}").ToArray();
                break;
            case "token-long":
                options.Cursor = CreateCursor(options).Encode(new string('t', 16385));
                break;
            case "token-control":
                options.Cursor = CreateCursor(options).Encode(Secret + "\n");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }

        var validation = new ValidationResult();
        Command.ValidateOptions(options, validation);

        Assert.False(validation.IsValid);
        Assert.NotEmpty(validation.Errors);
        Assert.Equal("Invalid storage table entity query options.", validation.TelemetrySafeMessage);
        Assert.DoesNotContain(Secret, validation.TelemetrySafeMessage);
        Assert.DoesNotContain("Secret", validation.TelemetrySafeMessage);
        var response = await ExecuteCommandAsync(CreateArguments(options));
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData("account")]
    [InlineData("table")]
    [InlineData("filter")]
    [InlineData("select")]
    [InlineData("cursor")]
    public void ValidateOptions_DoesNotIncludeSuppliedSecretInMessages(string argument)
    {
        var options = CreateOptions();
        switch (argument)
        {
            case "account":
                options.Account = Secret;
                break;
            case "table":
                options.Table = Secret;
                break;
            case "filter":
                options.Filter = Secret + "\n";
                break;
            case "select":
                options.Select = [Secret];
                break;
            case "cursor":
                options.Cursor = Secret;
                break;
        }
        var validation = new ValidationResult();

        Command.ValidateOptions(options, validation);

        Assert.False(validation.IsValid);
        Assert.DoesNotContain(Secret, string.Join('\n', validation.Errors));
        Assert.DoesNotContain(Secret, validation.TelemetrySafeMessage);
        Assert.Equal(argument == "cursor" ? "Invalid storage table entity query cursor." : "Invalid storage table entity query options.",
            validation.TelemetrySafeMessage);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidateOptions_RejectsEmptySelectOrProperty(bool emptyArray)
    {
        var options = CreateOptions();
        options.Select = emptyArray ? [] : [string.Empty];
        var validation = new ValidationResult();

        Command.ValidateOptions(options, validation);

        Assert.False(validation.IsValid);
        Assert.Equal("Invalid storage table entity query options.", validation.TelemetrySafeMessage);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(32768, "Invalid storage table entity query cursor.")]
    [InlineData(32769, "--cursor must not exceed 32768 characters.")]
    public async Task ValidateOptions_EnforcesEncodedCursorLimit(int length, string telemetryMessage)
    {
        var options = CreateOptions();
        options.Cursor = new string('x', length);
        var validation = new ValidationResult();

        Command.ValidateOptions(options, validation);

        Assert.False(validation.IsValid);
        Assert.Equal(telemetryMessage, validation.TelemetrySafeMessage);
        Assert.DoesNotContain(options.Cursor, string.Join('\n', validation.Errors));
        var response = await ExecuteCommandAsync(CreateArguments(options));
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Empty(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_AcceptsInclusiveInputBounds(bool maximum)
    {
        var options = CreateOptions();
        options.Account = new string('a', maximum ? 24 : 3);
        options.Table = new string('A', maximum ? 63 : 3);
        options.Top = maximum ? 1000 : 1;
        options.Filter = maximum ? "Name eq '" + new string('x', 8182) + "'" : "Age eq 1";
        options.Select = maximum
            ? Enumerable.Range(0, 255).Select(i => "P" + i.ToString(CultureInfo.InvariantCulture).PadLeft(254, 'x')).ToArray()
            : ["_", "A"];
        var rawToken = new string('t', maximum ? 16384 : 1);
        options.Cursor = CreateCursor(options).Encode(rawToken);
        Service.QueryTableEntities(options.Account, options.Table, options.Filter,
                Arg.Is<string[]>(select => select.SequenceEqual(options.Select)), options.Top.Value, rawToken, null,
                TestContext.Current.CancellationToken)
            .Returns(new TableEntityQueryResult([], null));

        var validation = new ValidationResult();
        Command.ValidateOptions(options, validation);
        Assert.True(validation.IsValid);
        var response = await ExecuteCommandAsync(CreateArguments(options));
        var result = ValidateAndDeserializeResponse(response, StorageJsonContext.Default.TableEntityQueryCommandResult);
        Assert.Empty(result.Entities);
        Assert.Single(Service.ReceivedCalls());
    }

    [Theory]
    [InlineData(400, "Invalid table query")]
    [InlineData(401, "Authentication failed")]
    [InlineData(403, "Storage Table Data Reader")]
    [InlineData(404, "not found")]
    [InlineData(500, "Unable to query")]
    public async Task ExecuteAsync_SanitizesRequestFailedExceptionAndPreservesStatus(int status, string expected)
    {
        var exception = new RequestFailedException(status, Secret, "sensitive-error-code", new Exception(InnerSecret));

        var response = await ExecuteWithServiceExceptionAsync(exception);

        AssertSafeError(response, (HttpStatusCode)status, expected, exception.Message);
        Assert.DoesNotContain("sensitive-error-code", JsonSerializer.Serialize(response.Results));
    }

    [Theory]
    [InlineData("unexpected", HttpStatusCode.InternalServerError)]
    [InlineData("authentication", HttpStatusCode.Unauthorized)]
    [InlineData("obo", HttpStatusCode.Forbidden)]
    [InlineData("timeout", HttpStatusCode.GatewayTimeout)]
    [InlineData("task-canceled", HttpStatusCode.GatewayTimeout)]
    [InlineData("operation-canceled", HttpStatusCode.InternalServerError)]
    public async Task ExecuteAsync_SanitizesOtherExceptionsAndPreservesStatus(string kind, HttpStatusCode status)
    {
        var inner = new Exception(InnerSecret);
        Exception exception = kind switch
        {
            "unexpected" => new Exception(Secret, inner),
            "authentication" => new AuthenticationFailedException(Secret, inner),
            "obo" => new OnBehalfOfUserTokenRequiredException(),
            "timeout" => new TimeoutException(Secret, inner),
            "task-canceled" => new TaskCanceledException(Secret, inner, TestContext.Current.CancellationToken),
            _ => new OperationCanceledException(Secret, inner, TestContext.Current.CancellationToken)
        };

        var response = await ExecuteWithServiceExceptionAsync(exception);

        var expected = kind switch
        {
            "authentication" => "Authentication failed",
            "obo" => "Storage Table Data Reader",
            _ => "Unable to query"
        };
        AssertSafeError(response, status, expected, exception.Message);
        // The sanitized RequestFailedException is deliberately handled a second time by the base command.
        // Cancellation/timeout status must survive even though its final public message is the generic fallback.
    }

    private async Task<CommandResponse> ExecuteWithServiceExceptionAsync(Exception exception)
    {
        Service.QueryTableEntities("storage123", "Customers", null, null, 100, null, null, TestContext.Current.CancellationToken)
            .ThrowsAsync(exception);

        var response = await ExecuteCommandAsync("--account", "storage123", "--table", "Customers");

        Assert.Single(Service.ReceivedCalls());
        foreach (var call in Logger.ReceivedCalls())
        {
            foreach (var argument in call.GetArguments())
            {
                Assert.DoesNotContain(Secret, argument?.ToString() ?? string.Empty);
                Assert.DoesNotContain(InnerSecret, argument?.ToString() ?? string.Empty);
                Assert.False(argument is Exception);
            }
        }
        return response;
    }

    private static void AssertSafeError(CommandResponse response, HttpStatusCode status, string expected, string originalMessage)
    {
        Assert.Equal(status, response.Status);
        Assert.Contains(expected, response.Message);
        Assert.NotNull(response.Results);
        var payload = JsonSerializer.Serialize(response.Results);
        foreach (var output in new[] { response.Message, payload })
        {
            Assert.DoesNotContain(Secret, output);
            Assert.DoesNotContain(InnerSecret, output);
            Assert.DoesNotContain(originalMessage, output);
        }
        using var document = JsonDocument.Parse(payload);
        Assert.Equal(nameof(RequestFailedException), document.RootElement.GetProperty("type").GetString());
    }

    private static TableEntityQueryOptions CreateOptions() => new() { Account = "storage123", Table = "Customers" };

    private PaginationCursor CreateCursor(TableEntityQueryOptions options) => new(
        Command.Id, options.Account, options.Table, options.Filter,
        options.Select is null ? null : string.Join(",", options.Select),
        (options.Top ?? 100).ToString(CultureInfo.InvariantCulture), options.Tenant);

    private static string[] CreateArguments(TableEntityQueryOptions options)
    {
        List<string> args = ["--account", options.Account, "--table", options.Table];
        if (options.Filter is not null)
        {
            args.AddRange(["--filter", options.Filter]);
        }
        if (options.Select is not null)
        {
            args.Add("--select");
            args.AddRange(options.Select);
        }
        if (options.Top is not null)
        {
            args.AddRange(["--top", options.Top.Value.ToString(CultureInfo.InvariantCulture)]);
        }
        if (options.Cursor is not null)
        {
            args.AddRange(["--cursor", options.Cursor]);
        }
        if (options.Tenant is not null)
        {
            args.AddRange(["--tenant", options.Tenant]);
        }
        return args.ToArray();
    }
}
