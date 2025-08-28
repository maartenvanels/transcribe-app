using System.Drawing;
using System.Windows.Forms;

namespace TranscribeApp.Services
{
    public class SystemTrayService : IDisposable
    {
        private NotifyIcon? _trayIcon;
        private ContextMenuStrip? _contextMenu;
        private readonly AppConfig _config;
        private bool _disposed;

        // Status tracking
        private bool _isRecording;
        private TranscriptionMode _currentMode = TranscriptionMode.BackgroundOnly;
        private string _currentMicrophone = "Unknown";

        // Dynamic microphone management
        private List<MicrophoneInfo> _availableMicrophones = new();
        private int _currentMicrophoneIndex = 0;

        // Events for tray menu actions
        public event EventHandler? StartRecordingRequested;
        public event EventHandler? StopRecordingRequested;
        public event EventHandler? MicrophoneSwitchRequested;
        public event EventHandler<int>? MicrophoneSelectedRequested;
        public event EventHandler? TranscriptionModeToggleRequested;
        public event EventHandler<string>? OutputFolderChanged;
        public event EventHandler? SettingsRequested;
        public event EventHandler? ExitRequested;

        public SystemTrayService(AppConfig config)
        {
            _config = config;
            InitializeTrayIcon();
            CreateContextMenu();
        }

        private void InitializeTrayIcon()
        {
            try
            {
                _trayIcon = new NotifyIcon
                {
                    Icon = CreateStatusIcon(TrayIconStatus.Idle),
                    Visible = true,
                    Text = "TranscribeApp - Idle"
                };

                _trayIcon.DoubleClick += OnTrayIconDoubleClick;
                _trayIcon.MouseClick += OnTrayIconClick;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij initialiseren system tray: {ex.Message}");
            }
        }

