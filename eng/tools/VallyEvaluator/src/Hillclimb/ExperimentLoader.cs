// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb.Models;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace VallyEvaluator.Hillclimb;

internal static class ExperimentLoader
{
    public const string FileName = "experiment.yaml";

    /// <summary>
    /// Loads <c>experiment.yaml</c> from a directory, or from the file itself when a file path is given.
    /// Unknown properties are errors so that typos in gates or path lists do not silently weaken the experiment.
    /// </summary>
    public static (ExperimentDefinition Experiment, string Directory, string FilePath) Load(string path)
    {
        var filePath = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Experiment file not found: {filePath}", filePath);
        }

        var fullPath = Path.GetFullPath(filePath);
        return (Parse(File.ReadAllText(fullPath)), Path.GetDirectoryName(fullPath)!, fullPath);
    }

    public static ExperimentDefinition Parse(string yaml)
    {
        var deserializer = new StaticDeserializerBuilder(new VallyYamlStaticContext())
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .Build();

        return deserializer.Deserialize<ExperimentDefinition>(yaml) ?? new ExperimentDefinition();
    }
}
