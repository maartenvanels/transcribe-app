# Implementation Plan

## [Overview]

Implement intelligent speaker identification and diarization to automatically identify and label speakers in transcriptions using machine learning and contextual analysis.

This feature will add speaker identification capabilities to the existing transcription app, allowing it to automatically detect when different people are speaking and label them based on context clues from the conversation. The system will learn speaker names during conversations (e.g., when someone says "Hi Maarten, I agree with that") and apply consistent labeling throughout the session. When speakers cannot be identified by name, they will be labeled with generic identifiers like "Person 1", "Person 2", or contextual roles like "Notulist" or "Programmeur" when mentioned.

The implementation leverages Google Cloud Speech-to-Text's speaker diarization capabilities combined with custom AI-powered contextual analysis using the existing Gemini integration. It maintains the current dual-mode transcription system while adding intelligent speaker labeling to both live typing and session file outputs.

## [Types]

Define new data structures and enums for speaker identification and management.

```csharp
// Speaker identification and management types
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
}

public class NameExtractionResult
{
    public List<string> Names { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public string? ReferencedSpeaker { get; set; }
    public double Confidence { get; set; }
}

public enum SpeakerLabelFormat
{
    NameOnly,           // "Maarten"
    NameWithColon,      // "Maarten:"
    RoleWhenUnknown,    // "Programmeur:" or "Person 1:"
    Generic             // "Speaker 1:", "Speaker 2:"
}

// Configuration types
public class SpeakerIdentificationConfig
{
    public bool EnableSpeakerDiarization { get; set; } = true;
    public bool EnableContextualAnalysis { get; set; } = true;
    public int MinSpeakerConfidence { get; set; } = 70;
    public int MaxSpeakersInSession { get; set; } = 10;
    public SpeakerLabelFormat LabelFormat { get; set; } = SpeakerLabelFormat.NameWithColon;
    public bool LearnNamesAutomatically { get; set; } = true;
    public bool UseGenericLabelsForUnknown { get; set; } = true;
}
```

## [Files]

Create new services and interfaces while modifying existing components for speaker identification integration.

**New Files:**

- `Interfaces/ISpeakerIdentificationService.cs` - Core speaker identification interface
- `Interfaces/IContextAnalysisService.cs` - AI-powered context analysis interface
- `Services/SpeakerIdentificationService.cs` - Main speaker identification logic
- `Services/ContextAnalysisService.cs` - Gemini-based context analysis for name extraction
- `Services/SpeakerSessionManager.cs` - Manages speakers within transcription sessions
- `Models/SpeakerModels.cs` - Speaker-related data models
- `Utils/SpeakerLabelFormatter.cs` - Text formatting utilities for speaker labels

**Modified Files:**

- `Configuration.cs` - Add SpeakerIdentificationConfig section
- `Services/GoogleSpeechService.cs` - Enable speaker diarization features
- `Services/LiveTranscriptionManager.cs` - Add speaker labeling to transcribed text
- `Services/SessionManager.cs` - Include speaker information in session files
- `Program.cs` - Register new speaker identification services
- `appsettings.template.json` - Add speaker identification configuration
- `TranscribeApp.csproj` - Add any required ML.NET or additional AI packages

**Configuration Updates:**

- Add speaker identification settings to appsettings.json
- Configure Google Cloud Speech diarization parameters
- Set up Gemini AI model settings for context analysis

## [Functions]

Define core functions for speaker identification, context analysis, and session management.

**New Functions:**

- `SpeakerIdentificationService.ProcessDiarizedTranscription(diarizedSegments, rawText)` - Main processing pipeline
- `SpeakerIdentificationService.IdentifySpeaker(speakerTag, text, sessionContext)` - Identify individual speakers
- `ContextAnalysisService.ExtractNamesAndRoles(text, existingSpeakers)` - AI-powered name/role extraction
- `ContextAnalysisService.AnalyzeReference(text, speakers)` - Determine which speaker is being referenced
- `SpeakerSessionManager.GetOrCreateSpeaker(speakerTag)` - Speaker session management
- `SpeakerSessionManager.UpdateSpeakerWithContext(speakerId, contextClues)` - Update speaker information
- `SpeakerLabelFormatter.FormatSpeakerText(speaker, text, format)` - Format output text with speaker labels

**Modified Functions:**

- `GoogleSpeechService.ProcessStreamingRecognitionAsync()` - Enable speaker diarization in recognition config
- `LiveTranscriptionManager.ProcessFinalTranscription()` - Add speaker identification pipeline
- `SessionManager.AppendToSession()` - Include speaker labels in session content
- `TranscriptionOrchestrator.OnFinalTranscription()` - Route through speaker identification

