using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Windows.Forms;
using TranscribeApp.Interfaces;
using TranscribeApp.Services;

namespace TranscribeApp
{
    internal class Program
    {
        private static ServiceProvider? _serviceProvider;
        private static SystemTrayService? _systemTrayService;
        private static TranscriptionOrchestrator? _orchestrator;

        [STAThread]
        private static async Task Main(string[] args)
        {
            // Initialize Windows Forms
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Console.WriteLine("🎯 TranscribeApp v2.0 - Enhanced Transcription");
            Console.WriteLine("===============================================");

            try
            {
                // Load configuration
                var config = AppConfig.Load();

                // Setup Dependency Injection
                var services = new ServiceCollection();
                ConfigureServices(services, config);
                _serviceProvider = services.BuildServiceProvider();

                // Get services
                _orchestrator = _serviceProvider.GetRequiredService<TranscriptionOrchestrator>();
                _systemTrayService = _serviceProvider.GetRequiredService<SystemTrayService>();

                // Connect system tray to orchestrator
                _orchestrator.SetSystemTrayService(_systemTrayService);

                // Wire up system tray events
                WireUpSystemTrayEvents();

                // Start the orchestrator
                await _orchestrator.StartAsync();

                // Show startup notification
                _systemTrayService.ShowBalloonTip("TranscribeApp Started",
                    "App is running in system tray. Right-click the icon to access features.",
                    ToolTipIcon.Info);

                Console.WriteLine("✅ System tray geïnitialiseerd - app draait op de achtergrond");
                Console.WriteLine("💡 Kijk in de system tray (rechtsboven) voor de groene TranscribeApp icon");

                // Start Windows Forms message loop
                Application.Run();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Kritieke fout: {ex.Message}");
                MessageBox.Show($"Kritieke fout: {ex.Message}", "TranscribeApp Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                await Cleanup();
            }
        }

        private static void WireUpSystemTrayEvents()
        {
            if (_systemTrayService == null || _orchestrator == null) return;

            _systemTrayService.StartRecordingRequested += async (sender, e) =>
            {
                Console.WriteLine("🎤 Start recording requested from system tray");
                // Trigger the same method as F9 hotkey
                await _orchestrator.StartRecordingFromTrayAsync();
            };

            _systemTrayService.StopRecordingRequested += async (sender, e) =>
            {
                Console.WriteLine("⏸️ Stop recording requested from system tray");
                // Trigger the same method as F9 hotkey  
                await _orchestrator.StopRecordingFromTrayAsync();
            };

            _systemTrayService.ExitRequested += async (sender, e) =>
            {
                Console.WriteLine("🚪 Exit requested from system tray");
                await Cleanup();
                Application.Exit();
            };

            _systemTrayService.TranscriptionModeToggleRequested += (sender, e) =>
            {
                Console.WriteLine("🔄 Mode toggle requested from system tray");
                var modeManager = _serviceProvider?.GetRequiredService<TranscriptionModeManager>();
                modeManager?.ToggleMode();
            };

            _systemTrayService.MicrophoneSelectedRequested += async (sender, deviceNumber) =>
            {
                Console.WriteLine($"🎤 Microphone selection requested from system tray: {deviceNumber}");
                await _orchestrator.HandleMicrophoneSelectionAsync(deviceNumber);
            };

            _systemTrayService.OutputFolderChanged += (sender, folderPath) =>
            {
                Console.WriteLine($"📁 Output folder change requested from system tray: {folderPath}");
                var sessionManager = _serviceProvider?.GetRequiredService<ISessionManager>();
                sessionManager?.SetOutputDirectory(folderPath);
            };
        }

        private static async Task Cleanup()
        {
            Console.WriteLine("🧹 Cleaning up resources...");

            if (_orchestrator != null)
            {
                await _orchestrator.StopAsync();
            }

            _systemTrayService?.Dispose();
            _serviceProvider?.Dispose();
        }

        private static void ConfigureServices(IServiceCollection services, AppConfig config)
        {
            // Register configuration
            services.AddSingleton(config);

            // Register services with their interfaces (SOLID: Dependency Inversion)
            services.AddSingleton<IAudioCapture, AudioCapture>();
            services.AddSingleton<ISpeechService>(provider =>
                new GoogleSpeechService(
                    provider.GetRequiredService<AppConfig>(),
                    provider.GetRequiredService<IAdvancedSpeakerRecognitionService>()
                ));
            services.AddSingleton<IKeyboardSimulator, WindowsKeyboardSimulator>();
            services.AddSingleton<HotkeyService>();

            // Register dual transcription mode services
            services.AddSingleton<TranscriptionModeManager>();
            services.AddSingleton<IAIFilenameGenerator, AIFilenameGenerator>();
            services.AddSingleton<ISessionManager, SessionManager>();
            services.AddSingleton<ILiveTranscriptionManager, LiveTranscriptionManager>();

            // Register speaker identification services
            services.AddSingleton<ISpeakerProfileService, SpeakerProfileService>();
            services.AddSingleton<IAdvancedSpeakerRecognitionService, AdvancedSpeakerRecognitionService>();
            services.AddSingleton<SpeakerSessionManager>();
            services.AddSingleton<IContextAnalysisService, ContextAnalysisService>();
            services.AddSingleton<ISpeakerIdentificationService, SpeakerIdentificationService>();

            // Register system tray service
            services.AddSingleton<SystemTrayService>();

            // Register orchestrator
            services.AddSingleton<TranscriptionOrchestrator>();

            Console.WriteLine("✅ Dependency Injection geconfigureerd (Speech-to-Text + System Tray + Hotkeys + Dual Modes + Speaker ID)");
        }
    }
}
