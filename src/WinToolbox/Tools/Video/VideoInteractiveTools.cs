using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WinToolbox.Core;
using WinToolbox.Services;
using WinToolbox.Windows;
using YoutubeExplode;
using YoutubeExplode.Videos.Streams;

namespace WinToolbox.Tools.Video;

// 1. Download Video (YoutubeExplode + ffmpeg mux + optional yt-dlp)
public sealed class DownloadVideoTool : UserControl
{
    public DownloadVideoTool()
    {
        var urlBox = UiFactory.CreateTextBox("Paste a video link (YouTube, X, TikTok, Vimeo...)", "");
        urlBox.BorderThickness = new Thickness(0);
        urlBox.Background = System.Windows.Media.Brushes.Transparent;

        var qualityCombo = UiFactory.CreateComboBox(new[] { "Best MP4 (Video + Audio)", "1080p MP4", "720p MP4", "480p MP4", "Audio Only (MP3)" }, 0, 220);
        var useYtDlpToggle = UiFactory.CreateToggleSwitch("Use yt-dlp.exe if configured", false);
        var outFolder = UiFactory.CreateFolderPicker("Save To", AppSettings.Current.ResolveOutputDir());
        var metaBanner = UiFactory.CreateStatusBanner();
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var pasteBtn = UiFactory.CreateSecondaryButton("Paste", "\uE77F", (_, _) =>
        {
            if (Clipboard.ContainsText()) urlBox.Text = Clipboard.GetText().Trim();
        });

        var downloadBtn = UiFactory.CreatePrimaryButton("Download", "\uE896", async (_, _) =>
        {
            string url = urlBox.Text.Trim();
            if (string.IsNullOrEmpty(url)) { metaBanner.ShowWarning("Paste a video URL first."); return; }
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir() : outFolder.SelectedPath;
            Directory.CreateDirectory(dir);
            int qIdx = qualityCombo.SelectedIndex;
            bool useYtDlp = useYtDlpToggle.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                if (useYtDlp && !string.IsNullOrWhiteSpace(AppSettings.Current.YtDlpPath) && File.Exists(AppSettings.Current.YtDlpPath))
                {
                    log("Running yt-dlp...");
                    string fmt = qIdx == 4 ? "-x --audio-format mp3" : "-f bestvideo+bestaudio/best --merge-output-format mp4";
                    using var p = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = AppSettings.Current.YtDlpPath,
                            Arguments = $"{fmt} -P \"{dir}\" \"{url}\"",
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true
                        }
                    };
                    p.OutputDataReceived += (_, e) => { if (e.Data != null) log(e.Data); };
                    p.ErrorDataReceived += (_, e) => { if (e.Data != null) log(e.Data); };
                    p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    await p.WaitForExitAsync(ct);
                    if (p.ExitCode != 0) throw new InvalidOperationException("yt-dlp failed.");
                    prog.Report(100);
                    return dir;
                }

                var yt = new YoutubeClient();
                var video = await yt.Videos.GetAsync(url, ct);
                log($"Title: {video.Title}");
                var manifest = await yt.Videos.Streams.GetManifestAsync(video.Id, ct);
                string safeName = string.Concat(video.Title.Split(Path.GetInvalidFileNameChars())).Trim();
                if (string.IsNullOrEmpty(safeName)) safeName = "video";

                if (qIdx == 4)
                {
                    var audio = manifest.GetAudioOnlyStreams().GetWithHighestBitrate();
                    string tmpAudio = Path.Combine(Path.GetTempPath(), $"wtb_aud_{Guid.NewGuid():N}.{audio.Container.Name}");
                    await yt.Videos.Streams.DownloadAsync(audio, tmpAudio, new Progress<double>(d => prog.Report(d * 75)), ct);
                    string outMp3 = Path.Combine(dir, $"{safeName}.mp3");
                    await FfmpegService.RunAsync($"-i \"{tmpAudio}\" -b:a 192k \"{outMp3}\"", null, null, log, ct);
                    try { File.Delete(tmpAudio); } catch { }
                    prog.Report(100);
                    return outMp3;
                }

                int maxH = qIdx switch { 1 => 1080, 2 => 720, 3 => 480, _ => 4320 };
                var vStream = manifest.GetVideoStreams()
                    .Where(s => s.VideoResolution.Height <= maxH)
                    .OrderByDescending(s => s.VideoResolution.Height)
                    .ThenByDescending(s => s.Bitrate)
                    .FirstOrDefault() ?? manifest.GetMuxedStreams().GetWithHighestVideoQuality();

                var aStream = manifest.GetAudioOnlyStreams().GetWithHighestBitrate();
                string outMp4 = Path.Combine(dir, $"{safeName}.mp4");

                if (vStream is IVideoStreamInfo && aStream != null && vStream is not MuxedStreamInfo)
                {
                    string tmpV = Path.Combine(Path.GetTempPath(), $"wtb_v_{Guid.NewGuid():N}.{vStream.Container.Name}");
                    string tmpA = Path.Combine(Path.GetTempPath(), $"wtb_a_{Guid.NewGuid():N}.{aStream.Container.Name}");
                    log($"Downloading video ({vStream.VideoQuality.Label})...");
                    await yt.Videos.Streams.DownloadAsync(vStream, tmpV, new Progress<double>(d => prog.Report(d * 50)), ct);
                    log("Downloading audio...");
                    await yt.Videos.Streams.DownloadAsync(aStream, tmpA, new Progress<double>(d => prog.Report(50 + d * 35)), ct);
                    log("Muxing with FFmpeg...");
                    await FfmpegService.RunAsync($"-i \"{tmpV}\" -i \"{tmpA}\" -c:v copy -c:a aac -shortest \"{outMp4}\"", null, null, log, ct);
                    try { File.Delete(tmpV); File.Delete(tmpA); } catch { }
                }
                else
                {
                    await yt.Videos.Streams.DownloadAsync(vStream, outMp4, new Progress<double>(d => prog.Report(d * 100)), ct);
                }

                prog.Report(100);
                return outMp4;
            }, "Downloading...");
        });

        var fetchBtn = UiFactory.CreateSecondaryButton("Check Info", "\uE946", async (_, _) =>
        {
            string url = urlBox.Text.Trim();
            if (string.IsNullOrEmpty(url)) { metaBanner.ShowWarning("Enter a video URL first."); return; }
            try
            {
                metaBanner.ShowInfo("Fetching metadata...");
                var yt = new YoutubeClient();
                var video = await yt.Videos.GetAsync(url);
                metaBanner.ShowSuccess($"{video.Title}  •  {video.Author.ChannelTitle}  •  {video.Duration}");
            }
            catch (Exception ex) { metaBanner.ShowWarning($"Could not fetch YouTube info ({ex.Message})."); }
        });

        // Top URL Pill Bar
        var urlGrid = new Grid();
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        urlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var linkIco = new TextBlock { Text = "\uE71B", FontSize = 14, Margin = new Thickness(4, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        linkIco.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        linkIco.SetResourceReference(TextBlock.ForegroundProperty, "AppAccentBrush");
        var urlBtns = new StackPanel { Orientation = Orientation.Horizontal };
        pasteBtn.Margin = new Thickness(0, 0, 6, 0);
        fetchBtn.Margin = new Thickness(0, 0, 6, 0);
        urlBtns.Children.Add(pasteBtn); urlBtns.Children.Add(fetchBtn); urlBtns.Children.Add(downloadBtn);
        Grid.SetColumn(linkIco, 0); Grid.SetColumn(urlBox, 1); Grid.SetColumn(urlBtns, 2);
        urlGrid.Children.Add(linkIco); urlGrid.Children.Add(urlBox); urlGrid.Children.Add(urlBtns);
        var urlCard = UiFactory.CreateCard(null, urlGrid);
        urlCard.Padding = new Thickness(12, 8, 12, 8);

        var mainStack = new StackPanel();
        mainStack.Children.Add(urlCard);
        mainStack.Children.Add(metaBanner);
        mainStack.Children.Add(progress);
        mainStack.Children.Add(UiFactory.CreateCard("Downloads", UiFactory.CreateLabel("Paste any YouTube link above (or enable yt-dlp in Options for X, TikTok, Vimeo, etc.) and click Download.", true, 12.5)));

        var optStack = new StackPanel();
        optStack.Children.Add(UiFactory.CreateLabel("Format / Quality", true, 12));
        qualityCombo.Margin = new Thickness(0, 4, 0, 10);
        qualityCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        optStack.Children.Add(qualityCombo);
        optStack.Children.Add(useYtDlpToggle);
        optStack.Children.Add(outFolder);
        var optCard = UiFactory.CreateCard("Options", optStack, "Applies to every download.");

        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = UiFactory.CreateWorkspaceLayout(mainStack, optCard) };
    }
}

