// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Speech.Commands.Stt;
using Azure.Mcp.Tools.Speech.Commands.Tts;
using Azure.Mcp.Tools.Speech.Models;
using Azure.Mcp.Tools.Speech.Models.FastTranscription;
using Azure.Mcp.Tools.Speech.Models.Realtime;
using Xunit;

namespace Azure.Mcp.Tools.Speech.Tests;

public class SpeechJsonContractTests
{
    [Fact]
    public void FastTranscriptionRequest_PreservesRestWireContract()
    {
        var request = new FastTranscriptionRequest
        {
            Locales = ["en-US"],
            ProfanityFilterMode = "Masked",
            PhraseList = "hello;world",
            Channels = [0],
            Diarization = new() { Enabled = false, MinSpeakers = 1, MaxSpeakers = 2 }
        };

        AssertJsonEqual("""
            {
                "locales": ["en-US"],
                "profanityFilterMode": "Masked",
                "phraseList": "hello;world",
                "channels": [0],
                "diarization": { "enabled": false, "minSpeakers": 1, "maxSpeakers": 2 }
            }
            """, JsonSerializer.SerializeToElement(request, SpeechJsonContext.Default.FastTranscriptionRequest));
        AssertJsonEqual("""{"locales":[]}""",
            JsonSerializer.SerializeToElement(new FastTranscriptionRequest(), SpeechJsonContext.Default.FastTranscriptionRequest));
    }

    [Fact]
    public void FastTranscriptionResult_PreservesRestAndCommandContracts()
    {
        const string wireJson = """
            {
                "durationMilliseconds": 1000,
                "combinedPhrases": [{
                    "channel": 0, "text": "Hello", "locale": "en-US", "confidence": 0.9,
                    "phrases": [{
                        "offsetMilliseconds": 0, "durationMilliseconds": 1000,
                        "text": "Hello", "locale": "en-US", "confidence": 0.9,
                        "words": [{
                            "text": "Hello", "offsetMilliseconds": 0,
                            "durationMilliseconds": 1000, "confidence": 0.9
                        }]
                    }]
                }]
            }
            """;
        var result = new FastTranscriptionResult
        {
            DurationMilliseconds = 1000,
            CombinedPhrases =
            [
                new()
                {
                    Channel = 0, Text = "Hello", Locale = "en-US", Confidence = 0.9,
                    Phrases =
                    [
                        new()
                        {
                            OffsetMilliseconds = 0, DurationMilliseconds = 1000,
                            Text = "Hello", Locale = "en-US", Confidence = 0.9,
                            Words = [new() { Text = "Hello", OffsetMilliseconds = 0, DurationMilliseconds = 1000, Confidence = 0.9 }]
                        }
                    ]
                }
            ]
        };

        AssertJsonEqual(wireJson, JsonSerializer.SerializeToElement(result, SpeechJsonContext.Default.FastTranscriptionResult));
        var parsed = JsonSerializer.Deserialize(wireJson, SpeechJsonContext.Default.FastTranscriptionResult);
        Assert.NotNull(parsed);
        Assert.Equal(1000, parsed.DurationMilliseconds);
        Assert.Equal("Hello", Assert.Single(Assert.Single(Assert.Single(parsed.CombinedPhrases).Phrases).Words).Text);

        var commandResult = new SttRecognizeCommand.SttRecognizeCommandResult(SpeechRecognitionResult.FromFastTranscriptionResult(result));
        AssertJsonEqual($$$"""{"result":{"fastTranscriptionResult":{{{wireJson}}},"recognizerType":1}}""",
            JsonSerializer.SerializeToElement(commandResult, SpeechJsonContext.Default.SttRecognizeCommandResult));
    }

    [Fact]
    public void RealtimeCommandResult_PreservesPolymorphismAcronymsAndNullOmission()
    {
        var result = SpeechRecognitionResult.FromRealtimeResult(new()
        {
            FullText = "Hello",
            Segments =
            [
                new() { Text = "Hello" },
                new RealtimeRecognitionDetailedResult
                {
                    Text = "Hello", Offset = 0, Duration = 1000, Language = "en-US", Reason = "RecognizedSpeech",
                    NBest =
                    [
                        new()
                        {
                            Confidence = 0.9, Lexical = "hello", ITN = "hello", MaskedITN = "hello", Display = "Hello",
                            Words = [new() { Word = "Hello", Offset = 0, Duration = 1000 }]
                        }
                    ]
                }
            ]
        });
        const string wireJson = """
            {
                "result": {
                    "realtimeContinuousResult": {
                        "fullText": "Hello",
                        "segments": [
                            { "$type": "simple", "text": "Hello" },
                            {
                                "$type": "detailed", "text": "Hello", "offset": 0, "duration": 1000,
                                "language": "en-US", "reason": "RecognizedSpeech",
                                "nBest": [{
                                    "confidence": 0.9, "lexical": "hello", "itn": "hello",
                                    "maskedITN": "hello", "display": "Hello",
                                    "words": [{ "word": "Hello", "offset": 0, "duration": 1000 }]
                                }]
                            }
                        ]
                    },
                    "recognizerType": 0
                }
            }
            """;

        AssertJsonEqual(wireJson, JsonSerializer.SerializeToElement(new SttRecognizeCommand.SttRecognizeCommandResult(result),
            SpeechJsonContext.Default.SttRecognizeCommandResult));
        var parsed = JsonSerializer.Deserialize(wireJson, SpeechJsonContext.Default.SttRecognizeCommandResult);
        Assert.NotNull(parsed);
        Assert.Equal(RecognizerType.Realtime, parsed.Result.RecognizerType);
        Assert.Null(parsed.Result.FastTranscriptionResult);
        var realtime = Assert.IsType<RealtimeRecognitionContinuousResult>(parsed.Result.RealtimeContinuousResult);
        Assert.IsType<RealtimeRecognitionResult>(realtime.Segments[0]);
        var detailed = Assert.IsType<RealtimeRecognitionDetailedResult>(realtime.Segments[1]);
        var best = Assert.Single(detailed.NBest!);
        Assert.Equal("hello", best.ITN);
        Assert.Equal("hello", best.MaskedITN);
        Assert.Equal("Hello", Assert.Single(best.Words!).Word);
    }

    [Fact]
    public void SynthesisCommandResult_PreservesWireKeysAndZeroValues()
    {
        var result = new TtsSynthesizeCommand.TtsSynthesizeCommandResult(new()
        {
            FilePath = "speech.wav",
            AudioSize = 1000,
            Format = "wav",
            Voice = "en-US-JennyNeural",
            Language = "en-US"
        });

        AssertJsonEqual("""
            {"result":{"filePath":"speech.wav","audioSize":1000,"format":"wav","voice":"en-US-JennyNeural","language":"en-US"}}
            """, JsonSerializer.SerializeToElement(result, SpeechJsonContext.Default.TtsSynthesizeCommandResult));
        AssertJsonEqual("""{"result":{"audioSize":0}}""",
            JsonSerializer.SerializeToElement(new TtsSynthesizeCommand.TtsSynthesizeCommandResult(new()),
                SpeechJsonContext.Default.TtsSynthesizeCommandResult));
    }

    private static void AssertJsonEqual(string expected, JsonElement actual)
    {
        using var document = JsonDocument.Parse(expected);
        Assert.True(JsonElement.DeepEquals(document.RootElement, actual), $"Expected: {expected}{Environment.NewLine}Actual: {actual}");
    }
}
