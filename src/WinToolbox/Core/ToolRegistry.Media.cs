using WinToolbox.Tools.Audio;
using WinToolbox.Tools.Video;

namespace WinToolbox.Core;

public static partial class ToolRegistry
{
    static partial void RegisterVideoTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("video-download", "Download Video", "Save YouTube and web videos as MP4 or MP3.", ToolCategory.Video, "\uE896",
                new[] { "youtube", "yt-dlp", "download", "mp4", "stream" }, () => new DownloadVideoTool()),
            new("video-burn-subtitles", "Burn In Subtitles", "Hardcode SRT, ASS, or VTT subtitles into video.", ToolCategory.Video, "\uE8C1",
                new[] { "srt", "ass", "captions", "subtitles", "hardcode" }, () => new BurnSubtitlesTool()),
            new("video-change-speed", "Change Speed", "Speed up or slow down video playback (0.25x–4x).", ToolCategory.Video, "\uEC4A",
                new[] { "speed", "fast", "slow", "timelapse", "atempo" }, () => new ChangeVideoSpeedTool()),
            new("video-extract-frames", "Extract Frames", "Export PNG or JPG frames at intervals or FPS.", ToolCategory.Video, "\uE8B9",
                new[] { "frames", "snapshots", "fps", "stills" }, () => new ExtractFramesTool()),
            new("video-record-screen", "Record Screen", "Record full screen or region with mic/system audio.", ToolCategory.Video, "\uE7C8",
                new[] { "screen", "recorder", "capture", "gdigrab" }, () => new RecordScreenTool()),
            new("video-compress", "Compress Video", "Shrink video file size with H.264 or H.265 CRF.", ToolCategory.Video, "\uE73F",
                new[] { "shrink", "compress", "size", "hevc", "h264" }, () => new CompressVideoTool()),
            new("video-convert", "Convert Video", "Batch convert between MP4, MKV, MOV, WebM, AVI.", ToolCategory.Video, "\uE8AB",
                new[] { "convert", "transcode", "mp4", "mkv", "webm" }, () => new ConvertVideoTool()),
            new("video-resize", "Resize Video", "Scale videos to 4K, 1080p, 720p, or custom dimensions.", ToolCategory.Video, "\uE740",
                new[] { "scale", "resolution", "1080p", "720p" }, () => new ResizeVideoTool()),
            new("video-crop-rotate", "Crop & Rotate Video", "Crop aspect ratios, rotate 90°/180°, or flip.", ToolCategory.Video, "\uE7A8",
                new[] { "crop", "rotate", "flip", "vertical", "16:9" }, () => new CropRotateVideoTool()),
            new("video-media-info", "Media Info", "Inspect codecs, bitrates, streams, and metadata tags.", ToolCategory.Video, "\uE946",
                new[] { "ffprobe", "codec", "info", "metadata", "bitrate" }, () => new MediaInfoTool()),
            new("video-trim", "Trim Video", "Preview and cut start/end segments losslessly.", ToolCategory.Video, "\uE8C6",
                new[] { "cut", "trim", "clip", "split" }, () => new TrimVideoTool()),
            new("video-merge", "Merge Videos", "Join multiple clips into a single continuous video.", ToolCategory.Video, "\uE898",
                new[] { "join", "concat", "combine", "merge" }, () => new MergeVideosTool()),
            new("video-mute", "Mute Video", "Strip audio tracks from video files losslessly.", ToolCategory.Video, "\uE74F",
                new[] { "mute", "silent", "remove audio" }, () => new MuteVideoTool()),
            new("video-replace-audio", "Replace Audio", "Swap or mix a new soundtrack onto any video.", ToolCategory.Video, "\uE8D6",
                new[] { "music", "soundtrack", "mix", "dub" }, () => new ReplaceAudioTool()),
            new("video-to-gif", "Video to GIF", "Create crisp animated GIFs with 2-pass palettes.", ToolCategory.Video, "\uEB9F",
                new[] { "gif", "animated", "palette" }, () => new VideoToGifTool())
        });
    }

    static partial void RegisterAudioTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("audio-cleanup", "Clean Up Audio", "Remove background noise, rumble, and normalize volume.", ToolCategory.Audio, "\uE8D6",
                new[] { "denoise", "noise", "clean", "afftdn", "voice" }, () => new CleanUpAudioTool()),
            new("audio-record", "Record Audio", "Record microphone or system loopback audio to MP3/WAV.", ToolCategory.Audio, "\uE720",
                new[] { "mic", "voice", "recorder", "loopback" }, () => new RecordAudioTool()),
            new("audio-trim", "Trim Audio", "Visualize waveform and trim audio clips with preview.", ToolCategory.Audio, "\uE8C6",
                new[] { "cut", "waveform", "trim", "audio" }, () => new TrimAudioTool()),
            new("audio-extract", "Extract Audio", "Batch extract MP3, WAV, M4A, or FLAC from videos.", ToolCategory.Audio, "\uE896",
                new[] { "rip", "extract", "mp3", "video to audio" }, () => new ExtractAudioTool()),
            new("audio-convert", "Convert Audio", "Batch convert between MP3, WAV, FLAC, M4A, OGG, Opus.", ToolCategory.Audio, "\uE8AB",
                new[] { "convert", "mp3", "flac", "wav", "opus" }, () => new ConvertAudioTool())
        });
    }
}
