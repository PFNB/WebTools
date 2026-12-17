using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NAudio.Wave;
using WinToolbox.Core;
using WinToolbox.Services;

namespace WinToolbox.Tools.Audio;

// 16. Clean Up Audio
public sealed class CleanUpAudioTool : UserControl
{
    public CleanUpAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Audio File", "Audio|*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.wma|All|*.*");
        var methodCombo = UiFactory.CreateComboBox(new[] { "FFT Denoise (afftdn)", "Non-Local Means (anlmdn)" }, 0, 220);
        var (strRow, strSlider, _) = UiFactory.CreateSliderRow("Noise Reduction", 5, 40, 18, 1);
        var highpassCheck = UiFactory.CreateCheckBox("Remove low-end rumble (80 Hz highpass)", true);
        var normCheck = UiFactory.CreateCheckBox("Normalize loudness (dynaudnorm)", true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Clean Up Audio", "\uE8D6", async (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            string input = picker.SelectedPath;
            string output = AppSettings.Current.SuggestOutputFile(input, "_cleaned");
            int method = methodCombo.SelectedIndex;
            int strength = (int)strSlider.Value;
            bool hp = highpassCheck.IsChecked == true;
            bool norm = normCheck.IsChecked == true;

            await runner.RunAsync(async (ct, prog, log) =>
            {
                var info = await FfmpegService.GetMediaInfoAsync(input, ct);
                var filters = new List<string>();
                if (hp) filters.Add("highpass=f=80");
                filters.Add(method == 0 ? $"afftdn=nf=-{strength}" : "anlmdn=s=0.002");
                if (norm) filters.Add("dynaudnorm");
                await FfmpegService.RunAsync($"-i \"{input}\" -af \"{string.Join(",", filters)}\" \"{output}\"", info.DurationSeconds, prog, log, ct);
                return output;
            }, "Cleaning audio...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Denoise Filter", null, methodCombo));
        s.Children.Add(strRow);
        s.Children.Add(highpassCheck);
        s.Children.Add(normCheck);
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Clean Up Audio", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 17. Record Audio
public sealed class RecordAudioTool : UserControl
{
    private AudioRecorderSession? _session;
    private string? _tempWav;
    private DateTime _start;
    private readonly DispatcherTimer _timer;

    public RecordAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var devices = AudioService.GetInputDevices();
        var sourceItems = new List<string> { "System Audio (Loopback)" };
        sourceItems.AddRange(devices.Select((d, i) => $"Mic {i + 1}: {d}"));

