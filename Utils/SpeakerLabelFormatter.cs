public static class SpeakerLabelFormatter
{
    public static string FormatSpeakerText(Speaker speaker, string text, SpeakerLabelFormat format)
    {
        var label = GetSpeakerLabel(speaker, format);
        return string.IsNullOrEmpty(label) ? text : $"{label} {text}";
    }

    private static string GetSpeakerLabel(Speaker speaker, SpeakerLabelFormat format)
    {
        return format switch
        {
            SpeakerLabelFormat.NameOnly => GetNameOrFallback(speaker),
            SpeakerLabelFormat.NameWithColon => $"{GetNameOrFallback(speaker)}:",
            SpeakerLabelFormat.RoleWhenUnknown => GetRoleOrNameWithColon(speaker),
            SpeakerLabelFormat.Generic => $"Speaker {ExtractSpeakerNumber(speaker.Id)}:",
            _ => GetNameOrFallback(speaker)
        };
    }

    private static string GetNameOrFallback(Speaker speaker)
    {
        if (!string.IsNullOrEmpty(speaker.Name))
            return speaker.Name;

        if (!string.IsNullOrEmpty(speaker.Role))
            return speaker.Role;

        return $"Person {ExtractSpeakerNumber(speaker.Id)}";
    }

    private static string GetRoleOrNameWithColon(Speaker speaker)
    {
        if (!string.IsNullOrEmpty(speaker.Name))
            return $"{speaker.Name}:";

        if (!string.IsNullOrEmpty(speaker.Role))
            return $"{speaker.Role}:";

        return $"Person {ExtractSpeakerNumber(speaker.Id)}:";
    }

    public static string ExtractSpeakerNumber(string speakerId)
    {
        // Extract number from speaker IDs like "speaker_0", "speaker_1", etc.
        var parts = speakerId.Split('_');
        if (parts.Length > 1 && int.TryParse(parts[^1], out int number))
        {
            return (number + 1).ToString(); // Convert to 1-based numbering for display
        }
        return "1";
    }
}
