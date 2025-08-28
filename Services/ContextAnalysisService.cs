using System.Text.Json;
using System.Text;

public class ContextAnalysisService : IContextAnalysisService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;
    private readonly bool _isConfigured;
    private readonly SpeakerIdentificationConfig _config;

    public ContextAnalysisService(AppConfig config)
    {
        _config = config.SpeakerIdentification;
        _httpClient = new HttpClient();
        _apiKey = LoadApiKey();
        _isConfigured = !string.IsNullOrEmpty(_apiKey) && _config.EnableContextualAnalysis;

        if (!_isConfigured)
        {
            Console.WriteLine("⚠️ Warning: Speaker context analysis not configured - will use basic name detection");
        }
        else
        {
            Console.WriteLine("🤖 Speaker context analysis enabled with AI");
        }
    }

    private string? LoadApiKey()
    {
        // Try to load API key from the same file as AIFilenameGenerator
        var apiKeyFile = "ai-config.txt";

        if (File.Exists(apiKeyFile))
        {
            try
            {
                var apiKey = File.ReadAllText(apiKeyFile).Trim();
                if (!string.IsNullOrEmpty(apiKey))
                {
                    return apiKey;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error reading ai-config.txt for context analysis: {ex.Message}");
            }
        }

        // Fallback to environment variable
        var envApiKey = Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY");
        if (!string.IsNullOrEmpty(envApiKey))
        {
            return envApiKey;
        }

        return null;
    }

    public async Task<NameExtractionResult> ExtractNamesAndRolesAsync(string text, IEnumerable<Speaker> existingSpeakers)
    {
        if (!_isConfigured || string.IsNullOrWhiteSpace(text))
        {
            return ExtractNamesBasic(text);
        }

        try
        {
            var prompt = CreateNameExtractionPrompt(text, existingSpeakers);
            var result = await CallGeminiForAnalysisAsync(prompt);

            if (result != null)
            {
                Console.WriteLine($"🤖 AI context analysis: Found {result.Names.Count} names, {result.Roles.Count} roles");
                return result;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ AI context analysis failed: {ex.Message}");
        }

        // Fallback to basic extraction
        return ExtractNamesBasic(text);
    }

    public async Task<Speaker?> AnalyzeReferenceAsync(string text, IEnumerable<Speaker> speakers)
    {
        if (!_isConfigured || string.IsNullOrWhiteSpace(text) || !speakers.Any())
        {
            return null;
        }

        try
        {
            var prompt = CreateReferenceAnalysisPrompt(text, speakers);
            var response = await CallGeminiSimpleAsync(prompt);

            if (!string.IsNullOrEmpty(response))
            {
                // Try to match the response to an existing speaker
                var speakerName = response.Trim().ToLower();
                return speakers.FirstOrDefault(s =>
                    (!string.IsNullOrEmpty(s.Name) && s.Name.ToLower().Contains(speakerName)) ||
                    (!string.IsNullOrEmpty(s.Role) && s.Role.ToLower().Contains(speakerName)));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ AI reference analysis failed: {ex.Message}");
        }

        return null;
    }

    public async Task<string?> DetermineRoleFromContextAsync(string text)
    {
        if (!_isConfigured || string.IsNullOrWhiteSpace(text))
        {
            return ExtractRoleBasic(text);
        }

        try
        {
            var prompt = CreateRoleDetectionPrompt(text);
            var role = await CallGeminiSimpleAsync(prompt);

            if (!string.IsNullOrEmpty(role))
            {
                Console.WriteLine($"🤖 AI role detection: {role}");
                return role.Trim();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ AI role detection failed: {ex.Message}");
        }

        return ExtractRoleBasic(text);
    }

    public async Task<bool> ContainsNameMentionAsync(string text, string name)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        // Simple case-insensitive check for now
        return text.Contains(name, StringComparison.OrdinalIgnoreCase);
    }

    private string CreateNameExtractionPrompt(string text, IEnumerable<Speaker> existingSpeakers)
    {
        var knownNames = string.Join(", ", existingSpeakers.Where(s => !string.IsNullOrEmpty(s.Name)).Select(s => s.Name));
        var knownRoles = string.Join(", ", existingSpeakers.Where(s => !string.IsNullOrEmpty(s.Role)).Select(s => s.Role));

        return $@"Analyze this Dutch text to extract names and professional roles mentioned:

Text: ""{text}""

Known speakers already identified: {(string.IsNullOrEmpty(knownNames) ? "none" : knownNames)}
Known roles already identified: {(string.IsNullOrEmpty(knownRoles) ? "none" : knownRoles)}

Extract:
1. Person names mentioned (like ""Hi Maarten"", ""Jan zegt"", etc.)
2. Professional roles mentioned (like ""notulist"", ""programmeur"", ""manager"", etc.)
3. Confidence level (0-100)

Return ONLY a JSON response in this exact format:
{{
  ""names"": [""Name1"", ""Name2""],
  ""roles"": [""Role1"", ""Role2""],
  ""confidence"": 85
}}";
    }

    private string CreateReferenceAnalysisPrompt(string text, IEnumerable<Speaker> speakers)
    {
        var speakerInfo = string.Join(", ", speakers.Select(s =>
            $"{s.Id}: {(string.IsNullOrEmpty(s.Name) ? "Unknown" : s.Name)} ({(string.IsNullOrEmpty(s.Role) ? "No role" : s.Role)})"));

        return $@"Analyze this Dutch text to determine which known speaker is being referenced:

Text: ""{text}""

Known speakers: {speakerInfo}

Who is being referenced or addressed in this text? Return only the name or role, or ""unknown"" if unclear.";
    }

    private string CreateRoleDetectionPrompt(string text)
    {
        return $@"Analyze this Dutch text to extract any professional role mentioned:

Text: ""{text}""

Common roles to look for: notulist, programmeur, manager, directeur, secretaris, voorzitter, teamleider, developer, analyst, consultant, etc.

Return only the role name in Dutch, or ""unknown"" if no clear role is mentioned.";
    }

    private async Task<NameExtractionResult?> CallGeminiForAnalysisAsync(string prompt)
    {
        try
        {
            var response = await CallGeminiSimpleAsync(prompt);
            if (string.IsNullOrEmpty(response)) return null;

            // Try to parse JSON response
            var jsonResponse = ExtractJsonFromResponse(response);
            if (!string.IsNullOrEmpty(jsonResponse))
            {
                var result = JsonSerializer.Deserialize<NameExtractionResult>(jsonResponse);
                return result;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Failed to parse AI analysis response: {ex.Message}");
        }

        return null;
    }

    private async Task<string> CallGeminiSimpleAsync(string prompt)
    {
        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash-latest:generateContent?key={_apiKey}";

            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.2,
                    maxOutputTokens = 150,
                    topP = 0.8,
                    topK = 20
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);

            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync();
                var responseObj = JsonSerializer.Deserialize<JsonElement>(responseJson);

                if (responseObj.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
                {
                    var firstCandidate = candidates[0];
                    if (firstCandidate.TryGetProperty("content", out var contentProp) &&
                        contentProp.TryGetProperty("parts", out var parts) && parts.GetArrayLength() > 0)
                    {
                        var firstPart = parts[0];
                        if (firstPart.TryGetProperty("text", out var textProp))
                        {
                            return textProp.GetString()?.Trim() ?? "";
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Gemini API call failed: {ex.Message}");
        }

        return "";
    }

    private string ExtractJsonFromResponse(string response)
    {
        // Find JSON content within the response
        var startIndex = response.IndexOf('{');
        var endIndex = response.LastIndexOf('}');

        if (startIndex >= 0 && endIndex > startIndex)
        {
            return response.Substring(startIndex, endIndex - startIndex + 1);
        }

        return "";
    }

    private NameExtractionResult ExtractNamesBasic(string text)
    {
        var result = new NameExtractionResult { Confidence = 0.7 };

        // Enhanced Dutch name patterns
        var namePatterns = new[]
        {
            // Greeting patterns: "Hi Maarten", "Hoi Jan"
            @"\b(Hi|Hoi|Dag|Hallo)\s+([A-Z][a-z]+)\b",
            
            // Speech patterns: "Maarten zegt", "Jan vraagt"
            @"\b([A-Z][a-z]+)\s+(zegt|zei|vraagt|antwoordt|vertelt)\b",
            
            // Title patterns: "Meneer Maarten", "Mevrouw Jan"
            @"\b(Meneer|Mevrouw|Dhr|Mevr)\s+([A-Z][a-z]+)\b",
            
            // Self-introduction patterns: "mijn naam is Maarten", "ik ben Jan", "ik heet Piet"
            @"\b(mijn\s+naam\s+is|ik\s+ben|ik\s+heet|naam\s+is)\s+([A-Z][a-z]+)\b",
            
            // Professional introduction: "Maarten en ik werk", "ik werk als"
            @"\b([A-Z][a-z]+)\s+en\s+ik\s+werk\b",
            
            // Question patterns: "weet je dat ik [naam] heet", "ik [naam] heet"
            @"\b(weet\s+.*\s+dat\s+ik|dat\s+ik)\s+([A-Z][a-z]+)\s+heet\b"
        };

        foreach (var pattern in namePatterns)
        {
            var matches = System.Text.RegularExpressions.Regex.Matches(text, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                // Different patterns have name in different groups
                string name = "";

                if (pattern.Contains("mijn\\s+naam\\s+is") || pattern.Contains("ik\\s+ben") || pattern.Contains("ik\\s+heet") || pattern.Contains("naam\\s+is"))
                {
                    name = match.Groups[2].Value; // "mijn naam is [Naam]"
                }
                else if (pattern.Contains("en\\s+ik\\s+werk"))
                {
                    name = match.Groups[1].Value; // "[Naam] en ik werk"
                }
                else if (pattern.Contains("dat\\s+ik") || pattern.Contains("weet"))
                {
                    name = match.Groups[2].Value; // "weet dat ik [Naam] heet"
                }
                else
                {
                    // For other patterns, usually group 2 contains the name
                    name = match.Groups[2].Value;
                }

                if (!string.IsNullOrEmpty(name) && !result.Names.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    result.Names.Add(name);
                    Console.WriteLine($"🔍 Extracted name: {name} from pattern: {pattern}");
                }
            }
        }

        // Enhanced role extraction with more patterns
        var rolePatterns = new[]
        {
            // Direct role mention: "ik werk als programmeur"
            @"\b(ik\s+werk\s+als|werk\s+als|ben\s+een?)\s+([\w\s]+?)(?:\s+en|\s*\.|$)",
            
            // Role in context: "als notulist", "de programmeur zegt"
            @"\b(als|de)\s+(notulist|programmeur|manager|directeur|secretaris|voorzitter|teamleider|developer|analyst|engineer|consultant|architect)\b"
        };

        foreach (var pattern in rolePatterns)
        {
            var matches = System.Text.RegularExpressions.Regex.Matches(text, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                var role = match.Groups[2].Value.Trim();
                if (!string.IsNullOrEmpty(role) && !result.Roles.Contains(role, StringComparer.OrdinalIgnoreCase))
                {
                    result.Roles.Add(role);
                    Console.WriteLine($"🔍 Extracted role: {role} from pattern: {pattern}");
                }
            }
        }

        // Basic role keyword fallback
        var roleKeywords = new[] { "notulist", "programmeur", "manager", "directeur", "secretaris", "voorzitter", "teamleider", "developer", "analyst", "engineer", "software engineer", "innovation", "consultant", "architect" };
        foreach (var role in roleKeywords)
        {
            if (text.Contains(role, StringComparison.OrdinalIgnoreCase) && !result.Roles.Contains(role, StringComparer.OrdinalIgnoreCase))
            {
                result.Roles.Add(role);
            }
        }

        if (result.Names.Any() || result.Roles.Any())
        {
            Console.WriteLine($"✅ Basic extraction found: {result.Names.Count} names ({string.Join(", ", result.Names)}), {result.Roles.Count} roles ({string.Join(", ", result.Roles)})");
        }

        return result;
    }

    private string? ExtractRoleBasic(string text)
    {
        var roleKeywords = new[] { "notulist", "programmeur", "manager", "directeur", "secretaris", "voorzitter", "teamleider", "developer", "analyst" };
        return roleKeywords.FirstOrDefault(role => text.Contains(role, StringComparison.OrdinalIgnoreCase));
    }
}
