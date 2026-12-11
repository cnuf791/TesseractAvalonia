# TesseractAvalonia

A cross-platform desktop OCR (Optical Character Recognition) application built with **Avalonia UI** and **Tesseract**. Capture a region or the entire screen with a global hotkey and instantly extract text using Tesseract models.

![Platform](https://img.shields.io/badge/platform-Windows-blue)
![Framework](https://img.shields.io/badge/.NET-10.0-purple)
![UI](https://img.shields.io/badge/UI-Avalonia%2011.2.3-8A2BE2)
![License](https://img.shields.io/badge/license-MIT-green)

---

## Features

- **System tray support** — runs silently in the background and is accessible from the tray icon.
- **Global hotkey (default: `F9`)** — trigger an OCR capture from anywhere.
- **Region or full-screen capture** — select a specific area or capture the entire screen.
- **Built-in settings**
  - Download and manage Tesseract trained models.
  - Change the global hotkey.
- **Cross-platform architecture** — currently fully functional on **Windows**. The platform abstraction layer for other operating systems (Linux/macOS) is in place, but the `hotkey` and `screen-capture` implementations for those platforms are still stubs and need to be completed.

---

## Platform Support

| Platform | Status | Notes |
|----------|--------|-------|
| Windows  | ✅ Fully supported | Hotkey + screen capture implemented |
| Linux    | 🚧 Partial | Method stubs exist — `hotkey` and `screen-capture` need implementation |
| macOS    | 🚧 Partial | Method stubs exist — `hotkey` and `screen-capture` need implementation |

Contributions to complete the Linux and macOS backends are welcome.

---

## Requirements

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- Windows 10/11 (for full functionality)
- Tesseract trained model files (`*.traineddata`) — downloadable from within the app.

---

## Build & Run

```bash
git clone https://github.com/cnuf791/TesseractAvalonia.git
cd TesseractAvalonia
dotnet restore
dotnet build
dotnet run
Usage
Launch the app. It will minimize to the system tray.

Press the default hotkey F9 to start a capture.

Choose to capture the entire screen or select a region.

The captured image is processed with Tesseract and the recognized text is shown.

Open the Settings window from the tray menu to:

Change the global hotkey.

Download / switch Tesseract language models.

Project Structure (high level)
Assets/
 — icons and resources.

TrainedModels/ — Tesseract language models (git-ignored; populated at runtime).

Platform-specific code is separated behind service interfaces so new backends (Linux/macOS) can be added with minimal changes.

Roadmap / TODO
□ Implement Linux global hotkey support.
□ Implement Linux screen capture.
□ Implement macOS global hotkey support.
□ Implement macOS screen capture.
□ Add more Tesseract model presets.
Contributing
Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.

License
This project is licensed under the MIT License — see the LICENSE file for details.