        var sourceCombo = UiFactory.CreateComboBox(sourceItems, devices.Count > 0 ? 1 : 0, 280);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "MP3", "WAV", "M4A", "FLAC" }, 0, 140);
        var outFolder = UiFactory.CreateFolderPicker("Save Recording To", AppSettings.Current.ResolveOutputDir());
        var levelBar = new ProgressBar { Height = 12, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 8, 0, 8) };
        var timerTxt = new TextBlock { Text = "00:00:00", FontSize = 26, FontWeight = FontWeights.SemiBold };
        timerTxt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        var banner = UiFactory.CreateStatusBanner();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => timerTxt.Text = (DateTime.UtcNow - _start).ToString(@"hh\:mm\:ss");

        Button startBtn = null!;
        Button stopBtn = null!;

        startBtn = UiFactory.CreatePrimaryButton("Record", "\uE720", (_, _) =>
        {
            if (_session != null) return;
            _tempWav = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"wtb_rec_{Guid.NewGuid():N}.wav");
            _session = new AudioRecorderSession(_tempWav);
            _session.LevelUpdated += lvl => Dispatcher.BeginInvoke(() => levelBar.Value = lvl * 100);
            if (sourceCombo.SelectedIndex == 0) _session.StartLoopback();
            else _session.StartMic(sourceCombo.SelectedIndex - 1);

            _start = DateTime.UtcNow;
            _timer.Start();
            startBtn.IsEnabled = false;
            stopBtn.IsEnabled = true;
            banner.ShowInfo("Recording audio...");
        });

        stopBtn = UiFactory.CreateDangerButton("Stop & Save", "\uE71A", async (_, _) =>
        {
            if (_session == null) return;
            stopBtn.IsEnabled = false;
            _timer.Stop();
            _session.Stop();
            _session.Dispose();
            _session = null;
            levelBar.Value = 0;

            string ext = (fmtCombo.SelectedItem?.ToString() ?? "MP3").ToLowerInvariant();
            string dir = string.IsNullOrWhiteSpace(outFolder.SelectedPath) ? AppSettings.Current.ResolveOutputDir() : outFolder.SelectedPath;
            Directory.CreateDirectory(dir);
            string outPath = System.IO.Path.Combine(dir, $"Audio_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}");

            try
            {
                if (ext == "wav") File.Move(_tempWav!, outPath, true);
                else
                {
                    await FfmpegService.RunAsync($"-i \"{_tempWav}\" \"{outPath}\"");
                    try { File.Delete(_tempWav!); } catch { }
                }
                banner.ShowSuccess($"Saved to {outPath}");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
            finally { startBtn.IsEnabled = true; }
        });
        stopBtn.IsEnabled = false;

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Input Source", null, sourceCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Output Format", null, fmtCombo));
        s.Children.Add(outFolder);

        var recStack = new StackPanel();
        recStack.Children.Add(timerTxt);
        recStack.Children.Add(levelBar);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(startBtn);
        stopBtn.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(stopBtn);
        recStack.Children.Add(row);
        recStack.Children.Add(banner);

        root.Children.Add(UiFactory.CreateCard("Audio Recorder Settings", s));
        root.Children.Add(UiFactory.CreateCard("Live Recorder", recStack));
        Content = scroll;
    }
}

// 18. Trim Audio (Interactive Waveform + RangeTimelineControl + Playback)
public sealed class TrimAudioTool : UserControl
{
    private WaveOutEvent? _waveOut;
    private AudioFileReader? _reader;

    public TrimAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Audio File", "Audio|*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.wma|All|*.*");
        var timeline = new RangeTimelineControl();
        var banner = UiFactory.CreateStatusBanner();
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        playTimer.Tick += (_, _) =>
        {
            if (_reader == null || _waveOut?.PlaybackState != PlaybackState.Playing) return;
            double pos = _reader.CurrentTime.TotalSeconds;
            timeline.SetPlayhead(pos);
            if (pos >= timeline.EndSeconds)
            {
                _waveOut.Stop();
                playTimer.Stop();
            }
        };

