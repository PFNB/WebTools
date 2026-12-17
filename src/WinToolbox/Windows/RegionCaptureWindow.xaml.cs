using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinToolbox.Windows;

public partial class RegionCaptureWindow : Window
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;

    private System.Windows.Point _startDip;
    private bool _dragging;
    private readonly int _virtX, _virtY, _virtW, _virtH;

    public Rectangle? SelectedPhysicalRect { get; private set; }

    public RegionCaptureWindow()
    {
        InitializeComponent();

        _virtX = GetSystemMetrics(SM_XVIRTUALSCREEN);
        _virtY = GetSystemMetrics(SM_YVIRTUALSCREEN);
        _virtW = GetSystemMetrics(SM_CXVIRTUALSCREEN);
        _virtH = GetSystemMetrics(SM_CYVIRTUALSCREEN);

        // Capture full virtual screen before showing overlay (instant HBitmap -> BitmapSource, <5ms)
        using var bmp = new Bitmap(_virtW, _virtH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(_virtX, _virtY, 0, 0, new System.Drawing.Size(_virtW, _virtH));
        }
        IntPtr hBmp = bmp.GetHbitmap();
        try
        {
            var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bs.Freeze();
            BackdropImage.Source = bs;
        }
        finally
        {
            DeleteObject(hBmp);
        }

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        UpdateCutout(Rect.Empty);

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                SelectedPhysicalRect = null;
                DialogResult = false;
                Close();
            }
        };

        MouseLeftButtonDown += (_, e) =>
        {
            _startDip = e.GetPosition(RootGrid);
            _dragging = true;
            RootGrid.CaptureMouse();
            SelectionRect.Visibility = Visibility.Visible;
            SizeBadge.Visibility = Visibility.Visible;
        };

        MouseMove += (_, e) =>
        {
            if (!_dragging) return;
            var cur = e.GetPosition(RootGrid);
            var rect = new Rect(
                Math.Min(_startDip.X, cur.X),
                Math.Min(_startDip.Y, cur.Y),
                Math.Abs(cur.X - _startDip.X),
                Math.Abs(cur.Y - _startDip.Y));

            SelectionRect.Margin = new Thickness(rect.X, rect.Y, 0, 0);
            SelectionRect.Width = rect.Width;
            SelectionRect.Height = rect.Height;

            var phys = DipRectToPhysical(rect);
            SizeText.Text = $"{phys.Width} × {phys.Height}";
            SizeBadge.Margin = new Thickness(rect.X, Math.Max(4, rect.Y - 30), 0, 0);
            UpdateCutout(rect);
        };

        MouseLeftButtonUp += (_, e) =>
        {
            if (!_dragging) return;
            _dragging = false;
            RootGrid.ReleaseMouseCapture();
            var cur = e.GetPosition(RootGrid);
            var rect = new Rect(
                Math.Min(_startDip.X, cur.X),
                Math.Min(_startDip.Y, cur.Y),
                Math.Abs(cur.X - _startDip.X),
                Math.Abs(cur.Y - _startDip.Y));

            var phys = DipRectToPhysical(rect);
            if (phys.Width >= 4 && phys.Height >= 4)
            {
                SelectedPhysicalRect = phys;
                DialogResult = true;
            }
            else
            {
                SelectedPhysicalRect = null;
                DialogResult = false;
            }
            Close();
        };
    }

    private Rectangle DipRectToPhysical(Rect dip)
    {
        double scaleX = _virtW / Math.Max(1.0, SystemParameters.VirtualScreenWidth);
        double scaleY = _virtH / Math.Max(1.0, SystemParameters.VirtualScreenHeight);
        int x = _virtX + (int)Math.Round(dip.X * scaleX);
        int y = _virtY + (int)Math.Round(dip.Y * scaleY);
        int w = Math.Max(1, (int)Math.Round(dip.Width * scaleX));
        int h = Math.Max(1, (int)Math.Round(dip.Height * scaleY));
        return new Rectangle(x, y, w, h);
    }

    private void UpdateCutout(Rect hole)
    {
        var outer = new RectangleGeometry(new Rect(0, 0, Width, Height));
        if (hole.Width > 0 && hole.Height > 0)
        {
            var inner = new RectangleGeometry(hole);
            DimOverlay.Data = new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner);
        }
        else
        {
            DimOverlay.Data = outer;
        }
    }

    public static Rectangle? CaptureRegion(Window? owner = null)
    {
        var win = new RegionCaptureWindow();
        if (owner != null) win.Owner = owner;
        return win.ShowDialog() == true ? win.SelectedPhysicalRect : null;
    }
}
