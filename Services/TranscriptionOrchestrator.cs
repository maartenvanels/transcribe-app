using TranscribeApp.Interfaces;

namespace TranscribeApp.Services
{
    public class TranscriptionOrchestrator : IDisposable
    {
        private readonly IAudioCapture _audioCapture;
        private readonly ISpeechService _speechService;
        private readonly IKeyboardSimulator _keyboardSimulator;
        private readonly HotkeyService _hotkeyService;
        private readonly AppConfig _config;
        private readonly TranscriptionModeManager _modeManager;
        private readonly ISessionManager _sessionManager;
        private readonly ILiveTranscriptionManager _liveTranscriptionManager;
        private readonly ISpeakerIdentificationService _speakerIdentificationService;
        private readonly ISpeakerProfileService _speakerProfileService;
        private SystemTrayService? _systemTrayService;
        private bool _disposed;
        private bool _isRecording;

        // Dependency Injection Constructor (SOLID: Dependency Inversion)
        public TranscriptionOrchestrator(
            IAudioCapture audioCapture,
            ISpeechService speechService,
            IKeyboardSimulator keyboardSimulator,
            HotkeyService hotkeyService,
            AppConfig config,
            TranscriptionModeManager modeManager,
            ISessionManager sessionManager,
            ILiveTranscriptionManager liveTranscriptionManager,
            ISpeakerIdentificationService speakerIdentificationService,
            ISpeakerProfileService speakerProfileService)
        {
            _audioCapture = audioCapture;
            _speechService = speechService;
            _keyboardSimulator = keyboardSimulator;
            _hotkeyService = hotkeyService;
            _config = config;
            _modeManager = modeManager;
            _sessionManager = sessionManager;
            _liveTranscriptionManager = liveTranscriptionManager;
            _speakerIdentificationService = speakerIdentificationService;
            _speakerProfileService = speakerProfileService;

            WireUpEvents();
        }

        private void WireUpEvents()
        {
            // Audio -> Speech pipeline (only when recording)
            _audioCapture.AudioDataAvailable += OnAudioDataAvailable;

            // Speech -> LiveTranscriptionManager pipeline for fast typing
            _speechService.TranscriptionReceived += OnInterimTranscription; // Interim results for fast typing
            _speechService.FinalTranscriptionReceived += OnFinalTranscription; // Final results for corrections

            // Speaker diarization pipeline
            _speechService.DiarizedTranscriptionReceived += OnDiarizedTranscription;

            // Speaker identification events
            _speakerIdentificationService.SpeakerDetected += OnSpeakerDetected;
            _speakerIdentificationService.SpeakerUpdated += OnSpeakerUpdated;

            // Hotkey -> Toggle recording
            _hotkeyService.ToggleRequested += OnToggleRecording;

            // Hotkey -> Switch microphone
            _hotkeyService.MicrophoneSwitchRequested += OnMicrophoneSwitchRequested;

            // Hotkey -> Switch transcription mode
            _hotkeyService.TranscriptionModeSwitchRequested += OnTranscriptionModeSwitchRequested;

            // Microphone change notifications
            _audioCapture.MicrophoneChanged += OnMicrophoneChanged;

            // Mode change notifications
            _modeManager.ModeChanged += OnModeChanged;
        }

        public void SetSystemTrayService(SystemTrayService systemTrayService)
        {
            _systemTrayService = systemTrayService;
        }

        public async Task StartAsync()
        {
            Console.WriteLine("🚀 Transcriptie orchestrator gestart");
            Console.WriteLine("✅ Klaar voor gebruik - druk F9 om opname te starten/stoppen");
            Console.WriteLine("✅ Druk F10 om tussen microfoons te wisselen");

            // Initialize speaker profiles
            await InitializeSpeakerProfilesAsync();

            // Initialize system tray with current status
            UpdateSystemTrayStatus();
            UpdateSystemTrayMicrophones();
        }

        private void UpdateSystemTrayStatus()
        {
            if (_systemTrayService == null) return;

            var currentMic = _audioCapture.GetCurrentMicrophone();
            _systemTrayService.UpdateStatus(_isRecording, _modeManager.CurrentMode, currentMic.DeviceName);
        }

