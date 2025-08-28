using System;
using System.IO;
using System.Text;

namespace TranscribeApp.Services
{
    public interface ISessionManager
    {
        void StartNewSession();
        void AppendToSession(string text);
        Task EndSessionAsync();
        string? GetCurrentSessionPath();
        bool IsSessionActive { get; }
        void SetOutputDirectory(string directory);
        string GetOutputDirectory();
    }

    public class SessionManager : ISessionManager
    {
        private string? _currentSessionPath;
        private string? _temporarySessionPath;
        private readonly object _fileLock = new object();
        private string _sessionDirectory;
        private readonly IAIFilenameGenerator _aiFilenameGenerator;
        private readonly StringBuilder _sessionContent = new StringBuilder();

        public SessionManager(IAIFilenameGenerator aiFilenameGenerator)
        {
            _aiFilenameGenerator = aiFilenameGenerator;

            // Create sessions directory in user's Documents folder
            _sessionDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "TranscribeApp_Sessions"
            );

            // Ensure directory exists
            Directory.CreateDirectory(_sessionDirectory);
        }

        public bool IsSessionActive => !string.IsNullOrEmpty(_currentSessionPath);

        public void StartNewSession()
        {
            var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            var tempFileName = $"temp_transcription_{timestamp}.txt";
            _temporarySessionPath = Path.Combine(_sessionDirectory, tempFileName);
            _currentSessionPath = _temporarySessionPath; // Will be renamed later with AI-generated name

            // Clear session content buffer
            _sessionContent.Clear();

            lock (_fileLock)
            {
                // Create file with session header
                var header = $"Transcription Session Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
                header += new string('=', 50) + "\n\n";
                File.WriteAllText(_temporarySessionPath, header);
                _sessionContent.Append(header);
            }

            Console.WriteLine($"📝 Nieuwe sessie gestart: {Path.GetFileName(_temporarySessionPath)}");
        }

        public void AppendToSession(string text)
        {
            if (string.IsNullOrEmpty(_currentSessionPath) || string.IsNullOrEmpty(text))
                return;

            lock (_fileLock)
            {
                try
                {
                    var timestampedText = $"[{DateTime.Now:HH:mm:ss}] {text}\n";
                    File.AppendAllText(_currentSessionPath, timestampedText);

                    // Also keep content in memory for AI analysis
                    _sessionContent.Append(timestampedText);
                }
                catch (Exception ex)
                {
                    // Log error but don't interrupt transcription
                    Console.WriteLine($"❌ Error writing to session file: {ex.Message}");
                }
            }
        }

        public async Task EndSessionAsync()
        {
            if (!IsSessionActive || string.IsNullOrEmpty(_temporarySessionPath))
                return;

            lock (_fileLock)
            {
                try
                {
                    var footer = $"\nTranscription Session Ended: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
                    footer += new string('=', 50) + "\n";
                    File.AppendAllText(_currentSessionPath!, footer);
                    _sessionContent.Append(footer);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error finalizing session file: {ex.Message}");
                }
            }

            // Generate AI-powered filename
            await RenameSessionWithAIAsync();
        }

        private async Task RenameSessionWithAIAsync()
        {
            if (string.IsNullOrEmpty(_temporarySessionPath) || !File.Exists(_temporarySessionPath))
                return;

            try
            {
                Console.WriteLine("🤖 AI analyseert transcriptie inhoud voor intelligente filename...");

                // Get AI-generated filename
                var sessionContentText = _sessionContent.ToString();
                var aiFilename = await _aiFilenameGenerator.GenerateFilenameAsync(sessionContentText);

                // Create the new path with AI-generated filename
                var newFileName = $"{aiFilename}.txt";
                var newPath = Path.Combine(_sessionDirectory, newFileName);

                // Handle potential filename conflicts
                var counter = 1;
                while (File.Exists(newPath))
                {
                    var fileNameWithoutExt = Path.GetFileNameWithoutExtension(aiFilename);
                    newFileName = $"{fileNameWithoutExt}_{counter:D2}.txt";
                    newPath = Path.Combine(_sessionDirectory, newFileName);
                    counter++;
                }

                // Rename the file
                File.Move(_temporarySessionPath, newPath);
                _currentSessionPath = newPath;

                Console.WriteLine($"✅ Sessie opgeslagen als: {Path.GetFileName(newPath)}");
                Console.WriteLine($"📁 Locatie: {newPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Fout bij hernoemen bestand: {ex.Message}");
                Console.WriteLine($"📄 Bestand blijft: {Path.GetFileName(_temporarySessionPath)}");

                // Keep the temporary filename if renaming fails
                _currentSessionPath = _temporarySessionPath;
            }
            finally
            {
                // Clean up
                _temporarySessionPath = null;
                _currentSessionPath = null;
                _sessionContent.Clear();
            }
        }

        public void SetOutputDirectory(string directory)
        {
            if (Directory.Exists(directory))
            {
                _sessionDirectory = directory;
                Console.WriteLine($"📁 Output directory ingesteld op: {directory}");
            }
            else
            {
                Console.WriteLine($"❌ Directory bestaat niet: {directory}");
            }
        }

        public string GetOutputDirectory()
        {
            return _sessionDirectory;
        }

        public string? GetCurrentSessionPath()
        {
            return _currentSessionPath;
        }
    }
}
