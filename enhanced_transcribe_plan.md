# Enhanced TranscribeApp Implementation Plan

## System Tray + Dual Modes + AI Filenames

### **Overview**

Transform the current console-based TranscribeApp into a full-featured system tray application with dual transcription modes, visual feedback, settings UI, and AI-generated filenames.

### **Core Features to Implement**

#### **1. System Tray Integration**

- **Visual Status Indicator**: Red (recording) / Green (idle) / Gray (disabled) tray icon
- **Context Menu Interface**: Replace command-line settings with right-click menu
- **Always Visible**: Shows status across all applications
- **Notification Support**: Toast notifications for mode changes and errors

#### **2. Dual Transcription Modes**

- **Background Mode**:
  - Only save to file, no live keyboard typing
  - Continuous recording to session file
  - No cursor position dependency
- **Live Typing Mode**:
  - Current behavior: type where cursor is located
  - Optionally also save to file simultaneously
- **Easy Mode Switching**: Via tray menu or F11 hotkey

#### **3. File Management System**

- **Configurable Output Location**: User-selectable folder via tray menu
- **Session Files**: Auto-create timestamped .txt/.md files
- **AI-Generated Filenames**: Use Google AI to analyze content → generate meaningful filename based on main topic
- **Session Management**: List recent sessions, open folder, etc.

#### **4. Enhanced Settings UI (System Tray Context Menu)**

```
📱 TranscribeApp
├── ▶️ Start Recording          [Ctrl+F9]
├── ⏸️ Stop Recording           [Currently recording]
├── ─────────────────
├── 🎤 Select Microphone      ▶
│   ├── ● HP USB-C Dock Audio     [Current]
│   ├── ○ Intel Smart Array
│   └── ○ Sony WH-1000XM2
├── 📝 Transcription Mode     ▶
│   ├── ● Background Only          [F11 to toggle]
│   └── ○ Live Typing + Background
├── ─────────────────
├── 📁 Set Output Folder...
├── 📄 Open Recent Sessions   ▶
├── ⚙️ Settings...
├── ─────────────────
├── ❓ About
└── ❌ Exit
```

#### **5. Enhanced Hotkey System**

- **F9**: Toggle Recording (preserved)
- **F10**: Cycle Microphone (preserved)
- **F11**: Switch Transcription Mode (NEW)
- **Global hotkeys**: Work across all applications
- **Visual feedback**: Tray icon changes + optional toast notifications

#### **6. AI-Powered Filename Generation**

- **Content Analysis**: Use Google AI API to analyze completed transcription
- **Topic Extraction**: Generate concise filename based on main subject
- **Format**: `MainTopic_YYYYMMDD_HHMM.txt` (e.g., "Meeting_Project_Alpha_20240828_1405.txt")
- **Fallback**: If AI fails, use timestamp: `Transcription_20240828_1405.txt`

### **Technical Implementation Plan**

#### **New Components Required**

1. **System Tray Service**

   ```csharp
   public class SystemTrayService : IDisposable
   {
       private NotifyIcon _trayIcon;
       private ContextMenuStrip _contextMenu;
       // Icon states: recording, idle, error
       // Context menu building and event handling
   }
   ```

2. **Transcription Mode Manager**

   ```csharp
   public enum TranscriptionMode
   {
       BackgroundOnly,      // Only save to file
       LiveTypingOnly,      // Only live typing
       Both                 // Live typing + file
   }

   public class TranscriptionModeManager
   {
       // Handle mode switching logic
       // Coordinate file writing vs live typing
   }
   ```

3. **File Session Manager**

   ```csharp
   public class SessionManager
   {
       // Create/manage session files
       // Handle output directory selection
       // Recent sessions tracking
   }
   ```

4. **AI Filename Generator**

   ```csharp
   public class AIFilenameGenerator
   {
       // Use Google AI API for content analysis
       // Generate meaningful filenames from transcription content
       // Handle API failures gracefully
   }
   ```

5. **Settings UI Manager**
   ```csharp
   public class SettingsUIManager
   {
       // Build dynamic context menu
       // Handle user selections
       // Persist settings changes
   }
   ```

#### **Modified Components**

1. **TranscriptionOrchestrator** - Add mode handling and file output coordination
2. **HotkeyService** - Add F11 hotkey for mode switching
3. **Configuration** - Add TranscriptionMode, OutputPath, and UI preferences
4. **Program.cs** - Initialize as Windows Forms application with system tray

### **Implementation Steps**

#### **Phase 1: System Tray Foundation (Steps 1-3)**

1. **Add Windows Forms Dependencies**: Update project to support NotifyIcon
2. **Create SystemTrayService**: Basic tray icon with context menu skeleton
3. **Integrate Visual Status**: Red/green icon states based on recording status

#### **Phase 2: Dual Mode System (Steps 4-6)**

4. **Implement TranscriptionModeManager**: Handle background vs live typing logic
5. **Create SessionManager**: File creation, directory selection, session tracking
6. **Update TranscriptionOrchestrator**: Coordinate modes and file output

#### **Phase 3: Enhanced UI & Settings (Steps 7-9)**

7. **Build Dynamic Context Menu**: Microphone selection, mode switching, settings
8. **Add F11 Hotkey**: Mode switching hotkey integration
9. **Settings Persistence**: Save user preferences (output folder, default mode, etc.)

#### **Phase 4: AI Integration (Steps 10-11)**

10. **Implement AIFilenameGenerator**: Google AI integration for content analysis
11. **Session Completion Flow**: Auto-rename files with AI-generated names

#### **Phase 5: Polish & Testing (Steps 12)**

12. **Integration Testing**: Verify all hotkeys, modes, file operations, and AI naming work together

### **File Structure Changes**

**New Files:**

- `Services/SystemTrayService.cs` - System tray icon and context menu
- `Services/TranscriptionModeManager.cs` - Mode switching and coordination
- `Services/SessionManager.cs` - File session management
- `Services/AIFilenameGenerator.cs` - AI-powered filename generation
- `Services/SettingsUIManager.cs` - UI settings management
- `Models/TranscriptionSession.cs` - Session data model

**Modified Files:**

- `TranscribeApp.csproj` - Add Windows Forms and System.Drawing references
- `Program.cs` - Initialize as Windows Forms app with system tray
- `Services/TranscriptionOrchestrator.cs` - Add dual mode support
- `Services/HotkeyService.cs` - Add F11 hotkey
- `Configuration.cs` - Add new config classes for modes and paths
- `appsettings.json` - Add new configuration sections

### **Dependencies to Add**

```xml
<PackageReference Include="System.Windows.Forms" Version="8.0.0" />
<PackageReference Include="System.Drawing.Common" Version="8.0.0" />
<PackageReference Include="Google.Cloud.AIPlatform.V1" Version="3.1.0" />
```

### **User Experience Flow**

1. **Startup**: App starts minimized to system tray with green icon
2. **Quick Recording**: Right-click tray → "Start Recording" or press F9
3. **Mode Selection**: Choose Background or Live+Background via tray menu or F11
4. **Microphone Switch**: F10 or tray menu selection (preserved functionality)
5. **Visual Feedback**: Tray icon turns red during recording
6. **Session End**: Stop recording → AI generates filename → File saved with meaningful name
7. **Session Access**: Right-click tray → "Recent Sessions" to access transcriptions

This implementation provides a professional, user-friendly transcription solution that works seamlessly in the background while maintaining the hotkey efficiency the user enjoys.