        private void CreateContextMenu()
        {
            _contextMenu = new ContextMenuStrip();

            // Header
            var headerItem = new ToolStripLabel("📱 TranscribeApp")
            {
                Font = new Font(_contextMenu.Font, FontStyle.Bold),
                ForeColor = Color.Navy
            };
            _contextMenu.Items.Add(headerItem);
            _contextMenu.Items.Add(new ToolStripSeparator());

            // Recording controls
            var startRecordingItem = new ToolStripMenuItem("▶️ Start Recording", null, OnStartRecording)
            {
                ShortcutKeyDisplayString = "F9"
            };
            var stopRecordingItem = new ToolStripMenuItem("⏸️ Stop Recording", null, OnStopRecording)
            {
                ShortcutKeyDisplayString = "F9",
                Visible = false // Initially hidden
            };

            _contextMenu.Items.Add(startRecordingItem);
            _contextMenu.Items.Add(stopRecordingItem);
            _contextMenu.Items.Add(new ToolStripSeparator());

            // Microphone selection submenu
            var microphoneMenu = new ToolStripMenuItem("🎤 Select Microphone");
            _contextMenu.Items.Add(microphoneMenu);

            // Transcription mode submenu
            var modeMenu = new ToolStripMenuItem("📝 Transcription Mode");
            var backgroundModeItem = new ToolStripMenuItem("● Background Only", null, OnToggleTranscriptionMode)
            {
                ShortcutKeyDisplayString = "F11",
                Checked = true
            };
            var liveTypingModeItem = new ToolStripMenuItem("○ Live Typing + Background", null, OnToggleTranscriptionMode)
            {
                ShortcutKeyDisplayString = "F11",
                Checked = false
            };

            modeMenu.DropDownItems.Add(backgroundModeItem);
            modeMenu.DropDownItems.Add(liveTypingModeItem);
            _contextMenu.Items.Add(modeMenu);
            _contextMenu.Items.Add(new ToolStripSeparator());

            // File management
            var outputFolderItem = new ToolStripMenuItem("📁 Set Output Folder...", null, OnSetOutputFolder);
            var recentSessionsMenu = new ToolStripMenuItem("📄 Open Recent Sessions");
            _contextMenu.Items.Add(outputFolderItem);
            _contextMenu.Items.Add(recentSessionsMenu);
            _contextMenu.Items.Add(new ToolStripSeparator());

            // Settings and exit
            var settingsItem = new ToolStripMenuItem("⚙️ Settings...", null, OnSettings);
            var aboutItem = new ToolStripMenuItem("❓ About", null, OnAbout);
            var exitItem = new ToolStripMenuItem("❌ Exit", null, OnExit);

            _contextMenu.Items.Add(settingsItem);
            _contextMenu.Items.Add(aboutItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(exitItem);

            _trayIcon!.ContextMenuStrip = _contextMenu;
        }

        public void UpdateStatus(bool isRecording, TranscriptionMode currentMode, string currentMicrophone)
        {
            _isRecording = isRecording;
            _currentMode = currentMode;
            _currentMicrophone = currentMicrophone;

            // Update tray icon
            var status = isRecording ? TrayIconStatus.Recording : TrayIconStatus.Idle;
            _trayIcon!.Icon = CreateStatusIcon(status);

            // Update tray text
            var modeText = GetModeDisplayName(currentMode);
            var statusText = isRecording ? "Recording" : "Idle";
            _trayIcon.Text = $"TranscribeApp - {statusText} ({modeText})";

            // Update context menu
            UpdateContextMenu();
        }

        private string GetModeDisplayName(TranscriptionMode mode)
        {
            return mode switch
            {
                TranscriptionMode.BackgroundOnly => "Background Only",
                TranscriptionMode.LiveTypingOnly => "Live Typing Only",
                TranscriptionMode.Both => "Live + Background",
                _ => "Unknown"
            };
        }

        public void UpdateAvailableMicrophones(List<MicrophoneInfo> microphones, int currentIndex)
        {
            _availableMicrophones = microphones ?? new List<MicrophoneInfo>();
            _currentMicrophoneIndex = currentIndex;

            // Update microphone submenu
            UpdateMicrophoneSubmenu();
        }

        private void UpdateMicrophoneSubmenu()
        {
            if (_contextMenu == null) return;

            // Find the microphone menu
            var microphoneMenu = _contextMenu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Text.Contains("Select Microphone"));
            if (microphoneMenu == null) return;

            // Clear existing items
            microphoneMenu.DropDownItems.Clear();

            // Add microphone items
            for (int i = 0; i < _availableMicrophones.Count; i++)
            {
                var mic = _availableMicrophones[i];
                var isCurrent = i == _currentMicrophoneIndex;

                var micItem = new ToolStripMenuItem(
                    isCurrent ? $"● {mic.DeviceName}" : $"○ {mic.DeviceName}",
                    null,
                    (sender, e) => OnMicrophoneSelected(mic.DeviceNumber))
                {
                    Checked = isCurrent,
                    Tag = mic.DeviceNumber
                };

                microphoneMenu.DropDownItems.Add(micItem);
            }

            // Add separator and refresh option
            if (_availableMicrophones.Count > 0)
            {
                microphoneMenu.DropDownItems.Add(new ToolStripSeparator());
            }

            var refreshItem = new ToolStripMenuItem("🔄 Refresh Microphones", null, OnRefreshMicrophones);
            microphoneMenu.DropDownItems.Add(refreshItem);

            // Update main menu text to show current microphone
            if (_availableMicrophones.Count > 0 && _currentMicrophoneIndex >= 0 && _currentMicrophoneIndex < _availableMicrophones.Count)
            {
                var currentMic = _availableMicrophones[_currentMicrophoneIndex];
                microphoneMenu.Text = $"🎤 {currentMic.DeviceName}";
                microphoneMenu.ShortcutKeyDisplayString = "F10";
            }
            else
            {
                microphoneMenu.Text = "🎤 Select Microphone";
                microphoneMenu.ShortcutKeyDisplayString = "";
            }
        }

        private void UpdateContextMenu()
        {
            if (_contextMenu == null) return;

            // Update recording buttons visibility
            var startItem = _contextMenu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Text.Contains("Start Recording"));
            var stopItem = _contextMenu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Text.Contains("Stop Recording"));

            if (startItem != null) startItem.Visible = !_isRecording;
            if (stopItem != null) stopItem.Visible = _isRecording;

