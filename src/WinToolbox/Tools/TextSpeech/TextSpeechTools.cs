using System.Drawing;
using System.Globalization;
using System.IO;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WinToolbox.Core;
using WinToolbox.Services;
using WinToolbox.Windows;

namespace WinToolbox.Tools.TextSpeech;

// 57. Transcribe (Whisper.net Offline AI + Windows Speech Fallback)
public sealed class TranscribeTool : UserControl
{
    public TranscribeTool()
    {
        var picker = UiFactory.CreateFilePicker("Audio or Video File", "Media|*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.mp4;*.mkv;*.mov;*.webm|All|*.*");

        var engines = new List<(string Id, string Label)>();
        foreach (var wm in NlpSpeechService.WhisperModels)
            engines.Add((wm.FileName, $"{wm.DisplayName} ({wm.SizeHint})"));
        foreach (var r in NlpSpeechService.GetSpeechRecognizers())
            engines.Add((r.Id, $"Windows Speech: {r.Name}"));

        var recCombo = UiFactory.CreateComboBox(engines.Select(e => e.Label), 0, 320);
        var modelStatusLbl = UiFactory.CreateLabel("", true, 12);
        var dlModelBtn = UiFactory.CreateSecondaryButton("Download Model", "\uE896");
        var srtToggle = UiFactory.CreateToggleSwitch("Format output as .SRT subtitles", false);
        var outBox = UiFactory.CreateCodeBox(readOnly: false, height: 340, wrap: true);
        var progress = UiFactory.CreateProgressPanel();
        var runner = new ToolExecutionRunner(progress);
        TextBlock sumVal = null!, sumSub = null!;

        void RefreshModelStatus()
        {
            int idx = recCombo.SelectedIndex;
            if (idx < 0 || idx >= engines.Count) return;
            string id = engines[idx].Id;
            if (id.StartsWith("ggml-", StringComparison.OrdinalIgnoreCase))
            {
                bool ready = NlpSpeechService.IsWhisperModelDownloaded(id);
                modelStatusLbl.Text = ready ? "Model downloaded and ready offline ✓" : "Model will download once (~1 click) and run 100% offline.";
                dlModelBtn.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                modelStatusLbl.Text = "Built-in Windows Speech fallback (lower accuracy than Whisper).";
                dlModelBtn.Visibility = Visibility.Collapsed;
            }
        }
        recCombo.SelectionChanged += (_, _) => RefreshModelStatus();
        RefreshModelStatus();

        dlModelBtn.Click += async (_, _) =>
        {
            int idx = recCombo.SelectedIndex;
            if (idx < 0 || idx >= engines.Count) return;
            string id = engines[idx].Id;
            if (!id.StartsWith("ggml-", StringComparison.OrdinalIgnoreCase)) return;
            await runner.RunAsync(async (ct, prog, log) =>
            {
                log($"Downloading {id} from HuggingFace...");
                await NlpSpeechService.DownloadWhisperModelAsync(id, prog, ct);
                log("Model ready!");
                await Dispatcher.InvokeAsync(RefreshModelStatus);
                return null;
            }, $"Downloading {id}...");
        };

        var runBtn = UiFactory.CreatePrimaryButton("Transcribe", "\uE720", async (_, _) =>
        {
            string inputPath = picker.SelectedPath;
            if (!File.Exists(inputPath)) return;
            string? engId = recCombo.SelectedIndex >= 0 && recCombo.SelectedIndex < engines.Count ? engines[recCombo.SelectedIndex].Id : null;
            bool srt = srtToggle.IsChecked == true;

            await runner.RunAsync(async (ct, prog, _) =>
            {
                string text = await NlpSpeechService.TranscribeAsync(inputPath, engId, srt, prog, ct);
                int wc = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
                await Dispatcher.InvokeAsync(() =>
                {
                    outBox.Text = text;
                    sumVal.Text = $"{wc} words";
                    sumSub.Text = srt ? "SRT Subtitles ready" : "Plain text transcript";
                    RefreshModelStatus();
                });
                return null;
            }, "Transcribing with offline AI...");
        });

        var copyBtn = UiFactory.CreateSecondaryButton("Copy", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        var saveBtn = UiFactory.CreateSecondaryButton("Export...", "\uE74E", (_, _) =>
        {
            var dlg = new SaveFileDialog { Filter = srtToggle.IsChecked == true ? "SRT|*.srt" : "Text|*.txt", FileName = srtToggle.IsChecked == true ? "transcript.srt" : "transcript.txt" };
            if (dlg.ShowDialog() == true) File.WriteAllText(dlg.FileName, outBox.Text);
        });
        saveBtn.Margin = new Thickness(6, 0, 0, 0);

        var engRow = new StackPanel { Orientation = Orientation.Horizontal };
        engRow.Children.Add(recCombo);
        dlModelBtn.Margin = new Thickness(8, 0, 0, 0);
        engRow.Children.Add(dlModelBtn);

        var topOpts = new StackPanel();
        topOpts.Children.Add(picker);
        topOpts.Children.Add(UiFactory.CreateSettingRow("AI Model / Engine", "Whisper runs locally on your CPU with high accuracy.", engRow));
        modelStatusLbl.Margin = new Thickness(0, 0, 0, 6);
        topOpts.Children.Add(modelStatusLbl);
        topOpts.Children.Add(srtToggle);

        var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        var mediaCard = UiFactory.CreateCard("Media & Speech Engine", topOpts);
        mediaCard.Margin = new Thickness(0);
        var sumCard = UiFactory.CreateSummaryActionCard("Transcript", "0 words", "Load audio or video to transcribe", runBtn, out sumVal, out sumSub);
        sumCard.Margin = new Thickness(0);
        Grid.SetColumn(mediaCard, 0); Grid.SetColumn(sumCard, 2);
        topGrid.Children.Add(mediaCard); topGrid.Children.Add(sumCard);

        var transcriptStack = new StackPanel();
        var tHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var tBtns = new StackPanel { Orientation = Orientation.Horizontal };
        tBtns.Children.Add(copyBtn); tBtns.Children.Add(saveBtn);
        DockPanel.SetDock(tBtns, Dock.Right);
        tHdr.Children.Add(tBtns);
        tHdr.Children.Add(new TextBlock { Text = "Transcript", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        transcriptStack.Children.Add(tHdr);
        transcriptStack.Children.Add(outBox);

        var (scroll, root) = UiFactory.CreateScrollPage();
        root.Children.Add(topGrid);
        root.Children.Add(progress);
        root.Children.Add(UiFactory.CreateCard(null, transcriptStack));
        Content = scroll;
    }
}

// 58. Summarize
public sealed class SummarizeTool : UserControl
{
    public SummarizeTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Optional Document (.txt, .md, .pdf, .docx)", "Documents|*.txt;*.md;*.pdf;*.docx|All|*.*");
        var inputBox = UiFactory.CreateCodeBox(readOnly: false, height: 170, wrap: true);
        var (sentRow, sentSlider, _) = UiFactory.CreateSliderRow("Summary Sentences", 2, 15, 5, 1);
        var bulletCheck = UiFactory.CreateCheckBox("Bullet points format", true);
        var ollamaCheck = UiFactory.CreateCheckBox("Use local Ollama LLM if running (Settings)", false);
        var outBox = UiFactory.CreateCodeBox(readOnly: true, height: 190, wrap: true);
        var statsLbl = UiFactory.CreateLabel("", true);

        picker.PathChanged += p =>
        {
            if (File.Exists(p))
            {
                try { inputBox.Text = NlpSpeechService.ExtractTextFromAnyDocument(p); }
                catch (Exception ex) { statsLbl.Text = ex.Message; }
            }
        };

        var runBtn = UiFactory.CreatePrimaryButton("Summarize Text", "\uE8A1", async (_, _) =>
        {
            string text = inputBox.Text.Trim();
            if (string.IsNullOrEmpty(text)) return;

            if (ollamaCheck.IsChecked == true)
            {
                statsLbl.Text = "Querying local Ollama...";
                string? ai = await NlpSpeechService.TryOllamaGenerateAsync(
                    AppSettings.Current.OllamaUrl, AppSettings.Current.OllamaModel,
                    $"Summarize the following text clearly in {(int)sentSlider.Value} key points:\n\n{text}");
                if (!string.IsNullOrWhiteSpace(ai))
                {
                    outBox.Text = ai;
                    statsLbl.Text = "Summarized using local Ollama.";
                    return;
                }
            }

            var res = NlpSpeechService.SummarizeOffline(text, (int)sentSlider.Value, bulletCheck.IsChecked == true);
            outBox.Text = res.Summary;
            double red = res.OriginalWords > 0 ? (1.0 - res.SummaryWords / (double)res.OriginalWords) * 100 : 0;
            statsLbl.Text = $"{res.OriginalWords} -> {res.SummaryWords} words ({red:0}% shorter)  •  Topics: {string.Join(", ", res.TopKeywords)}";
        });

        var copyBtn = UiFactory.CreateSecondaryButton("Copy Summary", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(runBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(inputBox);
        s.Children.Add(sentRow);
        s.Children.Add(bulletCheck);
        s.Children.Add(ollamaCheck);
        s.Children.Add(bar);
        s.Children.Add(statsLbl);
        outBox.Margin = new Thickness(0, 6, 0, 0);
        s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Summarize Text & Documents", s));
        Content = scroll;
    }
}

// 59. Extract Text (OCR from Image)
public sealed class ExtractTextOcrTool : UserControl
{
    public ExtractTextOcrTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Image File", "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tiff;*.heic|All|*.*");
        var langs = WinRtVisionService.GetAvailableOcrLanguages();
        var langCombo = UiFactory.CreateComboBox(langs.Select(l => $"{l.DisplayName} [{l.Tag}]"), 0, 260);
        var outBox = UiFactory.CreateCodeBox(readOnly: false, height: 240, wrap: true);
        var banner = UiFactory.CreateStatusBanner();

        async Task RunOcr(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                string? tag = langs.Count > 0 && langCombo.SelectedIndex >= 0 ? langs[langCombo.SelectedIndex].Tag : null;
                var res = await WinRtVisionService.RecognizeTextAsync(path, tag);
                outBox.Text = res.FullText;
                banner.ShowSuccess($"Extracted {res.Words.Count} word(s).");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        }

        picker.PathChanged += async p => await RunOcr(p);

        var pasteBtn = UiFactory.CreateSecondaryButton("Paste Image & OCR", "\uE77F", async (_, _) =>
        {
            if (!Clipboard.ContainsImage()) { banner.ShowWarning("No image on clipboard."); return; }
            var bmp = Clipboard.GetImage();
            string tmp = Path.Combine(Path.GetTempPath(), $"wtb_ocr_{Guid.NewGuid():N}.png");
            ImageProcessingService.SaveBitmapSourceToPng(bmp, tmp);
            await RunOcr(tmp);
            try { File.Delete(tmp); } catch { }
        });

        var copyBtn = UiFactory.CreatePrimaryButton("Copy Extracted Text", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        pasteBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(copyBtn); bar.Children.Add(pasteBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(UiFactory.CreateSettingRow("OCR Language", null, langCombo));
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Extract Text from Image (Offline OCR)", s));
        Content = scroll;
    }
}

// 60. Capture Text (Region Snip -> Immediate OCR -> Clipboard)
public sealed class CaptureTextScreenTool : UserControl
{
    public CaptureTextScreenTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var langs = WinRtVisionService.GetAvailableOcrLanguages();
        var langCombo = UiFactory.CreateComboBox(langs.Select(l => $"{l.DisplayName} [{l.Tag}]"), 0, 260);
        var outBox = UiFactory.CreateCodeBox(readOnly: false, height: 220, wrap: true);
        var previewImg = new System.Windows.Controls.Image { MaxHeight = 160, Stretch = System.Windows.Media.Stretch.Uniform };
        var banner = UiFactory.CreateStatusBanner();

        var captureBtn = UiFactory.CreatePrimaryButton("Capture Text from Screen", "\uE722", async (_, _) =>
        {
            var host = Window.GetWindow(this);
            host?.Hide();
            await Task.Delay(150);
            try
            {
                var rect = RegionCaptureWindow.CaptureRegion(null);
                if (!rect.HasValue) return;
                using var bmp = new Bitmap(rect.Value.Width, rect.Value.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(rect.Value.X, rect.Value.Y, 0, 0, rect.Value.Size);

                using var ms = new MemoryStream();
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                var pngBytes = ms.ToArray();
                previewImg.Source = WinRtVisionService.BytesToBitmapImage(pngBytes);

                string? tag = langs.Count > 0 && langCombo.SelectedIndex >= 0 ? langs[langCombo.SelectedIndex].Tag : null;
                var ocr = await WinRtVisionService.RecognizeTextFromPngBytesAsync(pngBytes, tag);
                outBox.Text = ocr.FullText;
                if (!string.IsNullOrWhiteSpace(ocr.FullText))
                {
                    Clipboard.SetText(ocr.FullText);
                    banner.ShowSuccess($"Captured {ocr.Words.Count} word(s) and copied to clipboard!");
                }
                else
                {
                    banner.ShowWarning("No text detected in selected region.");
                }
            }
            finally { host?.Show(); }
        });

        var copyBtn = UiFactory.CreateSecondaryButton("Copy Text", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        copyBtn.Margin = new Thickness(8, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(captureBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("OCR Language", null, langCombo));
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(outBox);
        previewImg.Margin = new Thickness(0, 8, 0, 0);
        s.Children.Add(previewImg);
        root.Children.Add(UiFactory.CreateCard("Capture Text from Screen", s));
        Content = scroll;
    }
}

// 61. Translate
public sealed class TranslateTool : UserControl
{
    public TranslateTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var srcList = new List<(string Code, string Name)> { ("auto", "Auto Detect") };
        srcList.AddRange(NlpSpeechService.TranslationLanguages);
        var dstList = NlpSpeechService.TranslationLanguages;

        var srcCombo = UiFactory.CreateComboBox(srcList.Select(l => l.Name), 0, 190);
        var dstCombo = UiFactory.CreateComboBox(dstList.Select(l => l.Name), 1 /* Spanish */, 190);
        var inBox = UiFactory.CreateCodeBox(readOnly: false, height: 170, wrap: true);
        var outBox = UiFactory.CreateCodeBox(readOnly: true, height: 170, wrap: true);
        var banner = UiFactory.CreateStatusBanner();

        var loadBtn = UiFactory.CreateSecondaryButton("Load .txt/.md/.docx", "\uE8E5", (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Documents|*.txt;*.md;*.srt;*.docx|All|*.*" };
            if (dlg.ShowDialog() == true) inBox.Text = NlpSpeechService.ExtractTextFromAnyDocument(dlg.FileName);
        });

        var translateBtn = UiFactory.CreatePrimaryButton("Translate", "\uE8C1", async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(inBox.Text)) return;
            try
            {
                banner.ShowInfo("Translating...");
                string sc = srcList[srcCombo.SelectedIndex].Code;
                string dc = dstList[dstCombo.SelectedIndex].Code;
                outBox.Text = await NlpSpeechService.TranslateAsync(inBox.Text, sc, dc);
                banner.ShowSuccess($"Translated to {dstList[dstCombo.SelectedIndex].Name}.");
            }
            catch (Exception ex) { banner.ShowError($"Translation failed: {ex.Message}"); }
        });

        var copyBtn = UiFactory.CreateSecondaryButton("Copy", "\uE8C8", (_, _) => Clipboard.SetText(outBox.Text));
        loadBtn.Margin = new Thickness(8, 0, 0, 0);
        copyBtn.Margin = new Thickness(8, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(translateBtn); bar.Children.Add(loadBtn); bar.Children.Add(copyBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateTwoColumnGrid(
            UiFactory.CreateSettingRow("From", null, srcCombo),
            UiFactory.CreateSettingRow("To", null, dstCombo)));
        s.Children.Add(inBox);
        s.Children.Add(bar);
        s.Children.Add(banner);
        s.Children.Add(outBox);
        root.Children.Add(UiFactory.CreateCard("Translate Text & Documents", s));
        Content = scroll;
    }
}

// 62. Text to Speech
public sealed class TextToSpeechTool : UserControl
{
    private SpeechSynthesizer? _synth;

    public TextToSpeechTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var voices = NlpSpeechService.GetTtsVoices();
        var voiceCombo = UiFactory.CreateComboBox(voices.Count > 0 ? voices : new List<string> { "Default Voice" }, 0, 260);
        var (rateRow, rateSlider, _) = UiFactory.CreateSliderRow("Speaking Speed", -8, 8, 0, 1);
        var (volRow, volSlider, _) = UiFactory.CreateSliderRow("Volume", 10, 100, 100, 5);
        var textBox = UiFactory.CreateCodeBox(readOnly: false, height: 190, wrap: true);
        textBox.Text = "Welcome to Windows Toolbox. Everything runs natively on your PC.";
        var banner = UiFactory.CreateStatusBanner();

        var speakBtn = UiFactory.CreatePrimaryButton("Speak Aloud", "\uE767", (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(textBox.Text)) return;
            _synth?.SpeakAsyncCancelAll();
            _synth?.Dispose();
            _synth = new SpeechSynthesizer();
            if (voices.Count > 0 && voiceCombo.SelectedIndex >= 0)
                _synth.SelectVoice(voices[voiceCombo.SelectedIndex]);
            _synth.Rate = (int)rateSlider.Value;
            _synth.Volume = (int)volSlider.Value;
            _synth.SpeakAsync(textBox.Text);
            banner.ShowInfo("Speaking...");
        });

        var stopBtn = UiFactory.CreateSecondaryButton("Stop", "\uE71A", (_, _) => _synth?.SpeakAsyncCancelAll());
        var exportBtn = UiFactory.CreateSecondaryButton("Export WAV / MP3...", "\uE74E", async (_, _) =>
        {
            var dlg = new SaveFileDialog { Filter = "MP3 Audio|*.mp3|WAV Audio|*.wav", FileName = "speech.mp3" };
            if (dlg.ShowDialog() != true) return;
            string voice = voices.Count > 0 && voiceCombo.SelectedIndex >= 0 ? voices[voiceCombo.SelectedIndex] : "";
            banner.ShowInfo("Exporting audio...");
            await NlpSpeechService.ExportTtsAsync(textBox.Text, voice, (int)rateSlider.Value, (int)volSlider.Value, dlg.FileName);
            banner.ShowSuccess($"Saved audio to {dlg.FileName}");
        });
        stopBtn.Margin = new Thickness(6, 0, 0, 0);
        exportBtn.Margin = new Thickness(6, 0, 0, 0);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        bar.Children.Add(speakBtn); bar.Children.Add(stopBtn); bar.Children.Add(exportBtn);

        var s = new StackPanel();
        s.Children.Add(UiFactory.CreateSettingRow("Windows Voice", null, voiceCombo));
        s.Children.Add(rateRow);
        s.Children.Add(volRow);
        s.Children.Add(textBox);
        s.Children.Add(bar);
        s.Children.Add(banner);
        root.Children.Add(UiFactory.CreateCard("Text to Speech", s));
        Content = scroll;

        Unloaded += (_, _) => { _synth?.SpeakAsyncCancelAll(); _synth?.Dispose(); };
    }
}

// 63. Ask a Document
public sealed class AskDocumentTool : UserControl
{
    private List<DocChunk> _chunks = new();

    public AskDocumentTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var picker = UiFactory.CreateFilePicker("Document (.pdf, .docx, .txt, .md)", "Documents|*.pdf;*.docx;*.txt;*.md|All|*.*");
        var questionBox = UiFactory.CreateTextBox("Ask a question about this document...", "");
        var ollamaCheck = UiFactory.CreateCheckBox("Use local Ollama LLM for phrasing (if running)", false);
        var answerBox = UiFactory.CreateCodeBox(readOnly: true, height: 260, wrap: true);
        var banner = UiFactory.CreateStatusBanner();

        picker.PathChanged += p =>
        {
            if (!File.Exists(p)) return;
            try
            {
                _chunks = NlpSpeechService.ExtractChunksFromDocument(p);
                banner.ShowSuccess($"Indexed {_chunks.Count} passage(s) from {Path.GetFileName(p)}.");
            }
            catch (Exception ex) { banner.ShowError(ex.Message); }
        };

        var askBtn = UiFactory.CreatePrimaryButton("Ask", "\uE8BD", async (_, _) =>
        {
            string q = questionBox.Text.Trim();
            if (string.IsNullOrEmpty(q) || _chunks.Count == 0) return;

            var res = NlpSpeechService.AnswerOffline(_chunks, q);
            var sb = new StringBuilder();
            if (ollamaCheck.IsChecked == true && res.Citations.Count > 0)
            {
                string ctx = string.Join("\n\n", res.Citations.Select(c => $"[Page {c.Page}]: {c.Snippet}"));
                string? ai = await NlpSpeechService.TryOllamaGenerateAsync(
                    AppSettings.Current.OllamaUrl, AppSettings.Current.OllamaModel,
                    $"Answer the question using ONLY the context below.\nContext:\n{ctx}\n\nQuestion: {q}");
                sb.AppendLine(ai ?? res.Answer);
            }
            else
            {
                sb.AppendLine(res.Answer);
            }

            if (res.Citations.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- Citations ---");
                foreach (var c in res.Citations)
                    sb.AppendLine($"[Page {c.Page}] {c.Snippet}");
            }
            answerBox.Text = sb.ToString();
        });

        var qRow = new Grid { Margin = new Thickness(0, 6, 0, 6) };
        qRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        qRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(questionBox, 0);
        askBtn.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(askBtn, 1);
        qRow.Children.Add(questionBox); qRow.Children.Add(askBtn);

        var s = new StackPanel();
        s.Children.Add(picker);
        s.Children.Add(banner);
        s.Children.Add(ollamaCheck);
        s.Children.Add(qRow);
        s.Children.Add(answerBox);
        root.Children.Add(UiFactory.CreateCard("Ask a Document (Offline Q&A + Citations)", s));
        Content = scroll;
    }
}

// 64. Word Counter
public sealed class WordCounterTool : UserControl
{
    public WordCounterTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var inputBox = UiFactory.CreateCodeBox(readOnly: false, height: 220, wrap: true);
        var statsText = UiFactory.CreateLabel("Type or paste text above to see live statistics.", false, 13.5);
        var topWordsBox = UiFactory.CreateCodeBox(readOnly: true, height: 130, wrap: true);

        void Update()
        {
            string t = inputBox.Text;
            int chars = t.Length;
            int charsNoSpace = t.Count(c => !char.IsWhiteSpace(c));
            var words = Regex.Matches(t, @"\b[\w']+\b").Select(m => m.Value).ToList();
            int wordCount = words.Count;
            int sentences = string.IsNullOrWhiteSpace(t) ? 0 : Regex.Matches(t, @"[.!?]+(\s|$)").Count;
            if (sentences == 0 && wordCount > 0) sentences = 1;
            int paragraphs = string.IsNullOrWhiteSpace(t) ? 0 : t.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries).Length;
            int lines = string.IsNullOrEmpty(t) ? 0 : t.Split('\n').Length;
            double readMin = wordCount / 225.0;
            double speakMin = wordCount / 140.0;

            statsText.Text =
                $"Words: {wordCount:N0}   •   Characters: {chars:N0}   •   No Spaces: {charsNoSpace:N0}\n" +
                $"Sentences: {sentences:N0}   •   Paragraphs: {paragraphs:N0}   •   Lines: {lines:N0}\n" +
                $"Reading Time: ~{Math.Max(1, (int)Math.Ceiling(readMin))} min   •   Speaking Time: ~{Math.Max(1, (int)Math.Ceiling(speakMin))} min";

            var freq = words.Where(w => w.Length > 2)
                .GroupBy(w => w.ToLowerInvariant())
                .OrderByDescending(g => g.Count())
                .Take(12)
                .Select(g => $"{g.Key} ({g.Count()})");
            topWordsBox.Text = "Top Words: " + string.Join("  |  ", freq);
        }

        inputBox.TextChanged += (_, _) => Update();
        Update();

        var s = new StackPanel();
        s.Children.Add(inputBox);
        statsText.Margin = new Thickness(0, 10, 0, 8);
        s.Children.Add(statsText);
        s.Children.Add(topWordsBox);
        root.Children.Add(UiFactory.CreateCard("Word & Character Counter", s));
        Content = scroll;
    }
}

