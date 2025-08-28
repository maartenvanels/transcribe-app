public class SpeakerProfile
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Role { get; set; }
    public List<string> VoiceCharacteristics { get; set; } = new();
    public List<string> CommonPhrases { get; set; } = new();
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }
    public int SessionCount { get; set; }
    public double ConfidenceScore { get; set; }
    public bool IsUserProfile { get; set; } = false; // Voor de hoofdgebruiker
}

public class SpeakerProfileDatabase
{
    public string UserName { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public List<SpeakerProfile> Profiles { get; set; } = new();
    public DateTime LastUpdated { get; set; }
}