        private void UpdateSystemTrayMicrophones()
        {
            if (_systemTrayService == null) return;

            try
            {
                var availableMics = _audioCapture.GetAvailableMicrophones();
                var currentMic = _audioCapture.GetCurrentMicrophone();
                var currentIndex = availableMics.FindIndex(m => m.DeviceNumber == currentMic.DeviceNumber);

                // Debugging info
                Console.WriteLine($"🔄 System tray microphone update:");
                Console.WriteLine($"   - Available mics: {availableMics.Count}");
                Console.WriteLine($"   - Current mic: {currentMic.DeviceName} (Device {currentMic.DeviceNumber})");
                Console.WriteLine($"   - Current index: {currentIndex}");

                _systemTrayService.UpdateAvailableMicrophones(availableMics, currentIndex);
                Console.WriteLine($"✅ System tray bijgewerkt met {availableMics.Count} microfoons, index {currentIndex}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij updaten system tray microphones: {ex.Message}");
            }
        }

        public async Task HandleMicrophoneSelectionAsync(int deviceNumber)
        {
            try
            {
                Console.WriteLine($"🎤 Microfoon selectie via system tray: Device {deviceNumber}");

                var availableMics = _audioCapture.GetAvailableMicrophones();
                var selectedMic = availableMics.FirstOrDefault(m => m.DeviceNumber == deviceNumber);

                if (selectedMic != null)
                {
                    Console.WriteLine($"🔄 Switching from {_audioCapture.GetCurrentMicrophone().DeviceName} to {selectedMic.DeviceName}");

                    _audioCapture.SetMicrophone(deviceNumber);
                    Console.WriteLine($"✅ Microfoon gewisseld naar: {selectedMic.DeviceName}");

                    // Wait a moment for the change to be processed
                    await Task.Delay(100);

                    // Update system tray immediately
                    UpdateSystemTrayStatus();
                    UpdateSystemTrayMicrophones();
                }
                else
                {
                    Console.WriteLine($"❌ Microfoon met device number {deviceNumber} niet gevonden");
                    Console.WriteLine($"Available devices: {string.Join(", ", availableMics.Select(m => $"{m.DeviceNumber}:{m.DeviceName}"))}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij selecteren microfoon: {ex.Message}");
                _systemTrayService?.ShowBalloonTip("Error",
                    $"Could not switch to microphone: {ex.Message}",
                    System.Windows.Forms.ToolTipIcon.Error);
            }
        }

        public async Task StartRecordingFromTrayAsync()
        {
            await StartRecordingAsync();
        }

        public async Task StopRecordingFromTrayAsync()
        {
            await StopRecordingAsync();
        }

        public async Task StopAsync()
        {
            Console.WriteLine("⏹️ Transcriptie orchestrator gestopt");

            if (_isRecording)
            {
                await StopRecordingAsync();
            }
        }

        private async void OnToggleRecording(object? sender, EventArgs e)
        {
            try
            {
                if (_isRecording)
                {
                    await StopRecordingAsync();
                }
                else
                {
                    await StartRecordingAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij toggle recording: {ex.Message}");
            }
        }

        private async Task StartRecordingAsync()
        {
            if (_isRecording) return;

            Console.WriteLine("🎙️ Opname gestart - spreek nu...");
            Console.WriteLine($"📝 Huidige modus: {_modeManager.GetModeDisplayName()} - {_modeManager.GetModeDescription()}");

            // Start speaker identification session
            if (_config.SpeakerIdentification.EnableSpeakerDiarization)
            {
                _speakerIdentificationService.StartSession();
                Console.WriteLine("🗣️ Speaker identificatie sessie gestart");
            }

            // Start session if current mode saves to file
            if (_modeManager.ShouldSaveToFile())
            {
                _sessionManager.StartNewSession();
                Console.WriteLine($"📁 Sessie gestart: {_sessionManager.GetCurrentSessionPath()}");
            }

            // Start speech recognition stream first
            await _speechService.StartStreamingAsync();

            // Then start audio capture
            await _audioCapture.StartRecordingAsync();

            _isRecording = true;

            // Update system tray to show recording status
            UpdateSystemTrayStatus();
            _systemTrayService?.ShowBalloonTip("Recording Started",
                "Transcription is now active. Speak to transcribe.",
                System.Windows.Forms.ToolTipIcon.Info);
        }

        private async Task StopRecordingAsync()
        {
            if (!_isRecording) return;

            Console.WriteLine("⏹️ Opname gestopt");

            // Stop audio capture first
            _audioCapture.StopRecording();

            // Then stop speech service
            _speechService.StopStreaming();

            // End speaker identification session
            if (_config.SpeakerIdentification.EnableSpeakerDiarization)
            {
                _speakerIdentificationService.EndSession();
                Console.WriteLine("🗣️ Speaker identificatie sessie beëindigd");
            }

            // End session if one is active
            if (_sessionManager.IsSessionActive)
            {
                await _sessionManager.EndSessionAsync();
                Console.WriteLine("📁 Sessie beëindigd");
            }

            _isRecording = false;

            // Update system tray to show idle status
            UpdateSystemTrayStatus();
            _systemTrayService?.ShowBalloonTip("Recording Stopped",
                "Transcription has been stopped.",
                System.Windows.Forms.ToolTipIcon.Info);
        }

        private void OnAudioDataAvailable(object? sender, byte[] audioData)
        {
            // Single Responsibility: alleen doorsturen naar speech service
            _speechService.ProcessAudioData(audioData);
        }

        private void OnInterimTranscription(object? sender, string transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript)) return;

            // Use LiveTranscriptionManager for fast interim typing
            _liveTranscriptionManager.ProcessInterimTranscription(transcript);
        }