// 5. Record Screen (Per-Monitor + Hardware Accelerated Encoder)
public sealed class RecordScreenTool : UserControl
{
    private Process? _recProc;
    private AudioRecorderSession? _audioRec;
    private string? _tempVideo;
    private string? _tempAudio;
    private string? _finalOut;
    private DateTime _startTime;
    private readonly DispatcherTimer _timer;

    public RecordScreenTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var monitors = WindowsNativeService.GetMonitors();
        var targetItems = monitors.Select(m => m.Label).ToList();
        targetItems.Add("All Displays (Virtual Desktop)");
        targetItems.Add("Select Region...");

        var targetCombo = UiFactory.CreateComboBox(targetItems, 0, 260);
        var fpsCombo = UiFactory.CreateComboBox(new[] { "60 FPS", "30 FPS", "15 FPS" }, 0, 140);
        var audioCombo = UiFactory.CreateComboBox(new[] { "No Audio", "System Audio (Loopback)", "Microphone" }, 0, 220);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "MP4 (Hardware H.264)", "MKV", "WebM" }, 0, 180);
        var outFolder = UiFactory.CreateFolderPicker("Save Recording To", AppSettings.Current.ResolveOutputDir());
        var regionInfo = UiFactory.CreateLabel(monitors.Count > 0 ? $"Target: {monitors[0].Label}" : "Target: Primary Display", true);
        var timerText = new TextBlock { Text = "00:00:00", FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 6) };
        timerText.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        var banner = UiFactory.CreateStatusBanner();

        System.Drawing.Rectangle? customRegion = null;
        var pickRegionBtn = UiFactory.CreateSecondaryButton("Pick Region", "\uE7EF", (_, _) =>
        {
            customRegion = RegionCaptureWindow.CaptureRegion(Window.GetWindow(this));
            if (customRegion.HasValue)
            {
                targetCombo.SelectedIndex = targetItems.Count - 1;
                regionInfo.Text = $"Region: {customRegion.Value.X},{customRegion.Value.Y}  ({customRegion.Value.Width}×{customRegion.Value.Height})";
            }
        });

        targetCombo.SelectionChanged += (_, _) =>
        {
            int idx = targetCombo.SelectedIndex;
            if (idx >= 0 && idx < monitors.Count)
                regionInfo.Text = $"Target: {monitors[idx].Label} at ({monitors[idx].X}, {monitors[idx].Y})";
            else if (idx == monitors.Count)
                regionInfo.Text = "Target: All Displays";
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => timerText.Text = (DateTime.UtcNow - _startTime).ToString(@"hh\:mm\:ss");

        Button startBtn = null!;
        Button stopBtn = null!;

        startBtn = UiFactory.CreatePrimaryButton("Start Recording", "\uE7C8", async (_, _) =>
        {
            if (_recProc != null) return;
            int idx = targetCombo.SelectedIndex;
            int regionIdx = targetItems.Count - 1;
            if (idx == regionIdx && !customRegion.HasValue)
            {
                customRegion = RegionCaptureWindow.CaptureRegion(Window.GetWindow(this));
                if (!customRegion.HasValue) return;
                regionInfo.Text = $"Region: {customRegion.Value.X},{customRegion.Value.Y} ({customRegion.Value.Width}×{customRegion.Value.Height})";
            }

            startBtn.IsEnabled = false;
            banner.ShowInfo("Starting hardware-accelerated capture...");

            int fps = fpsCombo.SelectedIndex switch { 1 => 30, 2 => 15, _ => 60 };
            string ext = fmtCombo.SelectedIndex switch { 1 => "mkv", 2 => "webm", _ => "mp4" };
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir() : outFolder.SelectedPath;
            Directory.CreateDirectory(dir);
            _finalOut = Path.Combine(dir, $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}");
            _tempVideo = audioCombo.SelectedIndex == 0 ? _finalOut : Path.Combine(Path.GetTempPath(), $"wtb_scr_{Guid.NewGuid():N}.mkv");

            string areaArgs = "";
            if (idx == regionIdx && customRegion.HasValue)
            {
                var r = customRegion.Value;
                areaArgs = $"-offset_x {r.X} -offset_y {r.Y} -video_size {FfmpegService.EnsureEven(r.Width)}x{FfmpegService.EnsureEven(r.Height)} ";
            }
            else if (idx >= 0 && idx < monitors.Count)
            {
                var m = monitors[idx];
                areaArgs = $"-offset_x {m.X} -offset_y {m.Y} -video_size {FfmpegService.EnsureEven(m.Width)}x{FfmpegService.EnsureEven(m.Height)} ";
            }

            string vCodec = ext == "webm" && audioCombo.SelectedIndex == 0
                ? "-c:v libvpx-vp9 -deadline realtime -cpu-used 6 -crf 30 -b:v 0"
                : await FfmpegService.DetectBestHardwareH264EncoderAsync();

            string ffArgs = $"-f gdigrab -framerate {fps} -draw_mouse 1 {areaArgs}-i desktop {vCodec} \"{_tempVideo}\"";
            _recProc = FfmpegService.StartInteractive(ffArgs);

            if (audioCombo.SelectedIndex > 0)
            {
                _tempAudio = Path.Combine(Path.GetTempPath(), $"wtb_scraud_{Guid.NewGuid():N}.wav");
                _audioRec = new AudioRecorderSession(_tempAudio);
                if (audioCombo.SelectedIndex == 1) _audioRec.StartLoopback();
                else _audioRec.StartMic(0);
            }

            _startTime = DateTime.UtcNow;
            _timer.Start();
            stopBtn.IsEnabled = true;
            banner.ShowInfo($"Recording ({fps} FPS)...");
        });

        stopBtn = UiFactory.CreateDangerButton("Stop & Save", "\uE71A", async (_, _) =>
        {
            if (_recProc == null) return;
            stopBtn.IsEnabled = false;
            _timer.Stop();
            banner.ShowInfo("Finalizing recording...");

            try
            {
                _audioRec?.Stop();
                _audioRec?.Dispose();
                _audioRec = null;

                await FfmpegService.StopInteractiveAsync(_recProc);
                _recProc.Dispose();
                _recProc = null;

                if (_tempAudio != null && File.Exists(_tempAudio) && _tempVideo != _finalOut)
                {
                    await FfmpegService.RunAsync($"-i \"{_tempVideo}\" -i \"{_tempAudio}\" -c:v copy -c:a aac -shortest \"{_finalOut}\"");
                    try { File.Delete(_tempVideo!); File.Delete(_tempAudio); } catch { }
                }

                banner.ShowSuccess($"Saved recording to {_finalOut}");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
            finally { startBtn.IsEnabled = true; }
        });
        stopBtn.IsEnabled = false;

        var optStack = new StackPanel();
        var tRow = new StackPanel { Orientation = Orientation.Horizontal };
        tRow.Children.Add(targetCombo);
        pickRegionBtn.Margin = new Thickness(8, 0, 0, 0);
        tRow.Children.Add(pickRegionBtn);
        optStack.Children.Add(UiFactory.CreateSettingRow("Capture Area", null, tRow));
        optStack.Children.Add(regionInfo);
        optStack.Children.Add(UiFactory.CreateSettingRow("Frame Rate", null, fpsCombo));
        optStack.Children.Add(UiFactory.CreateSettingRow("Audio Source", null, audioCombo));
        optStack.Children.Add(UiFactory.CreateSettingRow("Format", null, fmtCombo));
        optStack.Children.Add(outFolder);

        var recRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        recRow.Children.Add(startBtn);
        stopBtn.Margin = new Thickness(8, 0, 0, 0);
        recRow.Children.Add(stopBtn);

        var ctrlStack = new StackPanel();
        ctrlStack.Children.Add(timerText);
        ctrlStack.Children.Add(recRow);
        ctrlStack.Children.Add(banner);

        root.Children.Add(UiFactory.CreateCard("Screen Recording Settings", optStack));
        root.Children.Add(UiFactory.CreateCard("Recorder", ctrlStack));
        Content = scroll;
    }
}

