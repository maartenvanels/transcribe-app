using System.Text.Json;

public class SpeakerProfileService : ISpeakerProfileService
{
    private readonly string _profilesFilePath;
    private SpeakerProfileDatabase _database;
    private readonly SpeakerIdentificationConfig _config;

    public SpeakerProfileService(AppConfig config)
    {
        _config = config.SpeakerIdentification;
        _profilesFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TranscribeApp", "speaker-profiles.json");
        _database = new SpeakerProfileDatabase();

        // Zorg dat de directory bestaat
        Directory.CreateDirectory(Path.GetDirectoryName(_profilesFilePath)!);
    }

    public async Task LoadProfilesAsync()
    {
        try
        {
            if (File.Exists(_profilesFilePath))
            {
                var json = await File.ReadAllTextAsync(_profilesFilePath);
                var database = JsonSerializer.Deserialize<SpeakerProfileDatabase>(json);
                if (database != null)
                {
                    _database = database;
                    Console.WriteLine($"🧑‍💼 Loaded {_database.Profiles.Count} speaker profiles from disk");

                    if (!string.IsNullOrEmpty(_database.UserName))
                    {
                        Console.WriteLine($"👤 User profile loaded: {_database.UserName}" +
                            (!string.IsNullOrEmpty(_database.UserRole) ? $" ({_database.UserRole})" : ""));
                    }
                }
            }
            else
            {
                Console.WriteLine("📝 No existing speaker profiles found, creating new database");
                _database = new SpeakerProfileDatabase();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error loading speaker profiles: {ex.Message}");
            _database = new SpeakerProfileDatabase();
        }
    }

    public async Task SaveProfilesAsync()
    {
        try
        {
            _database.LastUpdated = DateTime.UtcNow;

            var json = JsonSerializer.Serialize(_database, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            await File.WriteAllTextAsync(_profilesFilePath, json);
            Console.WriteLine($"💾 Saved {_database.Profiles.Count} speaker profiles to disk");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error saving speaker profiles: {ex.Message}");
        }
    }

    public void SetUserProfile(string userName, string? userRole = null)
    {
        _database.UserName = userName;
        _database.UserRole = userRole ?? string.Empty;

        // Zoek of er al een user profile bestaat, anders maak een nieuwe
        var userProfile = _database.Profiles.FirstOrDefault(p => p.IsUserProfile);
        if (userProfile == null)
        {
            userProfile = new SpeakerProfile
            {
                Id = "user_profile",
                IsUserProfile = true,
                FirstSeen = DateTime.UtcNow,
                SessionCount = 0,
                ConfidenceScore = 1.0
            };
            _database.Profiles.Add(userProfile);
        }

        userProfile.Name = userName;
        userProfile.Role = userRole;
        userProfile.LastSeen = DateTime.UtcNow;

        Console.WriteLine($"👤 User profile set: {userName}" +
            (!string.IsNullOrEmpty(userRole) ? $" ({userRole})" : ""));
    }

    public SpeakerProfile? GetUserProfile()
    {
        return _database.Profiles.FirstOrDefault(p => p.IsUserProfile);
    }

    public SpeakerProfile? FindMatchingProfile(Speaker speaker)
    {
        if (string.IsNullOrEmpty(speaker.Name)) return null;

        // Eerst exacte match op naam
        var exactMatch = _database.Profiles.FirstOrDefault(p =>
            !string.IsNullOrEmpty(p.Name) &&
            p.Name.Equals(speaker.Name, StringComparison.OrdinalIgnoreCase));

        if (exactMatch != null)
        {
            Console.WriteLine($"🎯 Found exact profile match: {speaker.Name} -> {exactMatch.Name}");
            return exactMatch;
        }

        // Dan fuzzy match op naam (gedeeltelijke overeenkomst)
        var fuzzyMatch = _database.Profiles.FirstOrDefault(p =>
            !string.IsNullOrEmpty(p.Name) &&
            (p.Name.Contains(speaker.Name, StringComparison.OrdinalIgnoreCase) ||
             speaker.Name.Contains(p.Name, StringComparison.OrdinalIgnoreCase)));

        if (fuzzyMatch != null)
        {
            Console.WriteLine($"🔍 Found fuzzy profile match: {speaker.Name} -> {fuzzyMatch.Name}");
            return fuzzyMatch;
        }

        // Match op rol indien geen naam match
        if (!string.IsNullOrEmpty(speaker.Role))
        {
            var roleMatch = _database.Profiles.FirstOrDefault(p =>
                !string.IsNullOrEmpty(p.Role) &&
                p.Role.Equals(speaker.Role, StringComparison.OrdinalIgnoreCase));

            if (roleMatch != null)
            {
                Console.WriteLine($"👔 Found role profile match: {speaker.Role} -> {roleMatch.Name ?? roleMatch.Role}");
                return roleMatch;
            }
        }

        return null;
    }

    public void UpdateProfile(SpeakerProfile profile, Speaker speaker)
    {
        // Update naam indien deze beter/vollediger is
        if (!string.IsNullOrEmpty(speaker.Name) &&
            (string.IsNullOrEmpty(profile.Name) || speaker.Name.Length > profile.Name.Length))
        {
            profile.Name = speaker.Name;
        }

        // Update rol
        if (!string.IsNullOrEmpty(speaker.Role) && string.IsNullOrEmpty(profile.Role))
        {
            profile.Role = speaker.Role;
        }

        // Voeg context clues toe
        foreach (var clue in speaker.ContextClues)
        {
            if (!string.IsNullOrEmpty(clue) && !profile.CommonPhrases.Contains(clue))
            {
                profile.CommonPhrases.Add(clue);

                // Beperk het aantal phrases
                if (profile.CommonPhrases.Count > 20)
                {
                    profile.CommonPhrases.RemoveAt(0);
                }
            }
        }

        // Update statistieken
        profile.LastSeen = DateTime.UtcNow;
        profile.ConfidenceScore = Math.Max(profile.ConfidenceScore, speaker.ConfidenceScore);

        Console.WriteLine($"📊 Updated profile: {profile.Name ?? profile.Role ?? profile.Id}");
    }

    public void CreateOrUpdateProfile(Speaker speaker)
    {
        // Probeer eerst een match te vinden
        var existingProfile = FindMatchingProfile(speaker);

        if (existingProfile != null)
        {
            // Update bestaand profiel
            UpdateProfile(existingProfile, speaker);
            existingProfile.SessionCount++;
        }
        else
        {
            // Maak nieuw profiel als er een naam of rol is
            if (!string.IsNullOrEmpty(speaker.Name) || !string.IsNullOrEmpty(speaker.Role))
            {
                var newProfile = new SpeakerProfile
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = speaker.Name,
                    Role = speaker.Role,
                    FirstSeen = DateTime.UtcNow,
                    LastSeen = DateTime.UtcNow,
                    SessionCount = 1,
                    ConfidenceScore = speaker.ConfidenceScore,
                    IsUserProfile = false
                };

                // Voeg context clues toe
                newProfile.CommonPhrases.AddRange(speaker.ContextClues);

                _database.Profiles.Add(newProfile);
                Console.WriteLine($"➕ Created new profile: {newProfile.Name ?? newProfile.Role}");
            }
        }
    }

    public IEnumerable<SpeakerProfile> GetAllProfiles()
    {
        return _database.Profiles.AsReadOnly();
    }
}
