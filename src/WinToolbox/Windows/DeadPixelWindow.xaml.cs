using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace WinToolbox.Windows;

public partial class DeadPixelWindow : Window
{
    private int _index;
    private readonly (string Name, Brush Brush)[] _patterns;

    public DeadPixelWindow(bool allMonitors)
    {
        InitializeComponent();

        _patterns = new (string, Brush)[]
        {
            ("Pure Red (#FF0000)", new SolidColorBrush(Color.FromRgb(255, 0, 0))),
            ("Pure Green (#00FF00)", new SolidColorBrush(Color.FromRgb(0, 255, 0))),
            ("Pure Blue (#0000FF)", new SolidColorBrush(Color.FromRgb(0, 0, 255))),
            ("Pure White (#FFFFFF)", new SolidColorBrush(Color.FromRgb(255, 255, 255))),
            ("Pure Black (#000000)", new SolidColorBrush(Color.FromRgb(0, 0, 0))),
            ("50% Gray (#808080)", new SolidColorBrush(Color.FromRgb(128, 128, 128))),
            ("Horizontal Gradient", new LinearGradientBrush(Colors.Black, Colors.White, 0)),
            ("Vertical RGB Gradient", new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops =
                {
                    new GradientStop(Colors.Red, 0),
                    new GradientStop(Colors.Lime, 0.5),
                    new GradientStop(Colors.Blue, 1)
                }
            }),
            ("Subpixel Checkerboard", CreateCheckerBrush())
        };

        if (allMonitors)
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
        }
        else
        {
            WindowState = WindowState.Maximized;
        }

        ApplyPattern();

        MouseLeftButtonDown += (_, _) => Next();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key is Key.Space or Key.Right or Key.Enter) Next();
            else if (e.Key == Key.Left) Prev();
            else if (e.Key == Key.H)
                HudPanel.Visibility = HudPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        };
    }

    private void Next()
    {
        _index = (_index + 1) % _patterns.Length;
        ApplyPattern();
    }

    private void Prev()
    {
        _index = (_index - 1 + _patterns.Length) % _patterns.Length;
        ApplyPattern();
    }

    private void ApplyPattern()
    {
        var p = _patterns[_index];
        Surface.Background = p.Brush;
        PatternTitle.Text = $"{p.Name} ({_index + 1}/{_patterns.Length})";
    }

    private static DrawingBrush CreateCheckerBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 2, 2))));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(1, 1, 1, 1))));
        return new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 2, 2),
            ViewportUnits = BrushMappingMode.Absolute
        };
    }
}
