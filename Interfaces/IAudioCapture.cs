namespace TranscribeApp.Interfaces
{
    public interface IAudioCapture : IDisposable
    {
        event EventHandler<byte[]>? AudioDataAvailable;
        event EventHandler<MicrophoneChangedEventArgs>? MicrophoneChanged;
        bool IsRecording { get; }

        // Existing audio capture methods
        Task StartRecordingAsync();
        void StopRecording();

        // Microphone selection methods
        List<MicrophoneInfo> GetAvailableMicrophones();
        void SetMicrophone(int deviceNumber);
        MicrophoneInfo GetCurrentMicrophone();
        MicrophoneInfo CycleToNextMicrophone();
    }
}
