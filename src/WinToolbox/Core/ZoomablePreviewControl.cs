using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WinToolbox.Core;

public sealed class ZoomablePreviewControl : Grid
{
    private readonly ScaleTransform _scale = new(1.0, 1.0);
    private readonly Slider _zoomSlider;
    private readonly TextBlock _zoomLabel;
    private readonly ScrollViewer _scrollViewer;
    private readonly Border _stageHost;
    private bool _updating;

    public double Zoom
    {
        get => _scale.ScaleX;
        set
        {
            double clamped = Math.Clamp(value, 0.25, 3.0);
            _scale.ScaleX = clamped;
            _scale.ScaleY = clamped;
            _zoomLabel.Text = $"{Math.Round(clamped * 100)}%";
            if (!_updating)
            {
                _updating = true;
                _zoomSlider.Value = clamped;
                _updating = false;
            }
            ZoomChanged?.Invoke(clamped);
        }
    }

    public event Action<double>? ZoomChanged;

    public UIElement? StageContent
    {
        get => _stageHost.Child;
        set => _stageHost.Child = value;
    }

    public ZoomablePreviewControl(UIElement? content = null, double minHeight = 560, double maxHeight = 760)
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var btnStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var outBtn = UiFactory.CreateSecondaryButton("−", null, (_, _) => Zoom -= 0.2);
        outBtn.Padding = new Thickness(10, 4, 10, 4);

        _zoomLabel = new TextBlock
        {
            Text = "100%",
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Width = 48,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _zoomLabel.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");

        var inBtn = UiFactory.CreateSecondaryButton("+", null, (_, _) => Zoom += 0.2);
        inBtn.Padding = new Thickness(10, 4, 10, 4);

        var fitBtn = UiFactory.CreateSecondaryButton("Fit", null, (_, _) => FitCurrentContent());
        fitBtn.Margin = new Thickness(8, 0, 0, 0);
        fitBtn.Padding = new Thickness(10, 4, 10, 4);

        var actualBtn = UiFactory.CreateSecondaryButton("100%", null, (_, _) => Zoom = 1.0);
        actualBtn.Margin = new Thickness(4, 0, 0, 0);
        actualBtn.Padding = new Thickness(10, 4, 10, 4);

        var hint = UiFactory.CreateLabel("Ctrl + Scroll to zoom", true, 11.5);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(12, 0, 0, 0);

        btnStack.Children.Add(outBtn);
        btnStack.Children.Add(_zoomLabel);
        btnStack.Children.Add(inBtn);
        btnStack.Children.Add(fitBtn);
        btnStack.Children.Add(actualBtn);

        _zoomSlider = new Slider
        {
            Minimum = 0.25,
            Maximum = 3.0,
            Value = 1.0,
            Width = 150,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };
        _zoomSlider.ValueChanged += (_, e) =>
        {
            if (_updating) return;
            _updating = true;
            Zoom = e.NewValue;
            _updating = false;
        };

        DockPanel.SetDock(btnStack, Dock.Left);
        DockPanel.SetDock(hint, Dock.Right);
        toolbar.Children.Add(btnStack);
        toolbar.Children.Add(hint);
        toolbar.Children.Add(_zoomSlider);

        _stageHost = new Border
        {
            Child = content,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12),
            LayoutTransform = _scale
        };

        _scrollViewer = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MinHeight = minHeight,
            MaxHeight = maxHeight,
            Content = _stageHost
        };
        _scrollViewer.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                Zoom += e.Delta > 0 ? 0.15 : -0.15;
                e.Handled = true;
            }
        };

        var frame = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Child = _scrollViewer
        };
        frame.SetResourceReference(Border.BackgroundProperty, "AppCardInsetBrush");
        frame.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");

        SetRow(toolbar, 0);
        SetRow(frame, 1);
        Children.Add(toolbar);
        Children.Add(frame);
    }

    public void FitToViewport(double contentWidth, double contentHeight)
    {
        if (contentWidth <= 0 || contentHeight <= 0) return;
        double vw = Math.Max(420, _scrollViewer.ActualWidth - 36);
        double vh = Math.Max(480, _scrollViewer.ActualHeight - 36);
        double z = Math.Min(vw / contentWidth, vh / contentHeight);
        Zoom = Math.Clamp(z, 0.25, 2.0);
    }

    public void FitCurrentContent()
    {
        if (_stageHost.Child is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
            FitToViewport(fe.ActualWidth, fe.ActualHeight);
        else
            Zoom = 1.0;
    }
}
