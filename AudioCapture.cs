using NAudio.Wave;
using System.Collections.Concurrent;
using TranscribeApp.Interfaces;

namespace TranscribeApp.Services
{
    public class AudioCapture : IAudioCapture
    {
        private readonly AppConfig _config;
        private readonly ConcurrentQueue<byte[]> _audioQueue;
        private WaveInEvent? _waveIn;
        private bool _isRecording;
        private bool _disposed;

        // Microphone management fields
        private List<MicrophoneInfo> _availableMicrophones;
        private int _currentDeviceIndex;
        private MicrophoneInfo _currentMicrophone;

        public event EventHandler<byte[]>? AudioDataAvailable;
        public event EventHandler<MicrophoneChangedEventArgs>? MicrophoneChanged;
        public bool IsRecording => _isRecording;

        public AudioCapture(AppConfig config)
        {
            _config = config;
            _audioQueue = new ConcurrentQueue<byte[]>();

            // Initialize microphone management
            _availableMicrophones = new List<MicrophoneInfo>();
            _currentDeviceIndex = 0;
            _currentMicrophone = new MicrophoneInfo();

            // Enumerate available microphones on startup
            InitializeMicrophones();
        }

        public async Task StartRecordingAsync()
        {
            if (_isRecording) return;

            try
            {
                _waveIn = new WaveInEvent
                {
                    WaveFormat = new WaveFormat(_config.Audio.SampleRate, 1), // Mono, 16000 Hz
                    BufferMilliseconds = _config.Audio.ChunkSizeMs,
                    DeviceNumber = _currentMicrophone.DeviceNumber // Use selected microphone
                };

                _waveIn.DataAvailable += OnDataAvailable;
                _waveIn.RecordingStopped += OnRecordingStopped;

                _waveIn.StartRecording();
                _isRecording = true;

                Console.WriteLine($"🎤 Audio opname gestart met {_currentMicrophone.DeviceName} ({_config.Audio.SampleRate}Hz, {_config.Audio.ChunkSizeMs}ms chunks)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij starten opname: {ex.Message}");
                throw;
            }
        }

        public void StopRecording()
        {
            if (!_isRecording) return;

            try
            {
                _waveIn?.StopRecording();
                _isRecording = false;
                Console.WriteLine("⏹️ Audio opname gestopt");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij stoppen opname: {ex.Message}");
            }
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            if (!_isRecording || e.BytesRecorded == 0) return;

            try
            {
                // Copy audio data
                var audioData = new byte[e.BytesRecorded];
                Buffer.BlockCopy(e.Buffer, 0, audioData, 0, e.BytesRecorded);

                // Fire event for immediate processing (streaming)
                AudioDataAvailable?.Invoke(this, audioData);

                // Optional: Queue for batch processing if needed
                _audioQueue.Enqueue(audioData);

                // Memory management - keep queue size limited
                while (_audioQueue.Count > 100) // ~5 seconds of audio at 50ms chunks
                {
                    _audioQueue.TryDequeue(out _);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij audio data verwerking: {ex.Message}");
            }
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (e.Exception != null)
            {
                Console.WriteLine($"❌ Audio opname gestopt met fout: {e.Exception.Message}");
            }
        }

        #region Microphone Management Methods

        private void InitializeMicrophones()
        {
            try
            {
                _availableMicrophones.Clear();

                // Enumerate all available audio input devices
                for (int deviceId = 0; deviceId < WaveIn.DeviceCount; deviceId++)
                {
                    var capabilities = WaveIn.GetCapabilities(deviceId);
                    var micInfo = new MicrophoneInfo
                    {
                        DeviceNumber = deviceId,
                        DeviceName = capabilities.ProductName,
                        Manufacturer = capabilities.ManufacturerGuid.ToString(),
                        Channels = capabilities.Channels
                    };
                    _availableMicrophones.Add(micInfo);
                }

                // Set current microphone based on configuration or default to first device
                if (_config.Microphone.PreferredDevice >= 0 &&
                    _config.Microphone.PreferredDevice < _availableMicrophones.Count)
                {
                    _currentDeviceIndex = _config.Microphone.PreferredDevice;
                }
                else
                {
                    _currentDeviceIndex = 0; // Default to first available device
                }

                if (_availableMicrophones.Count > 0)
                {
                    _currentMicrophone = _availableMicrophones[_currentDeviceIndex];
                    Console.WriteLine($"🎤 Huidige microfoon: {_currentMicrophone}");
                }
                else
                {
                    Console.WriteLine("⚠️ Geen microfoons gevonden!");
                }

                // Display all available microphones
                if (_availableMicrophones.Count > 1)
                {
                    Console.WriteLine($"📋 Beschikbare microfoons ({_availableMicrophones.Count}):");
                    foreach (var mic in _availableMicrophones)
                    {
                        var marker = mic.DeviceNumber == _currentMicrophone.DeviceNumber ? "➤" : "  ";
                        Console.WriteLine($"{marker} {mic}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij enumereren microfoons: {ex.Message}");
            }
        }

        public List<MicrophoneInfo> GetAvailableMicrophones()
        {
            return new List<MicrophoneInfo>(_availableMicrophones);
        }

        public async Task SetMicrophoneAsync(int deviceNumber)
        {
            if (deviceNumber < 0 || deviceNumber >= _availableMicrophones.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(deviceNumber), "Invalid device number");
            }

            var wasRecording = _isRecording;
            var previousDevice = _currentMicrophone;

            try
            {
                // Stop current recording if active
                if (wasRecording)
                {
                    StopRecording();
                }

                // Update current microphone
                _currentDeviceIndex = _availableMicrophones.FindIndex(m => m.DeviceNumber == deviceNumber);
                _currentMicrophone = _availableMicrophones[_currentDeviceIndex];

                Console.WriteLine($"🎤 Microfoon gewijzigd naar: {_currentMicrophone}");

                // Restart recording if it was active
                if (wasRecording)
                {
                    await StartRecordingAsync();
                }

                // Fire microphone changed event
                MicrophoneChanged?.Invoke(this, new MicrophoneChangedEventArgs
                {
                    PreviousDevice = previousDevice,
                    CurrentDevice = _currentMicrophone
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij wisselen microfoon: {ex.Message}");
                throw;
            }
        }

        public void SetMicrophone(int deviceNumber)
        {
            SetMicrophoneAsync(deviceNumber).GetAwaiter().GetResult();
        }

        public MicrophoneInfo GetCurrentMicrophone()
        {
            return _currentMicrophone;
        }

        public MicrophoneInfo CycleToNextMicrophone()
        {
            if (_availableMicrophones.Count <= 1)
            {
                Console.WriteLine("⚠️ Geen andere microfoons beschikbaar om naar te wisselen");
                return _currentMicrophone;
            }

            var nextIndex = (_currentDeviceIndex + 1) % _availableMicrophones.Count;
            SetMicrophone(_availableMicrophones[nextIndex].DeviceNumber);
            return _currentMicrophone;
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;

            StopRecording();
            _waveIn?.Dispose();
            _disposed = true;
        }
    }
}