**Integration Functions:**

- `SpeakerIdentificationService.StartSession()` - Initialize speaker tracking for new session
- `SpeakerIdentificationService.EndSession()` - Finalize speaker information and generate summary
- Event handlers for speaker identification events and updates

## [Classes]

Create speaker identification service classes and extend existing classes with speaker capabilities.

**New Classes:**

- `SpeakerIdentificationService : ISpeakerIdentificationService` - Main service class in Services/
- `ContextAnalysisService : IContextAnalysisService` - AI context analysis in Services/
- `SpeakerSessionManager` - Session-scoped speaker management in Services/
- `SpeakerLabelFormatter` - Text formatting utilities in Utils/

**Modified Classes:**

- `GoogleSpeechService` - Add diarization configuration properties and event handling
- `LiveTranscriptionManager` - Integrate speaker identification in transcription pipeline
- `SessionManager` - Add speaker tracking and formatted output generation
- `AppConfig` - Add SpeakerIdentificationConfig property
- `TranscriptionOrchestrator` - Wire up speaker identification service events

**Event Integration:**

- Add speaker identification events to existing event pipeline
- Create event args classes for speaker detection and updates
- Integrate with existing transcription workflow events

## [Dependencies]

Add AI and machine learning packages for speaker identification capabilities.

**New Package Dependencies:**

```xml
<PackageReference Include="Microsoft.ML" Version="3.0.1" />
<PackageReference Include="Microsoft.ML.AudioAnalytics" Version="3.0.1" />
```

**Configuration Dependencies:**

- Google Cloud Speech V2 speaker diarization features (already available)
- Google Cloud AI Platform / Gemini API integration (already configured)
- Update existing Google.Cloud.Speech.V2 package usage for diarization features

**Integration Requirements:**

- Ensure Gemini API key has sufficient quota for context analysis requests
- Verify Google Cloud Speech API permissions include speaker diarization
- Test ML.NET compatibility with existing .NET 8.0 Windows framework

## [Testing]

Comprehensive testing strategy for speaker identification accuracy and integration.

**Unit Tests:**

- `SpeakerIdentificationServiceTests.cs` - Core identification logic
- `ContextAnalysisServiceTests.cs` - AI name extraction functionality
- `SpeakerSessionManagerTests.cs` - Session management and speaker tracking
- `SpeakerLabelFormatterTests.cs` - Text formatting utilities

**Integration Tests:**

- Speaker identification with Google Speech API diarization
- Gemini API integration for contextual analysis
- End-to-end transcription pipeline with speaker labels
- Session file generation with speaker information

**Test Scenarios:**

- Multi-speaker conversations with name introductions
- Role-based identification (notulist, programmeur, etc.)
- Generic labeling when speakers cannot be identified
- Speaker switching detection and labeling consistency
- Context learning accuracy with various speech patterns

## [Implementation Order]

Sequential implementation steps to minimize conflicts and ensure proper integration.

1. **Core Infrastructure Setup**

   - Add speaker identification configuration to AppConfig and appsettings
   - Create speaker data models and interfaces
   - Set up dependency injection for new services

2. **Google Speech Diarization Integration**

   - Modify GoogleSpeechService to enable speaker diarization
   - Update recognition configuration for speaker separation
   - Test diarization output parsing and speaker tag extraction

3. **Context Analysis Service**

   - Implement ContextAnalysisService with Gemini AI integration
   - Create name and role extraction logic
   - Test context analysis accuracy with sample conversations

4. **Speaker Session Management**

   - Implement SpeakerSessionManager for tracking speakers within sessions
   - Create speaker identification and learning logic
   - Test speaker consistency and context learning

5. **Core Speaker Identification Service**

   - Implement SpeakerIdentificationService integration layer
   - Connect diarization output with context analysis
   - Create speaker labeling and management pipeline

6. **Text Formatting and Output**

   - Implement SpeakerLabelFormatter for consistent text formatting
   - Update LiveTranscriptionManager with speaker labels
   - Modify SessionManager to include speaker information

7. **Integration and Testing**

   - Wire up all services in TranscriptionOrchestrator
   - Update Program.cs with new service registrations
   - Comprehensive testing with real conversation scenarios

8. **Configuration and Documentation**
   - Update configuration templates and documentation
   - Add user configuration options for speaker identification
   - Test different configuration scenarios and edge cases