// 10. Media Info
public sealed class MediaInfoTool : UserControl
{
    public MediaInfoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Media File (Video or Audio)", "Media Files|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.mp3;*.wav;*.flac;*.m4a;*.ogg|All|*.*");
        var summaryBox = UiFactory.CreateCodeBox(readOnly: true, height: 340, wrap: true);
        var banner = UiFactory.CreateStatusBanner();
        string rawJson = "";

        async void Inspect(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                banner.ShowInfo("Probing media file...");
                var info = await FfmpegService.GetMediaInfoAsync(path);
                rawJson = info.RawJson;
                var lines = new List<string>
                {
                    $"File:      {Path.GetFileName(info.FilePath)}",
                    $"Format:    {info.FormatLongName} ({info.FormatName})",
                    $"Duration:  {TimeSpan.FromSeconds(info.DurationSeconds):hh\\:mm\\:ss\\.ff}",
                    $"File Size: {info.SizeBytes / (1024.0 * 1024.0):0.00} MB ({info.SizeBytes:N0} bytes)",
                    $"Bitrate:   {info.BitRate / 1000.0:0} kbps",
                    ""
                };
                foreach (var st in info.Streams)
                {
                    lines.Add($"[Stream #{st.Index} — {st.CodecType.ToUpperInvariant()}]");
                    lines.Add($"  Codec:   {st.CodecName} ({st.CodecLongName})");
                    if (st.CodecType == "video")
                    {
                        lines.Add($"  Size:    {st.Width} × {st.Height}  |  {st.Fps}  |  {st.PixFmt}");
                    }
                    else if (st.CodecType == "audio")
                    {
                        lines.Add($"  Audio:   {st.SampleRate} Hz, {st.Channels} ch, {st.BitRate / 1000} kbps");
                    }
                    if (!string.IsNullOrEmpty(st.Language)) lines.Add($"  Lang:    {st.Language}");
                    lines.Add("");
                }
                if (info.Tags.Count > 0)
                {
                    lines.Add("[Metadata Tags]");
                    foreach (var kv in info.Tags) lines.Add($"  {kv.Key}: {kv.Value}");
                }
                summaryBox.Text = string.Join(Environment.NewLine, lines);
                banner.ShowSuccess($"Loaded {info.Streams.Count} stream(s).");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        }

