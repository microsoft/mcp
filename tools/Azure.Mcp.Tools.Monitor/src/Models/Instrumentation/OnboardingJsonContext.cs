// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Monitor.Instrumentation.Detectors;
using Azure.Mcp.Tools.Monitor.Tools.Instrumentation;

namespace Azure.Mcp.Tools.Monitor.Models.Instrumentation;

#pragma warning disable MSMCPJSON002 // Onboarding preserves indented, case-insensitive configuration contracts separately from command responses.
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AnalysisTemplate))]
[JsonSerializable(typeof(BrownfieldFindings))]
[JsonSerializable(typeof(GeneratorConfig))]
[JsonSerializable(typeof(InstrumentationData))]
[JsonSerializable(typeof(OrchestratorResponse))]
internal partial class OnboardingJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
