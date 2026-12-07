// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Microsoft.Mcp.Analyzers.Tests;

public sealed class JsonContextFixesTests()
{
    private static readonly ImmutableArray<MetadataReference> References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToImmutableArray<MetadataReference>();

    [Fact]
    public async Task FixesRemoveOnlyRedundantAttributesAndPreserveFormatting()
    {
        const string source = """
            #nullable enable
            using System.Text.Json.Serialization;
            public class Model {
                // Retain this contract note.
                [JsonPropertyName("name")]
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                public string? Name { get; set; }
                [JsonPropertyName("external_name")] public string? ExternalName { get; set; }
            }
            [JsonSerializable(typeof(Model))]
            [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
            public abstract class TestContext() : JsonSerializerContext(null);
            """;
        var (compilation, diagnostics) = await Compile(source);
        Assert.Equal(2, diagnostics.Length);
        var tree = Assert.Single(compilation.SyntaxTrees);
        var fixedText = JsonContextFixes.FixText(tree, compilation.GetSemanticModel(tree), diagnostics).ToString();
        string newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        Assert.Contains($"    // Retain this contract note.{newline}    public string? Name {{ get; set; }}", fixedText);
        Assert.Contains("[JsonPropertyName(\"external_name\")] public string? ExternalName", fixedText);
        Assert.Empty((await Compile(fixedText)).Diagnostics);
    }

    [Fact]
    public async Task SortingChangesOnlyAttributeContents()
    {
        const string source = """
            using System.Text.Json.Serialization;
            public class Z;
            public class A;
            // Keep the context documentation.
            [JsonSerializable(typeof(Z))]
            [JsonSerializable(typeof(A))]
            [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
            public abstract class TestContext() : JsonSerializerContext(null);
            """;
        var (compilation, diagnostics) = await Compile(source);
        Assert.Equal("MSMCPJSON004", Assert.Single(diagnostics).Id);
        var tree = Assert.Single(compilation.SyntaxTrees);
        var fixedText = JsonContextFixes.FixText(tree, compilation.GetSemanticModel(tree), diagnostics).ToString();
        Assert.Equal(source.Replace("typeof(Z)", "typeof(Temporary)").Replace("typeof(A)", "typeof(Z)").Replace("typeof(Temporary)", "typeof(A)"), fixedText);
        Assert.Empty((await Compile(fixedText)).Diagnostics);
    }

    [Fact]
    public async Task RemovingOneAttributeFromCombinedList_LeavesOtherAttributesIntact()
    {
        const string source = """
            #nullable enable
            using System.Text.Json.Serialization;
            public class Model {
                [JsonPropertyName("name"), System.Obsolete("Retained")]
                public string? Name { get; set; }
            }
            [JsonSerializable(typeof(Model))]
            [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
            public abstract class TestContext() : JsonSerializerContext(null);
            """;
        var (compilation, diagnostics) = await Compile(source);
        var tree = Assert.Single(compilation.SyntaxTrees);
        var fixedText = JsonContextFixes.FixText(tree, compilation.GetSemanticModel(tree), diagnostics).ToString();
        Assert.Contains("    [System.Obsolete(\"Retained\")]", fixedText);
        Assert.DoesNotContain("JsonPropertyName", fixedText);
        Assert.Empty((await Compile(fixedText)).Diagnostics);
    }

    [Fact]
    public async Task RemovingFirstAttributeFromTargetedList_NormalizesSeparatorWhitespace()
    {
        const string source = """
            #nullable enable
            using System.Text.Json.Serialization;
            public sealed record Model(
                [property: JsonPropertyName("id"), JsonPropertyOrder(1)] string? Id);
            [JsonSerializable(typeof(Model))]
            [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
            public abstract class TestContext() : JsonSerializerContext(null);
            """;
        var (compilation, diagnostics) = await Compile(source);
        var tree = Assert.Single(compilation.SyntaxTrees);
        var fixedText = JsonContextFixes.FixText(tree, compilation.GetSemanticModel(tree), diagnostics).ToString();
        Assert.Contains("    [property: JsonPropertyOrder(1)] string? Id);", fixedText);
        Assert.DoesNotContain("JsonPropertyName(\"id\")", fixedText);
        Assert.Empty((await Compile(fixedText)).Diagnostics.Where(diagnostic => diagnostic.Id == "MSMCPJSON005"));
    }

    private static async Task<(CSharpCompilation Compilation, ImmutableArray<Diagnostic> Diagnostics)> Compile(string source)
    {
        var compilation = CSharpCompilation.Create("FixTests",
            [CSharpSyntaxTree.ParseText(source, path: "TestContext.cs")], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(item => item.Severity == DiagnosticSeverity.Error));
        var diagnostics = await compilation.WithAnalyzers([new JsonContextAnalyzer()]).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return (compilation, diagnostics);
    }
}
