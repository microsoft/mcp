// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Speech.Models.Realtime;

public record RealtimeRecognitionWordResult
{
    public string? Word { get; set; }

    public ulong? Offset { get; set; }

    public ulong? Duration { get; set; }
}