// 65. Case Converter
public sealed class CaseConverterTool : UserControl
{
    public CaseConverterTool()
    {
        var (scroll, root) = UiFactory.CreateScrollPage();
        var box = UiFactory.CreateCodeBox(readOnly: false, height: 220, wrap: true);
        box.Text = "hello world from windows toolbox";

        string[] SplitWords(string s) => Regex.Split(Regex.Replace(s, @"([a-z])([A-Z])", "$1 $2"), @"[^a-zA-Z0-9]+")
            .Where(w => !string.IsNullOrEmpty(w)).ToArray();

        var btns = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        void AddBtn(string label, Func<string, string> fn)
        {
            var b = UiFactory.CreateSecondaryButton(label, null, (_, _) => box.Text = fn(box.Text));
            b.Margin = new Thickness(0, 0, 6, 6);
            btns.Children.Add(b);
        }

        AddBtn("UPPERCASE", s => s.ToUpperInvariant());
        AddBtn("lowercase", s => s.ToLowerInvariant());
        AddBtn("Title Case", s => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower()));
        AddBtn("Sentence case", s => Regex.Replace(s.ToLower(), @"(^\s*\w|[.!?]\s+\w)", m => m.Value.ToUpper()));
        AddBtn("camelCase", s => { var w = SplitWords(s); return w.Length == 0 ? "" : w[0].ToLower() + string.Concat(w.Skip(1).Select(x => char.ToUpper(x[0]) + x[1..].ToLower())); });
        AddBtn("PascalCase", s => string.Concat(SplitWords(s).Select(x => char.ToUpper(x[0]) + x[1..].ToLower())));
        AddBtn("snake_case", s => string.Join("_", SplitWords(s).Select(x => x.ToLower())));
        AddBtn("kebab-case", s => string.Join("-", SplitWords(s).Select(x => x.ToLower())));
        AddBtn("CONSTANT_CASE", s => string.Join("_", SplitWords(s).Select(x => x.ToUpper())));
        AddBtn("aLtErNaTiNg", s => new string(s.Select((c, i) => i % 2 == 0 ? char.ToLower(c) : char.ToUpper(c)).ToArray()));

        var copyBtn = UiFactory.CreatePrimaryButton("Copy Result", "\uE8C8", (_, _) => Clipboard.SetText(box.Text));

        var s = new StackPanel();
        s.Children.Add(box);
        s.Children.Add(btns);
        s.Children.Add(copyBtn);
        root.Children.Add(UiFactory.CreateCard("Case Converter", s));
        Content = scroll;
    }
}
