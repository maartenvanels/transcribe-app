public class SpeakerIdentificationService : ISpeakerIdentificationService
{
    private readonly SpeakerSessionManager _sessionManager;
    private readonly IContextAnalysisService _contextAnalysis;
    private readonly ISpeakerProfileService _profileService;
    private readonly SpeakerIdentificationConfig _config;
    private readonly Queue<string> _recentTranscriptions = new();
    private const int MaxRecentTranscriptions = 5;

    public event EventHandler<SpeakerDetectedEventArgs>? SpeakerDetected;
    public event EventHandler<SpeakerUpdatedEventArgs>? SpeakerUpdated;

    public SpeakerIdentificationService(
        AppConfig config,
        SpeakerSessionManager sessionManager,
        IContextAnalysisService contextAnalysis,
        ISpeakerProfileService profileService)
    {
        _config = config.SpeakerIdentification;
        _sessionManager = sessionManager;
        _contextAnalysis = contextAnalysis;
        _profileService = profileService;

        Console.WriteLine($"🗣️ Speaker identification service initialized (Diarization: {_config.EnableSpeakerDiarization}, Context: {_config.EnableContextualAnalysis})");
    }

    public async Task<string> ProcessDiarizedTranscriptionAsync(IEnumerable<SpeakerSegment> diarizedSegments, string rawText)
    {
        if (!_config.EnableSpeakerDiarization || !diarizedSegments.Any())
        {
            // Fallback to original text if diarization is disabled or no segments
            return rawText;
        }

        var formattedSegments = new List<string>();

        foreach (var segment in diarizedSegments)
        {
            try
            {
                var speaker = await IdentifySpeakerAsync(segment.SpeakerId, segment.Text);
                if (speaker != null)
                {
                    var formattedText = SpeakerLabelFormatter.FormatSpeakerText(speaker, segment.Text, _config.LabelFormat);
                    formattedSegments.Add(formattedText);

                    SpeakerDetected?.Invoke(this, new SpeakerDetectedEventArgs(speaker, segment.Text));
                }
                else
                {
                    // Fallback formatting for unidentified speakers
                    var fallbackSpeaker = _sessionManager.GetOrCreateSpeaker(segment.SpeakerId);
                    var formattedText = SpeakerLabelFormatter.FormatSpeakerText(fallbackSpeaker, segment.Text, _config.LabelFormat);
                    formattedSegments.Add(formattedText);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error processing speaker segment: {ex.Message}");
                // Add unformatted text as fallback
                formattedSegments.Add(segment.Text);
            }
        }

        var result = string.Join("\n", formattedSegments);

        // Keep track of recent transcriptions for context analysis
        AddToRecentTranscriptions(result);

        return result;
    }

    public async Task<Speaker?> IdentifySpeakerAsync(string speakerTag, string text)
    {
        try
        {
            // Get or create speaker from session
            var speaker = _sessionManager.GetOrCreateSpeaker(speakerTag);

            // Skip context analysis if disabled or if speaker already has sufficient information
            if (!_config.EnableContextualAnalysis || HasSufficientInformation(speaker))
            {
                return speaker;
            }

            // Perform context analysis
            await AnalyzeAndUpdateSpeakerContext(speaker, text);

            return speaker;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error identifying speaker {speakerTag}: {ex.Message}");
            return _sessionManager.GetOrCreateSpeaker(speakerTag);
        }
    }

    public void StartSession()
    {
        Console.WriteLine("🗣️ Starting new speaker identification session");
        _sessionManager.ClearSession();
        _recentTranscriptions.Clear();

        // Laad profiles voor deze sessie
        Task.Run(async () => await _profileService.LoadProfilesAsync());
    }

    public void EndSession()
    {
        Console.WriteLine("🗣️ Ending speaker identification session");
        var speakers = _sessionManager.GetAllSpeakers().ToList();

        Console.WriteLine($"📊 Session summary: {speakers.Count} speakers identified");
        foreach (var speaker in speakers)
        {
            var label = !string.IsNullOrEmpty(speaker.Name) ? speaker.Name :
                       !string.IsNullOrEmpty(speaker.Role) ? speaker.Role :
                       $"Person {SpeakerLabelFormatter.ExtractSpeakerNumber(speaker.Id)}";

            Console.WriteLine($"   - {speaker.Id}: {label} (confidence: {speaker.ConfidenceScore:F1})");

            // Update profile voor elke speaker
            _profileService.CreateOrUpdateProfile(speaker);
        }

        // Sla alle profiles op
        Task.Run(async () => await _profileService.SaveProfilesAsync());
    }

    private async Task AnalyzeAndUpdateSpeakerContext(Speaker speaker, string text)
    {
        try
        {
            // Build context from recent transcriptions
            var contextText = BuildContextualText(text);

            // Extract names and roles from the context
            var existingSpeakers = _sessionManager.GetAllSpeakers();
            var contextResult = await _contextAnalysis.ExtractNamesAndRolesAsync(contextText, existingSpeakers);

            if (contextResult.Names.Any() || contextResult.Roles.Any())
            {
                var oldLabel = GetSpeakerLabel(speaker);

                // Update speaker with context
                _sessionManager.UpdateSpeakerWithContext(speaker.Id, contextResult);

                var newLabel = GetSpeakerLabel(speaker);
                if (oldLabel != newLabel)
                {
                    Console.WriteLine($"🔄 Speaker {speaker.Id} updated: {oldLabel} → {newLabel}");
                    SpeakerUpdated?.Invoke(this, new SpeakerUpdatedEventArgs(speaker, $"Context analysis: {oldLabel} → {newLabel}"));
                }
            }

            // Try to determine if this text references another speaker
            if (contextResult.Names.Any())
            {
                var referencedSpeaker = await _contextAnalysis.AnalyzeReferenceAsync(text, existingSpeakers);
                if (referencedSpeaker != null && referencedSpeaker.Id != speaker.Id)
                {
                    Console.WriteLine($"🔗 Cross-reference detected: {speaker.Id} mentioned {referencedSpeaker.Id}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Context analysis failed for speaker {speaker.Id}: {ex.Message}");
        }
    }

    private bool HasSufficientInformation(Speaker speaker)
    {
        // Consider a speaker sufficiently identified if they have a name or role
        // and reasonable confidence
        return (!string.IsNullOrEmpty(speaker.Name) || !string.IsNullOrEmpty(speaker.Role))
               && speaker.ConfidenceScore >= _config.MinSpeakerConfidence / 100.0;
    }

    private string BuildContextualText(string currentText)
    {
        // Combine current text with recent transcriptions for better context
        var contextParts = new List<string>(_recentTranscriptions) { currentText };
        return string.Join(" ", contextParts);
    }

    private void AddToRecentTranscriptions(string text)
    {
        _recentTranscriptions.Enqueue(text);

        // Keep only recent transcriptions
        while (_recentTranscriptions.Count > MaxRecentTranscriptions)
        {
            _recentTranscriptions.Dequeue();
        }
    }

    private string GetSpeakerLabel(Speaker speaker)
    {
        if (!string.IsNullOrEmpty(speaker.Name))
            return speaker.Name;

        if (!string.IsNullOrEmpty(speaker.Role))
            return speaker.Role;

        return $"Person {SpeakerLabelFormatter.ExtractSpeakerNumber(speaker.Id)}";
    }
}
