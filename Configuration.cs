using Microsoft.Extensions.Configuration;

// Microphone device information and management classes
public class MicrophoneInfo
{
    public int DeviceNumber { get; set; }
    public string DeviceName { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public int Channels { get; set; }

    public override string ToString() => $"{DeviceNumber}: {DeviceName}";
}

public class MicrophoneChangedEventArgs : EventArgs
{
    public MicrophoneInfo? PreviousDevice { get; set; }
    public MicrophoneInfo CurrentDevice { get; set; } = new();
}

public class AppConfig
{
    public GoogleCloudConfig GoogleCloud { get; set; } = new();
    public AudioConfig Audio { get; set; } = new();
    public SpeechV2Config SpeechV2 { get; set; } = new();
    public HotkeysConfig Hotkeys { get; set; } = new();
    public MicrophoneConfig Microphone { get; set; } = new();
    public PerformanceConfig Performance { get; set; } = new();
    public SpeakerIdentificationConfig SpeakerIdentification { get; set; } = new();

    public static AppConfig Load()
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var appConfig = new AppConfig();
        config.Bind(appConfig);
        return appConfig;
    }
}

public class GoogleCloudConfig
{
    public string ProjectId { get; set; } = "";
    public string CredentialsPath { get; set; } = "";
    public string Location { get; set; } = "global";
}

public class AudioConfig
{
    public int SampleRate { get; set; } = 16000;
    public int ChunkSizeMs { get; set; } = 50;
    public string Language { get; set; } = "nl-NL";
}

public class SpeechV2Config
{
    public string Model { get; set; } = "latest_short";
    public bool EnableAutomaticPunctuation { get; set; } = true;
    public bool EnableWordTimeOffsets { get; set; } = false;
    public int MaxAlternatives { get; set; } = 1;
}

public class HotkeysConfig
{
    public string ToggleRecording { get; set; } = "F9";
    public string SwitchMicrophone { get; set; } = "F10";
}

public class MicrophoneConfig
{
    public string SwitchHotkey { get; set; } = "F10";
    public int PreferredDevice { get; set; } = -1; // -1 means use system default
}

public class PerformanceConfig
{
    public int MaxLatencyMs { get; set; } = 300;
    public int MaxMemoryMB { get; set; } = 20;
}

public enum SpeakerLabelFormat
{
    NameOnly,           // "Maarten"
    NameWithColon,      // "Maarten:"
    RoleWhenUnknown,    // "Programmeur:" or "Person 1:"
    Generic             // "Speaker 1:", "Speaker 2:"
}

public class SpeakerIdentificationConfig
{
    public bool EnableSpeakerDiarization { get; set; } = true;
    public bool EnableContextualAnalysis { get; set; } = true;
    public int MinSpeakerConfidence { get; set; } = 70;
    public int MaxSpeakersInSession { get; set; } = 10;
    public SpeakerLabelFormat LabelFormat { get; set; } = SpeakerLabelFormat.NameWithColon;
    public bool LearnNamesAutomatically { get; set; } = true;
    public bool UseGenericLabelsForUnknown { get; set; } = true;
    public string UserName { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
}
