using Google.Cloud.Speech.V2;
using Google.Protobuf;
using System.Collections.Concurrent;
using TranscribeApp.Interfaces;

namespace TranscribeApp.Services
{
    public class GoogleSpeechService : ISpeechService
    {
        private readonly AppConfig _config;
        private readonly SpeechClient _client;
        private readonly ConcurrentQueue<byte[]> _audioBuffer;
        private readonly IAdvancedSpeakerRecognitionService? _advancedRecognition;
        private CancellationTokenSource? _streamingCts;
        private Task? _streamingTask;
        private bool _disposed;
        private bool _isStreamingActive;

        // Audio chunk collection for advanced recognition
        private readonly List<byte[]> _audioChunksForRecognition = new();
        private readonly object _audioChunkLock = new object();
        private int _audioChunkCounter = 0;

        public event EventHandler<string>? TranscriptionReceived;
        public event EventHandler<string>? FinalTranscriptionReceived;
        public event EventHandler<SpeakerDiarizedTranscriptionEventArgs>? DiarizedTranscriptionReceived;

        public GoogleSpeechService(AppConfig config, IAdvancedSpeakerRecognitionService? advancedRecognition = null)
        {
            _config = config;
            _audioBuffer = new ConcurrentQueue<byte[]>();
            _advancedRecognition = advancedRecognition;

            // Initialize Google Cloud Speech client
            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", _config.GoogleCloud.CredentialsPath);
            _client = SpeechClient.Create();

            Console.WriteLine($"🎤 GoogleSpeechService initialized with {(advancedRecognition != null ? "advanced" : "standard")} recognition");
        }

        public async Task StartStreamingAsync()
        {
            _streamingCts = new CancellationTokenSource();
            Console.WriteLine("🔊 Google Speech-to-Text klaar voor streaming...");

            // Don't start the actual streaming here - wait for first audio data
            // This prevents timeout issues
        }

        public void StopStreaming()
        {
            _streamingCts?.Cancel();
            _isStreamingActive = false;
            Console.WriteLine("⏹️ Google Speech-to-Text streaming gestopt");
        }

        public void ProcessAudioData(byte[] audioData)
        {
            if (_disposed || audioData == null || audioData.Length == 0) return;

            _audioBuffer.Enqueue(audioData);

            // Collect audio chunks for advanced speaker recognition
            if (_advancedRecognition != null && _config.SpeakerIdentification.EnableSpeakerDiarization)
            {
                lock (_audioChunkLock)
                {
                    _audioChunksForRecognition.Add(audioData);
                    _audioChunkCounter++;

                    // Keep approximately 2 seconds of audio for recognition (40 chunks at 50ms each)
                    if (_audioChunksForRecognition.Count > 40)
                    {
                        _audioChunksForRecognition.RemoveAt(0);
                    }
                }
            }

            // Check if previous streaming task completed and reset flag
            if (_streamingTask?.IsCompleted == true)
            {
                Console.WriteLine("🔄 Vorige streaming task voltooid - flag gereset voor herstart");
                _isStreamingActive = false;
            }

            // Start streaming on first audio data (lazy initialization) or restart after completion
            if (!_isStreamingActive && _streamingCts != null && !_streamingCts.IsCancellationRequested)
            {
                _isStreamingActive = true;
                _streamingTask = Task.Run(async () =>
                {
                    try
                    {
                        await ProcessStreamingRecognitionAsync(_streamingCts.Token);
                    }
                    finally
                    {
                        // Always reset flag when task completes
                        _isStreamingActive = false;
                        Console.WriteLine("🔄 Streaming task afgerond - ready for restart");
                    }
                });
                Console.WriteLine("🔊 Google Speech-to-Text streaming gestart met audio data...");
            }

            // Memory management - keep buffer size reasonable
            while (_audioBuffer.Count > 200) // ~10 seconds of audio
            {
                _audioBuffer.TryDequeue(out _);
            }
        }

