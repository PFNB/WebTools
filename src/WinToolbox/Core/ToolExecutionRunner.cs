using System.Diagnostics;
using System.IO;
using System.Windows;

namespace WinToolbox.Core;

public sealed class ToolExecutionRunner
{
    private CancellationTokenSource? _cts;
    private readonly ProgressPanel _panel;

    public bool IsRunning => _cts != null;

    public ToolExecutionRunner(ProgressPanel panel)
    {
        _panel = panel;
        _panel.CancelClicked += Cancel;
    }

    public void Cancel()
    {
        _cts?.Cancel();
        _panel.SetStatus("Cancelling...");
    }

    public async Task RunAsync(
        Func<CancellationToken, IProgress<double>, Action<string>, Task<string?>> work,
        string initialStatus = "Working...")
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _panel.Start(initialStatus);

        var progress = new Progress<double>(pct =>
        {
            _panel.Dispatcher.Invoke(() => _panel.SetProgress(pct));
        });

        void Log(string msg)
        {
            _panel.Dispatcher.Invoke(() => _panel.AppendLog(msg));
        }

        try
        {
            string? outputPath = await Task.Run(() => work(token, progress, Log), token);
            _panel.CompleteSuccess(
                outputPath != null ? $"Done! Saved to {Path.GetFileName(outputPath)}" : "Completed successfully.",
                outputPath);
        }
        catch (OperationCanceledException)
        {
            _panel.CompleteError("Operation cancelled.");
        }
        catch (Exception ex)
        {
            _panel.AppendLog($"ERROR: {ex.Message}");
            _panel.CompleteError(ex.Message);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
        }
    }

    public static void OpenFile(string path)
    {
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }
        catch { }
    }

    public static void OpenFolderAndSelect(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            else if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
        }
        catch { }
    }
}
