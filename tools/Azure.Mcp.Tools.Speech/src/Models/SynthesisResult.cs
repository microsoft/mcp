// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Speech.Models;

public class SynthesisResult
{
    public string? FilePath { get; set; }

    public long AudioSize { get; set; }

    public string? Format { get; set; }

    public string? Voice { get; set; }

    public string? Language { get; set; }
}
