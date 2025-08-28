using TranscribeApp.Interfaces;

namespace TranscribeApp.Services
{
    public interface ILiveTranscriptionManager
    {
        void ProcessInterimTranscription(string interimText);
        void ProcessFinalTranscription(string finalText);
        void Reset();
    }

    public class LiveTranscriptionManager : ILiveTranscriptionManager
    {
        private readonly IKeyboardSimulator _keyboardSimulator;
        private readonly TranscriptionModeManager _modeManager;
        private readonly ISessionManager _sessionManager;

        private string _lastTypedText = string.Empty;
        private string _lastInterimText = string.Empty;
        private bool _hasTypedInterim = false;

        public LiveTranscriptionManager(
            IKeyboardSimulator keyboardSimulator,
            TranscriptionModeManager modeManager,
            ISessionManager sessionManager)
        {
            _keyboardSimulator = keyboardSimulator;
            _modeManager = modeManager;
            _sessionManager = sessionManager;
        }

        public void ProcessInterimTranscription(string interimText)
        {
            if (string.IsNullOrWhiteSpace(interimText)) return;

            // Log interim for debugging, but don't type it to prevent "gitter"
            Console.WriteLine($"⚡ Interim transcriptie (niet getypt): '{interimText.Trim()}'");

            // Store interim for comparison, but don't type it
            _lastInterimText = interimText.Trim();

            // NOTE: We skip live typing of interim results to prevent the "gitter" effect
            // Only final transcriptions will be typed for clean output
        }

        public void ProcessFinalTranscription(string finalText)
        {
            if (string.IsNullOrWhiteSpace(finalText)) return;

            finalText = finalText.Trim();
            Console.WriteLine($"✅ Finale transcriptie: '{finalText}'");

            // Handle typing based on mode
            bool shouldType = _modeManager.ShouldTypeToKeyboard();
            bool shouldSave = _modeManager.ShouldSaveToFile();

            if (shouldType)
            {
                // Always just type the final text cleanly - no more interim replacement
                TypeText(finalText);
                Console.WriteLine($"⌨️ Clean final text getypt: {finalText}");
            }

            if (shouldSave)
            {
                // Always save the final (accurate) text to session
                _sessionManager.AppendToSession(finalText);
                Console.WriteLine($"📁 Opgeslagen naar sessie: {finalText}");
            }

            // Reset for next transcription
            ResetState();
        }

        private void ReplaceLastTypedText(string newText)
        {
            if (string.IsNullOrEmpty(_lastTypedText)) return;

            // Calculate how many characters to backspace
            int backspaceCount = _lastTypedText.Length;
            if (_lastTypedText.EndsWith(" ")) backspaceCount++; // Account for space

            Console.WriteLine($"🔄 Vervangen '{_lastTypedText}' → '{newText}' ({backspaceCount} backspaces)");

            // Use backspace method to remove old text
            _keyboardSimulator.BackspaceText(backspaceCount);

            // Type new text
            TypeText(newText);
        }

        private void TypeText(string text)
        {
            _keyboardSimulator.TypeText(text + " ");
            Console.WriteLine($"⌨️ Getypt: {text}");
        }

        private void ResetState()
        {
            _lastTypedText = string.Empty;
            _lastInterimText = string.Empty;
            _hasTypedInterim = false;
        }

        public void Reset()
        {
            ResetState();
        }
    }
}
