using System.Text.Json;
using System.Text;

namespace TranscribeApp.Services
{
    public interface IAIFilenameGenerator
    {
        Task<string> GenerateFilenameAsync(string transcriptionContent);
        string GenerateFallbackFilename();
    }

    public class AIFilenameGenerator : IAIFilenameGenerator
    {
        private readonly HttpClient _httpClient;
        private readonly string _projectId;
        private readonly string _location;
        private readonly string _model;
        private readonly string? _apiKey;
        private readonly bool _isConfigured;

        public AIFilenameGenerator(AppConfig config)
        {
            _projectId = config.GoogleCloud.ProjectId;
            _location = "us-central1"; // Default location for Gemini
            _model = "gemini-1.5-flash"; // Fast model for filename generation
            _httpClient = new HttpClient();

            // Try to get API key from appsettings.json or a separate secure file
            _apiKey = LoadApiKey();

            _isConfigured = !string.IsNullOrEmpty(_apiKey);

            if (!_isConfigured)
            {
                Console.WriteLine($"⚠️ Warning: AI filename generation not configured");
                Console.WriteLine("📄 Create 'ai-config.txt' file with your Google AI API key for intelligent filenames");
                Console.WriteLine("📄 Fallback to keyword-based filenames will be used.");
            }
            else
            {
                Console.WriteLine("🤖 AI filename generation enabled");
            }
        }

        private string? LoadApiKey()
        {
            // Try to load API key from a separate file (more secure than appsettings.json)
            var apiKeyFile = "ai-config.txt";

            if (File.Exists(apiKeyFile))
            {
                try
                {
                    var apiKey = File.ReadAllText(apiKeyFile).Trim();
                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        Console.WriteLine("🔑 AI API key loaded from ai-config.txt");
                        return apiKey;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error reading ai-config.txt: {ex.Message}");
                }
            }

            // Fallback to environment variable if file doesn't exist
            var envApiKey = Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY");
            if (!string.IsNullOrEmpty(envApiKey))
            {
                Console.WriteLine("🔑 AI API key loaded from environment variable");
                return envApiKey;
            }

            return null;
        }

