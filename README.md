# AI-Powered Screen Recorder 🎥

> **Note:** This entire application was built 100% using AI-generated code! 🤖

A lightweight, efficient, and modern Windows screen recording application built with C# (WPF), .NET 8, and FFmpeg, for testing and exploring AI tools.

---

## 📸 Screenshot

![App Screenshot](assets/screenshot.png)

---

## 🚀 Main Functionality

- **Record Screen or Region**: Capture your entire full screen or draw a custom region to record.
- **Audio Capture**: Record system audio (what you hear), your microphone, or both simultaneously.
- **High Performance**: Uses FFmpeg under the hood to ensure smooth frame rates and low CPU usage.
- **Global Hotkeys**: You can control it without having the app open on top:
  - `F9`: Start/Stop Recording
  - `F10`: Pause/Resume Recording
- **Customizable Quality**: easily choose between 720p, 1080p, and 4K video qualities.

---

## 🛠️ How to Run

To run this project on your Windows machine, follow these steps:

1. **Clone the repository:**
   ```bash
   git clone https://github.com/alsaeeddev/windows-screen-recorder-ai.git
   cd screen-recorder
   ```

2. **Add FFmpeg:** 
   - Since this app uses FFmpeg for encoding, you need the executable file. 
   - Download the latest FFmpeg release from [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). 
   - Place the ffmpeg.exe file inside a new folder named ffmpeg right next to the app (ScreenRecorder/ffmpeg/ffmpeg.exe).

3. **Build & Run:**
   - Ensure you have the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) installed.
   - Open the project in Visual Studio 2022 and hit **Start**, OR 
   - Run it from your terminal using the .NET CLI:
     ```bash
     dotnet build
     dotnet run
     ```
