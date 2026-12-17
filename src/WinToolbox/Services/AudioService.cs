using System.IO;
using NAudio.Wave;

namespace WinToolbox.Services;

public sealed class AudioRecorderSession : IDisposable
{
    private WaveInEvent? _mic;
    private WasapiLoopbackCapture? _loopback;
    private WaveFileWriter? _writer;
    private bool _paused;

    public string TempWavPath { get; }
    public event Action<float>? LevelUpdated;

    public AudioRecorderSession(string outputWavPath)
    {
        TempWavPath = outputWavPath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputWavPath))!);
    }

    public void StartMic(int deviceNumber = 0)
    {
        _mic = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(44100, 16, 2),
            BufferMilliseconds = 50
        };
        _writer = new WaveFileWriter(TempWavPath, _mic.WaveFormat);
        _mic.DataAvailable += (_, e) =>
        {
            if (_paused) return;
            _writer?.Write(e.Buffer, 0, e.BytesRecorded);
            ReportLevel16Bit(e.Buffer, e.BytesRecorded);
        };
        _mic.StartRecording();
    }

    public void StartLoopback()
    {
        _loopback = new WasapiLoopbackCapture();
        _writer = new WaveFileWriter(TempWavPath, _loopback.WaveFormat);
        _loopback.DataAvailable += (_, e) =>
        {
            if (_paused) return;
            _writer?.Write(e.Buffer, 0, e.BytesRecorded);
            ReportLevelFloat(e.Buffer, e.BytesRecorded);
        };
        _loopback.StartRecording();
    }

    public void SetPaused(bool paused) => _paused = paused;

    public void Stop()
    {
        try { _mic?.StopRecording(); } catch { }
        try { _loopback?.StopRecording(); } catch { }
        _writer?.Flush();
        _writer?.Dispose();
        _writer = null;
        _mic?.Dispose();
        _mic = null;
        _loopback?.Dispose();
        _loopback = null;
    }

    private void ReportLevel16Bit(byte[] buffer, int bytesRecorded)
    {
        float max = 0;
        for (int i = 0; i + 1 < bytesRecorded; i += 2)
        {
            short sample = (short)(buffer[i] | (buffer[i + 1] << 8));
            float abs = Math.Abs(sample / 32768f);
            if (abs > max) max = abs;
        }
        LevelUpdated?.Invoke(max);
    }

    private void ReportLevelFloat(byte[] buffer, int bytesRecorded)
    {
        float max = 0;
        for (int i = 0; i + 3 < bytesRecorded; i += 4)
        {
            float sample = BitConverter.ToSingle(buffer, i);
            float abs = Math.Abs(sample);
            if (abs > max) max = abs;
        }
        LevelUpdated?.Invoke(Math.Clamp(max, 0f, 1f));
    }

    public void Dispose() => Stop();
}

public static class AudioService
{
    public static List<string> GetInputDevices()
    {
        var list = new List<string>();
        for (int i = 0; i < WaveInEvent.DeviceCount; i++)
        {
            var caps = WaveInEvent.GetCapabilities(i);
            list.Add(caps.ProductName);
        }
        return list;
    }

    public static async Task<(float[] Peaks, double DurationSeconds)> ComputeWaveformPeaksAsync(string audioPath, int buckets = 220)
    {
        var info = await FfmpegService.GetMediaInfoAsync(audioPath);
        double dur = Math.Max(0.1, info.DurationSeconds);

        var ffmpeg = FfmpegService.RequireFfmpeg();
        return await Task.Run(() =>
        {
            using var proc = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = $"-hide_banner -loglevel error -i \"{audioPath}\" -vn -ac 1 -ar 4000 -f s16le pipe:1",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                }
            };
            proc.Start();
            using var ms = new MemoryStream();
            proc.StandardOutput.BaseStream.CopyTo(ms);
            proc.WaitForExit(15000);

            var raw = ms.ToArray();
            int totalSamples = raw.Length / 2;
            var peaks = new float[buckets];
            if (totalSamples <= 0) return (peaks, dur);

            int samplesPerBucket = Math.Max(1, totalSamples / buckets);
            for (int b = 0; b < buckets; b++)
            {
                int start = b * samplesPerBucket;
                int end = b == buckets - 1 ? totalSamples : Math.Min(totalSamples, start + samplesPerBucket);
                float max = 0;
                for (int s = start; s < end; s++)
                {
                    short val = BitConverter.ToInt16(raw, s * 2);
                    float abs = Math.Abs(val / 32768f);
                    if (abs > max) max = abs;
                }
                peaks[b] = Math.Clamp(max, 0.03f, 1f);
            }
            return (peaks, dur);
        });
    }
}
