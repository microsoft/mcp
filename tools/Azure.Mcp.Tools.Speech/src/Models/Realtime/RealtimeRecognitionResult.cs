// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Speech.Models.Realtime;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(RealtimeRecognitionResult), "simple")]
[JsonDerivedType(typeof(RealtimeRecognitionDetailedResult), "detailed")]
public record RealtimeRecognitionResult
{
    public string? Text { get; set; }

    public ulong? Offset { get; set; }

    public ulong? Duration { get; set; }

    public string? Language { get; set; }

    public string? Reason { get; set; }
}
