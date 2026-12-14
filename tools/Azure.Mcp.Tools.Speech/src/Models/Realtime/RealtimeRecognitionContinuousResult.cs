// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Speech.Models.Realtime;

public record RealtimeRecognitionContinuousResult
{
    public string? FullText { get; set; }

    public List<RealtimeRecognitionResult> Segments { get; set; } = new();
}
