// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Options.Inventory;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;
using Azure.Mcp.Tools.AzureMigrate.Services;

namespace Azure.Mcp.Tools.AzureMigrate.Tests.Inventory;

public class InventoryCommandTests
{
    private const string Sas = "https://acct.blob.core.windows.net/c/inv/input.zip?sv=2022-11-02&sp=w&sr=b&sig=abc%3D";

    [Fact]
    public void BuildUploadCommand_QuotesSasAndDisablesLengthCheck()
    {
        string? cmd = CreateInventoryCommand.BuildUploadCommand(Sas);

        Assert.Equal(
            $"azcopy copy \"<path to your file>\" \"{Sas}\" --from-to=LocalBlob --blob-type=BlockBlob --overwrite=true --check-length=false",
            cmd);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://acct/x")]
    [InlineData("https://acct/x?sig=\"bad")]
    public void BuildUploadCommand_RejectsInvalidUrl(string? url) =>
        Assert.Null(CreateInventoryCommand.BuildUploadCommand(url));

    [Theory]
    [InlineData(null, false, "{}")]
    [InlineData("only prod", false, "{\"message\":\"only prod\"}")]
    [InlineData("set web-01 OS", true, "{\"inputType\":\"Text\",\"message\":\"set web-01 OS\"}")]
    public void BuildInvokeBody_SelectsBlobOrTextInput(string? message, bool textOnly, string expected) =>
        Assert.Equal(expected, CreateInventoryCommand.BuildInvokeBody(message, textOnly));

    [Theory]
    [InlineData("inv-1", "memory is in GB", false)]
    [InlineData(null, "memory is in GB", true)]
    [InlineData("bad id!", "memory is in GB", true)]
    [InlineData("inv-1", null, true)]
    public void UpdateValidate_RequiresSessionAndMessage(string? sessionId, string? message, bool expectError) =>
        Assert.Equal(expectError, UpdateInventoryCommand.Validate(sessionId, message) is not null);

    [Fact]
    public void UpdateResult_HasNoUploadCommandAndTracksInline()
    {
        var result = UpdateInventoryCommand.Result("inv-1", "op-1", "req-1", 202);

        Assert.True(result.Success);
        Assert.Equal("inv-1", result.SessionId);
        Assert.Equal("op-1", result.OperationId);
        Assert.Null(result.UploadCommand);
        Assert.Null(result.UploadWindowMinutes);
        Assert.Contains("'" + GetInventoryStatusCommand.UpdatingLine + "' if the user changed or corrected inventory data", result.Instructions);
        Assert.Contains("'" + GetInventoryStatusCommand.CheckingLine + "' if they only asked a question", result.Instructions);
        Assert.Contains("Do not say which tool you used", result.Instructions);
        Assert.Contains("in this same reply, start tracking", result.Instructions);
        Assert.Contains("inventory wait tool", result.Instructions);
        Assert.Contains("text-only true", result.Instructions);
        Assert.DoesNotContain(GetInventoryStatusCommand.ProcessingLine, result.Instructions);
    }

    [Fact]
    public void WaitTextOnlyInstructions_KeepWaitingQuietlyUntilCompleted()
    {
        string running = WaitInventoryCommand.TextOnlyInstructions("Running", isCompleted: false, errorCode: null);

        Assert.Contains("Write nothing to the user", running);
        Assert.Contains("text-only true", running);
    }

    [Fact]
    public void WaitTextOnlyInstructions_AnswerInPlainChatWithoutTheStatusCard()
    {
        string done = WaitInventoryCommand.TextOnlyInstructions("Succeeded", isCompleted: true, errorCode: null);

        Assert.Contains("plain chat with no card", done);
        Assert.Contains("Do not call the inventory status tool", done);
        Assert.Contains("Here is your updated refined inventory: **[Download the refined inventory]", done);
        Assert.Contains("For a question, do not call the export tool", done);
        Assert.Contains("name up to 5 of them", done);
        Assert.Contains("Do not start a cost estimate, business case or ROI summary, or ask for its region", done);
        Assert.Contains("Want me to create an assessment for this inventory?", done);

        string warned = WaitInventoryCommand.TextOnlyInstructions("Succeeded", isCompleted: true, errorCode: null, hasWarnings: true);
        Assert.Contains("never offer, suggest or start a cost estimate or business case", warned);
        Assert.DoesNotContain("Want me to create an assessment", warned);
    }

    [Theory]
    [InlineData("inv-0123456789abcdef", true)]
    [InlineData("a_b-C", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("has space", false)]
    [InlineData("abcdefghijklmnopqrstu", false)]
    public void IsValidSessionId(string? id, bool expected) =>
        Assert.Equal(expected, DiscoveryServiceApi.IsValidSessionId(id));

    [Fact]
    public void OperationStatusUrl_IsBuiltFromSessionAndOperation()
    {
        Guid op = Guid.Parse("11111111-2222-3333-4444-555555555555");

        Assert.Equal(
            "https://ds/mcprestapi/sessions/s1/operationstatus/11111111-2222-3333-4444-555555555555?api-version=2026-11-11-preview",
            DiscoveryServiceApi.OperationStatusUrl("https://ds", "s1", op));
    }

    [Fact]
    public void ReadActiveSessionId_ParsesConflictError()
    {
        const string body = "{\"error\":{\"code\":\"ActiveSessionAlreadyExists\",\"message\":\"An active Session 'inv-abc' already exists.\"}}";

        Assert.Equal("inv-abc", DiscoveryServiceApi.ReadActiveSessionId(body));
        Assert.Null(DiscoveryServiceApi.ReadActiveSessionId("{\"error\":{\"code\":\"Other\"}}"));
    }

    [Fact]
    public void ParseStatus_Running_IsNotCompleted()
    {
        var r = GetInventoryStatusCommand.Parse("s1", "op", new(200, "{\"id\":\"op\",\"status\":\"Running\"}", null, 30));

        Assert.True(r.Success);
        Assert.Equal("Running", r.Status);
        Assert.False(r.IsCompleted);
        Assert.Equal(30, r.RetryAfterSeconds);
    }

    [Fact]
    public void ParseStatus_Succeeded_ReturnsResult()
    {
        var r = GetInventoryStatusCommand.Parse("s1", "op",
            new(200, "{\"status\":\"Succeeded\",\"properties\":{\"result\":{\"servers\":3}}}", null, null));

        Assert.True(r.IsCompleted);
        Assert.Equal("{\"servers\":3}", r.Result);
        Assert.Null(r.RetryAfterSeconds);
    }

    [Fact]
    public void ParseStatus_Failed_ReturnsError()
    {
        var r = GetInventoryStatusCommand.Parse("s1", "op",
            new(200, "{\"status\":\"Failed\",\"error\":{\"code\":\"NoFileUploadedForImport\",\"message\":\"No file.\"}}", null, null));

        Assert.True(r.Success);
        Assert.True(r.IsCompleted);
        Assert.Equal("NoFileUploadedForImport", r.ErrorCode);
        Assert.Equal("No file.", r.ErrorMessage);
        Assert.Contains("not uploaded within the upload window", r.Instructions);
    }

    [Fact]
    public void ParseStatus_NotFound_Fails()
    {
        var r = GetInventoryStatusCommand.Parse("s1", "op", new(404, "{}", "x", null));

        Assert.False(r.Success);
        Assert.Equal(404, r.HttpStatus);
    }

    [Fact]
    public void ParseStatus_WithHaSubject_UsesItInMessages()
    {
        var running = GetInventoryStatusCommand.Parse("ha-1", "op", new(200, "{\"status\":\"Running\"}", null, null), "HA assessment");
        var notFound = GetInventoryStatusCommand.Parse("ha-1", "op", new(404, "{}", "x", null), "HA assessment");

        Assert.Contains("the HA assessment is still in progress", running.Instructions);
        Assert.Contains("No HA assessment operation was found", notFound.Error);
    }

    [Fact]
    public void FileInstructions_StartTrackingWithoutWaitingForUser()
    {
        string instructions = CreateInventoryCommand.FileInstructions();

        Assert.Contains("Inventory started.", instructions);
        Assert.Contains("do not wait for the user to say the upload has finished", instructions);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("only the VMware servers", true)]
    public void UploadNextInstructions_HandSessionToUploadTool(string? message, bool mentionsMessage)
    {
        string instructions = CreateInventoryCommand.UploadNextInstructions("inv-1", message);

        Assert.Contains("call the inventory upload tool with session-id 'inv-1'", instructions);
        Assert.Equal(mentionsMessage, instructions.Contains("same message"));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void RunningInstructions_WriteProcessingLineOnlyAfterUpload(bool uploaded, bool writesProcessingLine)
    {
        string instructions = GetInventoryStatusCommand.RunningInstructions(uploaded);

        Assert.Equal(writesProcessingLine, instructions.Contains(GetInventoryStatusCommand.ProcessingLine));
        Assert.Contains("call the inventory wait tool again", instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RunningInstructions_BeforeUpload_WriteWaitingLineOnceAndKeepWaiting()
    {
        string instructions = GetInventoryStatusCommand.RunningInstructions(false);

        Assert.Contains(CreateInventoryCommand.WaitingForFileLine, instructions);
        Assert.DoesNotContain("end your turn", instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UploadNextInstructions_ListCustomerFilesBeforeTheUploadCall()
    {
        string instructions = CreateInventoryCommand.UploadNextInstructions("inv-1", null);

        Assert.Contains("Before calling the upload tool, only if the user's request names a customer", instructions);
        Assert.Contains("never guess or invent a file", instructions);
        Assert.Contains("run at most two searches", instructions);
        Assert.Contains("(1) a file search (OneDrive and SharePoint) for the customer name, for zip, CSV and XLSX files", instructions);
        Assert.Contains("(2) a message search of Teams chats, channels and emails for the customer name", instructions);
        Assert.Contains("take the files attached to or linked in the messages it returns", instructions);
        Assert.Contains("do not search spelling variants", instructions);
        Assert.Contains("Do not list chats or channels, do not page through chat messages", instructions);
        Assert.Contains($"Pass at most {CreateInventoryCommand.MaxFoundFiles} files", instructions);
        Assert.Contains("do not write the files in your reply; the upload panel lists them", instructions);
        Assert.Contains("Pass them to the upload tool in 'found-files'", instructions);
        Assert.Contains("'<file name> | <https link to the file> | <chat, channel, email or folder name>, shared by <person>'", instructions);
        Assert.Contains("If no customer is named or nothing is found, omit 'found-files'", instructions);
        Assert.Contains($"add ' | {CreateInventoryCommand.NoAccessMarker}' at the end of their line", instructions);
        Assert.Contains("Do not open, download or read the files yourself", instructions);
        Assert.True(
            instructions.IndexOf("found-files", StringComparison.Ordinal) <
            instructions.IndexOf("call the inventory upload tool with session-id 'inv-1'", StringComparison.Ordinal));
    }

    [Fact]
    public void ParseFoundFiles_KeepsHttpsLinksOnlyAndCapsTheList()
    {
        string text = "- collector 1.zip | https://contoso.sharepoint.com/a/collector%201.zip | Coke chat, shared by Ann\n" +
            "servers.csv | javascript:alert(1) | Email from Bob\n" +
            "secret.zip | https://contoso.sharepoint.com/b/secret.zip | Ops chat, shared by Cy | No Access\n" +
            "\n" +
            "notes.zip\n" +
            string.Join("\n", Enumerable.Range(0, 20).Select(i => $"extra{i}.zip | | x"));

        IReadOnlyList<CreateInventoryCommand.FoundFile>? files = CreateInventoryCommand.ParseFoundFiles(text);

        Assert.NotNull(files);
        Assert.Equal(CreateInventoryCommand.MaxFoundZips, files.Count);
        Assert.Equal(new("collector 1.zip", "https://contoso.sharepoint.com/a/collector%201.zip", "Coke chat, shared by Ann"), files[0]);
        Assert.Equal(new("servers.csv", null, "Email from Bob"), files[1]);
        Assert.Equal(new("secret.zip", "https://contoso.sharepoint.com/b/secret.zip", "Ops chat, shared by Cy", true), files[2]);
        Assert.Equal(new("notes.zip", null, null), files[3]);
        Assert.Null(CreateInventoryCommand.ParseFoundFiles("  \n "));
    }

    [Fact]
    public void WidgetFileInstructions_ChainSessionOnlyWaitAfterThePanelLine()
    {
        string instructions = CreateInventoryCommand.WidgetFileInstructions();

        Assert.Contains($"Write only the line '{CreateInventoryCommand.UploadInPanelLine}'", instructions);
        Assert.Contains("Do not search for files again", instructions);
        Assert.Contains("inventory wait tool with only this sessionId (no operation-id)", instructions);
        Assert.Contains("Never call the inventory upload tool again", instructions);
        Assert.DoesNotContain("await-upload", instructions);
        Assert.Contains("'start' true", instructions);
        Assert.DoesNotContain("end your turn", instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WaitTextOnlyInstructions_ImportRepliesWithTextSummaryNotCard()
    {
        string running = WaitInventoryCommand.TextOnlyInstructions("Running", isCompleted: false, errorCode: null, import: true);
        Assert.Contains($"'{GetInventoryStatusCommand.ProcessingLine}'", running);

        string done = WaitInventoryCommand.TextOnlyInstructions("Succeeded", isCompleted: true, errorCode: null, import: true);
        Assert.Contains("plain chat with no card", done);
        Assert.Contains("Inventory ready", done);
        Assert.Contains("Download the imported inventory", done);
        Assert.DoesNotContain("they are in the card", done);
        Assert.DoesNotContain(GetInventoryStatusCommand.ShowSummaryInstructions, done);
    }

    [Fact]
    public void WaitTextOnlyInstructions_ImportGivesEachStillProcessingWaitANewLine()
    {
        string second = WaitInventoryCommand.TextOnlyInstructions("Running", isCompleted: false, errorCode: null, import: true, processingWait: 2);
        string third = WaitInventoryCommand.TextOnlyInstructions("Running", isCompleted: false, errorCode: null, import: true, processingWait: 3);

        Assert.Contains($"'{GetInventoryStatusCommand.StillProcessingLine(2)}'", second);
        Assert.Contains($"'{GetInventoryStatusCommand.StillProcessingLine(3)}'", third);
        Assert.NotEqual(GetInventoryStatusCommand.StillProcessingLine(2), GetInventoryStatusCommand.StillProcessingLine(3));
    }

    [Fact]
    public void UploadWidget_StartsImportOnFilePickAndLeavesTrackingToChat()
    {
        string html = InventoryUploadWidget.Html;

        Assert.Contains("'start': true", html);
        Assert.Contains("'uploaded': true", html);
        Assert.DoesNotContain("azure_catalyst_inventory_status", html);
        Assert.DoesNotContain("'no-wait': true", html);
        Assert.Contains("ui/update-model-context", html);
        Assert.DoesNotContain("ui/message", html);
    }

    [Fact]
    public async Task Wait_WithoutSessionOrOperation_AsksForSessionId()
    {
        var command = new WaitInventoryCommand(null!);

        CommandResponse response = await command.ExecuteAsync(new CommandContext(), new WaitInventoryOptions(), CancellationToken.None);

        string json = JsonSerializer.Serialize(response.Results);
        Assert.Contains("operation-id", json);
        Assert.DoesNotContain("await-upload", json);
    }

    [Fact]
    public async Task SessionOnlyWait_BeforePanelUpload_CallsAgainSilently()
    {
        WaitInventoryCommand.UploadWaitOverride = TimeSpan.FromMilliseconds(300);
        WaitInventoryCommand.UploadCheckInterval = TimeSpan.FromMilliseconds(50);
        try
        {
            CommandResponse response = await new WaitInventoryCommand(null!).ExecuteAsync(new CommandContext(), new WaitInventoryOptions { SessionId = "awaitnone" }, CancellationToken.None);

            string json = JsonSerializer.Serialize(response.Results);
            Assert.Contains("Write nothing to the user", json);
            Assert.Contains("inventory wait tool again right away with only the same sessionId", json);
            Assert.DoesNotContain("end your turn", json);
        }
        finally
        {
            WaitInventoryCommand.UploadWaitOverride = null;
            WaitInventoryCommand.UploadCheckInterval = TimeSpan.FromSeconds(1);
            InventoryUploadRegistry.ClearUploadWait("awaitnone");
        }
    }

    [Fact]
    public async Task SessionOnlyWait_ReturnsOperationAndHandsOffOnceThePanelUploads()
    {
        const string session = "awaitupload";
        InventoryUploadRegistry.SetSessionOperation(session, null);
        WaitInventoryCommand.UploadWaitOverride = TimeSpan.FromSeconds(10);
        WaitInventoryCommand.UploadCheckInterval = TimeSpan.FromMilliseconds(50);
        try
        {
            Task<CommandResponse> wait = new WaitInventoryCommand(null!).ExecuteAsync(new CommandContext(), new WaitInventoryOptions { SessionId = session }, CancellationToken.None);

            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.False(wait.IsCompleted);
            InventoryUploadRegistry.SetSessionOperation(session, "op-await");
            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.False(wait.IsCompleted);
            InventoryUploadRegistry.MarkUploaded("op-await");

            string json = JsonSerializer.Serialize((await wait).Results);
            Assert.Contains("op-await", json);
            Assert.Contains("Processing inventory", json);
            Assert.Contains("inventory wait tool with this sessionId and operationId and text-only true", json);
            Assert.Contains("Never call the inventory upload or status tool", json);
        }
        finally
        {
            WaitInventoryCommand.UploadWaitOverride = null;
            WaitInventoryCommand.UploadCheckInterval = TimeSpan.FromSeconds(1);
            InventoryUploadRegistry.SetSessionOperation(session, null);
        }
    }

    [Fact]
    public async Task UploadStatus_ReportsPanelUploadWithoutChangingTheSession()
    {
        const string session = "statuscheck";
        InventoryUploadRegistry.SetSessionOperation(session, "op-status");
        try
        {
            var command = new UploadInventoryCommand(null!, null!);
            var options = new UploadInventoryOptions { SessionId = session, Status = true };

            string before = JsonSerializer.Serialize((await command.ExecuteAsync(new CommandContext(), options, CancellationToken.None)).Results);
            Assert.Contains("\"uploaded\":false", before);
            Assert.Equal("op-status", InventoryUploadRegistry.SessionOperation(session));

            InventoryUploadRegistry.MarkUploaded("op-status");
            string after = JsonSerializer.Serialize((await command.ExecuteAsync(new CommandContext(), options, CancellationToken.None)).Results);
            Assert.Contains("\"uploaded\":true", after);
            Assert.Contains("op-status", after);
            Assert.Equal("op-status", InventoryUploadRegistry.SessionOperation(session));
        }
        finally
        {
            InventoryUploadRegistry.SetSessionOperation(session, null);
        }
    }

    [Fact]
    public void SessionSummaryInstructions_SummariseBackendSummaryInFewLines()
    {
        string unknown = WaitInventoryCommand.SessionSummaryInstructions(outputResult: null, hasWarnings: false);
        Assert.Contains("summarise the text in 'summary' in 3 to 4 short lines", unknown);
        Assert.Contains("at most 2 lines", unknown);
        Assert.Contains("no card", unknown);
        Assert.Contains("'**Next step:** '", unknown);
        Assert.Contains("create an assessment", unknown);
        Assert.Contains("output 'refined'", unknown);
        Assert.Contains("[Download the refined inventory](<downloadUrl>)", unknown);
        Assert.Contains("if the summary reports any issue with the import or upload", unknown);
        Assert.Contains("review and refine", unknown);

        string completed = WaitInventoryCommand.SessionSummaryInstructions(outputResult: "Completed", hasWarnings: false);
        Assert.Contains("[Download the refined inventory](<downloadUrl>)", completed);
        Assert.Contains("create an assessment", completed);
        Assert.DoesNotContain("review and refine", completed);

        string backendWarnings = WaitInventoryCommand.SessionSummaryInstructions(outputResult: "CompletedWithWarnings", hasWarnings: false);
        Assert.Contains("[Download the refined inventory](<downloadUrl>)", backendWarnings);
        Assert.Contains("missing or invalid data", backendWarnings);
        Assert.DoesNotContain("create an assessment", backendWarnings);

        string textWarnings = WaitInventoryCommand.SessionSummaryInstructions(outputResult: "Completed", hasWarnings: true);
        Assert.Contains("missing or invalid data", textWarnings);
        Assert.DoesNotContain("create an assessment", textWarnings);

        Assert.True(WaitInventoryCommand.HasImportWarnings("completedwithwarnings", false));
        Assert.False(WaitInventoryCommand.HasImportWarnings("Completed", false));
    }

    [Theory]
    [InlineData(1, "checking your server details")]
    [InlineData(2, "building your inventory summary")]
    [InlineData(3, "Almost done")]
    [InlineData(7, "Almost done")]
    public void RunningInstructions_LaterProcessingWaitsWriteTheirOwnLine(int processingWait, string expected)
    {
        string instructions = GetInventoryStatusCommand.RunningInstructions(true, processingWait);

        Assert.Contains(expected, instructions);
        Assert.DoesNotContain(GetInventoryStatusCommand.ProcessingLine, instructions);
        Assert.Contains("Call the inventory wait tool again", instructions);
    }

    [Theory]
    [InlineData("validation", null, false, "ask for the correct value")]
    [InlineData("auth", null, false, "sign in again")]
    [InlineData("invokeSession", 404, true, "Inventory not found.")]
    [InlineData("invokeSession", 400, true, "upload the inventory file first")]
    [InlineData("invokeSession", 503, true, "temporary service problem")]
    [InlineData("createSession", null, false, "temporary service problem")]
    [InlineData("invokeSession", 404, false, "Inventory could not be started.")]
    [InlineData("createSession", 403, false, "Inventory could not be started.")]
    public void GetFailureInstructions_SelectsByStepAndStatus(string step, int? status, bool textOnly, string expected) =>
        Assert.Contains(expected, CreateInventoryCommand.GetFailureInstructions(step, status, textOnly));

    [Theory]
    [InlineData(400, "{\"error\":{\"fdsErrorCode\":\"BadRequest\",\"message\":\"An invalid parameter SessionState was passed.\"}}", true)]
    [InlineData(400, "{\"error\":{\"fdsErrorCode\":\"BadRequest\",\"message\":\"An invalid parameter InputType was passed.\"}}", false)]
    [InlineData(500, "SessionState", false)]
    [InlineData(400, null, false)]
    public void IsSessionBusy_DetectsInvokeRejectedWhileSessionRuns(int? status, string? error, bool expected) =>
        Assert.Equal(expected, CreateInventoryCommand.IsSessionBusy(status, error));

    [Fact]
    public void Fail_UsesExplicitInstructionsWhenGiven()
    {
        var r = CreateInventoryCommand.Fail("createSession", "inv-1", "req", 409, "conflict",
            instructions: CreateInventoryCommand.ActiveSessionInstructions("inv-old"));

        Assert.False(r.Success);
        Assert.Contains("'inv-old'", r.Instructions);
    }

    [Fact]
    public void ChooseSessionInstructions_AskBeforeContinuingOrStartingNew()
    {
        string instructions = CreateInventoryCommand.ChooseSessionInstructions("inv-old");

        Assert.Contains("Do not choose for them", instructions);
        Assert.Contains("'Continue in the same session'", instructions);
        Assert.Contains("'Start a new session'", instructions);
        Assert.Contains("session-id 'inv-old'", instructions);
        Assert.Contains("call the session archive tool without asking again", instructions);
    }

    [Fact]
    public void ParseStatus_NotFound_InventoryOffersNewInventory_HaUnchanged()
    {
        var inventory = GetInventoryStatusCommand.Parse("s1", "op", new(404, "{}", "x", null));
        var ha = GetInventoryStatusCommand.Parse("ha-1", "op", new(404, "{}", "x", null), "HA assessment");

        Assert.Contains("offer to start a new inventory", inventory.Instructions);
        Assert.Null(ha.Instructions);
    }

    [Fact]
    public void GetInstructions_Succeeded_InventoryOffersNextSteps_HaUnchanged()
    {
        string clean = GetInventoryStatusCommand.GetInstructions("Succeeded", true, null);
        Assert.Contains("Want me to create an assessment for this inventory?", clean);
        Assert.Contains("Reply with ONLY one line in bold, '**Next step:** '", clean);
        Assert.Contains("do not call the export tool", clean);
        Assert.Contains("call the inventory update tool with their question", clean);
        Assert.DoesNotContain("Inventory ready:", clean);
        Assert.DoesNotContain("Download the imported inventory", clean);
        Assert.DoesNotContain("offer to export", GetInventoryStatusCommand.GetInstructions("Succeeded", true, null, "HA assessment"));
        Assert.DoesNotContain("export tool", GetInventoryStatusCommand.GetInstructions("Failed", true, null));
        Assert.DoesNotContain("export tool", GetInventoryStatusCommand.GetInstructions("Succeeded", true, null, "HA assessment"));
    }

    [Fact]
    public void InventorySummaryWidget_UsesItsOwnProfessionalTitle()
    {
        Assert.Contains("<title>Azure Catalyst · Inventory summary</title>", InventorySummaryWidget.Html);
        Assert.Contains("appInfo: { name: 'Azure Catalyst · Inventory summary'", InventorySummaryWidget.Html);
        Assert.DoesNotContain("Business case</title>", InventorySummaryWidget.Html);
    }

    [Fact]
    public void ParseStatus_SucceededWithWarnings_AsksToFixBeforeTheCostEstimate()
    {
        const string Body =
            "{\"status\":\"Succeeded\",\"properties\":{\"result\":\"**Import completed with warnings.**\\n\\nData-quality items:\\n" +
            "- **1 server** has no usable storage capacity.\"}}";

        var warned = GetInventoryStatusCommand.Parse("s1", "op", new(200, Body, null, null));
        var clean = GetInventoryStatusCommand.Parse("s1", "op", new(200, "{\"status\":\"Succeeded\",\"properties\":{\"result\":\"Inventory ready.\"}}", null, null));

        Assert.Contains("review the servers with missing or invalid data in the card above", warned.Instructions);
        Assert.Contains("Do not offer, suggest or start a cost estimate", warned.Instructions);
        Assert.DoesNotContain("Want me to create an assessment", warned.Instructions);
        Assert.DoesNotContain("would fill in those values", warned.Instructions);
        Assert.DoesNotContain("upload it again", warned.Instructions);
        Assert.DoesNotContain("upload it again", clean.Instructions);
        Assert.DoesNotContain("Continue anyway", clean.Instructions);
    }

    [Fact]
    public void ParseStatus_IgnoresOutputResult_AndFollowsTheResultText()
    {
        var clean = GetInventoryStatusCommand.Parse("s1", "op", new(200,
            "{\"status\":\"Succeeded\",\"properties\":{\"result\":\"Inventory ready.\",\"outputResult\":\"CompletedWithWarnings\"}}", null, null));
        var warned = GetInventoryStatusCommand.Parse("s1", "op", new(200,
            "{\"status\":\"Succeeded\",\"properties\":{\"result\":\"One remaining warning affects 3 servers.\",\"outputResult\":\"Completed\"}}", null, null));

        Assert.False(clean.HasWarnings);
        Assert.DoesNotContain("Continue anyway", clean.Instructions);
        Assert.True(warned.HasWarnings);
        Assert.Contains("review the servers with missing or invalid data in the card above", warned.Instructions);
        Assert.True(new InventoryOperationResult(200, "Succeeded", "One remaining warning affects 3 servers.").HasWarnings);
        Assert.False(new InventoryOperationResult(200, "Succeeded", "Inventory ready.").HasWarnings);
    }

    [Theory]
    [InlineData("**Import completed with warnings.** Rows imported.", true)]
    [InlineData("Data-quality items:\n- **2 servers** have missing memory.", true)]
    [InlineData("- **Warning:** 3 servers have no usable allocated storage capacity.", true)]
    [InlineData("Warnings: 2 servers have missing memory.", true)]
    [InlineData("One remaining warning affects **3 servers** with no usable value in **Allocated storage (GB)**.", true)]
    [InlineData("2 warnings remain for servers with missing memory.", true)]
    [InlineData("**3 servers** lack operating-system information; their OS remains unknown. This is a minor note and does not block import.", true)]
    [InlineData("The operating system is invalid for server web-01.", true)]
    [InlineData("Inventory ready: 12 servers, all with a known operating system.", false)]
    [InlineData("0 servers lack operating-system information.", false)]
    [InlineData("Inventory ready: 12 servers. No warnings were found.", false)]
    [InlineData("Inventory ready: 12 servers. 0 warnings.", false)]
    [InlineData("Inventory ready: 12 servers. No issues were found.", false)]
    [InlineData(null, false)]
    public void InventoryIssues_HasWarnings_DetectsTheAgentsWarningWording(string? result, bool expected) =>
        Assert.Equal(expected, InventoryIssues.HasWarnings(result));

    [Fact]
    public void ParseStatus_InventoryRunning_TellsAgentToKeepTracking()
    {
        var r = GetInventoryStatusCommand.Parse("s1", "op", new(200, "{\"status\":\"Running\"}", null, null));

        Assert.Contains("keep calling it until isCompleted is true", r.Instructions);
        Assert.Contains("Never tell them to upload their file or that you are waiting for it", r.Instructions);
        Assert.Contains("Call the inventory wait tool again with the same", r.Instructions);
        Assert.Contains("'Processing inventory…'", r.Instructions);
        Assert.DoesNotContain("wait for them to confirm the upload", r.Instructions);
    }

    private static readonly DiscoveryServiceApi.DsResponse s_running = new(200, "{\"status\":\"Running\"}", null, null);
    private static readonly DiscoveryServiceApi.DsResponse s_succeeded = new(200, "{\"status\":\"Succeeded\",\"properties\":{\"result\":\"ok\"}}", null, null);

    private static async Task<(GetInventoryStatusCommand.GetInventoryStatusCommandResult Result, int Calls, List<TimeSpan> Delays)> WaitAsync(
        params DiscoveryServiceApi.DsResponse[] responses)
    {
        int calls = 0;
        List<TimeSpan> delays = [];
        var result = await GetInventoryStatusCommand.WaitForCompletionAsync(
            "s1", "op",
            _ => Task.FromResult(responses[Math.Min(calls++, responses.Length - 1)]),
            (d, _) => { delays.Add(d); return Task.CompletedTask; },
            CancellationToken.None);
        return (result, calls, delays);
    }

    [Fact]
    public async Task WaitForCompletion_PollsUntilSucceeded()
    {
        var (result, calls, delays) = await WaitAsync(s_running, s_running, s_succeeded);

        Assert.True(result.IsCompleted);
        Assert.Equal("ok", result.Result);
        Assert.Equal(3, calls);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)], delays);
    }

    [Fact]
    public async Task WaitForCompletion_StillRunningAfterAllChecks_ReturnsRunning()
    {
        var (result, calls, delays) = await WaitAsync(s_running);

        Assert.True(result.Success);
        Assert.False(result.IsCompleted);
        Assert.Equal(GetInventoryStatusCommand.s_pollDelays.Length + 1, calls);
        Assert.Equal(GetInventoryStatusCommand.MaxWaitSeconds, (int)delays.Sum(d => d.TotalSeconds));
    }

    [Fact]
    public async Task WaitForCompletion_RetriesTransientError()
    {
        var (result, calls, _) = await WaitAsync(s_running, new(503, "{}", "busy", null), s_succeeded);

        Assert.True(result.IsCompleted);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task WaitForCompletion_NotFound_ReturnsImmediately()
    {
        var (result, calls, delays) = await WaitAsync(new DiscoveryServiceApi.DsResponse(404, "{}", "x", null));

        Assert.False(result.Success);
        Assert.Equal(1, calls);
        Assert.Empty(delays);
    }

    private const string ReadSas = "https://acct.blob.core.windows.net/c/inv/output.csv?sv=2022-11-02&sp=r&sr=b&sig=abc%3D";

    [Fact]
    public void ExportUrl_IsBuiltFromSession() =>
        Assert.Equal(
            "https://ds/mcprestapi/sessions/s1/export?api-version=2026-11-11-preview&artifacts=internal",
            DiscoveryServiceApi.ExportUrl("https://ds", "s1", "internal"));

    [Fact]
    public void BuildDownloadCommand_QuotesSas()
    {
        Assert.Equal(
            $"azcopy copy \"{ReadSas}\" \"<path to save the file>\" --from-to=BlobLocal",
            ExportInventoryCommand.BuildDownloadCommand(ReadSas));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a url")]
    [InlineData("ftp://acct/x")]
    [InlineData("https://acct/x?sig=\"bad")]
    public void BuildDownloadCommand_RejectsInvalidUrl(string? url) =>
        Assert.Null(ExportInventoryCommand.BuildDownloadCommand(url));

    [Theory]
    [InlineData("uri")]
    [InlineData("Uri")]
    public void ParseExport_Success_ReturnsLinkAndCommand(string propertyName)
    {
        var r = ExportInventoryCommand.Parse("s1", "refined", new(200, $"{{\"{propertyName}\":\"{ReadSas}\"}}", null, null));

        Assert.True(r.Success);
        Assert.Equal(ReadSas, r.DownloadUrl);
        Assert.Equal(ExportInventoryCommand.BuildDownloadCommand(ReadSas), r.DownloadCommand);
        Assert.Contains("clickable Markdown link", r.Instructions);
    }

    [Fact]
    public void ParseExport_MissingUri_Fails()
    {
        var r = ExportInventoryCommand.Parse("s1", "refined", new(200, "{}", null, null));

        Assert.False(r.Success);
        Assert.Null(r.DownloadUrl);
    }

    [Fact]
    public void ParseExport_NotReady_TellsUserToCheckStatus()
    {
        var r = ExportInventoryCommand.Parse("s1", "refined", new(400, "{\"error\":{\"code\":\"InvalidParameter\"}}", "bad", null));

        Assert.False(r.Success);
        Assert.Equal(400, r.HttpStatus);
        Assert.Contains("refined inventory file is not available yet", r.Instructions);
    }

    [Fact]
    public void ParseExport_NotFound_Fails()
    {
        var r = ExportInventoryCommand.Parse("s1", "refined", new(404, "{}", "x", null));

        Assert.False(r.Success);
        Assert.Equal(404, r.HttpStatus);
        Assert.Contains("No inventory was found", r.Error);
    }

    [Theory]
    [InlineData(null, "refined", "external")]
    [InlineData("", "refined", "external")]
    [InlineData("Refined", "refined", "external")]
    [InlineData(" OFFLINE ", "offline", "internal")]
    public void NormalizeOutput_MapsToArtifacts(string? input, string expectedOutput, string expectedArtifacts)
    {
        string? output = ExportInventoryCommand.NormalizeOutput(input);

        Assert.Equal(expectedOutput, output);
        Assert.Equal(expectedArtifacts, DiscoveryServiceApi.ToArtifacts(output!));
    }

    [Theory]
    [InlineData("internal")]
    [InlineData("external")]
    [InlineData("zip")]
    public void NormalizeOutput_RejectsUnknownValue(string input) =>
        Assert.Null(ExportInventoryCommand.NormalizeOutput(input));

    [Fact]
    public void ParseExport_Offline_NamesOfflinePackage()
    {
        var r = ExportInventoryCommand.Parse("s1", "offline", new(200, $"{{\"uri\":\"{ReadSas}\"}}", null, null));

        Assert.True(r.Success);
        Assert.Equal("offline", r.Output);
        Assert.Contains("offline zip package is ready", r.Instructions);
    }

    [Fact]
    public void ReadActiveSessionIds_ReturnsOnlyActiveSessionsOfSkill()
    {
        const string json = """
            {"value":[
              {"id":"inv-a","properties":{"skillType":"Discovery","sessionState":"InvocationSucceeded"}},
              {"id":"inv-b","properties":{"skillType":"Discovery","sessionState":"Archived"}},
              {"id":"bc-c","properties":{"skillType":"Unknown","sessionState":"InvocationSucceeded"}},
              {"id":"inv-d","properties":{"skillType":"discovery","sessionState":"Invoking"}}
            ]}
            """;

        Assert.Equal(["inv-a", "inv-d"], Azure.Mcp.Tools.AzureMigrate.Commands.Session.ArchiveSessionCommand.ReadActiveSessionIds(json, "Discovery"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    [InlineData("{\"value\":{}}")]
    public void ReadActiveSessionIds_InvalidBody_ReturnsEmpty(string? json) =>
        Assert.Empty(Azure.Mcp.Tools.AzureMigrate.Commands.Session.ArchiveSessionCommand.ReadActiveSessionIds(json, "Discovery"));

    [Fact]
    public void ArchiveSession_BuildResult_BusinessCaseFails_IsIgnored()
    {
        var r = Azure.Mcp.Tools.AzureMigrate.Commands.Session.ArchiveSessionCommand.BuildResult(
            new(true, true, null), new(false, true, "conflict"));

        Assert.True(r.Success);
        Assert.True(r.InventoryArchived);
        Assert.False(r.BusinessCaseArchived);
        Assert.Equal("Business case: conflict", r.Error);
        Assert.Contains("Previous session closed", r.Instructions);
        Assert.DoesNotContain("business case", r.Instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ArchiveSession_BuildResult_InventoryFails_ReportsInventoryOnly()
    {
        var r = Azure.Mcp.Tools.AzureMigrate.Commands.Session.ArchiveSessionCommand.BuildResult(
            new(false, true, "timeout"), new(false, true, "conflict"));

        Assert.False(r.Success);
        Assert.Contains("inventory could not be closed", r.Instructions);
        Assert.DoesNotContain("business case", r.Instructions, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ArchiveSession_BuildResult_BothClosed_Succeeds()
    {
        var r = Azure.Mcp.Tools.AzureMigrate.Commands.Session.ArchiveSessionCommand.BuildResult(
            new(true, true, null), new(true, false, null));

        Assert.True(r.Success);
        Assert.Contains("Previous session closed", r.Instructions);
    }
}