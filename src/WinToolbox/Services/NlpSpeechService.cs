using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using Whisper.net;
using WinToolbox.Core;

namespace WinToolbox.Services;

public sealed record SummaryResult(string Summary, List<string> TopKeywords, int OriginalWords, int SummaryWords);
public sealed record DocChunk(int PageNumber, string Text);
public sealed record AskAnswerResult(string Answer, List<(int Page, string Snippet, double Score)> Citations);

public static class NlpSpeechService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the","a","an","and","or","but","if","then","else","when","at","from","by","on","off","for","in","out","over","to","into","with","is","are","was","were","be","been","being","have","has","had","do","does","did","will","would","shall","should","can","could","may","might","must","this","that","these","those","it","its","they","them","their","we","our","you","your","he","she","his","her","as","of","not","no","so","than","too","very","just","about","which","who","whom","what","where","why","how","all","any","both","each","few","more","most","other","some","such"
    };

    public static string ExtractTextFromAnyDocument(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".pdf")
        {
            var sb = new StringBuilder();
            using var pdf = PdfDocument.Open(path);
            foreach (var page in pdf.GetPages())
            {
                sb.AppendLine($"--- Page {page.Number} ---");
                sb.AppendLine(page.Text);
            }
            return sb.ToString();
        }
        if (ext == ".docx")
        {
            using var doc = WordprocessingDocument.Open(path, false);
            var body = doc.MainDocumentPart?.Document.Body;
            return body == null ? "" : string.Join(Environment.NewLine, body.Elements().Select(e => e.InnerText));
        }
        return File.ReadAllText(path);
    }

    public static List<DocChunk> ExtractChunksFromDocument(string path)
    {
        var chunks = new List<DocChunk>();
        string ext = Path.GetExtension(path).ToLowerInvariant();

        if (ext == ".pdf")
        {
            using var pdf = PdfDocument.Open(path);
            foreach (var page in pdf.GetPages())
            {
                AddChunkedPage(chunks, page.Number, page.Text);
            }
        }
        else
        {
            string text = ExtractTextFromAnyDocument(path);
            AddChunkedPage(chunks, 1, text);
        }
        return chunks;
    }

    private static void AddChunkedPage(List<DocChunk> chunks, int pageNum, string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return;
        const int size = 120;
        const int stride = 95;
        for (int i = 0; i < words.Length; i += stride)
        {
            var slice = string.Join(" ", words.Skip(i).Take(size));
            chunks.Add(new DocChunk(pageNum, slice));
            if (i + size >= words.Length) break;
        }
    }

    private static List<string> Tokenize(string text) =>
        Regex.Matches(text.ToLowerInvariant(), @"[a-z0-9']+")
            .Select(m => m.Value)
            .Where(w => w.Length > 2 && !StopWords.Contains(w))
            .ToList();

    public static SummaryResult SummarizeOffline(string text, int maxSentences = 5, bool bulletMode = false)
    {
        var sentences = Regex.Split(text.Trim(), @"(?<=[.!?])\s+|\r?\n{2,}")
            .Select(s => s.Trim())
            .Where(s => s.Length > 15)
            .ToList();

        int totalWords = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        if (sentences.Count == 0)
            return new SummaryResult(text.Trim(), new List<string>(), totalWords, totalWords);

        maxSentences = Math.Clamp(maxSentences, 1, sentences.Count);
        var sentTokens = sentences.Select(Tokenize).ToList();

        // Term frequency across document
        var tf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var tokList in sentTokens)
            foreach (var t in tokList)
                tf[t] = tf.GetValueOrDefault(t) + 1;

        var topKeywords = tf.OrderByDescending(k => k.Value).Take(8).Select(k => k.Key).ToList();

        // Score each sentence by TF weight + lead bias
        var scores = new double[sentences.Count];
        for (int i = 0; i < sentences.Count; i++)
        {
            var toks = sentTokens[i];
            if (toks.Count == 0) continue;
            double sum = toks.Sum(t => tf.GetValueOrDefault(t));
            double norm = sum / Math.Sqrt(toks.Count + 1);
            double leadBoost = i == 0 ? 1.35 : i < 3 ? 1.15 : 1.0;
            scores[i] = norm * leadBoost;
        }

        var selectedIndices = Enumerable.Range(0, sentences.Count)
            .OrderByDescending(i => scores[i])
            .Take(maxSentences)
            .OrderBy(i => i)
            .ToList();

        string summary = bulletMode
            ? string.Join(Environment.NewLine, selectedIndices.Select(i => "• " + sentences[i]))
            : string.Join(" ", selectedIndices.Select(i => sentences[i]));

        int sumWords = summary.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return new SummaryResult(summary, topKeywords, totalWords, sumWords);
    }

    public static AskAnswerResult AnswerOffline(List<DocChunk> chunks, string question)
    {
        if (chunks.Count == 0)
            return new AskAnswerResult("No readable text was found in this document.", new());

        var qTokens = Tokenize(question);
        if (qTokens.Count == 0)
            qTokens = question.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

        // BM25-style scoring
        double avgLen = chunks.Average(c => Math.Max(1, c.Text.Split(' ').Length));
        var df = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var qt in qTokens.Distinct())
        {
            df[qt] = chunks.Count(c => c.Text.Contains(qt, StringComparison.OrdinalIgnoreCase));
        }

        var scored = new List<(DocChunk Chunk, double Score)>();
        foreach (var c in chunks)
        {
            var cTokens = Tokenize(c.Text);
            double dl = Math.Max(1, cTokens.Count);
            double score = 0;
            foreach (var qt in qTokens)
            {
                int freq = cTokens.Count(t => t.Equals(qt, StringComparison.OrdinalIgnoreCase));
                if (freq == 0 && c.Text.Contains(qt, StringComparison.OrdinalIgnoreCase)) freq = 1;
                if (freq == 0) continue;
                double idf = Math.Log((chunks.Count - df[qt] + 0.5) / (df[qt] + 0.5) + 1.0);
                double k1 = 1.5, b = 0.75;
                score += idf * (freq * (k1 + 1)) / (freq + k1 * (1 - b + b * dl / avgLen));
            }
            if (score > 0) scored.Add((c, score));
        }

        var top = scored.OrderByDescending(x => x.Score).Take(3).ToList();
        if (top.Count == 0)
            return new AskAnswerResult("I couldn't find a strong match for that question in the document.", new());

        var citations = top.Select(t => (t.Chunk.PageNumber, t.Chunk.Text, t.Score)).ToList();
        var bestSentences = Regex.Split(top[0].Chunk.Text, @"(?<=[.!?])\s+")
            .Where(s => s.Length > 10)
            .OrderByDescending(s => qTokens.Count(qt => s.Contains(qt, StringComparison.OrdinalIgnoreCase)))
            .Take(3);

        string answer = string.Join(" ", bestSentences);
        if (string.IsNullOrWhiteSpace(answer)) answer = top[0].Chunk.Text;
        return new AskAnswerResult(answer, citations);
    }

    public static async Task<List<string>> ListOllamaModelsAsync(string baseUrl)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var resp = await Http.GetStringAsync($"{baseUrl.TrimEnd('/')}/api/tags", cts.Token);
            using var doc = JsonDocument.Parse(resp);
            var list = new List<string>();
            if (doc.RootElement.TryGetProperty("models", out var models))
            {
                foreach (var m in models.EnumerateArray())
                    if (m.TryGetProperty("name", out var n)) list.Add(n.GetString() ?? "");
            }
            return list;
        }
        catch { return new List<string>(); }
    }

    public static async Task<string?> TryOllamaGenerateAsync(string baseUrl, string model, string prompt, CancellationToken ct = default)
    {
        try
        {
            var payload = new { model, prompt, stream = false };
            var resp = await Http.PostAsJsonAsync($"{baseUrl.TrimEnd('/')}/api/generate", payload, ct);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("response", out var r) ? r.GetString() : null;
        }
        catch { return null; }
    }

    public static readonly (string Code, string Name)[] TranslationLanguages =
    {
        ("en", "English"), ("es", "Spanish"), ("fr", "French"), ("de", "German"),
        ("it", "Italian"), ("pt", "Portuguese"), ("nl", "Dutch"), ("pl", "Polish"),
        ("ru", "Russian"), ("uk", "Ukrainian"), ("ja", "Japanese"), ("ko", "Korean"),
        ("zh-CN", "Chinese (Simplified)"), ("zh-TW", "Chinese (Traditional)"),
        ("ar", "Arabic"), ("hi", "Hindi"), ("tr", "Turkish"), ("vi", "Vietnamese"),
        ("th", "Thai"), ("sv", "Swedish"), ("da", "Danish"), ("fi", "Finnish"),
        ("no", "Norwegian"), ("cs", "Czech"), ("el", "Greek"), ("he", "Hebrew"),
        ("id", "Indonesian"), ("ro", "Romanian"), ("hu", "Hungarian")
    };

    public static async Task<string> TranslateAsync(string text, string sourceLang, string targetLang, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (sourceLang == targetLang) return text;

        var lines = text.Split('\n');
        var result = new StringBuilder();
        var batch = new StringBuilder();

        async Task FlushBatch()
        {
            if (batch.Length == 0) return;
            string q = batch.ToString().TrimEnd('\n');
            batch.Clear();
            string src = sourceLang == "auto" ? "autodetect" : sourceLang;
            string url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(q)}&langpair={Uri.EscapeDataString(src)}|{Uri.EscapeDataString(targetLang)}";
            var json = await Http.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(json);
            string? translated = doc.RootElement.GetProperty("responseData").GetProperty("translatedText").GetString();
            result.AppendLine(translated ?? q);
        }

        foreach (var rawLine in lines)
        {
            string line = rawLine.TrimEnd('\r');
            if (batch.Length + line.Length > 420 && batch.Length > 0)
                await FlushBatch();

            if (line.Length > 420)
            {
                for (int i = 0; i < line.Length; i += 400)
                {
                    batch.Append(line.Substring(i, Math.Min(400, line.Length - i)));
                    await FlushBatch();
                }
            }
            else
            {
                batch.AppendLine(line);
            }
        }
        await FlushBatch();
        return result.ToString().TrimEnd();
    }

    public static List<string> GetTtsVoices()
    {
        using var synth = new SpeechSynthesizer();
        return synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToList();
    }

    public static async Task ExportTtsAsync(string text, string voiceName, int rate, int volume, string outputPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        bool isWav = Path.GetExtension(outputPath).Equals(".wav", StringComparison.OrdinalIgnoreCase);
        string wavPath = isWav ? outputPath : Path.Combine(Path.GetTempPath(), $"wtb_tts_{Guid.NewGuid():N}.wav");

        await Task.Run(() =>
        {
            using var synth = new SpeechSynthesizer();
            if (!string.IsNullOrEmpty(voiceName)) synth.SelectVoice(voiceName);
            synth.Rate = Math.Clamp(rate, -10, 10);
            synth.Volume = Math.Clamp(volume, 0, 100);
            synth.SetOutputToWaveFile(wavPath);
            synth.Speak(text);
            synth.SetOutputToNull();
        });

        if (!isWav)
        {
            try
            {
                await FfmpegService.RunAsync($"-i \"{wavPath}\" -b:a 192k \"{outputPath}\"");
            }
            finally
            {
                try { File.Delete(wavPath); } catch { }
            }
        }
    }

    public static readonly (string FileName, string DisplayName, string SizeHint)[] WhisperModels =
    {
        ("ggml-base.en.bin", "Whisper Base (English — Recommended)", "~142 MB"),
        ("ggml-tiny.en.bin", "Whisper Tiny (English — Fast)", "~75 MB"),
        ("ggml-small.en.bin", "Whisper Small (English — Best Accuracy)", "~466 MB"),
        ("ggml-base.bin", "Whisper Base (Multilingual)", "~142 MB")
    };

    public static string ModelsDirectory
    {
        get
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebTools", "models");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string GetWhisperModelPath(string fileName) => Path.Combine(ModelsDirectory, fileName);

    public static bool IsWhisperModelDownloaded(string fileName)
    {
        string p = GetWhisperModelPath(fileName);
        return File.Exists(p) && new FileInfo(p).Length > 1_000_000;
    }

    public static async Task<string> DownloadWhisperModelAsync(string fileName, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        string dest = GetWhisperModelPath(fileName);
        if (IsWhisperModelDownloaded(fileName)) { progress?.Report(100); return dest; }

        string tmp = dest + ".downloading";
        string url = $"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/{fileName}";
        using var dlClient = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
        using var resp = await dlClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? -1;

        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(tmp))
        {
            var buf = new byte[81920];
            long readTotal = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                readTotal += n;
                if (total > 0) progress?.Report(Math.Clamp(readTotal * 100.0 / total, 0, 99));
            }
        }

        File.Move(tmp, dest, true);
        progress?.Report(100);
        return dest;
    }

    public static List<(string Id, string Name)> GetSpeechRecognizers()
    {
        return SpeechRecognitionEngine.InstalledRecognizers()
            .Select(r => (r.Id, $"{r.Name} ({r.Culture.Name})"))
            .ToList();
    }

    public static async Task<string> TranscribeAsync(
        string mediaPath, string? recognizerOrModel, bool asSrt, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (!File.Exists(mediaPath))
            throw new FileNotFoundException("Input audio/video file not found.", mediaPath);

        // Optional user-configured Whisper CLI
        var whisper = AppSettings.Current.WhisperCliPath;
        if (!string.IsNullOrWhiteSpace(whisper) && File.Exists(whisper))
        {
            string outDir = Path.Combine(Path.GetTempPath(), $"wtb_wh_{Guid.NewGuid():N}");
            Directory.CreateDirectory(outDir);
            try
            {
                string fmt = asSrt ? "srt" : "txt";
                using var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = whisper,
                        Arguments = $"\"{mediaPath}\" --output_dir \"{outDir}\" --output_format {fmt}",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                proc.Start();
                await proc.WaitForExitAsync(ct);
                var outFile = Directory.GetFiles(outDir, $"*.{fmt}").FirstOrDefault();
                if (outFile != null) return await File.ReadAllTextAsync(outFile, ct);
            }
            finally
            {
                try { Directory.Delete(outDir, true); } catch { }
            }
        }

        // Convert to 16kHz mono 16-bit PCM WAV
        string tempWav = Path.Combine(Path.GetTempPath(), $"wtb_stt_{Guid.NewGuid():N}.wav");
        try
        {
            await FfmpegService.RunAsync($"-y -i \"{mediaPath}\" -vn -ac 1 -ar 16000 -c:a pcm_s16le \"{tempWav}\"", progress: null, ct: ct);
            if (!File.Exists(tempWav) || new FileInfo(tempWav).Length <= 100)
                throw new InvalidOperationException("No usable audio track was found in this file.");

            // Whisper.net local neural transcription (high accuracy!)
            if (!string.IsNullOrWhiteSpace(recognizerOrModel) && recognizerOrModel.StartsWith("ggml-", StringComparison.OrdinalIgnoreCase))
            {
                string modelPath = await DownloadWhisperModelAsync(recognizerOrModel, new Progress<double>(p => progress?.Report(p * 0.35)), ct);
                var segments = new List<(TimeSpan Start, TimeSpan End, string Text)>();
                double totalSec = Math.Max(1.0, (new FileInfo(tempWav).Length - 44.0) / 32000.0);

                await Task.Run(async () =>
                {
                    using var factory = WhisperFactory.FromPath(modelPath);
                    var builder = factory.CreateBuilder();
                    if (recognizerOrModel.Contains(".en.", StringComparison.OrdinalIgnoreCase))
                        builder.WithLanguage("en");
                    else
                        builder.WithLanguage("auto");

                    await using var processor = builder.Build();
                    await using var wavStream = File.OpenRead(tempWav);
                    await foreach (var seg in processor.ProcessAsync(wavStream, ct))
                    {
                        string t = (seg.Text ?? "").Trim();
                        if (!string.IsNullOrEmpty(t))
                        {
                            segments.Add((seg.Start, seg.End, t));
                            double pct = 35.0 + Math.Clamp(seg.End.TotalSeconds / totalSec * 65.0, 0, 64);
                            progress?.Report(pct);
                        }
                    }
                }, ct);

                progress?.Report(100);
                return FormatTranscript(segments, asSrt);
            }

            // Fallback: Native Windows Speech Recognition Engine (using async RecognizeMode.Multiple so it never throws past EOF)
            return await Task.Run(async () =>
            {
                var info = string.IsNullOrEmpty(recognizerOrModel)
                    ? SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault()
                    : SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r => r.Id == recognizerOrModel)
                      ?? SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault();

                if (info == null)
                    throw new InvalidOperationException("No Windows Speech Recognition engine is installed. Select a Whisper model instead.");

                using var sre = new SpeechRecognitionEngine(info);
                sre.LoadGrammar(new DictationGrammar());
                sre.SetInputToWaveFile(tempWav);

                var segments = new List<(TimeSpan Start, TimeSpan End, string Text)>();
                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

                sre.SpeechRecognized += (_, e) =>
                {
                    if (e.Result != null && !string.IsNullOrWhiteSpace(e.Result.Text))
                    {
                        var start = e.Result.Audio?.AudioPosition ?? TimeSpan.Zero;
                        var dur = e.Result.Audio?.Duration ?? TimeSpan.FromSeconds(2);
                        segments.Add((start, start + dur, e.Result.Text.Trim()));
                    }
                };
                sre.RecognizeCompleted += (_, e) =>
                {
                    if (e.Error != null) tcs.TrySetException(e.Error);
                    else tcs.TrySetResult(true);
                };

                using var reg = ct.Register(() => { try { sre.RecognizeAsyncCancel(); } catch { } tcs.TrySetCanceled(ct); });
                sre.RecognizeAsync(RecognizeMode.Multiple);
                await tcs.Task;

                progress?.Report(100);
                return FormatTranscript(segments, asSrt);
            }, ct);
        }
        finally
        {
            try { if (File.Exists(tempWav)) File.Delete(tempWav); } catch { }
        }
    }

    private static string FormatTranscript(List<(TimeSpan Start, TimeSpan End, string Text)> segments, bool asSrt)
    {
        if (segments.Count == 0) return "";
        if (!asSrt) return string.Join(" ", segments.Select(s => s.Text));

        var srt = new StringBuilder();
        for (int i = 0; i < segments.Count; i++)
        {
            var s = segments[i];
            srt.AppendLine((i + 1).ToString());
            srt.AppendLine($"{FormatSrtTime(s.Start)} --> {FormatSrtTime(s.End)}");
            srt.AppendLine(s.Text);
            srt.AppendLine();
        }
        return srt.ToString();
    }

    private static string FormatSrtTime(TimeSpan t) =>
        $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00},{t.Milliseconds:000}";
}
