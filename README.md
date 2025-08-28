# 🎤 TranscribeApp v2.0 - AI-Powered Speech-to-Text

Een geavanceerde transcriptie applicatie met **AI-intelligente bestandsnamen**, **system tray integratie**, en **schone speech-to-text** zonder "gitter" effecten.

## ✨ Features

### 🎯 Core Functionaliteit

- **Real-time speech-to-text** via Google Cloud Speech-to-Text V2
- **3 transcriptie modes**: Background Only, Live Typing, of Both
- **System tray app** met visuele status (groen=idle, rood=recording)
- **Hotkey controle**: F9 (record), F10 (mic switch), F11 (mode switch)
- **Nederlandse spraakherkenning** geoptimaliseerd

### 🤖 AI-Intelligente Features

- **AI-powered filenames**: Automatisch betekenisvolle namen zoals `Vergadering_Project_Alpha_20240828_1405.txt`
- **Smart audio filtering**: Geen "gitter" meer door verbeterde interim filtering
- **Geoptimaliseerde chunks**: 250ms audio chunks voor schonere transcriptie

### 🎛️ System Tray Interface

- **Complete context menu** met alle functies
- **Microfoon selectie** via dropdown menu
- **Mode switching** tussen Background/Live/Both
- **Output folder** configuratie via GUI
- **Visual feedback** met colored tray icons

### 🎙️ Audio Management

- **Multi-microphone support** met runtime switching
- **Unicode character support** (é, ë, ü, etc.)
- **Optimized audio processing** voor betere kwaliteit

## 🚀 Quick Start

### 1. Repository Clonen

```bash
git clone https://github.com/yourusername/TranscribeApp.git
cd TranscribeApp
```

### 2. API Keys Configureren

**Google Cloud Speech-to-Text Setup:**

1. Ga naar [Google Cloud Console](https://console.cloud.google.com)
2. Maak nieuw project of selecteer bestaand project
3. Activeer "Cloud Speech-to-Text API"
4. Maak Service Account + download JSON key
5. Hernoem JSON bestand naar je project naam (bijv. `my-project-key.json`)

**Gemini AI Setup (voor intelligente filenames):**

1. Ga naar [Google AI Studio](https://aistudio.google.com/apikey)
2. Maak API key voor Gemini
3. Kopieer de API key

### 3. Configuration Files Maken

```bash
# Kopieer templates naar echte config files
cp appsettings.template.json appsettings.json
cp ai-config.template.txt ai-config.txt
```

**Bewerk `appsettings.json`:**

```json
{
  "GoogleCloud": {
    "ProjectId": "jouw-google-cloud-project-id",
    "CredentialsPath": "jouw-service-account-key.json",
    "Location": "global"
  }
}
```

**Bewerk `ai-config.txt`:**

```
jouw-gemini-api-key-hier
```

### 4. Build & Run

```bash
dotnet build
dotnet run
```

## 🎛️ Gebruik

### System Tray Control

- **Right-click tray icon** voor alle opties
- **Double-click** voor quick record toggle
- **Icons**: 🟢 Idle, 🔴 Recording, 🟠 Error

### Hotkeys (globaal)

- **F9**: Toggle recording on/off
- **F10**: Switch naar volgende microfoon
- **F11**: Switch tussen transcriptie modes

### Transcriptie Modes

1. **Background Only**: Alleen opslaan naar bestand (geen live typing)
2. **Live Typing Only**: Alleen live typen waar cursor staat
3. **Both**: Live typing + bestand opslaan

## 📁 Project Structuur

```
TranscribeApp/
├── Services/
│   ├── GoogleSpeechService.cs      # Speech-to-Text v2 integratie
│   ├── AIFilenameGenerator.cs      # Gemini AI voor intelligente namen
│   ├── SystemTrayService.cs        # System tray UI management
│   ├── SessionManager.cs           # File session management
│   ├── TranscriptionOrchestrator.cs # Main orchestration logic
│   └── ...
├── Interfaces/                     # Service contracts
├── Configuration.cs               # Configuration classes
├── Program.cs                    # Main entry point
├── appsettings.template.json     # Template voor configuratie
├── ai-config.template.txt        # Template voor AI API key
└── .gitignore                   # Beveiligt je API keys!
```

## 🔒 Beveiliging

### API Keys Bescherming

- **Alle gevoelige files** staan in `.gitignore`
- **Template files** voor veilige setup zonder keys te exposen
- **Separate AI config** file voor Gemini API key

### Wat wordt NIET gecommit:

- `appsettings.json` (echte configuratie)
- `ai-config.txt` (AI API key)
- `*.json` (Google Cloud credentials)
- `bin/`, `obj/` (build artifacts)

## 🛠️ Development

### Build Commands

```bash
# Development build
dotnet build

# Release build
dotnet build -c Release

# Publish single executable
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

### Architecture

**SOLID Principles** met **Dependency Injection**:

```
AudioCapture → GoogleSpeechService → LiveTranscriptionManager
     ↓                ↓                        ↓
TranscriptionOrchestrator ← SystemTrayService → SessionManager
                                                     ↓
                                            AIFilenameGenerator
```

## 📋 Requirements

- **OS**: Windows 10/11
- **Runtime**: .NET 8.0
- **Hardware**: Microfoon + internetverbinding
- **APIs**: Google Cloud Speech-to-Text + Gemini AI (optional)

## 💰 Kosten

- **Speech-to-Text V2**: ~€0.006 per minuut
- **Gemini AI**: Zeer goedkoop voor filename generation
- **$300 Google Cloud credits** voor nieuwe accounts = ~50.000 minuten gratis!

## 🐛 Troubleshooting

### Audio Issues

- Check microfoon permissies in Windows Privacy Settings
- Test verschillende audio input devices via system tray
- Controleer Windows Audio service

### API Issues

- Verify Google Cloud project ID in `appsettings.json`
- Check service account JSON file path
- Test AI API key in `ai-config.txt`
- Controleer internet verbinding

### Performance

- **RAM**: ~15-20MB normaal gebruik
- **CPU**: <5% tijdens transcriptie
- **Disk**: AI-generated filenames in Documents/TranscribeApp_Sessions/

## 🤝 Contributing

1. Fork de repository
2. Maak feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit changes (`git commit -m 'Add AmazingFeature'`)
4. Push naar branch (`git push origin feature/AmazingFeature`)
5. Open Pull Request

## 📄 License

Dit project is beschikbaar onder de MIT License. Zie `LICENSE` file voor details.

## 🙏 Credits

- **Google Cloud Speech-to-Text V2** voor accurate Nederlandse spraakherkenning
- **Google Gemini AI** voor intelligente filename generation
- **NAudio** voor Windows audio capture
- **GlobalHotKey** voor system-wide hotkeys

---

**Made with ❤️ voor Nederlandse transcriptie workflows**
