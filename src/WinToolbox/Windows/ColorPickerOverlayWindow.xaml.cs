using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace WinToolbox.Windows;

public partial class ColorPickerOverlayWindow : Window
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;

    private readonly Bitmap _screenBmp;
    private readonly int _virtW, _virtH;

    public System.Windows.Media.Color? PickedColor { get; private set; }

    public ColorPickerOverlayWindow()
    {
        InitializeComponent();

        int vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
        int vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
        _virtW = GetSystemMetrics(SM_CXVIRTUALSCREEN);
        _virtH = GetSystemMetrics(SM_CYVIRTUALSCREEN);

        _screenBmp = new Bitmap(_virtW, _virtH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(_screenBmp))
        {
            g.CopyFromScreen(vx, vy, 0, 0, new System.Drawing.Size(_virtW, _virtH));
        }

        BackdropImage.Source = ToBitmapImage(_screenBmp);
        BackdropImage.Width = SystemParameters.VirtualScreenWidth;
        BackdropImage.Height = SystemParameters.VirtualScreenHeight;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                PickedColor = null;
                DialogResult = false;
                Close();
            }
        };

        MouseMove += (_, e) => UpdateLoupe(e.GetPosition(RootCanvas));

        MouseLeftButtonDown += (_, e) =>
        {
            var pt = e.GetPosition(RootCanvas);
            var c = SampleAtDip(pt);
            PickedColor = c;
            DialogResult = true;
            Close();
        };

        Closed += (_, _) => _screenBmp.Dispose();
    }

    private System.Windows.Media.Color SampleAtDip(System.Windows.Point dip)
    {
        int px = Math.Clamp((int)Math.Round(dip.X * _virtW / Math.Max(1, Width)), 0, _virtW - 1);
        int py = Math.Clamp((int)Math.Round(dip.Y * _virtH / Math.Max(1, Height)), 0, _virtH - 1);
        var p = _screenBmp.GetPixel(px, py);
        return System.Windows.Media.Color.FromRgb(p.R, p.G, p.B);
    }

    private void UpdateLoupe(System.Windows.Point dip)
    {
        int px = Math.Clamp((int)Math.Round(dip.X * _virtW / Math.Max(1, Width)), 0, _virtW - 1);
        int py = Math.Clamp((int)Math.Round(dip.Y * _virtH / Math.Max(1, Height)), 0, _virtH - 1);

        var c = _screenBmp.GetPixel(px, py);
        var mc = System.Windows.Media.Color.FromRgb(c.R, c.G, c.B);
        ColorSwatch.Background = new System.Windows.Media.SolidColorBrush(mc);
        ColorLabel.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        // 15x15 zoom crop
        using var crop = new Bitmap(15, 15);
        for (int dy = -7; dy <= 7; dy++)
        {
            for (int dx = -7; dx <= 7; dx++)
            {
                int sx = Math.Clamp(px + dx, 0, _virtW - 1);
                int sy = Math.Clamp(py + dy, 0, _virtH - 1);
                crop.SetPixel(dx + 7, dy + 7, _screenBmp.GetPixel(sx, sy));
            }
        }
        ZoomImage.Source = ToBitmapImage(crop);

        double lx = dip.X + 20;
        double ly = dip.Y + 20;
        if (lx + 130 > Width) lx = dip.X - 140;
        if (ly + 150 > Height) ly = dip.Y - 160;
        Canvas.SetLeft(LoupePanel, lx);
        Canvas.SetTop(LoupePanel, ly);
    }

    private static BitmapSource ToBitmapImage(Bitmap bmp)
    {
        IntPtr hBmp = bmp.GetHbitmap();
        try
        {
            var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bs.Freeze();
            return bs;
        }
        finally
        {
            DeleteObject(hBmp);
        }
    }

    public static System.Windows.Media.Color? PickScreenColor(Window? owner = null)
    {
        var win = new ColorPickerOverlayWindow();
        if (owner != null) win.Owner = owner;
        return win.ShowDialog() == true ? win.PickedColor : null;
    }
}
