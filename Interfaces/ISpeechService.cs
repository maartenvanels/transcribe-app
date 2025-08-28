namespace TranscribeApp.Interfaces
{
    public interface ISpeechService : IDisposable
    {
        event EventHandler<string>? TranscriptionReceived;
        event EventHandler<string>? FinalTranscriptionReceived;

        Task StartStreamingAsync();
        void StopStreaming();
        void ProcessAudioData(byte[] audioData);
    }
}
