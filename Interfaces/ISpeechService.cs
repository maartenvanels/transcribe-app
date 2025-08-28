namespace TranscribeApp.Interfaces
{
    public interface ISpeechService : IDisposable
    {
        event EventHandler<string>? TranscriptionReceived;
        event EventHandler<string>? FinalTranscriptionReceived;
        event EventHandler<SpeakerDiarizedTranscriptionEventArgs>? DiarizedTranscriptionReceived;

        Task StartStreamingAsync();
        void StopStreaming();
        void ProcessAudioData(byte[] audioData);
    }

    public class SpeakerDiarizedTranscriptionEventArgs : EventArgs
    {
        public IEnumerable<SpeakerSegment> DiarizedSegments { get; }
        public string RawText { get; }
        public bool IsFinal { get; }

        public SpeakerDiarizedTranscriptionEventArgs(IEnumerable<SpeakerSegment> diarizedSegments, string rawText, bool isFinal)
        {
            DiarizedSegments = diarizedSegments;
            RawText = rawText;
            IsFinal = isFinal;
        }
    }
}
