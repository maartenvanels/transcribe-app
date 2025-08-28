# Implementation Plan

[Overview]
Add runtime microphone switching functionality via hotkey (F10) to allow users to cycle through available audio input devices during transcription sessions.

The current application uses NAudio's WaveInEvent with the system's default microphone. This implementation will extend the audio capture system to enumerate available microphones, track the currently selected device, and provide seamless switching during runtime without interrupting the transcription workflow. Users will be able to press F10 to cycle through available microphones, with visual feedback showing the current device name.

[Types]
Add new types for microphone device management and selection.

```csharp
public class MicrophoneInfo
{
    public int DeviceNumber { get; set; }
    public string DeviceName { get; set; }
    public string Manufacturer { get; set; }
    public int Channels { get; set; }
    public override string ToString() => $"{DeviceNumber}: {DeviceName}";
}

public class MicrophoneChangedEventArgs : EventArgs
{
    public MicrophoneInfo PreviousDevice { get; set; }
    public MicrophoneInfo CurrentDevice { get; set; }
}
```

[Files]
Modify existing files and add new configuration for microphone management.

- **Modify Configuration.cs**: Add MicrophoneConfig class and integrate into AppConfig
- **Modify Interfaces/IAudioCapture.cs**: Add microphone enumeration and selection methods
- **Modify AudioCapture.cs**: Implement device enumeration, selection, and hot-swapping
- **Modify Services/HotkeyService.cs**: Add F10 hotkey registration for microphone switching
- **Modify Services/TranscriptionOrchestrator.cs**: Handle microphone switching events and coordination
- **Modify appsettings.json**: Add microphone configuration section
- **No new files required**: All functionality will be integrated into existing structure

[Functions]
Add and modify functions for microphone management and device switching.

**New functions in AudioCapture.cs:**

- `GetAvailableMicrophones() : List<MicrophoneInfo>` - Enumerate all available audio input devices using NAudio.Wave.WaveIn.DeviceCount
- `SetMicrophone(int deviceNumber) : void` - Switch to specified microphone device
- `GetCurrentMicrophone() : MicrophoneInfo` - Get currently selected microphone info
- `CycleToNextMicrophone() : MicrophoneInfo` - Switch to next available microphone in list

**New functions in HotkeyService.cs:**

- `RegisterMicrophoneSwitchHotkey(string hotkey)` - Register F10 hotkey for microphone switching
- Event: `MicrophoneSwitchRequested` - Triggered when F10 is pressed

**Modified functions in AudioCapture.cs:**

- `StartRecordingAsync()` - Use selected device number when creating WaveInEvent
- Constructor - Initialize with device enumeration and default selection

**New functions in TranscriptionOrchestrator.cs:**

- `OnMicrophoneSwitchRequested(object sender, EventArgs e)` - Handle F10 hotkey press
- `SwitchToNextMicrophone() : void` - Coordinate microphone switching process

[Classes]
Modify existing classes to support microphone management functionality.

**Modified AudioCapture class:**

- Add fields: `List<MicrophoneInfo> _availableMicrophones`, `int _currentDeviceIndex`, `MicrophoneInfo _currentMicrophone`
- Add event: `MicrophoneChanged` for notifying when device switches
- Implement device enumeration in constructor
- Modify WaveInEvent initialization to use specific device number

**Modified HotkeyService class:**

- Add event: `MicrophoneSwitchRequested`
- Add method to register F10 hotkey alongside existing F9 hotkey
- Extend hotkey handling to support multiple hotkeys

**Modified TranscriptionOrchestrator class:**

- Add microphone switching coordination logic
- Wire up microphone switch events
- Handle smooth transitions during recording (stop->switch->start)

**New MicrophoneConfig class in Configuration.cs:**

- Properties: `string SwitchHotkey` (default: "F10"), `int PreferredDevice` (default: -1 for system default)

[Dependencies]
No new external dependencies required.

All functionality will use existing NAudio.Wave library capabilities:

- `WaveIn.DeviceCount` - Get number of available devices
- `WaveInCapabilities.GetCapabilities(int deviceNumber)` - Get device information
- `WaveInEvent.DeviceNumber` property - Set specific input device

[Testing]
Test microphone switching functionality and device enumeration.

**Manual testing scenarios:**

- Test device enumeration on startup with multiple microphones connected
- Test F10 hotkey switching between devices during idle state
- Test F10 hotkey switching during active recording (should restart seamlessly)
- Test behavior when no additional microphones are available
- Test device name display and selection feedback

**Integration testing:**

- Verify existing F9 functionality remains unaffected
- Test configuration loading and hotkey registration
- Verify transcription continues smoothly after device switches

[Implementation Order]
Implement changes in logical dependency order to maintain working application.

1. **Add MicrophoneInfo and MicrophoneConfig types** - Create the data structures needed for device management
2. **Extend IAudioCapture interface** - Add microphone selection methods to interface
3. **Implement device enumeration in AudioCapture** - Add GetAvailableMicrophones() and device tracking
4. **Add device selection to AudioCapture** - Implement SetMicrophone() and modify StartRecording to use selected device
5. **Extend HotkeyService for F10** - Add microphone switch hotkey registration and event
6. **Update TranscriptionOrchestrator** - Wire up microphone switching coordination and event handling
7. **Update configuration files** - Add MicrophoneConfig to appsettings.json and Configuration.cs
8. **Add console feedback** - Display current microphone on startup and when switching
9. **Test integration** - Verify all functionality works together and existing features remain intact
