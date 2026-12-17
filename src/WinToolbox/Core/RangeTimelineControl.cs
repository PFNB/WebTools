using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WinToolbox.Core;

public sealed class RangeTimelineControl : StackPanel
{
    private readonly Grid _trackGrid;
    private readonly StackPanel _thumbStrip;
    private readonly Canvas _waveCanvas;
    private readonly Border _leftDim;
    private readonly Border _rightDim;
    private readonly Border _selectionBorder;
    private readonly Border _startHandle;
    private readonly Border _endHandle;
    private readonly Rectangle _playheadLine;
    private readonly TextBlock _startLbl;
    private readonly TextBlock _durLbl;
    private readonly TextBlock _endLbl;

    private double _duration = 10.0;
    private double _startSec;
    private double _endSec = 10.0;
    private double _playheadSec;
    private float[]? _peaks;
    private int _dragMode; // 0=none, 1=start, 2=end, 3=scrub

    public double DurationSeconds => _duration;
    public double StartSeconds => _startSec;
    public double EndSeconds => _endSec;

    public event Action<double, double>? RangeChanged;
    public event Action<double>? Scrubbed;

    public RangeTimelineControl()
    {
        Margin = new Thickness(0, 8, 0, 8);

        _trackGrid = new Grid
        {
            Height = 76,
            ClipToBounds = true,
            Cursor = Cursors.Hand
        };
        var trackBg = new Border { CornerRadius = new CornerRadius(8) };
        trackBg.SetResourceReference(Border.BackgroundProperty, "AppCodeBgBrush");
        trackBg.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
        trackBg.BorderThickness = new Thickness(1);

        _thumbStrip = new StackPanel { Orientation = Orientation.Horizontal };
        _waveCanvas = new Canvas { IsHitTestVisible = false };
        _leftDim = new Border { Background = new SolidColorBrush(Color.FromArgb(145, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        _rightDim = new Border { Background = new SolidColorBrush(Color.FromArgb(145, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false };

        _selectionBorder = new Border
        {
            BorderThickness = new Thickness(2, 3, 2, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            IsHitTestVisible = false
        };
        _selectionBorder.SetResourceReference(Border.BorderBrushProperty, "AppAccentBrush");

        Border MakeHandle()
        {
            var h = new Border
            {
                Width = 12,
                CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.SizeWE,
                Child = new Border { Width = 2, Height = 24, Background = Brushes.White, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            h.SetResourceReference(Border.BackgroundProperty, "AppAccentBrush");
            return h;
        }

        _startHandle = MakeHandle();
        _endHandle = MakeHandle();
        _playheadLine = new Rectangle { Width = 2, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };

        _trackGrid.Children.Add(trackBg);
        _trackGrid.Children.Add(_thumbStrip);
        _trackGrid.Children.Add(_waveCanvas);
        _trackGrid.Children.Add(_leftDim);
        _trackGrid.Children.Add(_rightDim);
        _trackGrid.Children.Add(_selectionBorder);
        _trackGrid.Children.Add(_playheadLine);
        _trackGrid.Children.Add(_startHandle);
        _trackGrid.Children.Add(_endHandle);

        _startHandle.MouseLeftButtonDown += (_, e) => { _dragMode = 1; _trackGrid.CaptureMouse(); e.Handled = true; };
        _endHandle.MouseLeftButtonDown += (_, e) => { _dragMode = 2; _trackGrid.CaptureMouse(); e.Handled = true; };
        _trackGrid.MouseLeftButtonDown += (_, e) =>
        {
            _dragMode = 3;
            _trackGrid.CaptureMouse();
            UpdateFromMouse(e.GetPosition(_trackGrid).X);
        };
        _trackGrid.MouseMove += (_, e) =>
        {
            if (_dragMode == 0) return;
            UpdateFromMouse(e.GetPosition(_trackGrid).X);
        };
        _trackGrid.MouseLeftButtonUp += (_, _) =>
        {
            if (_dragMode == 0) return;
            _dragMode = 0;
            _trackGrid.ReleaseMouseCapture();
        };
        _trackGrid.SizeChanged += (_, _) =>
        {
            DrawWaveform();
            UpdateLayoutPositions();
        };

        var labels = new DockPanel { Margin = new Thickness(2, 5, 2, 0) };
        _startLbl = UiFactory.CreateLabel("Start: 00:00.0", true, 11.5);
        _endLbl = UiFactory.CreateLabel("End: 00:10.0", true, 11.5);
        _durLbl = UiFactory.CreateLabel("Selected: 00:10.0", false, 11.5);
        _durLbl.HorizontalAlignment = HorizontalAlignment.Center;
        DockPanel.SetDock(_startLbl, Dock.Left);
        DockPanel.SetDock(_endLbl, Dock.Right);
        labels.Children.Add(_startLbl);
        labels.Children.Add(_endLbl);
        labels.Children.Add(_durLbl);

        Children.Add(_trackGrid);
        Children.Add(labels);
    }

    public void SetDuration(double durationSeconds)
    {
        _duration = Math.Max(0.1, durationSeconds);
        _startSec = 0;
        _endSec = _duration;
        _playheadSec = 0;
        UpdateLayoutPositions();
    }

    public void SetRange(double startSec, double endSec, bool notify = false)
    {
        _startSec = Math.Clamp(startSec, 0, Math.Max(0, _duration - 0.1));
        _endSec = Math.Clamp(endSec, _startSec + 0.1, _duration);
        UpdateLayoutPositions();
        if (notify) RangeChanged?.Invoke(_startSec, _endSec);
    }

    public void SetPlayhead(double sec)
    {
        _playheadSec = Math.Clamp(sec, 0, _duration);
        UpdateLayoutPositions();
    }

    public void SetWaveform(float[] peaks)
    {
        _peaks = peaks;
        _thumbStrip.Children.Clear();
        DrawWaveform();
    }

    public void SetThumbnails(IEnumerable<ImageSource> thumbs)
    {
        _peaks = null;
        _waveCanvas.Children.Clear();
        _thumbStrip.Children.Clear();
        foreach (var img in thumbs)
        {
            _thumbStrip.Children.Add(new Image { Source = img, Height = 74, Stretch = Stretch.UniformToFill });
        }
    }

    private void UpdateFromMouse(double x)
    {
        double w = Math.Max(1, _trackGrid.ActualWidth);
        double sec = Math.Clamp(x / w, 0, 1) * _duration;
        double minSpan = Math.Min(0.25, _duration * 0.05);

        if (_dragMode == 1)
        {
            _startSec = Math.Clamp(sec, 0, _endSec - minSpan);
            _playheadSec = _startSec;
            UpdateLayoutPositions();
            RangeChanged?.Invoke(_startSec, _endSec);
            Scrubbed?.Invoke(_startSec);
        }
        else if (_dragMode == 2)
        {
            _endSec = Math.Clamp(sec, _startSec + minSpan, _duration);
            _playheadSec = _endSec;
            UpdateLayoutPositions();
            RangeChanged?.Invoke(_startSec, _endSec);
            Scrubbed?.Invoke(_endSec);
        }
        else if (_dragMode == 3)
        {
            _playheadSec = sec;
            UpdateLayoutPositions();
            Scrubbed?.Invoke(sec);
        }
    }

    private void DrawWaveform()
    {
        _waveCanvas.Children.Clear();
        if (_peaks == null || _peaks.Length == 0) return;
        double w = _trackGrid.ActualWidth;
        double h = _trackGrid.ActualHeight;
        if (w <= 10 || h <= 10) return;

        double barW = w / _peaks.Length;
        var brush = (Brush)TryFindResource("AppAccentBrush") ?? Brushes.DeepSkyBlue;
        for (int i = 0; i < _peaks.Length; i++)
        {
            double bh = Math.Max(3, _peaks[i] * (h - 12));
            var r = new Rectangle
            {
                Width = Math.Max(1.5, barW - 1.0),
                Height = bh,
                Fill = brush,
                Opacity = 0.85,
                RadiusX = 1,
                RadiusY = 1
            };
            Canvas.SetLeft(r, i * barW);
            Canvas.SetTop(r, (h - bh) / 2);
            _waveCanvas.Children.Add(r);
        }
    }

    private void UpdateLayoutPositions()
    {
        double w = _trackGrid.ActualWidth;
        if (w > 0)
        {
            double x1 = (_startSec / _duration) * w;
            double x2 = (_endSec / _duration) * w;
            double xp = (_playheadSec / _duration) * w;

            _leftDim.Width = Math.Max(0, x1);
            _rightDim.Width = Math.Max(0, w - x2);
            _selectionBorder.Margin = new Thickness(x1, 0, 0, 0);
            _selectionBorder.Width = Math.Max(4, x2 - x1);

            _startHandle.Margin = new Thickness(Math.Clamp(x1 - 6, 0, Math.Max(0, w - 12)), 0, 0, 0);
            _endHandle.Margin = new Thickness(Math.Clamp(x2 - 6, 0, Math.Max(0, w - 12)), 0, 0, 0);
            _playheadLine.Margin = new Thickness(Math.Clamp(xp - 1, 0, Math.Max(0, w - 2)), 0, 0, 0);
        }

        _startLbl.Text = $"Start: {Fmt(_startSec)}";
        _endLbl.Text = $"End: {Fmt(_endSec)}";
        _durLbl.Text = $"Selected: {Fmt(Math.Max(0, _endSec - _startSec))}";
    }

    private static string Fmt(double sec)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, sec));
        return ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss\.f") : ts.ToString(@"mm\:ss\.f");
    }
}
