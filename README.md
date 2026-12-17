# WinKit

**102 free, offline-first native Windows utilities in one lightweight app.**

WinKit is a native C# / .NET 9 WPF desktop suite built for Windows 10 & 11, featuring all 102 tools across 8 categories:

- **Video (15):** Download Video, Burn In Subtitles (with live font/outline preview), Change Speed, Extract Frames, Record Screen (per-monitor + hardware acceleration), Compress Video, Convert Video, Resize Video, Crop & Rotate Video, Media Info, Trim Video (interactive timeline), Merge Videos, Mute Video, Replace Audio, Video to GIF
- **Audio (5):** Clean Up Audio, Record Audio, Trim Audio (waveform timeline), Extract Audio, Convert Audio
- **Images (13):** Screenshot (Region / Full / Scrolling), Blur Faces (WinRT AI), Beautify Screenshot, Remove Background (ONNX AI Cutout + Smart Auto Matting + Pick Color), Convert Images (HEIC/WebP/RAW/PNG/JPG/ICO), Compress Images, Resize Images, Rotate Images, Remove Metadata, Color Picker, Redact Image, Annotate Screenshot, Watermark
- **Docs & PDF (23):** Scan Document, Redact PDF (zoomable), Fill & Flatten Forms, Make PDF Searchable (WinRT OCR), PDF to Word, Sign PDF (zoomable), Merge PDFs, Split PDF, Organize PDF (zoomable thumbnails), Delete Pages, Extract Pages, Images to PDF, Crop PDF (live zoomable margin preview), Compress PDF, Add Password, Remove Password, PDF to Images, Convert Documents, Word/PowerPoint/Excel/Web Page/Markdown to PDF
- **Text & Speech (9):** Transcribe (local Whisper.net AI + .SRT), Summarize, Extract Text (OCR), Capture Text, Translate, Text to Speech, Ask a Document, Word Counter, Case Converter
- **Files (5):** QR Code, Batch Rename, Find Duplicates, Zip & Unzip, Organize Downloads
- **Windows Utilities (18):** Network Speed Test (side-by-side Download & Upload gauges), Clipboard History, Storage Explorer, Wi-Fi Password & QR, Disk Speed Test, Battery Health, Keep Awake, Uninstall App, Presentation Mode, Clean Keyboard, Dead Pixel Test, Eject All Disks, Login & Background Items, Fix Blocked Files, Reset Permissions, Hidden Settings, Display Control, Mouse Fixes
- **Developer (14):** JSON Formatter, Base64, Hash Generator, UUID Generator, JWT Decoder, Timestamp Converter, Diff Checker, Regex Tester, Clean Links, Coordinate Picker, Unicode Inspector, Lorem Ipsum, Password Generator, CSV ↔ JSON

## Build & Run

Requires **.NET 9 SDK** on Windows 10/11 (x64) and `ffmpeg` in `PATH` for video/audio tools.

```powershell
dotnet test WinToolbox.sln
dotnet build src\WinToolbox\WinToolbox.csproj -c Release
dotnet publish src\WinToolbox\WinToolbox.csproj -c Release -r win-x64 --self-contained false -o dist
```
