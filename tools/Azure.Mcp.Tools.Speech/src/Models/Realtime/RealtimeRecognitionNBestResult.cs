// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Speech.Models.Realtime;

public record RealtimeRecognitionNBestResult
{
    public double? Confidence { get; set; }

    public string? Lexical { get; set; }

    public string? ITN { get; set; }

    public string? MaskedITN { get; set; }

    public string? Display { get; set; }

    public List<RealtimeRecognitionWordResult>? Words { get; set; }
}
