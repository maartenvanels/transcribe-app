using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TranscribeApp.Services
{
    public class HotkeyService : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int VK_F9 = 0x78;
        private const int VK_F10 = 0x79;
        private const int VK_F11 = 0x7A;
        private bool _disposed;
        private bool _isRegistered;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public event EventHandler? ToggleRequested;
        public event EventHandler? MicrophoneSwitchRequested;
        public event EventHandler? TranscriptionModeSwitchRequested;

        public HotkeyService(AppConfig config)
        {
            try
            {
                // Register F9 hotkey globally
                bool f9Registered = RegisterHotKey(IntPtr.Zero, 1, 0, VK_F9);

                // Register F10 hotkey globally  
                bool f10Registered = RegisterHotKey(IntPtr.Zero, 2, 0, VK_F10);

                // Register F11 hotkey globally
                bool f11Registered = RegisterHotKey(IntPtr.Zero, 3, 0, VK_F11);

                if (f9Registered)
                {
                    Console.WriteLine($"🎹 Hotkey geregistreerd: F9 (Toggle Recording)");
                }
                else
                {
                    Console.WriteLine($"⚠️ Kon F9 hotkey niet registreren - mogelijk al in gebruik");
                }

                if (f10Registered)
                {
                    Console.WriteLine($"🎹 Hotkey geregistreerd: F10 (Switch Microphone)");
                }
                else
                {
                    Console.WriteLine($"⚠️ Kon F10 hotkey niet registreren - mogelijk al in gebruik");
                }

                if (f11Registered)
                {
                    Console.WriteLine($"🎹 Hotkey geregistreerd: F11 (Switch Transcription Mode)");
                }
                else
                {
                    Console.WriteLine($"⚠️ Kon F11 hotkey niet registreren - mogelijk al in gebruik");
                }

                _isRegistered = f9Registered || f10Registered || f11Registered;

                if (_isRegistered)
                {
                    // Start a background thread to listen for hotkey messages
                    Task.Run(MessageLoop);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij registreren hotkey: {ex.Message}");
            }
        }

        private async Task MessageLoop()
        {
            // Simple polling approach - check F9, F10, and F11 key states with debouncing
            bool wasF9Pressed = false;
            bool wasF10Pressed = false;
            bool wasF11Pressed = false;
            DateTime lastF9Trigger = DateTime.MinValue;
            DateTime lastF10Trigger = DateTime.MinValue;
            DateTime lastF11Trigger = DateTime.MinValue;

            while (!_disposed)
            {
                try
                {
                    // Check F9 (Toggle Recording)
                    bool isF9Pressed = (GetAsyncKeyState(VK_F9) & 0x8000) != 0;
                    if (isF9Pressed && !wasF9Pressed && DateTime.Now.Subtract(lastF9Trigger).TotalMilliseconds > 500)
                    {
                        ToggleRequested?.Invoke(this, EventArgs.Empty);
                        lastF9Trigger = DateTime.Now;
                    }
                    wasF9Pressed = isF9Pressed;

                    // Check F10 (Switch Microphone)
                    bool isF10Pressed = (GetAsyncKeyState(VK_F10) & 0x8000) != 0;
                    if (isF10Pressed && !wasF10Pressed && DateTime.Now.Subtract(lastF10Trigger).TotalMilliseconds > 500)
                    {
                        MicrophoneSwitchRequested?.Invoke(this, EventArgs.Empty);
                        lastF10Trigger = DateTime.Now;
                    }
                    wasF10Pressed = isF10Pressed;

                    // Check F11 (Switch Transcription Mode)
                    bool isF11Pressed = (GetAsyncKeyState(VK_F11) & 0x8000) != 0;
                    if (isF11Pressed && !wasF11Pressed && DateTime.Now.Subtract(lastF11Trigger).TotalMilliseconds > 500)
                    {
                        TranscriptionModeSwitchRequested?.Invoke(this, EventArgs.Empty);
                        lastF11Trigger = DateTime.Now;
                    }
                    wasF11Pressed = isF11Pressed;

                    await Task.Delay(100); // Check every 100ms to reduce CPU usage
                }
                catch
                {
                    break;
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        public void Dispose()
        {
            if (_disposed) return;

            try
            {
                if (_isRegistered)
                {
                    UnregisterHotKey(IntPtr.Zero, 1); // F9
                    UnregisterHotKey(IntPtr.Zero, 2); // F10
                    UnregisterHotKey(IntPtr.Zero, 3); // F11
                }
            }
            catch { }

            _disposed = true;
        }
    }
}
