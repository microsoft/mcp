// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Speech.Models.Realtime;
using Azure.Mcp.Tools.Speech.Services;
using Azure.Mcp.Tools.Speech.Services.Recognizers;
using Azure.Mcp.Tools.Speech.Services.Synthesizers;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Speech.Tests.Services;

public class SpeechServiceTests
{
    private readonly IAzureService _azureService;
    private readonly ILogger<SpeechService> _logger;
    private readonly IFastTranscriptionRecognizer _fastTranscriptionRecognizer;
    private readonly IRealtimeTranscriptionRecognizer _realtimeTranscriptionRecognizer;
    private readonly IRealtimeTtsSynthesizer _realtimeTtsSynthesizer;
    private readonly SpeechService _speechService;

    public SpeechServiceTests()
    {
        _azureService = AzureServiceTestHelpers.CreateAzureService();
        _logger = Substitute.For<ILogger<SpeechService>>();
        _fastTranscriptionRecognizer = Substitute.For<IFastTranscriptionRecognizer>();
        _realtimeTranscriptionRecognizer = Substitute.For<IRealtimeTranscriptionRecognizer>();
        _realtimeTtsSynthesizer = Substitute.For<IRealtimeTtsSynthesizer>();

        _speechService = new SpeechService(_azureService, _logger, _fastTranscriptionRecognizer, _realtimeTranscriptionRecognizer, _realtimeTtsSynthesizer);
    }

    [Fact]
    public void Constructor_WithValidParameters_ShouldCreateInstance()
    {
        // Arrange & Act
        var service = new SpeechService(_azureService, _logger, _fastTranscriptionRecognizer, _realtimeTranscriptionRecognizer, _realtimeTtsSynthesizer);

        // Assert
        Assert.NotNull(service);
    }

    [Fact]
    public async Task RecognizeSpeechFromFile_Realtime_DoesNotLogFilePath()
    {
        var filePath = Path.GetTempFileName();
        try
        {
            _realtimeTranscriptionRecognizer.RecognizeAsync(
                Arg.Any<string>(), filePath, Arg.Any<string?>(), Arg.Any<string[]?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(new RealtimeRecognitionContinuousResult { FullText = "recognized text" });

            var result = await _speechService.RecognizeSpeechFromFile(
                "https://speech.cognitiveservices.azure.com/", filePath, "en-US",
                format: "simple", cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(result);
            var logCalls = _logger.ReceivedCalls()
                .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
                .ToArray();
            Assert.Contains(logCalls, call => call.GetArguments()[2]?.ToString()?
                .Contains("Using Realtime Transcription", StringComparison.Ordinal) == true);
            Assert.All(logCalls, call =>
            {
                var message = call.GetArguments()[2]?.ToString();
                Assert.NotNull(message);
                Assert.DoesNotContain(filePath, message, StringComparison.Ordinal);
                Assert.DoesNotContain(Path.GetFileName(filePath), message, StringComparison.Ordinal);
            });
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void SpeechService_TypeValidation_ShouldHaveCorrectInterfaces()
    {
        // Act
        var type = typeof(SpeechService);

        // Assert
        Assert.True(type.IsClass);
        Assert.False(type.IsAbstract);
        Assert.False(type.IsInterface);

        // Verify it has a public constructor
        var constructors = type.GetConstructors();
        Assert.NotEmpty(constructors);

        // Verify it has the RecognizeSpeechFromFile method
        var recognizeMethod = type.GetMethod("RecognizeSpeechFromFile");
        Assert.NotNull(recognizeMethod);
        Assert.True(recognizeMethod.IsPublic);
    }
}