        picker.PathChanged += async path =>
        {
            if (!File.Exists(path)) return;
            try
            {
                banner.ShowInfo("Decoding audio waveform...");
                var (peaks, dur) = await AudioService.ComputeWaveformPeaksAsync(path, 200);
                timeline.SetDuration(dur);
                timeline.SetWaveform(peaks);
                banner.ShowSuccess($"Loaded {TimeSpan.FromSeconds(dur):mm\\:ss\\.f} audio. Drag handles on the waveform to set trim range.");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        };

        var playBtn = UiFactory.CreateSecondaryButton("Preview Selection", "\uE768", (_, _) =>
        {
            if (!File.Exists(picker.SelectedPath)) return;
            _waveOut?.Stop();
            _waveOut?.Dispose();
            _reader?.Dispose();
            try
            {
                _reader = new AudioFileReader(picker.SelectedPath) { CurrentTime = TimeSpan.FromSeconds(timeline.StartSeconds) };
                _waveOut = new WaveOutEvent();
                _waveOut.Init(_reader);
                _waveOut.Play();
                playTimer.Start();
            }
            catch (Exception ex) { banner.ShowWarning(ex.Message); }
        });
        var stopPrevBtn = UiFactory.CreateSecondaryButton("Stop Preview", "\uE71A", (_, _) => { _waveOut?.Stop(); playTimer.Stop(); });
        stopPrevBtn.Margin = new Thickness(6, 0, 0, 0);

        var trimBtn = UiFactory.CreatePrimaryButton("Trim & Save", "\uE8C6", async (_, _) =>
        {
            string input = picker.SelectedPath;
            if (!File.Exists(input)) return;
            string output = AppSettings.Current.SuggestOutputFile(input, "_trimmed");
            double ss = timeline.StartSeconds;
            double to = Math.Max(ss + 0.1, timeline.EndSeconds);

            await runner.RunAsync(async (ct, prog, log) =>
            {
                await FfmpegService.RunAsync($"-ss {ss.ToString("0.###", CultureInfo.InvariantCulture)} -to {to.ToString("0.###", CultureInfo.InvariantCulture)} -i \"{input}\" \"{output}\"", to - ss, prog, log, ct);
                return output;
            }, "Trimming audio...");
        });
        trimBtn.Margin = new Thickness(6, 0, 0, 0);

        var btnBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        btnBar.Children.Add(playBtn);
        btnBar.Children.Add(stopPrevBtn);
        btnBar.Children.Add(trimBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(timeline);
        s.Children.Add(banner);
        s.Children.Add(btnBar);
        root.Children.Add(UiFactory.CreateCard("Trim Audio (Drag handles on waveform)", s));
        root.Children.Add(progress);
        Content = scroll;

        Unloaded += (_, _) => { playTimer.Stop(); _waveOut?.Dispose(); _reader?.Dispose(); };
    }
}

// 19. Extract Audio
public sealed class ExtractAudioTool : UserControl
{
    public ExtractAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Video Files", "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|All|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "mp3", "m4a", "wav", "flac", "ogg" }, 0, 140);
        var bitrateCombo = UiFactory.CreateComboBox(new[] { "320k", "192k", "128k" }, 1, 140);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Extract Audio", "\uE8D6", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string ext = fmtCombo.SelectedItem?.ToString() ?? "mp3";
            string br = bitrateCombo.SelectedItem?.ToString() ?? "192k";

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "", "." + ext);
                    string qArgs = ext is "wav" or "flac" ? "" : $"-b:a {br}";
                    await FfmpegService.RunAsync($"-i \"{f}\" -vn {qArgs} \"{outPath}\"", null, null, log, ct);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Extracting audio...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Audio Format", null, fmtCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Bitrate", null, bitrateCombo));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Extract Audio from Video", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}

// 20. Convert Audio
public sealed class ConvertAudioTool : UserControl
{
    public ConvertAudioTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateMultiFilePicker("Audio Files", "Audio|*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.opus;*.wma;*.aac|All|*.*", false);
        var fmtCombo = UiFactory.CreateComboBox(new[] { "mp3", "wav", "flac", "m4a", "ogg", "opus" }, 0, 140);
        var bitrateCombo = UiFactory.CreateComboBox(new[] { "320k", "256k", "192k", "128k" }, 2, 140);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);

        var runBtn = UiFactory.CreatePrimaryButton("Convert Audio", "\uE8AB", async (_, _) =>
        {
            var files = picker.Files;
            if (files.Count == 0) return;
            string ext = fmtCombo.SelectedItem?.ToString() ?? "mp3";
            string br = bitrateCombo.SelectedItem?.ToString() ?? "192k";

            await runner.RunAsync(async (ct, prog, log) =>
            {
                string? last = null;
                for (int i = 0; i < files.Count; i++)
                {
                    string f = files[i];
                    string outPath = AppSettings.Current.SuggestOutputFile(f, "_converted", "." + ext);
                    string qArgs = ext is "wav" or "flac" ? "" : $"-b:a {br}";
                    await FfmpegService.RunAsync($"-i \"{f}\" {qArgs} \"{outPath}\"", null, null, log, ct);
                    last = outPath;
                    prog.Report((i + 1) * 100.0 / files.Count);
                }
                return last;
            }, "Converting audio...");
        });

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("Target Format", null, fmtCombo));
        s.Children.Add(UiFactory.CreateSettingRow("Bitrate", null, bitrateCombo));
        runBtn.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(runBtn);
        root.Children.Add(UiFactory.CreateCard("Convert Audio", s));
        root.Children.Add(progress);
        Content = scroll;
    }
}
