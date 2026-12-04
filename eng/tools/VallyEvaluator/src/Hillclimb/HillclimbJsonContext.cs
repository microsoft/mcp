// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using VallyEvaluator.Hillclimb.Models;

namespace VallyEvaluator.Hillclimb;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ExperimentSummary))]
[JsonSerializable(typeof(RunSummary))]
[JsonSerializable(typeof(DecisionResult))]
[JsonSerializable(typeof(PathCheckResult))]
[JsonSerializable(typeof(FailurePacket))]
[JsonSerializable(typeof(RunReport))]
internal partial class HillclimbJsonContext : JsonSerializerContext
{
}
