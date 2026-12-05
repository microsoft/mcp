// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Speech.Models.FastTranscription;

/// <summary>
/// Represents a combined phrase in the Fast Transcription response.
/// </summary>
public record FastTranscriptionCombinedPhrase
{
    /// <summary>
    /// The channel identifier (0-based index).
    /// </summary>
    public int Channel { get; set; }

    /// <summary>
    /// The transcribed text for this phrase.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The locale of the recognized speech.
    /// </summary>
    public string? Locale { get; set; }

    /// <summary>
    /// The confidence score of the recognition (0.0 to 1.0).
    /// </summary>
    public double? Confidence { get; set; }

    /// <summary>
    /// The phrases that make up this combined phrase.
    /// </summary>
    public List<FastTranscriptionPhrase> Phrases { get; set; } = new();
}
