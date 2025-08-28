using System.Runtime.InteropServices;
using TranscribeApp.Interfaces;

namespace TranscribeApp.Services
{
    public class WindowsKeyboardSimulator : IKeyboardSimulator
    {
        private bool _disposed;

        // Windows API imports for keyboard input
        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern short VkKeyScan(char ch);

        [DllImport("user32.dll")]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint Type;
            public INPUTUNION Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)]
            public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public nuint dwExtraInfo;
        }

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_UNICODE = 0x0004;
        private const byte VK_BACK = 0x08;
        private const byte VK_SHIFT = 0x10;

        public bool IsAvailable => OperatingSystem.IsWindows();

        public void TypeText(string text)
        {
            if (_disposed || string.IsNullOrEmpty(text) || !IsAvailable) return;

            foreach (char c in text)
            {
                TypeCharacter(c);
                Thread.Sleep(1); // Minimal delay voor stability
            }
        }

        public void BackspaceText(int characterCount)
        {
            if (_disposed || characterCount <= 0 || !IsAvailable) return;

            for (int i = 0; i < characterCount; i++)
            {
                // Send backspace key
                keybd_event(VK_BACK, 0, 0, 0);           // Key down
                keybd_event(VK_BACK, 0, KEYEVENTF_KEYUP, 0); // Key up
                Thread.Sleep(1); // Minimal delay
            }
        }

        private void TypeCharacter(char character)
        {
            try
            {
                short vkResult = VkKeyScan(character);

                if (vkResult == -1)
                {
                    // Character kan niet direct getypt worden, gebruik Unicode input
                    TypeUnicodeCharacter(character);
                    return;
                }

                byte virtualKey = (byte)(vkResult & 0xFF);
                byte shiftState = (byte)((vkResult >> 8) & 0xFF);

                // Check if shift is needed
                bool needShift = (shiftState & 1) != 0;

                if (needShift)
                {
                    keybd_event(VK_SHIFT, 0, 0, 0); // Shift down
                }

                // Type the character
                keybd_event(virtualKey, 0, 0, 0);                    // Key down
                keybd_event(virtualKey, 0, KEYEVENTF_KEYUP, 0);      // Key up

                if (needShift)
                {
                    keybd_event(VK_SHIFT, 0, KEYEVENTF_KEYUP, 0); // Shift up
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij typen karakter '{character}': {ex.Message}");
            }
        }

        private void TypeUnicodeCharacter(char character)
        {
            try
            {
                // Gebruik SendInput API voor unicode karakters
                INPUT[] inputs = new INPUT[2];

                // Key down
                inputs[0].Type = INPUT_KEYBOARD;
                inputs[0].Data.ki.wVk = 0;
                inputs[0].Data.ki.wScan = character;
                inputs[0].Data.ki.dwFlags = KEYEVENTF_UNICODE;
                inputs[0].Data.ki.time = 0;
                inputs[0].Data.ki.dwExtraInfo = 0;

                // Key up
                inputs[1].Type = INPUT_KEYBOARD;
                inputs[1].Data.ki.wVk = 0;
                inputs[1].Data.ki.wScan = character;
                inputs[1].Data.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                inputs[1].Data.ki.time = 0;
                inputs[1].Data.ki.dwExtraInfo = 0;

                uint result = SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));

                if (result != 2)
                {
                    Console.WriteLine($"⚠️ Unicode karakter '{character}' mogelijk niet correct getypt");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Fout bij typen unicode karakter '{character}': {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
        }
    }
}
