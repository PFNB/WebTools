using WinToolbox.Tools.Developer;
using WinToolbox.Tools.Files;
using WinToolbox.Tools.TextSpeech;
using WinToolbox.Tools.Windows;

namespace WinToolbox.Core;

public static partial class ToolRegistry
{
    static partial void RegisterTextSpeechTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("text-transcribe", "Transcribe", "Transcribe audio/video to text or .SRT subtitles offline.", ToolCategory.TextSpeech, "\uE720",
                new[] { "speech to text", "stt", "srt", "whisper", "transcribe" }, () => new TranscribeTool()),
            new("text-summarize", "Summarize", "Summarize text or documents offline (or via local Ollama).", ToolCategory.TextSpeech, "\uE8A1",
                new[] { "summary", "tldr", "bullets", "ai" }, () => new SummarizeTool()),
            new("text-extract-ocr", "Extract Text", "Extract text from any image or clipboard using Windows OCR.", ToolCategory.TextSpeech, "\uE8C1",
                new[] { "ocr", "image to text", "copy text" }, () => new ExtractTextOcrTool()),
            new("text-capture-screen", "Capture Text", "Snip any screen region and copy recognized text instantly.", ToolCategory.TextSpeech, "\uE722",
                new[] { "screen ocr", "snip text", "capture" }, () => new CaptureTextScreenTool()),
            new("text-translate", "Translate", "Translate text and documents across 29+ languages.", ToolCategory.TextSpeech, "\uE8C1",
                new[] { "translate", "language", "spanish", "french" }, () => new TranslateTool()),
            new("text-to-speech", "Text to Speech", "Speak text aloud with Windows voices or export MP3/WAV.", ToolCategory.TextSpeech, "\uE767",
                new[] { "tts", "voice", "read aloud", "narrate" }, () => new TextToSpeechTool()),
            new("text-ask-doc", "Ask a Document", "Ask questions on PDF/DOCX/TXT with grounded page citations.", ToolCategory.TextSpeech, "\uE8BD",
                new[] { "chat pdf", "qa", "document", "search" }, () => new AskDocumentTool()),
            new("text-word-counter", "Word Counter", "Live word, character, sentence, and reading time stats.", ToolCategory.TextSpeech, "\uE8A5",
                new[] { "words", "characters", "reading time" }, () => new WordCounterTool()),
            new("text-case-converter", "Case Converter", "Convert between UPPER, lower, Title, camel, snake, kebab.", ToolCategory.TextSpeech, "\uE8D2",
                new[] { "uppercase", "lowercase", "camelcase", "snake_case" }, () => new CaseConverterTool())
        });
    }

    static partial void RegisterFileTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("file-qr-code", "QR Code", "Generate PNG/SVG QR codes for URLs, Wi-Fi, Email, or Phone.", ToolCategory.Files, "\uED14",
                new[] { "qr", "barcode", "wifi", "svg" }, () => new QrCodeTool()),
            new("file-batch-rename", "Batch Rename", "Rename files with regex, numbering, prefix/suffix, and undo.", ToolCategory.Files, "\uE8AC",
                new[] { "rename", "bulk", "regex", "numbering" }, () => new BatchRenameTool()),
            new("file-find-duplicates", "Find Duplicates", "Find exact duplicate files via 3-stage SHA-256 hashing.", ToolCategory.Files, "\uE721",
                new[] { "duplicates", "dedupe", "hash", "cleanup" }, () => new FindDuplicatesTool()),
            new("file-zip-unzip", "Zip & Unzip", "Extract ZIP, RAR, 7Z, TAR, GZ and create ZIP/TAR.GZ archives.", ToolCategory.Files, "\uF012",
                new[] { "zip", "rar", "7z", "extract", "archive" }, () => new ZipUnzipTool()),
            new("file-organize-downloads", "Organize Downloads", "Sort folders by category, extension, or download source domain.", ToolCategory.Files, "\uE8B7",
                new[] { "downloads", "sort", "organize", "clean" }, () => new OrganizeDownloadsTool())
        });
    }

    static partial void RegisterWindowsTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("win-network-speed", "Network Speed Test", "Measure Download/Upload Mbps, Ping, Jitter, and Public IP.", ToolCategory.Windows, "\uE968",
                new[] { "internet", "speed", "ping", "bandwidth" }, () => new NetworkSpeedTestTool()),
            new("win-clipboard-history", "Clipboard History", "Live clipboard history with search, pin, and 1-click copy.", ToolCategory.Windows, "\uE77F",
                new[] { "clipboard", "paste", "history", "pin" }, () => new ClipboardHistoryTool()),
            new("win-storage-explorer", "Storage Explorer", "Find largest folders and files across any drive or folder.", ToolCategory.Windows, "\uEDA2",
                new[] { "disk", "space", "storage", "cleanup" }, () => new StorageExplorerTool()),
            new("win-wifi-password", "Wi-Fi Password & QR", "Reveal saved Windows Wi-Fi passwords and share via QR.", ToolCategory.Windows, "\uE701",
                new[] { "wifi", "password", "qr", "network" }, () => new WifiPasswordTool()),
            new("win-disk-speed", "Disk Speed Test", "Benchmark sequential and random 4K read/write speeds.", ToolCategory.Windows, "\uEDA2",
                new[] { "ssd", "nvme", "benchmark", "disk" }, () => new DiskSpeedTestTool()),
            new("win-battery-health", "Battery Health", "Check battery wear, cycle count, capacity, and powercfg report.", ToolCategory.Windows, "\uE83F",
                new[] { "battery", "health", "cycles", "laptop" }, () => new BatteryHealthTool()),
            new("win-keep-awake", "Keep Awake", "Prevent Windows from sleeping or turning off the display.", ToolCategory.Windows, "\uE706",
                new[] { "caffeine", "awake", "sleep", "screen" }, () => new KeepAwakeTool()),
            new("win-uninstall-app", "Uninstall App", "Search installed apps, launch uninstallers, and scan leftovers.", ToolCategory.Windows, "\uE74D",
                new[] { "uninstall", "apps", "programs", "leftovers" }, () => new UninstallAppTool()),
            new("win-presentation-mode", "Presentation Mode", "Hide desktop icons, auto-hide taskbar, and keep PC awake.", ToolCategory.Windows, "\uE7F4",
                new[] { "presentation", "screen share", "desktop icons" }, () => new PresentationModeTool()),
            new("win-clean-keyboard", "Clean Keyboard", "Lock keyboard input safely while wiping keys (mouse hold to unlock).", ToolCategory.Windows, "\uE765",
                new[] { "keyboard", "lock", "clean" }, () => new CleanKeyboardTool()),
            new("win-dead-pixel", "Dead Pixel Test", "Fullscreen RGB, gray, gradient, and checkerboard screen test.", ToolCategory.Windows, "\uE7F4",
                new[] { "monitor", "dead pixel", "screen test" }, () => new DeadPixelTestTool()),
            new("win-eject-disks", "Eject All Disks", "Safely dismount and eject connected USB drives.", ToolCategory.Windows, "\uE894",
                new[] { "usb", "eject", "drive", "safely remove" }, () => new EjectAllDisksTool()),
            new("win-startup-items", "Login & Background Items", "Enable, disable, or remove Windows startup programs.", ToolCategory.Windows, "\uE7E8",
                new[] { "startup", "login items", "boot" }, () => new StartupItemsTool()),
            new("win-unblock-files", "Unblock Downloaded Files", "Remove Windows Mark-of-the-Web (Zone.Identifier) quarantine.", ToolCategory.Windows, "\uE785",
                new[] { "unblock", "smartscreen", "zone.identifier", "damaged" }, () => new UnblockFilesTool()),
            new("win-reset-permissions", "App Privacy & Permissions", "Inspect and toggle Windows camera, mic, and location access.", ToolCategory.Windows, "\uE72E",
                new[] { "privacy", "permissions", "camera", "microphone" }, () => new AppPermissionsTool()),
            new("win-hidden-settings", "Hidden Settings", "Toggle useful Windows Explorer, Start, and theme tweaks.", ToolCategory.Windows, "\uE713",
                new[] { "tweaks", "registry", "extensions", "explorer" }, () => new HiddenSettingsTool()),
            new("win-display-control", "Display Control", "Adjust brightness and contrast on built-in & DDC/CI monitors.", ToolCategory.Windows, "\uE7F4",
                new[] { "brightness", "contrast", "monitor", "ddc" }, () => new DisplayControlTool()),
            new("win-mouse-fixes", "Mouse Fixes", "Reverse/natural scroll, pointer speed, and disable acceleration.", ToolCategory.Windows, "\uE962",
                new[] { "mouse", "scroll", "reverse", "acceleration" }, () => new MouseFixesTool())
        });
    }

    static partial void RegisterDeveloperTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("dev-json", "JSON Formatter", "Format, minify, sort keys, and validate JSON with line errors.", ToolCategory.Developer, "\uE943",
                new[] { "json", "format", "minify", "validate" }, () => new JsonFormatterTool()),
            new("dev-base64", "Base64", "Encode/decode text, URL-safe Base64, and files.", ToolCategory.Developer, "\uE8AB",
                new[] { "base64", "encode", "decode" }, () => new Base64Tool()),
            new("dev-hash", "Hash Generator", "Compute and verify MD5, SHA-1, SHA-256, SHA-384, SHA-512, CRC32.", ToolCategory.Developer, "\uE72E",
                new[] { "sha256", "md5", "checksum", "hash" }, () => new HashGeneratorTool()),
            new("dev-uuid", "UUID Generator", "Generate bulk UUID v4, time-ordered v7, or NIL GUIDs.", ToolCategory.Developer, "\uE72C",
                new[] { "uuid", "guid", "v4", "v7" }, () => new UuidGeneratorTool()),
            new("dev-jwt", "JWT Decoder", "Decode JWT header/payload, check expiry, and verify HS256.", ToolCategory.Developer, "\uE8D7",
                new[] { "jwt", "token", "auth", "decode" }, () => new JwtDecoderTool()),
            new("dev-timestamp", "Timestamp Converter", "Convert Unix epochs (s/ms) to Local, UTC, ISO-8601, and relative.", ToolCategory.Developer, "\uE823",
                new[] { "unix", "epoch", "timestamp", "date" }, () => new TimestampConverterTool()),
            new("dev-diff", "Diff Checker", "Compare two text blocks line-by-line with added/removed counts.", ToolCategory.Developer, "\uE943",
                new[] { "diff", "compare", "merge" }, () => new DiffCheckerTool()),
            new("dev-regex", "Regex Tester", "Test regular expressions with live match offsets and flags.", ToolCategory.Developer, "\uE721",
                new[] { "regex", "pattern", "match" }, () => new RegexTesterTool()),
            new("dev-clean-links", "Clean Links", "Strip UTM, fbclid, gclid, and tracking parameters from URLs.", ToolCategory.Developer, "\uE71B",
                new[] { "url", "utm", "tracking", "clean" }, () => new CleanLinksTool()),
            new("dev-coord-picker", "Coordinate Picker", "Live cursor physical & normalized coordinates logger.", ToolCategory.Developer, "\uE81A",
                new[] { "coordinates", "mouse", "xy", "pixels" }, () => new CoordinatePickerTool()),
            new("dev-unicode", "Unicode Inspector", "Inspect code points, UTF-8/16 hex, and strip invisible chars.", ToolCategory.Developer, "\uE8D2",
                new[] { "unicode", "utf8", "zero-width", "emoji" }, () => new UnicodeInspectorTool()),
            new("dev-lorem", "Lorem Ipsum", "Generate placeholder paragraphs, sentences, words, or HTML.", ToolCategory.Developer, "\uE8A5",
                new[] { "lorem", "placeholder", "dummy text" }, () => new LoremIpsumTool()),
            new("dev-password", "Password Generator", "Cryptographic random passwords with exact entropy calculation.", ToolCategory.Developer, "\uE72E",
                new[] { "password", "entropy", "random", "security" }, () => new PasswordGeneratorTool()),
            new("dev-csv-json", "CSV ↔ JSON", "Bidirectional CSV and JSON converter with custom delimiters.", ToolCategory.Developer, "\uE8AB",
                new[] { "csv", "json", "convert", "table" }, () => new CsvJsonTool())
        });
    }
}