        private async Task ProcessStreamingRecognitionAsync(CancellationToken cancellationToken)
        {
            var recognizer = $"projects/{_config.GoogleCloud.ProjectId}/locations/{_config.GoogleCloud.Location}/recognizers/_";

            var config = new RecognitionConfig
            {
                ExplicitDecodingConfig = new ExplicitDecodingConfig
                {
                    Encoding = ExplicitDecodingConfig.Types.AudioEncoding.Linear16,
                    SampleRateHertz = _config.Audio.SampleRate,
                    AudioChannelCount = 1
                },
                Model = _config.SpeechV2.Model,
                LanguageCodes = { _config.Audio.Language },
                Features = new RecognitionFeatures
                {
                    EnableAutomaticPunctuation = _config.SpeechV2.EnableAutomaticPunctuation,
                    EnableWordTimeOffsets = _config.SpeechV2.EnableWordTimeOffsets,
                    MaxAlternatives = _config.SpeechV2.MaxAlternatives
                }
            };

            var streamingConfig = new StreamingRecognitionConfig
            {
                Config = config,
                StreamingFeatures = new StreamingRecognitionFeatures
                {
                    InterimResults = true, // Voor real-time resultaten
                    EnableVoiceActivityEvents = true // Voor snellere detectie van spraak pauzes
                }
            };

            SpeechClient.StreamingRecognizeStream? stream = null;
            try
            {
                stream = _client.StreamingRecognize();

                // Send initial config
                await stream.WriteAsync(new StreamingRecognizeRequest
                {
                    Recognizer = recognizer,
                    StreamingConfig = streamingConfig
                });

                // Use a separate cancellation token to control audio sending
                using var audioSendingCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                // Start listening for responses and sending audio concurrently
                var responseTask = ProcessResponseStreamAsync(stream, cancellationToken);
                var audioTask = SendAudioDataAsync(stream, audioSendingCts.Token);

                // Wait for cancellation or response task completion
                var completedTask = await Task.WhenAny(responseTask, audioTask, Task.Delay(Timeout.Infinite, cancellationToken));

                // Stop audio sending first
                audioSendingCts.Cancel();

                // Wait a bit for audio task to finish cleanly
                try
                {
                    await audioTask.WaitAsync(TimeSpan.FromMilliseconds(500));
                }
                catch
                {
                    // Audio task cleanup timeout - continue
                }

                // Complete the stream if not already cancelled
                if (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        await stream.WriteCompleteAsync();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"⚠️ Fout bij afsluiten stream (verwacht): {ex.Message}");
                    }
                }