        picker.PathChanged += Inspect;

        var btnBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        btnBar.Children.Add(UiFactory.CreateSecondaryButton("Copy Summary", "\uE8C8", (_, _) => Clipboard.SetText(summaryBox.Text)));
        var copyJsonBtn = UiFactory.CreateSecondaryButton("Copy Raw JSON", "\uE943", (_, _) => Clipboard.SetText(rawJson));
        copyJsonBtn.Margin = new Thickness(8, 0, 0, 0);
        btnBar.Children.Add(copyJsonBtn);

        var stack = new StackPanel();
        stack.Children.Add(picker);
        stack.Children.Add(banner);
        stack.Children.Add(summaryBox);
        stack.Children.Add(btnBar);

        root.Children.Add(UiFactory.CreateCard("Inspect Media Codec & Streams", stack));
        Content = scroll;
    }
}

// 11. Trim Video (with MediaElement preview + draggable RangeTimelineControl)
public sealed class TrimVideoTool : UserControl
{
    public TrimVideoTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Input Video", "Video Files|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*");
        var player = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Height = 260, Stretch = System.Windows.Media.Stretch.Uniform };
        var timeline = new RangeTimelineControl();
        var startBox = UiFactory.CreateTextBox("00:00:00.0", "00:00:00.0");
        var endBox = UiFactory.CreateTextBox("00:00:10.0", "00:00:10.0");
        var fastCopyCheck = UiFactory.CreateCheckBox("Fast lossless stream copy (instant, keyframe-aligned)", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        bool playing = false;

        var playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        playTimer.Tick += (_, _) =>
        {
            if (!playing) return;
            double pos = player.Position.TotalSeconds;
            timeline.SetPlayhead(pos);
            if (pos >= timeline.EndSeconds)
            {
                player.Pause();
                playing = false;
                playTimer.Stop();
            }
        };
        Unloaded += (_, _) => playTimer.Stop();

        timeline.RangeChanged += (sSec, eSec) =>
        {
            startBox.Text = TimeSpan.FromSeconds(sSec).ToString(@"hh\:mm\:ss\.f");
            endBox.Text = TimeSpan.FromSeconds(eSec).ToString(@"hh\:mm\:ss\.f");
        };
        timeline.Scrubbed += sec =>
        {
            if (player.Source != null)
                player.Position = TimeSpan.FromSeconds(sec);
        };

        picker.PathChanged += async p =>
        {
            if (!File.Exists(p)) return;
            player.Source = new Uri(p);
            player.Play();
            player.Pause();
            playing = false;
            try
            {
                var info = await FfmpegService.GetMediaInfoAsync(p);
                double dur = Math.Max(0.5, info.DurationSeconds);
                timeline.SetDuration(dur);
                startBox.Text = "00:00:00.0";
                endBox.Text = TimeSpan.FromSeconds(dur).ToString(@"hh\:mm\:ss\.f");

                // Extract 8 quick frame thumbnails in background for the timeline strip
                string tmpDir = Path.Combine(Path.GetTempPath(), $"wtb_th_{Guid.NewGuid():N}");
                Directory.CreateDirectory(tmpDir);
                try
                {
                    double fps = 8.0 / dur;
                    await FfmpegService.RunAsync($"-i \"{p}\" -vf \"fps={fps.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)},scale=160:-1\" -frames:v 8 \"{Path.Combine(tmpDir, "t_%02d.jpg")}\"");
                    var imgs = Directory.GetFiles(tmpDir, "*.jpg").OrderBy(x => x)
                        .Select(f => WinRtVisionService.BytesToBitmapImage(File.ReadAllBytes(f))).ToList();
                    if (imgs.Count > 0) timeline.SetThumbnails(imgs);
                }
                catch { }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }
            }
            catch { }
        };

        var playBtn = UiFactory.CreateSecondaryButton("Play / Pause", "\uE768", (_, _) =>
        {
            if (player.Source == null) return;
            if (playing) { player.Pause(); playing = false; playTimer.Stop(); }
            else
            {
                if (player.Position.TotalSeconds < timeline.StartSeconds || player.Position.TotalSeconds >= timeline.EndSeconds)
                    player.Position = TimeSpan.FromSeconds(timeline.StartSeconds);
                player.Play();
                playing = true;
                playTimer.Start();
            }
        });
        var setStartBtn = UiFactory.CreateSecondaryButton("Set Start Here", null, (_, _) =>
            timeline.SetRange(player.Position.TotalSeconds, timeline.EndSeconds, notify: true));
        var setEndBtn = UiFactory.CreateSecondaryButton("Set End Here", null, (_, _) =>
            timeline.SetRange(timeline.StartSeconds, player.Position.TotalSeconds, notify: true));
        setStartBtn.Margin = new Thickness(6, 0, 0, 0);
        setEndBtn.Margin = new Thickness(6, 0, 0, 0);

        var ctrlBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 4) };
        ctrlBar.Children.Add(playBtn);
        ctrlBar.Children.Add(setStartBtn);
        ctrlBar.Children.Add(setEndBtn);

        var trimBtn = UiFactory.CreatePrimaryButton("Trim Video", "\uE8C6", async (_, _) =>
        {
            string input = picker.SelectedPath;
            if (!File.Exists(input)) return;
            string output = AppSettings.Current.SuggestOutputFile(input, "_trimmed");
            string ss = startBox.Text.Trim();
            string to = endBox.Text.Trim();
            bool fast = fastCopyCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                string codec = fast ? "-c copy" : "-c:v libx264 -crf 20 -c:a aac";
                await FfmpegService.RunAsync($"-ss {ss} -to {to} -i \"{input}\" {codec} \"{output}\"", info.DurationSeconds, prog, log, ct);
                return output;
            }, "Trimming video...");
        });

        var stack = new StackPanel();
        stack.Children.Add(picker);
        stack.Children.Add(new Border { Background = System.Windows.Media.Brushes.Black, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 8, 0, 0), Child = player });
        stack.Children.Add(timeline);
        stack.Children.Add(ctrlBar);
        stack.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("Start Time", null, startBox),
            UiFactory.CreateSettingRow("End Time", null, endBox)));
        stack.Children.Add(fastCopyCheck);
        trimBtn.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(trimBtn);

        root.Children.Add(UiFactory.CreateCard("Trim Video (Drag handles on timeline to trim)", stack));
        root.Children.Add(progress);
        Content = scroll;
    }
}
