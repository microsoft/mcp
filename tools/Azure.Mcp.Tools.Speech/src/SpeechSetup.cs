// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Speech.Commands.Stt;
using Azure.Mcp.Tools.Speech.Commands.Tts;
using Azure.Mcp.Tools.Speech.Services;
using Azure.Mcp.Tools.Speech.Services.Recognizers;
using Azure.Mcp.Tools.Speech.Services.Synthesizers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;

namespace Azure.Mcp.Tools.Speech;

public class SpeechSetup : IAreaSetup
{
    public string Name => "speech";

    public string Title => "Azure AI Speech";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddEndpointValidation();
        // New recognizer-based architecture for STT
        services.AddSingleton<IFastTranscriptionRecognizer, FastTranscriptionRecognizer>();
        services.AddSingleton<IRealtimeTranscriptionRecognizer, RealtimeTranscriptionRecognizer>();

        // New synthesizer-based architecture for TTS
        services.AddSingleton<IRealtimeTtsSynthesizer, RealtimeTtsSynthesizer>();

        // Orchestration service
        services.AddSingleton<ISpeechService, SpeechService>();

        // Commands
        services.AddSingleton<SttRecognizeCommand>();
        services.AddSingleton<TtsSynthesizeCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var speech = new CommandGroup(Name,
            "Azure AI Speech: transcribe audio, detect language, and synthesize supplied text to an audio file. Synthesis " +
            "does not read text from an input file.",
            Title);

        var stt = new CommandGroup(
            name: "stt",
            description: "Speech-to-text operations - Commands for converting spoken audio to text using Azure AI Services Speech recognition.");

        stt.AddCommand<SttRecognizeCommand>(serviceProvider);

        speech.AddSubGroup(stt);

        var tts = new CommandGroup(
            name: "tts",
            description: "Text-to-speech operations - Commands for converting text to spoken audio using Azure AI Services Speech synthesis.");

        tts.AddCommand<TtsSynthesizeCommand>(serviceProvider);

        speech.AddSubGroup(tts);

        return speech;
    }
}