                // Wait for response task to complete
                try
                {
                    await responseTask.WaitAsync(TimeSpan.FromMilliseconds(1000));
                }
                catch
                {
                    // Response task cleanup timeout - continue
                }
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // Expected when stopping
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout in streaming recognition: {ex.Message}");
            }
            finally
            {
                try
                {
                    stream?.Dispose();
                }
                catch
                {
                    // Ignore disposal errors
                }
            }
        }

        private async Task ProcessResponseStreamAsync(SpeechClient.StreamingRecognizeStream stream, CancellationToken cancellationToken)
        {
            try
            {
                Console.WriteLine("🔄 Response stream listener gestart...");
                var responseStream = stream.GetResponseStream();
                string lastInterimText = "";
                DateTime lastInterimTime = DateTime.MinValue;

                await foreach (var response in responseStream.WithCancellation(cancellationToken))
                {
                    foreach (var result in response.Results)
                    {
                        if (result.Alternatives.Count > 0)
                        {
                            var transcript = result.Alternatives[0].Transcript.Trim();

                            if (string.IsNullOrWhiteSpace(transcript)) continue;

                            if (result.IsFinal)
                            {
                                // Process speaker diarization if enabled
                                bool hasProcessedWithDiarization = false;
                                if (_config.SpeakerIdentification.EnableSpeakerDiarization)
                                {
                                    var diarizedSegments = await ParseSpeakerDiarization(result);
                                    if (diarizedSegments.Any())
                                    {
                                        Console.WriteLine($"🗣️ Final with speaker diarization: {diarizedSegments.Count()} speakers");
                                        DiarizedTranscriptionReceived?.Invoke(this,
                                            new SpeakerDiarizedTranscriptionEventArgs(diarizedSegments, transcript, result.IsFinal));
                                        hasProcessedWithDiarization = true;
                                    }
                                }

                                // Only send regular final transcription if we haven't already processed with diarization
                                if (!hasProcessedWithDiarization)
                                {
                                    Console.WriteLine($"✅ Final: {transcript}");
                                    FinalTranscriptionReceived?.Invoke(this, transcript);
                                }

                                // Reset interim tracking
                                lastInterimText = "";
                                lastInterimTime = DateTime.MinValue;

                                // Schedule stream restart after final result
                                Task.Run(async () =>
                                {
                                    await Task.Delay(100); // Brief delay
                                    if (!cancellationToken.IsCancellationRequested)
                                    {
                                        Console.WriteLine("🔄 Scheduling stream restart na finale transcriptie...");
                                        _isStreamingActive = false; // Allow restart
                                    }
                                });
                            }
                            else
                            {
                                // Handle interim results with speaker diarization if enabled
                                bool processedWithDiarization = false;
                                if (_config.SpeakerIdentification.EnableSpeakerDiarization)
                                {
                                    var diarizedSegments = await ParseSpeakerDiarization(result);
                                    if (diarizedSegments.Any())
                                    {
                                        Console.WriteLine($"🗣️ Interim with diarization: {diarizedSegments.Count()} speakers");
                                        DiarizedTranscriptionReceived?.Invoke(this,
                                            new SpeakerDiarizedTranscriptionEventArgs(diarizedSegments, transcript, result.IsFinal));
                                        processedWithDiarization = true;
                                    }
                                }

                                // Only process regular interim if not already processed with diarization
                                if (!processedWithDiarization)
                                {
                                    // Filter interim results to reduce "gitter" - optimized for faster response
                                    var now = DateTime.Now;

                                    // Only process interim if:
                                    // 1. It's significantly different from last interim
                                    // 2. Enough time has passed (debounce) - reduced for faster response
                                    // 3. It's substantial enough (length check) - lowered threshold
                                    bool shouldProcess = transcript.Length > 1 && // Lower minimum length for faster response
                                                       (now - lastInterimTime).TotalMilliseconds > 200 && // 200ms debounce (faster)
                                                       !transcript.Equals(lastInterimText, StringComparison.OrdinalIgnoreCase);

                                    if (shouldProcess)
                                    {
                                        Console.WriteLine($"⏳ Filtered Interim: {transcript}");
                                        TranscriptionReceived?.Invoke(this, transcript);

                                        lastInterimText = transcript;
                                        lastInterimTime = now;
                                    }
                                    else
                                    {
                                        // Skip noisy interim result
                                        Console.WriteLine($"🔇 Skipped noisy interim: '{transcript}'");
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine("🛑 Response stream gestopt (verwacht)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout in response stream: {ex.Message}");
            }
        }

        private async Task<IEnumerable<SpeakerSegment>> ParseSpeakerDiarization(StreamingRecognitionResult result)
        {
            var segments = new List<SpeakerSegment>();

            try
            {
                if (result.Alternatives.Count == 0) return segments;

                var alternative = result.Alternatives[0];

                // If there are words with speaker tags, group them by speaker
                if (alternative.Words.Count > 0)
                {
                    var speakerGroups = alternative.Words
                        .Where(w => w.SpeakerLabel != null)
                        .GroupBy(w => w.SpeakerLabel)
                        .ToList();

                    foreach (var group in speakerGroups)
                    {
                        var words = group.OrderBy(w => w.StartOffset?.Seconds ?? 0).ToList();
                        if (!words.Any()) continue;

                        var text = string.Join(" ", words.Select(w => w.Word)).Trim();
                        if (string.IsNullOrEmpty(text)) continue;

                        var segment = new SpeakerSegment
                        {
                            SpeakerId = $"speaker_{group.Key}",
                            Text = text,
                            StartTime = words.First().StartOffset?.ToTimeSpan() ?? TimeSpan.Zero,
                            EndTime = words.Last().EndOffset?.ToTimeSpan() ?? TimeSpan.Zero,
                            Confidence = words.Average(w => w.Confidence)
                        };

                        // Enhanced speaker identification with advanced recognition
                        if (_advancedRecognition != null)
                        {
                            segment = await EnhanceSegmentWithAdvancedRecognition(segment);
                        }

                        segments.Add(segment);
                    }
                }
                else
                {
                    // Fallback: create single segment if no speaker diarization data
                    var segment = new SpeakerSegment
                    {
                        SpeakerId = "speaker_0",
                        Text = alternative.Transcript.Trim(),
                        StartTime = TimeSpan.Zero,
                        EndTime = TimeSpan.Zero,
                        Confidence = alternative.Confidence
                    };

                    // Enhanced speaker identification with advanced recognition
                    if (_advancedRecognition != null)
                    {
                        segment = await EnhanceSegmentWithAdvancedRecognition(segment);
                    }

                    segments.Add(segment);
                }

                Console.WriteLine($"🔍 Parsed {segments.Count} speaker segments from response");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error parsing speaker diarization: {ex.Message}");

                // Fallback: create single segment
                if (result.Alternatives.Count > 0)
                {
                    segments.Add(new SpeakerSegment
                    {
                        SpeakerId = "speaker_0",
                        Text = result.Alternatives[0].Transcript.Trim(),
                        StartTime = TimeSpan.Zero,
                        EndTime = TimeSpan.Zero,
                        Confidence = result.Alternatives[0].Confidence
                    });
                }
            }

            return segments;
        }

        private async Task<SpeakerSegment> EnhanceSegmentWithAdvancedRecognition(SpeakerSegment segment)
        {
            try
            {
                // Get recent audio data for advanced analysis
                byte[] combinedAudio;
                lock (_audioChunkLock)
                {
                    if (!_audioChunksForRecognition.Any())
                    {
                        return segment; // No audio data available
                    }

                    // Combine recent audio chunks for analysis
                    var totalLength = _audioChunksForRecognition.Sum(chunk => chunk.Length);
                    combinedAudio = new byte[totalLength];
                    var offset = 0;

                    foreach (var chunk in _audioChunksForRecognition)
                    {
                        Array.Copy(chunk, 0, combinedAudio, offset, chunk.Length);
                        offset += chunk.Length;
                    }
                }

                // Perform advanced speaker identification
                var advancedMatch = await _advancedRecognition!.IdentifySpeakerAsync(combinedAudio);

                if (advancedMatch.Confidence > 0.7) // High confidence threshold
                {
                    // Update segment with advanced recognition results
                    segment.SpeakerId = !string.IsNullOrEmpty(advancedMatch.Name) ?
                        advancedMatch.Name.ToLowerInvariant().Replace(" ", "_") :
                        advancedMatch.SpeakerId;

                    segment.Confidence = Math.Max(segment.Confidence, advancedMatch.Confidence);

                    Console.WriteLine($"🎯 Advanced recognition enhanced segment: {segment.SpeakerId} (confidence: {advancedMatch.Confidence:F3})");
                    Console.WriteLine($"   - F0: {advancedMatch.VoiceProfile.FundamentalFrequency:F1} Hz");
                    Console.WriteLine($"   - Speaking Rate: {advancedMatch.VoiceProfile.SpeakingRate:F1} wpm");

                    // Store voice characteristics in segment for later use
                    segment.VoiceCharacteristics = new Dictionary<string, object>
                    {
                        ["FundamentalFrequency"] = advancedMatch.VoiceProfile.FundamentalFrequency,
                        ["SpeakingRate"] = advancedMatch.VoiceProfile.SpeakingRate,
                        ["SpectralCentroid"] = advancedMatch.VoiceProfile.SpectralCentroid,
                        ["VoiceFingerprint"] = advancedMatch.VoiceProfile.VoiceFingerprint,
                        ["AdvancedConfidence"] = advancedMatch.Confidence
                    };
                }
                else
                {
                    Console.WriteLine($"🔍 Advanced recognition: Low confidence match ({advancedMatch.Confidence:F3}) - using Google diarization only");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Advanced recognition enhancement failed: {ex.Message}");
            }

            return segment;
        }

        private async Task SendAudioDataAsync(SpeechClient.StreamingRecognizeStream stream, CancellationToken cancellationToken)
        {
            int audioChunkCount = 0;
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (_audioBuffer.TryDequeue(out var audioData))
                    {
                        try
                        {
                            await stream.WriteAsync(new StreamingRecognizeRequest
                            {
                                Audio = ByteString.CopyFrom(audioData)
                            });

                            audioChunkCount++;
                            if (audioChunkCount % 100 == 0) // Log every 5 seconds
                            {
                                Console.WriteLine($"📡 Audio chunks verstuurd: {audioChunkCount} ({audioData.Length} bytes)");
                            }
                        }
                        catch (InvalidOperationException ex) when (ex.Message.Contains("WriteCompleteAsync"))
                        {
                            // Stream is already completed - stop sending
                            Console.WriteLine("🛑 Audio stream reeds afgesloten - stoppen met verzenden");
                            break;
                        }
                    }
                    else
                    {
                        await Task.Delay(10, cancellationToken); // Small delay to prevent busy waiting
                    }
                }
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine("🛑 Audio verzending gestopt (verwacht)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij versturen audio data: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            StopStreaming();
            _streamingCts?.Dispose();
            _disposed = true;
        }
    }
}
