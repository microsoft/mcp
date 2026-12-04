// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb.Models;
using VallyEvaluator.Models;
using YamlDotNet.Serialization;

namespace VallyEvaluator;

[YamlStaticContext]
[YamlSerializable(typeof(Evaluation))]
[YamlSerializable(typeof(Stimulus))]
[YamlSerializable(typeof(StimulusGraderConfig))]
[YamlSerializable(typeof(GraderConfigEntry))]
[YamlSerializable(typeof(GraderConfigEntryPair))]
[YamlSerializable(typeof(ExperimentDefinition))]
[YamlSerializable(typeof(ExperimentSplits))]
[YamlSerializable(typeof(ExperimentGates))]
[YamlSerializable(typeof(ExperimentBounds))]
[YamlSerializable(typeof(ImprovementAgentSettings))]
[YamlSerializable(typeof(ExperimentOutputSettings))]
// YamlDotNet's static generator supports a single context per assembly, so hillclimb types live here too.
public partial class VallyYamlStaticContext : StaticContext
{
}