        private void OnFinalTranscription(object? sender, string transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript)) return;

            // Use LiveTranscriptionManager for final corrections and session saving
            _liveTranscriptionManager.ProcessFinalTranscription(transcript);
        }

        private async void OnDiarizedTranscription(object? sender, SpeakerDiarizedTranscriptionEventArgs e)
        {
            try
            {
                if (!_config.SpeakerIdentification.EnableSpeakerDiarization || !e.DiarizedSegments.Any())
                {
                    return;
                }

                Console.WriteLine($"🗣️ Processing diarized transcription with {e.DiarizedSegments.Count()} segments");

                // Process the diarized transcription through speaker identification
                var formattedTranscript = await _speakerIdentificationService.ProcessDiarizedTranscriptionAsync(e.DiarizedSegments, e.RawText);

                if (!string.IsNullOrWhiteSpace(formattedTranscript))
                {
                    if (e.IsFinal)
                    {
                        // Process as final transcription with speaker labels
                        Console.WriteLine($"✅ Final with speakers: {formattedTranscript}");
                        _liveTranscriptionManager.ProcessFinalTranscription(formattedTranscript);
                    }
                    else
                    {
                        // Process as interim transcription with speaker labels
                        Console.WriteLine($"⏳ Interim with speakers: {formattedTranscript}");
                        _liveTranscriptionManager.ProcessInterimTranscription(formattedTranscript);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error processing diarized transcription: {ex.Message}");
                // Fallback: process raw text without speaker labels
                if (e.IsFinal)
                {
                    _liveTranscriptionManager.ProcessFinalTranscription(e.RawText);
                }
                else
                {
                    _liveTranscriptionManager.ProcessInterimTranscription(e.RawText);
                }
            }
        }

        private void OnSpeakerDetected(object? sender, SpeakerDetectedEventArgs e)
        {
            try
            {
                var displayName = !string.IsNullOrEmpty(e.Speaker.Name) ? e.Speaker.Name :
                                 !string.IsNullOrEmpty(e.Speaker.Role) ? e.Speaker.Role :
                                 $"Person {SpeakerLabelFormatter.ExtractSpeakerNumber(e.Speaker.Id)}";

                Console.WriteLine($"👤 Speaker detected: {displayName} said \"{e.Text.Substring(0, Math.Min(50, e.Text.Length))}...\"");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error handling speaker detected event: {ex.Message}");
            }
        }

        private void OnSpeakerUpdated(object? sender, SpeakerUpdatedEventArgs e)
        {
            try
            {
                var displayName = !string.IsNullOrEmpty(e.Speaker.Name) ? e.Speaker.Name :
                                 !string.IsNullOrEmpty(e.Speaker.Role) ? e.Speaker.Role :
                                 $"Person {SpeakerLabelFormatter.ExtractSpeakerNumber(e.Speaker.Id)}";

                Console.WriteLine($"🔄 Speaker updated: {displayName} - {e.UpdateReason}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error handling speaker updated event: {ex.Message}");
            }
        }

        private async void OnMicrophoneSwitchRequested(object? sender, EventArgs e)
        {
            try
            {
                Console.WriteLine("🔄 Wisselen naar volgende microfoon...");

                // Switch to next microphone
                var newMicrophone = _audioCapture.CycleToNextMicrophone();

                Console.WriteLine($"🎤 Actieve microfoon: {newMicrophone}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij wisselen microfoon: {ex.Message}");
            }
        }

        private void OnMicrophoneChanged(object? sender, MicrophoneChangedEventArgs e)
        {
            try
            {
                Console.WriteLine($"🎤 Microfoon gewijzigd van '{e.PreviousDevice?.DeviceName}' naar '{e.CurrentDevice.DeviceName}'");

                // Update system tray with new microphone (status + menu)
                UpdateSystemTrayStatus();
                UpdateSystemTrayMicrophones();

                // Show balloon tip for microphone change
                _systemTrayService?.ShowBalloonTip("Microphone Changed",
                    $"Now using: {e.CurrentDevice.DeviceName}",
                    System.Windows.Forms.ToolTipIcon.Info);

                // If we were recording when the microphone changed, show status
                if (_isRecording)
                {
                    Console.WriteLine("🎙️ Opname wordt voortgezet met nieuwe microfoon");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij verwerken microphone change event: {ex.Message}");
            }
        }

        private async void OnTranscriptionModeSwitchRequested(object? sender, EventArgs e)
        {
            try
            {
                Console.WriteLine("🔄 Wisselen naar volgende transcriptie modus...");

                // Switch to next transcription mode
                _modeManager.ToggleMode();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij wisselen transcriptie modus: {ex.Message}");
            }
        }

        private void OnModeChanged(object? sender, TranscriptionMode currentMode)
        {
            try
            {
                Console.WriteLine($"🔄 Transcriptie modus gewijzigd naar '{_modeManager.GetModeDisplayName(currentMode)}'");
                Console.WriteLine($"📝 {_modeManager.GetModeDescription(currentMode)}");

                // Handle session management based on mode
                HandleModeChangeSessionManagement(currentMode);

                // Update system tray with new mode status
                UpdateSystemTrayStatus();

                // Show balloon tip for mode change
                _systemTrayService?.ShowBalloonTip("Transcription Mode Changed",
                    $"Now in {_modeManager.GetModeDisplayName(currentMode)} mode",
                    System.Windows.Forms.ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij verwerken mode change event: {ex.Message}");
            }
        }

        private void HandleModeChangeSessionManagement(TranscriptionMode currentMode)
        {
            // Check if we should have a session with current mode
            bool shouldHaveSession = _modeManager.ShouldSaveToFile();

            if (shouldHaveSession && !_sessionManager.IsSessionActive && _isRecording)
            {
                // Start new session
                _sessionManager.StartNewSession();
                Console.WriteLine($"📁 Sessie gestart: {_sessionManager.GetCurrentSessionPath()}");
            }
            else if (!shouldHaveSession && _sessionManager.IsSessionActive)
            {
                // End current session
                Task.Run(async () => await _sessionManager.EndSessionAsync());
                Console.WriteLine("📁 Sessie beëindigd");
            }
        }

        private async Task InitializeSpeakerProfilesAsync()
        {
            try
            {
                // Laad bestaande profiles
                await _speakerProfileService.LoadProfilesAsync();

                // Initialiseer gebruikersprofiel als geconfigureerd
                if (!string.IsNullOrEmpty(_config.SpeakerIdentification.UserName))
                {
                    _speakerProfileService.SetUserProfile(
                        _config.SpeakerIdentification.UserName,
                        _config.SpeakerIdentification.UserRole);

                    // Sla het profiel direct op
                    await _speakerProfileService.SaveProfilesAsync();

                    Console.WriteLine($"👤 Gebruikersprofiel geïnitialiseerd: {_config.SpeakerIdentification.UserName}" +
                        (!string.IsNullOrEmpty(_config.SpeakerIdentification.UserRole) ?
                         $" ({_config.SpeakerIdentification.UserRole})" : ""));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij initialiseren speaker profiles: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            _audioCapture?.Dispose();
            _speechService?.Dispose();
            _keyboardSimulator?.Dispose();

            _disposed = true;
        }
    }
}
