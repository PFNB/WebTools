# WebTools

**This is a free, open-source Windows alternative to Toolbox for Mac, because why would you want to pay for vibecoded software when you can whip an AI into making it yourself for free** - all 102 utilities in one lightweight, native Windows 10 & 11 app, running 100% locally on your PC.

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square&logo=windows)
![.NET 9](https://img.shields.io/badge/.NET-9.0%20WPF-512BD4?style=flat-square&logo=dotnet)
![Tools](https://img.shields.io/badge/Tools-102%20Included-10B981?style=flat-square)
![Price](https://img.shields.io/badge/Price-100%25%20Free-22C55E?style=flat-square)

![WebTools Dashboard](docs/screenshots/dashboard.png)

---

## Download

Grab the latest Windows 10/11 (x64) build from [**Releases**](https://github.com/PFNB/WebTools/releases/latest) — both builds are **self-contained** (no `.NET` installation required):

- **Easy Windows Installer (`WebTools-2.2.1-Setup-win-x64.exe`)** — Recommended. One-click per-user install (no admin prompt), Start Menu & Desktop shortcuts, and built-in Windows uninstaller.
- **Portable Version (`WebTools-2.2.1-Portable-win-x64.zip`)** — Unzip anywhere and run `WebTools.exe` with no installation needed.

---

## Highlights

- **Built to feel native to Windows** — Automatic Light/Dark mode synced with Windows, native Fluent styling, instant search (`Ctrl+K`), favorites, and usage stats.
- **100% Free & Offline-First** — No subscriptions, no paywalls, no uploading your private files to random websites.
- **Local AI Built In** — Offline `Whisper.net` audio/video transcription (`.txt` & `.srt`), offline ONNX `u2netp` AI background removal, Windows WinRT OCR & Face Detection, and optional local Ollama integration.
- **Hardware-Accelerated Media** — Per-monitor screen recording with NVENC/AMF/QSV detection, interactive video/audio trim timelines with waveforms, and live styled subtitle burn-in previews.
- **Full Zoomable PDF Suite** — Redact, sign, crop (with live margin guides), organize, OCR, merge, split, compress, and convert documents.

---

## All 102 Tools

### Video (15)
| Tool | Description |
| --- | --- |
| **Download Video** | Download videos/audio via `YoutubeExplode` or 1-click `yt-dlp` integration |
| **Burn In Subtitles** | Hardcode `.srt`/`.ass`/`.vtt` with custom font, size, colors, outline thickness & live preview |
| **Change Speed** | Speed up or slow down video & audio (`0.25x` – `4x`) |
| **Extract Frames** | Export frames every N seconds, at fixed FPS, or every frame |
| **Record Screen** | Capture any monitor or custom region with hardware H.264 acceleration & optional mic |
| **Compress Video** | Shrink file size with H.264/H.265 CRF presets |
| **Convert Video** | Convert between MP4, MKV, MOV, WebM, AVI, and more |
| **Resize Video** | Scale to 4K, 1080p, 720p, 480p, or custom dimensions |
| **Crop & Rotate Video** | Crop frame dimensions and rotate/flip video |
| **Media Info** | Inspect codecs, bitrates, resolution, frame rate, and streams |
| **Trim Video** | Interactive start/end timeline slider with lossless or re-encoded trim |
| **Merge Videos** | Concatenate multiple video clips into one file |
| **Mute Video** | Strip audio tracks losslessly |
| **Replace Audio** | Swap or add a new audio track to any video |
| **Video to GIF** | High-quality 2-pass palette-optimized GIF export |

### Audio (5)
| Tool | Description |
| --- | --- |
| **Clean Up Audio** | Reduce background noise and normalize voice levels |
| **Record Audio** | Record microphone input directly to WAV or MP3 |
| **Trim Audio** | Visual waveform timeline for precise audio trimming |
| **Extract Audio** | Pull MP3, WAV, FLAC, AAC, or OGG audio from any video |
| **Convert Audio** | Batch convert between MP3, WAV, FLAC, M4A, OGG, and Opus |

### Images (13)
| Tool | Description |
| --- | --- |
| **Screenshot** | Full screen, region select, delayed timer, or auto-scrolling stitched capture |
| **Blur Faces** | Offline Windows AI face detection with Gaussian blur, pixelate, or solid black |
| **Beautify Screenshot** | Add gradient backgrounds, rounded corners, drop shadows, and window frames |
| **Remove Background** | Offline ONNX AI Subject Cutout (`u2netp`), Smart Auto Matting, or Pick Color |
| **Convert Images** | Batch convert HEIC, WebP, AVIF, RAW, PNG, JPG, BMP, TIFF, GIF, and ICO |
| **Compress Images** | Shrink PNG (palette quantization), JPG, and WebP file sizes |
| **Resize Images** | Batch resize by pixels, percentage, or presets |
| **Rotate Images** | Batch rotate and flip horizontal/vertical |
| **Remove Metadata** | Inspect and strip EXIF, GPS, IPTC, and XMP tags |
| **Color Picker** | Live screen eyedropper + HEX/RGB/HSL/CMYK & WCAG contrast checker |
| **Redact Image** | Draw blur, pixelate, or black redaction boxes directly on images |
| **Annotate Screenshot** | Draw arrows, rectangles, highlights, and text callouts |
| **Watermark** | Batch text or logo watermarks with live proxy preview, opacity & rotation |

### Docs & PDF (23)
| Tool | Description |
| --- | --- |
| **Scan Document** | WIA scanner capture & photo-to-scan B&W/color enhancement to PDF |
| **Redact PDF** | Zoomable viewer to permanently burn black redactions into PDF pages |
| **Fill & Flatten Forms** | Edit AcroForm fields and optionally flatten them |
| **Make PDF Searchable** | Offline Windows OCR to embed a searchable text layer |
| **PDF to Word** | Extract PDF text & structure into `.docx` |
| **Sign PDF** | Draw or type a signature and place it accurately on a zoomable PDF preview |
| **Merge PDFs** | Combine multiple PDFs in custom order |
| **Split PDF** | Split by page ranges or into individual pages |
| **Organize PDF** | Visual zoomable thumbnail grid to reorder, rotate, and delete pages |
| **Delete Pages** | Remove specific pages or ranges from a PDF |
| **Extract Pages** | Save selected pages into a new PDF |
| **Images to PDF** | Combine images into an A4, Letter, or Fit-to-Image PDF |
| **Crop PDF** | Zoomable page preview with live red crop-margin guides |
| **Compress PDF** | Reduce PDF file size via image re-encoding & stream compression |
| **Add Password** | Encrypt PDFs with owner/user passwords |
| **Remove Password** | Unlock password-protected PDFs you own |
| **PDF to Images** | Render PDF pages to high-DPI PNG or JPG |
| **Convert Documents** | Convert between DOCX, TXT, HTML, and Markdown |
| **Word to PDF** | Convert `.docx` documents to PDF |
| **PowerPoint to PDF** | Convert `.pptx` presentations to PDF |
| **Excel to PDF** | Convert `.xlsx` spreadsheets to PDF |
| **Web Page to PDF** | Render live URLs to PDF via headless Microsoft Edge |
| **Markdown to PDF** | Render styled Markdown to PDF |

### Text & Speech (9)
| Tool | Description |
| --- | --- |
| **Transcribe** | Offline `Whisper.net` AI speech-to-text (plain text or `.SRT`) + Windows Speech fallback |
| **Summarize** | Offline extractive summarization (or optional local Ollama LLM) |
| **Extract Text** | Offline Windows OCR from images |
| **Capture Text** | Snip any region of your screen and copy recognized text |
| **Translate** | Translate text & documents across 29 languages |
| **Text to Speech** | Speak text aloud or export WAV/MP3 using Windows voices |
| **Ask a Document** | Offline BM25 Q&A with page citations (or optional local Ollama LLM) |
| **Word Counter** | Live word, character, sentence, paragraph & reading-time stats |
| **Case Converter** | UPPER, lower, Title, camelCase, snake_case, kebab-case, PascalCase |

### Files (5)
| Tool | Description |
| --- | --- |
| **QR Code** | Generate crisp PNG/SVG QR codes for URLs, text, or Wi-Fi |
| **Batch Rename** | Find/replace, prefix/suffix, regex, and sequential numbering with preview |
| **Find Duplicates** | Fast size + SHA-256 duplicate file scanner |
| **Zip & Unzip** | Create `.zip` archives and extract `.zip`, `.rar`, `.7z`, `.tar`, `.gz` |
| **Organize Downloads** | Sort your Downloads folder cleanly by file category |

### Windows Utilities (18)
| Tool | Description |
| --- | --- |
| **Network Speed Test** | Side-by-side Download & Upload gauges, Latency, Jitter, Public IP & history |
| **Clipboard History** | Searchable, pinnable clipboard manager |
| **Storage Explorer** | Interactive folder explorer + Space Hogs finder + drive capacity overview |
| **Wi-Fi Password & QR** | Reveal saved Windows Wi-Fi passwords and generate a shareable QR code |
| **Disk Speed Test** | Sequential read/write benchmark for any drive |
| **Battery Health** | Design vs. full-charge capacity, wear level, and charge status |
| **Keep Awake** | Prevent display/system sleep for a set duration or indefinitely |
| **Uninstall App** | Browse installed Windows apps and launch uninstallers |
| **Presentation Mode** | Toggle desktop icons and clean up for screen sharing |
| **Clean Keyboard** | Lock keyboard input temporarily while wiping down your keyboard |
| **Dead Pixel Test** | Fullscreen solid-color cycling monitor test |
| **Eject All Disks** | Safely eject removable USB drives |
| **Login & Background Items** | Inspect and manage Windows startup entries |
| **Fix Blocked Files** | Remove Windows "Mark of the Web" (`Zone.Identifier`) blocks |
| **Reset Permissions** | Open Windows Privacy & App Permission settings quickly |
| **Hidden Settings** | Toggle file extensions, hidden files, dark mode, classic context menu & more |
| **Display Control** | Adjust external monitor brightness via DDC/CI |
| **Mouse Fixes** | Toggle natural/reverse scroll direction, pointer speed & wheel lines |

### Developer (14)
| Tool | Description |
| --- | --- |
| **JSON Formatter** | Format, minify, validate, and sort JSON keys |
| **Base64** | Encode & decode text or files to/from Base64 |
| **Hash Generator** | MD5, SHA-1, SHA-256, and SHA-512 for text or files |
| **UUID Generator** | Bulk generate v4 UUIDs (uppercase, braces, no-hyphens) |
| **JWT Decoder** | Decode JWT headers, payloads, and expiration timestamps |
| **Timestamp Converter** | Convert Unix epoch (seconds/ms) ↔ local & UTC ISO-8601 |
| **Diff Checker** | Side-by-side / inline text diff viewer |
| **Regex Tester** | Live regex matching, capture groups, and replacement |
| **Clean Links** | Strip `utm_*`, `fbclid`, `gclid`, and tracking parameters from URLs |
| **Coordinate Picker** | Live screen X/Y cursor coordinates with hotkey point logging |
| **Unicode Inspector** | Inspect code points, UTF-8/UTF-16 bytes, and character names |
| **Lorem Ipsum** | Generate paragraphs, sentences, or words of placeholder text |
| **Password Generator** | Cryptographically secure passwords & passphrases with entropy meter |
| **CSV ↔ JSON** | Bidirectional CSV and JSON converter |

---

## Build & Run from Source

### Requirements
- **Windows 10 or 11 (x64)**
- **[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)**
- **[FFmpeg](https://ffmpeg.org/download.html)** in your `PATH` (for Video & Audio tools)

### Commands
```powershell
# Run all automated tests
dotnet test WinToolbox.sln

# Build & publish a ready-to-run Windows binary
dotnet publish src\WinToolbox\WinToolbox.csproj -c Release -r win-x64 --self-contained false -o dist

# Launch WebTools
.\dist\WebTools.exe
```
