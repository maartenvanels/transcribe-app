public class Speaker
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Role { get; set; }
    public List<string> ContextClues { get; set; } = new();
    public DateTime FirstDetected { get; set; }
    public DateTime LastActive { get; set; }
    public double ConfidenceScore { get; set; }
}

public class SpeakerSegment
{
    public string SpeakerId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public double Confidence { get; set; }
    public Dictionary<string, object>? VoiceCharacteristics { get; set; }
}

public class NameExtractionResult
{
    public List<string> Names { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public string? ReferencedSpeaker { get; set; }
    public double Confidence { get; set; }
}
