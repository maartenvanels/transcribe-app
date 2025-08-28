public class SpeakerSessionManager
{
    private readonly Dictionary<string, Speaker> _sessionSpeakers = new();
    private readonly SpeakerIdentificationConfig _config;
    private readonly ISpeakerProfileService _profileService;
    private int _nextSpeakerNumber = 1;

    public SpeakerSessionManager(AppConfig config, ISpeakerProfileService profileService)
    {
        _config = config.SpeakerIdentification;
        _profileService = profileService;
    }

    public IEnumerable<Speaker> GetAllSpeakers() => _sessionSpeakers.Values;

    public Speaker GetOrCreateSpeaker(string speakerTag)
    {
        if (_sessionSpeakers.TryGetValue(speakerTag, out var existingSpeaker))
        {
            existingSpeaker.LastActive = DateTime.UtcNow;
            return existingSpeaker;
        }

        if (_sessionSpeakers.Count >= _config.MaxSpeakersInSession)
        {
            // Return a generic speaker if we've reached the limit
            return GetGenericSpeaker(speakerTag);
        }

        var speaker = new Speaker
        {
            Id = speakerTag,
            FirstDetected = DateTime.UtcNow,
            LastActive = DateTime.UtcNow,
            ConfidenceScore = 0.0
        };

        // Probeer te matchen met een bestaand profiel op basis van speech patterns
        // (Dit is een vereenvoudigde aanpak - in de toekomst zou dit meer geavanceerd kunnen)
        TryMatchWithExistingProfile(speaker);

        _sessionSpeakers[speakerTag] = speaker;
        return speaker;
    }

    public void UpdateSpeakerWithContext(string speakerId, NameExtractionResult contextResult)
    {
        if (!_sessionSpeakers.TryGetValue(speakerId, out var speaker))
        {
            Console.WriteLine($"⚠️ Speaker {speakerId} not found for context update");
            return;
        }

        Console.WriteLine($"🔄 Updating speaker {speakerId} with context: {contextResult.Names.Count} names, {contextResult.Roles.Count} roles");

        // Update name if found and learning is enabled
        if (_config.LearnNamesAutomatically && contextResult.Names.Any())
        {
            var newName = contextResult.Names.First();

            // Always update if no name exists, or if we found a better name
            if (string.IsNullOrEmpty(speaker.Name) || speaker.Name.StartsWith("Person"))
            {
                var oldName = speaker.Name ?? "None";
                speaker.Name = newName;
                Console.WriteLine($"✅ Speaker {speakerId} name updated: '{oldName}' → '{speaker.Name}'");
            }
            else
            {
                Console.WriteLine($"🔒 Speaker {speakerId} already has name '{speaker.Name}', keeping it");
            }
        }

        // Update role if found 
        if (contextResult.Roles.Any())
        {
            var newRole = contextResult.Roles.First();

            // Update role if no role exists or we found a better one
            if (string.IsNullOrEmpty(speaker.Role))
            {
                speaker.Role = newRole;
                Console.WriteLine($"✅ Speaker {speakerId} role updated to '{speaker.Role}'");
            }
        }

        // Add context clues for future reference
        foreach (var name in contextResult.Names)
        {
            if (!speaker.ContextClues.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                speaker.ContextClues.Add(name);
            }
        }

        foreach (var role in contextResult.Roles)
        {
            if (!speaker.ContextClues.Contains(role, StringComparer.OrdinalIgnoreCase))
            {
                speaker.ContextClues.Add(role);
            }
        }

        speaker.ConfidenceScore = Math.Max(speaker.ConfidenceScore, contextResult.Confidence / 100.0);
        speaker.LastActive = DateTime.UtcNow;

        Console.WriteLine($"📊 Speaker {speakerId} final state: Name='{speaker.Name}', Role='{speaker.Role}', Confidence={speaker.ConfidenceScore:F2}");
    }

    public void ClearSession()
    {
        _sessionSpeakers.Clear();
        _nextSpeakerNumber = 1;
    }

    private void TryMatchWithExistingProfile(Speaker speaker)
    {
        try
        {
            // Controleer of er een user profile is - dat heeft altijd prioriteit
            var userProfile = _profileService.GetUserProfile();
            if (userProfile != null)
            {
                // Voor nu simpele aanpak: eerste speaker krijgt automatisch user profile
                // Later kan dit verfijnder met voice pattern matching
                if (_sessionSpeakers.Count == 0)
                {
                    speaker.Name = userProfile.Name;
                    speaker.Role = userProfile.Role;
                    speaker.ConfidenceScore = 0.8; // Hoge confidence voor user profile
                    Console.WriteLine($"👤 Matched speaker with user profile: {speaker.Name}");
                    return;
                }
            }

            // Voor andere speakers, zoek naar matching profielen
            // Dit is een basis implementatie - later kan dit uitgebreider
            var profiles = _profileService.GetAllProfiles().Where(p => !p.IsUserProfile);
            foreach (var profile in profiles.OrderByDescending(p => p.SessionCount))
            {
                // Match op basis van timing en context (simplistisch voor nu)
                if (!string.IsNullOrEmpty(profile.Name) && _sessionSpeakers.Values.All(s => s.Name != profile.Name))
                {
                    speaker.Name = profile.Name;
                    speaker.Role = profile.Role;
                    speaker.ConfidenceScore = 0.6;
                    Console.WriteLine($"🔍 Matched speaker with existing profile: {speaker.Name}");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error matching with existing profile: {ex.Message}");
        }
    }

    private Speaker GetGenericSpeaker(string speakerTag)
    {
        return new Speaker
        {
            Id = speakerTag,
            Name = $"Person {_nextSpeakerNumber++}",
            FirstDetected = DateTime.UtcNow,
            LastActive = DateTime.UtcNow,
            ConfidenceScore = 0.5
        };
    }
}
