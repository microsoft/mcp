// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// cspell:ignore Bname reportname Résilience

using System.Text;
using Azure.Mcp.Tools.ResiliencyAgent.Models;
using Azure.Mcp.Tools.ResiliencyAgent.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using Xunit;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Azure.Mcp.Tools.ResiliencyAgent.Tests.Services;

[CollectionDefinition("ArtifactWriter process directory", DisableParallelization = true)]
public sealed class ArtifactWriterTestCollection
{
}

[Collection("ArtifactWriter process directory")]
public sealed class ArtifactWriterTests : IDisposable
{
    private static readonly IFileSystem s_fileSystem = new FileSystem(OptionsFactory.Create(new ServerRuntimeConfiguration()));
    private readonly string _workingDirectory;
    private readonly string _originalDirectory;
    private readonly FixedTimeProvider _timeProvider =
        new(new DateTimeOffset(2026, 11, 12, 9, 30, 45, 123, TimeSpan.Zero));
    private readonly ArtifactWriter _writer;

    public ArtifactWriterTests()
    {
        _originalDirectory = Environment.CurrentDirectory;
        string requestedWorkingDirectory =
            Path.Combine(Path.GetTempPath(), "resiliency-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(requestedWorkingDirectory);
        Environment.CurrentDirectory = requestedWorkingDirectory;
        _workingDirectory = Environment.CurrentDirectory;
        _writer = new ArtifactWriter(
            Substitute.For<ILogger<ArtifactWriter>>(),
            s_fileSystem,
            _timeProvider);
    }

    [Fact]
    public void Write_HttpModeDenialIsNotConvertedToInlineFallback()
    {
        var writer = new ArtifactWriter(Substitute.For<ILogger<ArtifactWriter>>(),
            new FileSystem(OptionsFactory.Create(new ServerRuntimeConfiguration { Transport = "http" })),
            TimeProvider.System);
        var artifact = new AgentArtifact("main.bicep", null, "text/plain", "content", "bicep");

        Assert.Throws<UnauthorizedAccessException>(() => writer.Write([artifact], "conv-1"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_workingDirectory));
    }

    [Fact]
    public void Write_PutsContentInAFileUnderTheWorkingDirectory()
    {
        var artifact = new AgentArtifact("main.bicep", "template", "text/plain", "param a string", "bicep");

        var written = _writer.Write([artifact], "conv-1");

        WrittenArtifact only = AssertWritten(written);
        Assert.Equal("main.bicep", only.Name);
        Assert.Equal("bicep", only.Format);
        Assert.True(File.Exists(only.Path));
        Assert.Equal("param a string", File.ReadAllText(only.Path));
        Assert.StartsWith(_workingDirectory, only.Path, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            Path.Combine("azure-resiliency", "bicep-20261112T093045123Z"),
            only.Path,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            ArtifactWriter.CreateMarkdownLink(only.Name, only.Path),
            only.MarkdownLink);
    }

    [Fact]
    public void Write_UsesSemanticFamilyForZonalResiliencyArtifacts()
    {
        var artifact = new AgentArtifact(
            "Zone-Resilient Posture Report.md",
            "posture",
            "text/markdown",
            "# Zonal Posture Report",
            "resiliencyagent",
            "zonal-resiliency");

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-zr"));

        Assert.Contains(
            Path.Combine("azure-resiliency", "zonal-resiliency-20261112T093045123Z"),
            written.Path,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Write_UsesSemanticFamilyForStayResilientArtifacts()
    {
        var artifact = new AgentArtifact(
            "FullList.md",
            "complete list",
            "text/markdown",
            "# Full list",
            "md",
            "stay-resilient");

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-stay"));

        Assert.Contains(
            Path.Combine("azure-resiliency", "stay-resilient-20261112T093045123Z"),
            written.Path,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Write_UsesStrictUtf8WithoutBom()
    {
        const string content = "# Résilience\n\n東京 — ✅";
        var artifact = new AgentArtifact("report.md", null, "text/markdown", content, "md");

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-1"));
        byte[] bytes = File.ReadAllBytes(written.Path);
        byte[] expected = new UTF8Encoding(false, true).GetBytes(content);

        Assert.Equal(expected, bytes);
        Assert.False(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
        Assert.Equal(content, new UTF8Encoding(false, true).GetString(bytes));
    }

    [Theory]
    [InlineData("../../escape.txt")]
    [InlineData("..\\..\\escape.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\System32\\evil.txt")]
    public void Write_KeepsAgentSuppliedNamesInsideTheOutputFolder(string hostileName)
    {
        // Artifact names arrive from a remote service and are treated as untrusted input.
        var artifact = new AgentArtifact(hostileName, null, "text/plain", "content", null);

        var written = _writer.Write([artifact], "conv-1");

        WrittenArtifact only = AssertWritten(written);
        Assert.StartsWith(_workingDirectory, only.Path, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("..", only.Path, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData("\t \u2003--..  ")]
    public void Write_SkipsArtifactsWithAnUnusableName(string name)
    {
        var artifact = new AgentArtifact(name, null, "text/plain", "content", null);

        Assert.Empty(_writer.Write([artifact], "conv-1"));
    }

    [Fact]
    public void Write_SkipsArtifactsWithNoContent()
    {
        var artifact = new AgentArtifact("empty.bicep", null, "text/plain", null, "bicep");

        Assert.Empty(_writer.Write([artifact], "conv-1"));
    }

    [Theory]
    [InlineData("posture-report", "text/markdown", null, "posture-report.md")]
    [InlineData("posture-report.json", "text/markdown", null, "posture-report.md")]
    [InlineData("corrected", "text/plain", "bicep", "corrected.bicep")]
    [InlineData("corrected.txt", "text/plain", "bicep", "corrected.bicep")]
    [InlineData("corrected", "text/markdown", "bicep", "corrected.bicep")]
    [InlineData("already.bicep", "text/plain", "bicep", "already.bicep")]
    [InlineData("main", "text/plain", "arm", "main.json")]
    [InlineData("main.txt", "text/plain", "arm", "main.json")]
    [InlineData("main.json", "application/json", "arm", "main.json")]
    [InlineData("main", "text/plain", "terraform", "main.tf")]
    [InlineData("main.txt", "text/plain", "terraform", "main.tf")]
    [InlineData("main.tf", "text/plain", "terraform", "main.tf")]
    [InlineData("main", "text/plain", "tf", "main.tf")]
    [InlineData("variables.tfvars", "text/plain", "terraform", "variables.tfvars")]
    public void Write_AddsAUsefulExtension(
        string name,
        string mimeType,
        string? format,
        string expectedName)
    {
        var artifact = new AgentArtifact(name, null, mimeType, "content", format);

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-1"));

        Assert.Equal(expectedName, written.Name);
        Assert.True(File.Exists(written.Path));
    }

    [Theory]
    [InlineData(
        "Zone-Resilient Posture Report",
        "text/markdown",
        null,
        "Zone-ResilientPostureReport.md")]
    [InlineData(
        "  report name.md  ",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "report\tname.md",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "report\nname.md",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "report\u2028name.md",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "report\u2029name.md",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "report\u001Bname.md",
        "text/markdown",
        null,
        "reportname.md")]
    [InlineData(
        "already-safe_name.v1.md",
        "text/markdown",
        null,
        "already-safe_name.v1.md")]
    public void Write_RemovesWhitespaceWithoutChangingContent(
        string name,
        string mimeType,
        string? format,
        string expectedName)
    {
        const string content = "content remains exactly the same";
        var artifact = new AgentArtifact(name, null, mimeType, content, format);

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-1"));

        Assert.Equal(expectedName, written.Name);
        Assert.Equal(content, File.ReadAllText(written.Path));
        Assert.Equal(
            ArtifactWriter.CreateMarkdownLink(expectedName, written.Path),
            written.MarkdownLink);
    }

    [Fact]
    public void Write_RejectsNamesThatCollideAfterWhitespaceRemoval()
    {
        var first = new AgentArtifact("Zone Report.md", null, "text/markdown", "first", null);
        var second = new AgentArtifact("Zone  Report.md", null, "text/markdown", "second", null);

        var written = _writer.Write([first, second], "conv-1");

        Assert.All(written, result => Assert.Null(result.WorkspaceArtifact));
        Assert.False(Directory.Exists(Path.Combine(_workingDirectory, "azure-resiliency")));
    }

    [Fact]
    public void Write_RejectsDuplicateArtifactNamesWithoutWritingAPartialSet()
    {
        var first = new AgentArtifact("main.bicep", null, "text/plain", "param first string", "bicep");
        var second = new AgentArtifact("main.bicep", null, "text/plain", "param second string", "bicep");

        var written = _writer.Write([first, second], "conv-1");

        Assert.All(written, result => Assert.Null(result.WorkspaceArtifact));
        Assert.False(Directory.Exists(Path.Combine(_workingDirectory, "azure-resiliency")));
    }

    [Fact]
    public void Write_PreservesExistingRootArtifactAndUsesCanonicalNameInTimestampedSet()
    {
        string outputDirectory = Path.Combine(_workingDirectory, "azure-resiliency");
        Directory.CreateDirectory(outputDirectory);
        string existingPath = Path.Combine(outputDirectory, "main.bicep");
        File.WriteAllText(existingPath, "existing");
        var artifact = new AgentArtifact("main.bicep", null, "text/plain", "new", "bicep");

        WrittenArtifact written = AssertWritten(_writer.Write([artifact], "conv-1"));

        Assert.Equal("existing", File.ReadAllText(existingPath));
        Assert.Equal("main.bicep", written.Name);
        Assert.Equal("new", File.ReadAllText(written.Path));
        Assert.NotEqual(existingPath, written.Path);
    }

    [Fact]
    public void Write_UsesNextMillisecondFolderAcrossInvocations()
    {
        var artifact = new AgentArtifact("main.bicep", null, "text/plain", "content", "bicep");

        WrittenArtifact first = AssertWritten(_writer.Write([artifact], "conv-1"));
        WrittenArtifact second = AssertWritten(_writer.Write([artifact], "conv-2"));

        Assert.Equal("main.bicep", first.Name);
        Assert.Equal("main.bicep", second.Name);
        Assert.Equal("content", File.ReadAllText(first.Path));
        Assert.Equal("content", File.ReadAllText(second.Path));
        Assert.NotEqual(Path.GetDirectoryName(first.Path), Path.GetDirectoryName(second.Path));
        Assert.EndsWith(
            "bicep-20261112T093045123Z",
            Path.GetDirectoryName(first.Path),
            StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(
            "bicep-20261112T093045124Z",
            Path.GetDirectoryName(second.Path),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Write_ReturnsInMemoryArtifactWhenWorkspaceDirectoryCannotBeCreated()
    {
        File.WriteAllText(Path.Combine(_workingDirectory, "azure-resiliency"), "blocking file");
        var artifact = new AgentArtifact("main.bicep", null, "text/plain", "content", "bicep");

        ArtifactWriteResult result = Assert.Single(_writer.Write([artifact], "conv-1"));

        Assert.Same(artifact, result.Artifact);
        Assert.Equal("main.bicep", result.Name);
        Assert.Null(result.WorkspaceArtifact);
        Assert.EndsWith(
            Path.Combine("bicep-20261112T093045123Z", "main.bicep"),
            result.IntendedRelativePath,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Write_DoesNotRetryWithSuffixWhenStreamWriteFails()
    {
        int createCount = 0;
        var writer = new ArtifactWriter(
            Substitute.For<ILogger<ArtifactWriter>>(),
            s_fileSystem,
            _ =>
            {
                createCount++;
                return new ThrowingWriteStream();
            });
        var artifact = new AgentArtifact("main.bicep", null, "text/plain", "content", "bicep");

        ArtifactWriteResult result = Assert.Single(writer.Write([artifact], "conv-1"));

        Assert.Equal(1, createCount);
        Assert.Equal("main.bicep", result.Name);
        Assert.Null(result.WorkspaceArtifact);
    }

    [Fact]
    public void Write_SecondFileFailureRemovesStagedArtifactSet()
    {
        int createCount = 0;
        var writer = new ArtifactWriter(
            Substitute.For<ILogger<ArtifactWriter>>(),
            s_fileSystem,
            path => ++createCount == 1
                ? s_fileSystem.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                : new ThrowingWriteStream(),
            _timeProvider);
        var artifacts = new[]
        {
            new AgentArtifact("main.bicep", null, "text/plain", "first", "bicep"),
            new AgentArtifact("module.bicep", null, "text/plain", "second", "bicep")
        };

        var results = writer.Write(artifacts, "conv-1");

        Assert.Equal(2, createCount);
        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.Null(result.WorkspaceArtifact));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(_workingDirectory, "azure-resiliency")));
    }

    [Theory]
    [InlineData(
        "main.bicep",
        "main.bicep",
        "main.bicep")]
    [InlineData(
        "Zone-Resilient Posture Report.md",
        "Zone-Resilient Posture Report.md",
        "Zone-Resilient Posture Report.md")]
    [InlineData(
        "Report (final) [1] #demo.md",
        "Report (final) [1] #demo.md",
        @"Report \(final\) \[1\] \#demo.md")]
    [InlineData(
        "![open](unexpected)#.md",
        "![open](unexpected)#.md",
        @"\!\[open\]\(unexpected\)\#.md")]
    public void CreateMarkdownLink_EscapesLabelAndFileUri(
        string displayName,
        string fileName,
        string expectedLabel)
    {
        string path = Path.Combine(_workingDirectory, "azure-resiliency", fileName);
        string expectedUri = new Uri(Path.GetFullPath(path)).AbsoluteUri
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("[", "%5B", StringComparison.Ordinal)
            .Replace("]", "%5D", StringComparison.Ordinal);

        Assert.Equal(
            $"[{expectedLabel}]({expectedUri})",
            ArtifactWriter.CreateMarkdownLink(displayName, path));
    }

    [Fact]
    public void CreateMarkdownLink_UsesWindowsFileUriForWindowsAbsolutePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        const string path = @"C:\workspace\azure-resiliency\main.bicep";

        Assert.Equal(
            "[main.bicep](file:///C:/workspace/azure-resiliency/main.bicep)",
            ArtifactWriter.CreateMarkdownLink("main.bicep", path));
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _originalDirectory;
        try
        {
            Directory.Delete(_workingDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is not worth failing a test run over.
        }
    }

    private static WrittenArtifact AssertWritten(IReadOnlyList<ArtifactWriteResult> results) =>
        Assert.IsType<WrittenArtifact>(Assert.Single(results).WorkspaceArtifact);

    private sealed class ThrowingWriteStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new IOException("Simulated write failure.");

        public override void Write(ReadOnlySpan<byte> buffer) =>
            throw new IOException("Simulated write failure.");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
