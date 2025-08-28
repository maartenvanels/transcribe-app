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
        private CancellationTokenSource? _streamingCts;
        private Task? _streamingTask;
        private bool _disposed;
        private bool _isStreamingActive;

        public event EventHandler<string>? TranscriptionReceived;
        public event EventHandler<string>? FinalTranscriptionReceived;

        public GoogleSpeechService(AppConfig config)
        {
            _config = config;
            _audioBuffer = new ConcurrentQueue<byte[]>();

            // Initialize Google Cloud Speech client
            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", _config.GoogleCloud.CredentialsPath);
            _client = SpeechClient.Create();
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
                    InterimResults = true // Voor real-time resultaten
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
                                // Final transcription - always process these
                                Console.WriteLine($"✅ Final: {transcript}");
                                FinalTranscriptionReceived?.Invoke(this, transcript);

                                // Reset interim tracking
                                lastInterimText = "";
                                lastInterimTime = DateTime.MinValue;

                                // Schedule stream restart after final result
                                // Google Speech V2 typically closes the stream after final results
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
                                // Filter interim results to reduce "gitter"
                                var now = DateTime.Now;

                                // Only process interim if:
                                // 1. It's significantly different from last interim
                                // 2. Enough time has passed (debounce)
                                // 3. It's substantial enough (length check)
                                bool shouldProcess = transcript.Length > 3 && // Minimum length
                                                   (now - lastInterimTime).TotalMilliseconds > 500 && // 500ms debounce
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
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine("🛑 Response stream gestopt (verwacht)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout in response stream: {ex.Message}");
            }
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