        public async Task<string> GenerateFilenameAsync(string transcriptionContent)
        {
            if (!_isConfigured || string.IsNullOrWhiteSpace(transcriptionContent))
            {
                return GenerateFallbackFilename();
            }

            try
            {
                // Clean the transcription content for analysis
                var cleanedContent = CleanTranscriptionForAnalysis(transcriptionContent);

                if (cleanedContent.Length < 50) // Too short for meaningful analysis
                {
                    Console.WriteLine("📄 Transcriptie te kort voor AI analyse, gebruik fallback filename");
                    return GenerateFallbackFilename();
                }

                // Create the AI prompt for filename generation
                var prompt = CreateFilenamePrompt(cleanedContent);

                // Call Gemini AI for filename generation
                var generatedFilename = await CallGeminiForFilenameAsync(prompt);

                if (!string.IsNullOrEmpty(generatedFilename))
                {
                    var sanitizedFilename = SanitizeFilename(generatedFilename);
                    Console.WriteLine($"🤖 AI gegenereerde filename: {sanitizedFilename}");
                    return sanitizedFilename;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ AI filename generatie gefaald: {ex.Message}");
            }

            // Fallback to timestamp-based filename
            return GenerateFallbackFilename();
        }

        private string CleanTranscriptionForAnalysis(string content)
        {
            if (string.IsNullOrEmpty(content)) return "";

            // Remove session headers and footers
            var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var contentLines = new List<string>();

            foreach (var line in lines)
            {
                // Skip session metadata lines
                if (line.Contains("Transcription Session") ||
                    line.Contains("===") ||
                    line.StartsWith("[") && line.Contains("]") && line.Length < 30) // Skip short timestamp lines
                {
                    continue;
                }

                // Remove timestamps from the beginning of lines [HH:mm:ss]
                var cleanedLine = System.Text.RegularExpressions.Regex.Replace(line, @"^\[\d{2}:\d{2}:\d{2}\]\s*", "").Trim();

                if (!string.IsNullOrEmpty(cleanedLine))
                {
                    contentLines.Add(cleanedLine);
                }
            }

            var result = string.Join(" ", contentLines);

            // Limit content length for AI analysis (keep first ~1000 characters for efficiency)
            if (result.Length > 1000)
            {
                result = result.Substring(0, 1000) + "...";
            }

            return result;
        }

        private string CreateFilenamePrompt(string content)
        {
            return $@"Analyze this Dutch transcription and generate a concise, descriptive filename (max 40 characters, Dutch language preferred):

Content: {content}

Requirements:
- Generate only the filename without extension
- Use Dutch language when possible
- Be descriptive but concise
- Use underscores instead of spaces
- Max 40 characters
- Focus on the main topic or subject
- Examples: 'Vergadering_Project_Alpha', 'Brainstorm_Marketing', 'Interview_Jan_Smit'

Filename:";
        }

        private async Task<string> CallGeminiForFilenameAsync(string prompt)
        {
            try
            {
                if (!string.IsNullOrEmpty(_apiKey))
                {
                    // Use the REST API with API key (simpler approach)
                    return await CallGeminiRestApiAsync(prompt);
                }
                else
                {
                    // For now, fall back to simple logic-based filename generation
                    return GenerateSimpleFilename(prompt);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Gemini AI call failed: {ex.Message}");
            }

            return "";
        }

        private async Task<string> CallGeminiRestApiAsync(string prompt)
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
                        temperature = 0.3,
                        maxOutputTokens = 50,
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
                                var generatedText = textProp.GetString()?.Trim();
                                return ExtractFilenameFromResponse(generatedText ?? "");
                            }
                        }
                    }
                }
                else
                {
                    var errorText = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"❌ API Error: {response.StatusCode} - {errorText}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ REST API call failed: {ex.Message}");
            }

            return "";
        }

        private string ExtractFilenameFromResponse(string generatedText)
        {
            if (string.IsNullOrEmpty(generatedText)) return "";

            // Look for the actual filename (remove any prefixes like "Filename:" or other text)
            var lines = generatedText.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var filename = lines.LastOrDefault()?.Trim() ?? "";

            // Clean up any remaining prefixes
            if (filename.Contains(':'))
            {
                var parts = filename.Split(':', 2);
                if (parts.Length > 1)
                {
                    filename = parts[1].Trim();
                }
            }

            return filename;
        }

        private string GenerateSimpleFilename(string prompt)
        {
            // Simple fallback logic when AI is not available
            // Extract first few meaningful words from the content
            var content = prompt.Split("Content:")[1].Split("Requirements:")[0].Trim();
            var words = content.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 3 && !IsCommonWord(w))
                .Take(3)
                .ToArray();

            if (words.Length > 0)
            {
                var simpleFilename = string.Join("_", words);
                return simpleFilename.Length > 30 ? simpleFilename.Substring(0, 30) : simpleFilename;
            }

            return "Transcriptie";
        }

        private bool IsCommonWord(string word)
        {
            var commonWords = new[] { "dit", "dat", "een", "de", "het", "van", "voor", "met", "aan", "in", "op", "bij", "naar", "om", "over", "door", "als", "maar", "want", "dus", "ook", "nog", "wel", "niet", "geen", "alle", "veel", "meer", "minder" };
            return commonWords.Contains(word.ToLower());
        }

        private string SanitizeFilename(string filename)
        {
            if (string.IsNullOrEmpty(filename)) return GenerateFallbackFilename();

            // Remove or replace invalid filename characters
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = filename;

            foreach (char c in invalidChars)
            {
                sanitized = sanitized.Replace(c, '_');
            }

            // Replace spaces with underscores
            sanitized = sanitized.Replace(' ', '_');

            // Remove multiple consecutive underscores
            while (sanitized.Contains("__"))
            {
                sanitized = sanitized.Replace("__", "_");
            }

            // Trim underscores from start and end
            sanitized = sanitized.Trim('_');

            // Ensure it's not too long
            if (sanitized.Length > 40)
            {
                sanitized = sanitized.Substring(0, 40).TrimEnd('_');
            }

            // Ensure it's not empty after cleaning
            if (string.IsNullOrEmpty(sanitized))
            {
                return GenerateFallbackFilename();
            }

            // Add timestamp for uniqueness
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            return $"{sanitized}_{timestamp}";
        }

        public string GenerateFallbackFilename()
        {
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            return $"Transcriptie_{timestamp}";
        }
    }
}