            // Update mode menu to show current mode
            var modeMenu = _contextMenu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Text.Contains("Transcription Mode"));
            if (modeMenu != null)
            {
                // Clear existing items and rebuild with all three modes
                modeMenu.DropDownItems.Clear();

                // Add all three mode options
                var backgroundOnlyItem = new ToolStripMenuItem(
                    _currentMode == TranscriptionMode.BackgroundOnly ? "● Background Only" : "○ Background Only",
                    null, OnToggleTranscriptionMode)
                {
                    Checked = _currentMode == TranscriptionMode.BackgroundOnly,
                    Tag = TranscriptionMode.BackgroundOnly
                };

                var liveTypingOnlyItem = new ToolStripMenuItem(
                    _currentMode == TranscriptionMode.LiveTypingOnly ? "● Live Typing Only" : "○ Live Typing Only",
                    null, OnToggleTranscriptionMode)
                {
                    Checked = _currentMode == TranscriptionMode.LiveTypingOnly,
                    Tag = TranscriptionMode.LiveTypingOnly
                };

                var bothItem = new ToolStripMenuItem(
                    _currentMode == TranscriptionMode.Both ? "● Live Typing + Background" : "○ Live Typing + Background",
                    null, OnToggleTranscriptionMode)
                {
                    Checked = _currentMode == TranscriptionMode.Both,
                    Tag = TranscriptionMode.Both
                };

                modeMenu.DropDownItems.Add(backgroundOnlyItem);
                modeMenu.DropDownItems.Add(liveTypingOnlyItem);
                modeMenu.DropDownItems.Add(bothItem);

                // Update main menu text to show current mode
                modeMenu.Text = $"📝 {GetModeDisplayName(_currentMode)}";
                modeMenu.ShortcutKeyDisplayString = "F11";
            }
        }

        private Icon CreateStatusIcon(TrayIconStatus status)
        {
            // Create a simple colored icon based on status
            var bitmap = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bitmap))
            {
                var color = status switch
                {
                    TrayIconStatus.Recording => Color.Red,
                    TrayIconStatus.Idle => Color.Green,
                    TrayIconStatus.Error => Color.Orange,
                    _ => Color.Gray
                };

                g.Clear(Color.Transparent);
                g.FillEllipse(new SolidBrush(color), 2, 2, 12, 12);
                g.DrawEllipse(new Pen(Color.Black, 1), 2, 2, 12, 12);
            }

            return Icon.FromHandle(bitmap.GetHicon());
        }

        public void ShowBalloonTip(string title, string text, ToolTipIcon icon = ToolTipIcon.Info)
        {
            _trayIcon?.ShowBalloonTip(3000, title, text, icon);
        }

        #region Event Handlers

        private void OnTrayIconDoubleClick(object? sender, EventArgs e)
        {
            // Double-click toggles recording
            if (_isRecording)
                StopRecordingRequested?.Invoke(this, EventArgs.Empty);
            else
                StartRecordingRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayIconClick(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                // Right-click shows context menu (handled automatically)
            }
        }

        private void OnStartRecording(object? sender, EventArgs e)
        {
            StartRecordingRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnStopRecording(object? sender, EventArgs e)
        {
            StopRecordingRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnToggleTranscriptionMode(object? sender, EventArgs e)
        {
            TranscriptionModeToggleRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnSetOutputFolder(object? sender, EventArgs e)
        {
            using var folderDialog = new FolderBrowserDialog
            {
                Description = "Selecteer output folder voor transcripties",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };

            if (folderDialog.ShowDialog() == DialogResult.OK)
            {
                Console.WriteLine($"📁 Nieuwe output folder geselecteerd: {folderDialog.SelectedPath}");

                // Trigger event to update SessionManager
                OutputFolderChanged?.Invoke(this, folderDialog.SelectedPath);

                ShowBalloonTip("Output Folder Updated",
                    $"Transcripties worden nu opgeslagen in: {folderDialog.SelectedPath}",
                    ToolTipIcon.Info);
            }
        }

        private void OnSettings(object? sender, EventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnAbout(object? sender, EventArgs e)
        {
            MessageBox.Show(
                "TranscribeApp v2.0\n\n" +
                "Enhanced transcription with:\n" +
                "• System tray integration\n" +
                "• Dual transcription modes\n" +
                "• AI-generated filenames\n" +
                "• Multiple microphone support\n\n" +
                "Hotkeys:\n" +
                "• F9: Toggle Recording\n" +
                "• F10: Switch Microphone\n" +
                "• F11: Switch Mode",
                "About TranscribeApp",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void OnMicrophoneSelected(int deviceNumber)
        {
            Console.WriteLine($"🎤 Microfoon geselecteerd via menu: Device {deviceNumber}");
            MicrophoneSelectedRequested?.Invoke(this, deviceNumber);
        }

        private void OnRefreshMicrophones(object? sender, EventArgs e)
        {
            Console.WriteLine("🔄 Microphones refresh requested from system tray");
            ShowBalloonTip("Refreshing Microphones",
                "Scanning for available audio input devices...",
                ToolTipIcon.Info);
            // This will trigger a refresh in the orchestrator
            MicrophoneSwitchRequested?.Invoke(this, EventArgs.Empty);
        }

        private void OnExit(object? sender, EventArgs e)
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;

            _trayIcon?.Dispose();
            _contextMenu?.Dispose();
            _disposed = true;
        }
    }

    public enum TrayIconStatus
    {
        Idle,
        Recording,
        Error
    }
}
