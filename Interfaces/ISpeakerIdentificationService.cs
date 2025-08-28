public interface ISpeakerIdentificationService
{
    Task<string> ProcessDiarizedTranscriptionAsync(IEnumerable<SpeakerSegment> diarizedSegments, string rawText);
    Task<Speaker?> IdentifySpeakerAsync(string speakerTag, string text);
    void StartSession();
    void EndSession();
    event EventHandler<SpeakerDetectedEventArgs>? SpeakerDetected;
    event EventHandler<SpeakerUpdatedEventArgs>? SpeakerUpdated;
}

public class SpeakerDetectedEventArgs : EventArgs
{
    public Speaker Speaker { get; }
    public string Text { get; }

    public SpeakerDetectedEventArgs(Speaker speaker, string text)
    {
        Speaker = speaker;
        Text = text;
    }
}

public class SpeakerUpdatedEventArgs : EventArgs
{
    public Speaker Speaker { get; }
    public string UpdateReason { get; }

    public SpeakerUpdatedEventArgs(Speaker speaker, string updateReason)
    {
        Speaker = speaker;
        UpdateReason = updateReason;
    }
}
