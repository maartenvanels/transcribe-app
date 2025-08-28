namespace TranscribeApp.Services
{
    public enum TranscriptionMode
    {
        BackgroundOnly,      // Only save to file
        LiveTypingOnly,      // Only live typing (current behavior)
        Both                 // Live typing + file
    }

    public class TranscriptionModeManager
    {
        private TranscriptionMode _currentMode;
        private readonly AppConfig _config;

        // Events for mode changes
        public event EventHandler<TranscriptionMode>? ModeChanged;

        public TranscriptionMode CurrentMode => _currentMode;

        public TranscriptionModeManager(AppConfig config)
        {
            _config = config;
            // Default to Background Only for new dual-mode experience
            _currentMode = TranscriptionMode.BackgroundOnly;
        }

        public void SetMode(TranscriptionMode mode)
        {
            var previousMode = _currentMode;
            _currentMode = mode;

            Console.WriteLine($"🔄 Transcriptie mode gewijzigd: {GetModeDisplayName(previousMode)} → {GetModeDisplayName(mode)}");

            // Fire event to notify other services
            ModeChanged?.Invoke(this, mode);
        }

        public void ToggleMode()
        {
            var nextMode = _currentMode switch
            {
                TranscriptionMode.BackgroundOnly => TranscriptionMode.LiveTypingOnly,
                TranscriptionMode.LiveTypingOnly => TranscriptionMode.Both,
                TranscriptionMode.Both => TranscriptionMode.BackgroundOnly,
                _ => TranscriptionMode.BackgroundOnly
            };

            SetMode(nextMode);
        }

        public bool ShouldTypeToKeyboard()
        {
            return _currentMode == TranscriptionMode.LiveTypingOnly || _currentMode == TranscriptionMode.Both;
        }

        public bool ShouldSaveToFile()
        {
            return _currentMode == TranscriptionMode.BackgroundOnly || _currentMode == TranscriptionMode.Both;
        }

        public string GetModeDisplayName(TranscriptionMode? mode = null)
        {
            var modeToDisplay = mode ?? _currentMode;

            return modeToDisplay switch
            {
                TranscriptionMode.BackgroundOnly => "Background Only",
                TranscriptionMode.LiveTypingOnly => "Live Typing Only",
                TranscriptionMode.Both => "Live Typing + Background",
                _ => "Unknown"
            };
        }

        public string GetModeDescription(TranscriptionMode? mode = null)
        {
            var modeToDisplay = mode ?? _currentMode;

            return modeToDisplay switch
            {
                TranscriptionMode.BackgroundOnly => "Transcriptie wordt alleen naar bestand opgeslagen",
                TranscriptionMode.LiveTypingOnly => "Transcriptie wordt alleen live getypt waar cursor staat",
                TranscriptionMode.Both => "Transcriptie wordt zowel live getypt als naar bestand opgeslagen",
                _ => "Onbekende mode"
            };
        }

        public string GetModeIcon(TranscriptionMode? mode = null)
        {
            var modeToDisplay = mode ?? _currentMode;

            return modeToDisplay switch
            {
                TranscriptionMode.BackgroundOnly => "📄",
                TranscriptionMode.LiveTypingOnly => "⌨️",
                TranscriptionMode.Both => "📝",
                _ => "❓"
            };
        }
    }
}
