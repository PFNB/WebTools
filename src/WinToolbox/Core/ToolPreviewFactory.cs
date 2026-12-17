using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WinToolbox.Core;

public static class ToolPreviewFactory
{
    public static UIElement CreatePreview(ToolDefinition tool, double height = 104)
    {
        var inset = new Border
        {
            Height = height,
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Padding = new Thickness(8)
        };
        inset.SetResourceReference(Border.BackgroundProperty, "AppCardInsetBrush");
        inset.Child = BuildGraphic(tool);
        return inset;
    }

    private static UIElement BuildGraphic(ToolDefinition tool)
    {
        var accent = ToolCategories.Get(tool.Category).AccentBrush;

        return tool.Id switch
        {
            // VIDEO (15)
            "video-download" => MakeFlowBadges(new[] { "YT", "X", "TT" }, "MP4", "#0067C0"),
            "video-burn-subtitles" => MakeSubtitleGraphic(),
            "video-change-speed" => MakeGaugeGraphic("2x", "0.5x – 4x", "#4F46E5"),
            "video-extract-frames" => MakeFilmstripGraphic("PNG", "#0078D4"),
            "video-record-screen" => MakeScreenRecGraphic(),
            "video-compress" => MakeCompressionGraphic("MOV", "1.4 GB", "MP4", "186 MB", "-87%"),
            "video-convert" => MakeFlowBadges(new[] { "MOV" }, "MP4", "#0067C0"),
            "video-resize" => MakeResizeGraphic("3840×2160", "1920×1080"),
            "video-crop-rotate" => MakeCropGraphic("90°"),
            "video-media-info" => MakeMediaInfoGraphic(),
            "video-trim" => MakeTrimBarGraphic("#EAB308"),
            "video-merge" => MakeFlowBadges(new[] { "1", "2", "3" }, "1+2+3", "#0EA5E9"),
            "video-mute" => MakeAudioWaveGraphic("#64748B", muted: true),
            "video-replace-audio" => MakeFlowBadges(new[] { "MP4", "MP3" }, "MUX", "#8764B8"),
            "video-to-gif" => MakeFlowBadges(new[] { "MP4" }, "GIF", "#EA580C"),

            // AUDIO (5)
            "audio-cleanup" => MakeAudioWaveGraphic("#E11D48"),
            "audio-record" => MakeAudioWaveGraphic("#DC2626"),
            "audio-trim" => MakeTrimBarGraphic("#8764B8"),
            "audio-extract" => MakeFlowBadges(new[] { "MP4" }, "MP3", "#8764B8"),
            "audio-convert" => MakeFlowBadges(new[] { "WAV" }, "MP3", "#8764B8"),

            // IMAGES (13)
            "image-screenshot" => MakeScreenRecGraphic("SNIP"),
            "image-blur-faces" => MakeBlurFaceGraphic(),
            "image-beautify" => MakeBeautifyGraphic(),
            "image-remove-bg" => MakeCheckerCutoutGraphic(),
            "image-convert" => MakeFlowBadges(new[] { "HEIC" }, "JPG", "#0078D4"),
            "image-compress" => MakeCompressionGraphic("PNG", "4.8 MB", "JPG", "640 KB", "-86%"),
            "image-resize" => MakeResizeGraphic("4000 px", "1920 px"),
            "image-rotate" => MakeCropGraphic("↻ 90°"),
            "image-remove-metadata" => MakeExifGraphic(),
            "image-color-picker" => MakeColorPickerGraphic(),
            "image-redact" => MakeRedactDocGraphic(),
            "image-annotate" => MakeAnnotateGraphic(),
            "image-watermark" => MakeWatermarkGraphic(),

            // DOCS (23)
            "doc-scan" => MakeFlowBadges(new[] { "SCAN" }, "PDF", "#107C10"),
            "doc-redact-pdf" => MakeRedactDocGraphic(),
            "doc-fill-forms" => MakeFormGraphic(),
            "doc-ocr-pdf" => MakeFlowBadges(new[] { "SCAN" }, "OCR PDF", "#107C10"),
            "doc-pdf-to-word" => MakeFlowBadges(new[] { "PDF" }, "DOCX", "#2563EB"),
            "doc-sign-pdf" => MakeSignGraphic(),
            "doc-merge-pdf" => MakeFlowBadges(new[] { "1", "2", "3" }, "PDF", "#107C10"),
            "doc-split-pdf" => MakeFlowBadges(new[] { "PDF" }, "1 | 2 | 3", "#107C10"),
            "doc-organize-pdf" => MakePageGridGraphic(),
            "doc-delete-pages" => MakePageGridGraphic(hasDelete: true),
            "doc-extract-pages" => MakePageGridGraphic(hasCheck: true),
            "doc-images-to-pdf" => MakeFlowBadges(new[] { "JPG", "PNG" }, "PDF", "#107C10"),
            "doc-crop-pdf" => MakeCropGraphic("Crop"),
            "doc-compress-pdf" => MakeCompressionGraphic("PDF", "12 MB", "PDF", "1.1 MB", "-91%"),
            "doc-add-password" => MakeBadgeHero("\uE72E", "AES Encrypted", "#107C10"),
            "doc-remove-password" => MakeBadgeHero("\uE785", "Unlocked PDF", "#107C10"),
            "doc-pdf-to-images" => MakeFlowBadges(new[] { "PDF" }, "PNG", "#0078D4"),
            "doc-convert" => MakeFlowBadges(new[] { "DOCX" }, "PDF / HTML", "#107C10"),
            "doc-word-to-pdf" => MakeFlowBadges(new[] { "DOCX" }, "PDF", "#2563EB"),
            "doc-ppt-to-pdf" => MakeFlowBadges(new[] { "PPTX" }, "PDF", "#D83B01"),
            "doc-excel-to-pdf" => MakeFlowBadges(new[] { "XLSX" }, "PDF", "#107C10"),
            "doc-webpage-to-pdf" => MakeFlowBadges(new[] { "URL" }, "PDF", "#0078D4"),
            "doc-markdown-to-pdf" => MakeFlowBadges(new[] { ".MD" }, "PDF", "#334155"),

            // TEXT & SPEECH (9)
            "text-transcribe" => MakeTranscriptLinesGraphic(),
            "text-summarize" => MakeRedactDocGraphic(isBullets: true),
            "text-extract-ocr" => MakeFlowBadges(new[] { "IMG" }, "TEXT", "#038387"),
            "text-capture-screen" => MakeScreenRecGraphic("OCR"),
            "text-translate" => MakeFlowBadges(new[] { "EN" }, "ES / FR", "#038387"),
            "text-to-speech" => MakeAudioWaveGraphic("#038387"),
            "text-ask-doc" => MakeBadgeHero("\uE8BD", "Ask PDF + Citations", "#038387"),
            "text-word-counter" => MakeStatHero("1,420", "words · 6 min read"),
            "text-case-converter" => MakeFlowBadges(new[] { "abc" }, "camelCase", "#038387"),

            // FILES (5)
            "file-qr-code" => MakeQrGraphic(),
            "file-batch-rename" => MakeBatchRenameGraphic(),
            "file-find-duplicates" => MakeFlowBadges(new[] { "A", "A" }, "SHA-256", "#CA5010"),
            "file-zip-unzip" => MakeFlowBadges(new[] { "RAR / 7Z" }, "UNZIP", "#CA5010"),
            "file-organize-downloads" => MakeFlowBadges(new[] { "DL" }, "Sorted", "#CA5010"),

            // WINDOWS (18)
            "win-network-speed" => MakeGaugeGraphic("148", "Mbps", "#0891B2"),
            "win-clipboard-history" => MakeBadgeHero("\uE77F", "Pinned & History", "#4F6BED"),
            "win-storage-explorer" => MakeStorageBarsGraphic(),
            "win-wifi-password" => MakeQrGraphic("Wi-Fi QR"),
            "win-disk-speed" => MakeGaugeGraphic("3.4", "GB/s", "#4F6BED"),
            "win-battery-health" => MakeBatteryGraphic(),
            "win-keep-awake" => MakeStatHero("0:59:42", "Sleep paused"),
            "win-uninstall-app" => MakeFlowBadges(new[] { "APP", "Cache" }, "Clean", "#DC2626"),
            "win-presentation-mode" => MakeToggleListGraphic(new[] { ("Hide Icons", true), ("Keep Awake", true) }),
            "win-clean-keyboard" => MakeKeyboardGraphic(),
            "win-dead-pixel" => MakeDeadPixelGraphic(),
            "win-eject-disks" => MakeFlowBadges(new[] { "USB D:", "SD E:" }, "Eject", "#107C10"),
            "win-startup-items" => MakeToggleListGraphic(new[] { ("Updater", true), ("Helper", false) }),
            "win-unblock-files" => MakeBadgeHero("\uE785", "Unblock Zone.Id", "#107C10"),
            "win-reset-permissions" => MakeToggleListGraphic(new[] { ("Camera", true), ("Mic", true) }),
            "win-hidden-settings" => MakeToggleListGraphic(new[] { ("Extensions", true), ("Seconds", true) }),
            "win-display-control" => MakeStatHero("85%", "DDC/CI Brightness"),
            "win-mouse-fixes" => MakeToggleListGraphic(new[] { ("Natural Scroll", true), ("No Accel", true) }),

            // DEVELOPER (14)
            "dev-json" => MakeCodePreview("{\n  \"ok\": true,\n  \"tools\": 102\n}", "#107C10"),
            "dev-base64" => MakeFlowBadges(new[] { "Hello" }, "SGVsbG8=", "#18181B"),
            "dev-hash" => MakeCodePreview("SHA-256\n2cf24dba5fb0a30e...", "#107C10"),
            "dev-uuid" => MakeCodePreview("01939a4b-7c21-7000\n-8a42-9c0d6e3f1a10", "#4F6BED"),
            "dev-jwt" => MakeJwtGraphic(),
            "dev-timestamp" => MakeFlowBadges(new[] { "1765929600" }, "ISO-8601", "#6B69D6"),
            "dev-diff" => MakeDiffGraphic(),
            "dev-regex" => MakeCodePreview("/(\\d{4})-(\\d{2})/i\n2 matches", "#D97706"),
            "dev-clean-links" => MakeFlowBadges(new[] { "?utm=..." }, "Clean URL", "#107C10"),
            "dev-coord-picker" => MakeStatHero("X:1420 Y:680", "Normalized 0.74, 0.63"),
            "dev-unicode" => MakeCodePreview("U+200B  Zero-Width\nUTF-8: E2 80 8B", "#DC2626"),
            "dev-lorem" => MakeRedactDocGraphic(isBullets: true),
            "dev-password" => MakeCodePreview("k9#Px!mQ4@zL8w\n131 bits entropy", "#107C10"),
            "dev-csv-json" => MakeFlowBadges(new[] { "CSV" }, "JSON", "#6B69D6"),

            _ => MakeBadgeHero(tool.IconGlyph, tool.Category.ToString(), ToolCategories.Get(tool.Category).AccentHex)
        };
    }

    private static Brush Hex(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    private static Border Pill(string text, string bgHex, string fgHex = "#FFFFFF", double fontSize = 10)
    {
        return new Border
        {
            Background = Hex(bgHex),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                Foreground = Hex(fgHex),
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold
            }
        };
    }

    private static UIElement MakeFlowBadges(string[] left, string right, string accentHex)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var l in left)
        {
            var b = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(2) };
            b.SetResourceReference(Border.BackgroundProperty, "AppCardBrush");
            var t = new TextBlock { Text = l, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
            t.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
            b.Child = t;
            leftStack.Children.Add(b);
        }
        row.Children.Add(leftStack);

        var arr = new TextBlock { Text = " → ", FontSize = 13, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        arr.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        row.Children.Add(arr);
        row.Children.Add(Pill(right, accentHex));
        return row;
    }

    private static UIElement MakeCompressionGraphic(string srcExt, string srcSize, string dstExt, string dstSize, string pct)
    {
        var grid = new Grid();
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        Border FileCard(string ext, string sz, bool dark)
        {
            var b = new Border
            {
                Width = 48, Height = 58, CornerRadius = new CornerRadius(6), Padding = new Thickness(5),
                Background = dark ? Hex("#18181B") : Brushes.White,
                BorderBrush = Hex("#D4D4D8"), BorderThickness = new Thickness(1)
            };
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            st.Children.Add(new TextBlock { Text = ext, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = dark ? Brushes.White : Hex("#18181B") });
            st.Children.Add(new TextBlock { Text = sz, FontSize = 8.5, Foreground = Hex("#71717A"), Margin = new Thickness(0, 2, 0, 0) });
            b.Child = st;
            return b;
        }

        row.Children.Add(FileCard(srcExt, srcSize, false));
        row.Children.Add(Pill(pct, "#4F46E5"));
        row.Children.Add(FileCard(dstExt, dstSize, true));
        grid.Children.Add(row);
        return grid;
    }

    private static UIElement MakeGaugeGraphic(string bigVal, string sub, string hex)
    {
        var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var path = new System.Windows.Shapes.Path
        {
            Stroke = Hex(hex),
            StrokeThickness = 6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = Geometry.Parse("M 10,58 A 34,34 0 1 1 66,58"),
            Width = 76, Height = 68
        };
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        var v = new TextBlock { Text = bigVal, FontSize = 16, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        v.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        var s = new TextBlock { Text = sub, FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center };
        s.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        st.Children.Add(v); st.Children.Add(s);
        g.Children.Add(path); g.Children.Add(st);
        return g;
    }

    private static UIElement MakeAudioWaveGraphic(string hex, bool muted = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        int[] heights = { 12, 26, 40, 22, 48, 34, 52, 24, 38, 18, 44, 28, 16 };
        foreach (var h in heights)
        {
            row.Children.Add(new Border
            {
                Width = 4, Height = h, CornerRadius = new CornerRadius(2),
                Background = Hex(hex), Opacity = muted ? 0.4 : 0.9,
                Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center
            });
        }
        if (muted)
        {
            var g = new Grid();
            g.Children.Add(row);
            var p = Pill("Muted", "#3F3F46");
            p.HorizontalAlignment = HorizontalAlignment.Center;
            p.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(p);
            return g;
        }
        return row;
    }

    private static UIElement MakeTrimBarGraphic(string hex)
    {
        var b = new Border
        {
            Width = 148, Height = 36, CornerRadius = new CornerRadius(7),
            Background = Hex("#27272A"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var sel = new Border
        {
            Width = 82, Height = 36, CornerRadius = new CornerRadius(5),
            BorderBrush = Hex(hex), BorderThickness = new Thickness(3),
            Background = new SolidColorBrush(Color.FromArgb(45, 250, 204, 21)),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        b.Child = sel;
        return b;
    }

    private static UIElement MakeFilmstripGraphic(string badge, string hex)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < 3; i++)
        {
            row.Children.Add(new Border
            {
                Width = 36, Height = 28, CornerRadius = new CornerRadius(4),
                Background = Hex(i == 1 ? "#0EA5E9" : "#334155"), Margin = new Thickness(2)
            });
        }
        row.Children.Add(Pill(badge, hex));
        return row;
    }

    private static UIElement MakeSubtitleGraphic()
    {
        var card = new Border { Width = 140, Height = 72, CornerRadius = new CornerRadius(8), Background = Hex("#334155"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var pill = Pill("Welcome to the video", "#18181B");
        pill.VerticalAlignment = VerticalAlignment.Bottom;
        pill.HorizontalAlignment = HorizontalAlignment.Center;
        pill.Margin = new Thickness(0, 0, 0, 8);
        card.Child = pill;
        return card;
    }

    private static UIElement MakeScreenRecGraphic(string badge = "REC 60fps")
    {
        var outer = new Border
        {
            Width = 142, Height = 74, CornerRadius = new CornerRadius(6),
            BorderBrush = Hex("#0078D4"), BorderThickness = new Thickness(1.5),
            Background = new SolidColorBrush(Color.FromArgb(22, 0, 120, 212)),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var p = Pill(badge, badge.StartsWith("REC") ? "#DC2626" : "#0078D4");
        p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center;
        outer.Child = p;
        return outer;
    }

    private static UIElement MakeResizeGraphic(string from, string to)
    {
        var outer = new Border
        {
            Width = 136, Height = 72, CornerRadius = new CornerRadius(6),
            BorderBrush = Hex("#94A3B8"), BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(6)
        };
        var inner = new Border
        {
            Width = 86, Height = 42, CornerRadius = new CornerRadius(4),
            Background = Hex("#0078D4"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Child = new TextBlock { Text = to, FontSize = 9, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        outer.Child = inner;
        return outer;
    }

    private static UIElement MakeCropGraphic(string label)
    {
        var outer = new Border
        {
            Width = 110, Height = 68, CornerRadius = new CornerRadius(6),
            Background = Hex("#334155"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var crop = new Border
        {
            Width = 64, Height = 48, BorderBrush = Brushes.White, BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = label, Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        outer.Child = crop;
        return outer;
    }

    private static UIElement MakeMediaInfoGraphic() =>
        MakeCodePreview("Codec   H.264\nSize    1920×1080\nBitrate 24 Mbps", "#0078D4");

    private static UIElement MakeBlurFaceGraphic()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var face = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Hex("#94A3B8"), Margin = new Thickness(4) };
        row.Children.Add(face);
        row.Children.Add(Pill("Blurred", "#0078D4"));
        return row;
    }

    private static UIElement MakeBeautifyGraphic()
    {
        var bg = new Border
        {
            Width = 140, Height = 76, CornerRadius = new CornerRadius(8),
            Background = new LinearGradientBrush(Color.FromRgb(0, 120, 212), Color.FromRgb(0, 183, 195), 45),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12)
        };
        bg.Child = new Border { CornerRadius = new CornerRadius(5), Background = Brushes.White };
        return bg;
    }

    private static UIElement MakeCheckerCutoutGraphic()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b1 = new Border { Width = 46, Height = 56, CornerRadius = new CornerRadius(6), Background = Hex("#38BDF8"), Child = new Ellipse { Width = 22, Height = 22, Fill = Hex("#0F172A") } };
        var arr = new TextBlock { Text = " → ", FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        arr.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        var b2 = new Border { Width = 46, Height = 56, CornerRadius = new CornerRadius(6), BorderBrush = Hex("#CBD5E1"), BorderThickness = new Thickness(1), Background = Brushes.White, Child = new Ellipse { Width = 22, Height = 22, Fill = Hex("#0F172A") } };
        row.Children.Add(b1); row.Children.Add(arr); row.Children.Add(b2);
        return row;
    }

    private static UIElement MakeExifGraphic() =>
        MakeCodePreview("GPS   Removed\nEXIF  Stripped\n✓ Clean", "#107C10");

    private static UIElement MakeColorPickerGraphic()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = Hex("#0067C0"), Margin = new Thickness(0, 0, 8, 0) });
        row.Children.Add(Pill("#0067C0", "#18181B"));
        return row;
    }

    private static UIElement MakeAnnotateGraphic()
    {
        var b = new Border { Width = 130, Height = 70, CornerRadius = new CornerRadius(6), Background = Brushes.White, BorderBrush = Hex("#E4E4E8"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Pill("1", "#DC2626"));
        row.Children.Add(new Border { Width = 46, Height = 24, BorderBrush = Hex("#DC2626"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3), Margin = new Thickness(4, 0, 0, 0) });
        b.Child = row;
        return b;
    }

    private static UIElement MakeWatermarkGraphic()
    {
        var b = new Border { Width = 130, Height = 70, CornerRadius = new CornerRadius(6), Background = Hex("#334155"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var t = new TextBlock { Text = "© SAMPLE", Foreground = Brushes.White, Opacity = 0.55, FontWeight = FontWeights.Bold, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new RotateTransform(-15, 30, 10) };
        b.Child = t;
        return b;
    }

    private static UIElement MakeRedactDocGraphic(bool isBullets = false)
    {
        var doc = new Border { Width = 110, Height = 74, CornerRadius = new CornerRadius(6), Background = Brushes.White, BorderBrush = Hex("#E4E4E8"), BorderThickness = new Thickness(1), Padding = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        st.Children.Add(new Border { Height = 6, Width = 76, CornerRadius = new CornerRadius(3), Background = isBullets ? Hex("#038387") : Hex("#CBD5E1"), Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Left });
        st.Children.Add(new Border { Height = 7, Width = 54, CornerRadius = new CornerRadius(3), Background = isBullets ? Hex("#94A3B8") : Hex("#18181B"), Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Left });
        st.Children.Add(new Border { Height = 7, Width = 68, CornerRadius = new CornerRadius(3), Background = isBullets ? Hex("#94A3B8") : Hex("#18181B"), Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Left });
        doc.Child = st;
        return doc;
    }

    private static UIElement MakeFormGraphic()
    {
        var b = new Border { Width = 128, Height = 72, CornerRadius = new CornerRadius(6), Background = Brushes.White, BorderBrush = Hex("#E4E4E8"), BorderThickness = new Thickness(1), Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var st = new StackPanel();
        var p = Pill("FLATTEN", "#DC2626", "#FFFFFF", 8.5); p.HorizontalAlignment = HorizontalAlignment.Right;
        st.Children.Add(p);
        st.Children.Add(new Border { Height = 16, CornerRadius = new CornerRadius(4), Background = Hex("#FEE2E2"), Margin = new Thickness(0, 6, 0, 0) });
        b.Child = st;
        return b;
    }

    private static UIElement MakeSignGraphic()
    {
        var b = new Border { Width = 132, Height = 68, CornerRadius = new CornerRadius(6), Background = Brushes.White, BorderBrush = Hex("#E4E4E8"), BorderThickness = new Thickness(1), Padding = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        row.Children.Add(Pill("Sign here", "#E0F2FE", "#0369A1", 9.5));
        row.Children.Add(new TextBlock { Text = "  Ada L.", FontFamily = new FontFamily("Segoe Script"), FontSize = 15, Foreground = Hex("#0284C7"), VerticalAlignment = VerticalAlignment.Center });
        b.Child = row;
        return b;
    }

    private static UIElement MakePageGridGraphic(bool hasDelete = false, bool hasCheck = false)
    {
        var wp = new WrapPanel { Width = 114, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 1; i <= 6; i++)
        {
            var pg = new Border
            {
                Width = 30, Height = 34, CornerRadius = new CornerRadius(4), Margin = new Thickness(3),
                Background = Brushes.White,
                BorderBrush = hasCheck && i <= 3 ? Hex("#0078D4") : hasDelete && i == 2 ? Hex("#DC2626") : Hex("#CBD5E1"),
                BorderThickness = new Thickness(hasCheck && i <= 3 || hasDelete && i == 2 ? 2 : 1),
                Child = new TextBlock { Text = i.ToString(), FontSize = 9.5, Foreground = Hex("#52525B"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            wp.Children.Add(pg);
        }
        return wp;
    }

    private static UIElement MakeTranscriptLinesGraphic()
    {
        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (t, l) in new[] { ("0:00", "Thanks for joining."), ("0:03", "Project is live.") })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(Pill(t, "#E4E4E7", "#18181B", 9));
            var txt = new TextBlock { Text = " " + l, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            txt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
            row.Children.Add(txt);
            st.Children.Add(row);
        }
        return st;
    }

    private static UIElement MakeQrGraphic(string? label = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var qr = new Grid { Width = 54, Height = 54, Background = Brushes.White };
        var wp = new UniformGrid { Rows = 5, Columns = 5, Margin = new Thickness(5) };
        int[] pattern = { 1,1,0,1,1, 1,0,1,0,1, 0,1,1,1,0, 1,0,1,0,1, 1,1,0,1,1 };
        foreach (int v in pattern)
            wp.Children.Add(new Border { Background = v == 1 ? Brushes.Black : Brushes.White, Margin = new Thickness(0.8) });
        qr.Children.Add(wp);
        row.Children.Add(qr);
        if (!string.IsNullOrEmpty(label)) row.Children.Add(Pill(label, "#18181B"));
        return row;
    }

    private static UIElement MakeBatchRenameGraphic()
    {
        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (int i in new[] { 1, 2 })
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            r.Children.Add(Pill($"IMG_0{i}.JPG", "#FFFFFF", "#18181B", 9));
            r.Children.Add(Pill($"Trip-0{i}.jpg", "#18181B", "#60CDFF", 9));
            st.Children.Add(r);
        }
        return st;
    }

    private static UIElement MakeStorageBarsGraphic()
    {
        var st = new StackPanel { Width = 148, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (lbl, w) in new[] { ("Apps", 105.0), ("Temp", 68.0), ("Media", 44.0) })
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            var t = new TextBlock { Text = lbl, Width = 40, FontSize = 9.5 };
            t.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
            r.Children.Add(t);
            r.Children.Add(new Border { Width = w, Height = 8, CornerRadius = new CornerRadius(4), Background = Hex("#0EA5E9"), VerticalAlignment = VerticalAlignment.Center });
            st.Children.Add(r);
        }
        return st;
    }

    private static UIElement MakeBatteryGraphic()
    {
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var shell = new Border { Width = 86, Height = 32, CornerRadius = new CornerRadius(6), BorderBrush = Hex("#94A3B8"), BorderThickness = new Thickness(1.5), Padding = new Thickness(3) };
        shell.Child = new Border { Width = 66, CornerRadius = new CornerRadius(3), Background = Hex("#22C55E"), HorizontalAlignment = HorizontalAlignment.Left };
        st.Children.Add(shell);
        var txt = new TextBlock { Text = "86% · Normal", FontSize = 10, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) };
        txt.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        st.Children.Add(txt);
        return st;
    }

    private static UIElement MakeToggleListGraphic((string Name, bool On)[] items)
    {
        var st = new StackPanel { Width = 146, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (name, on) in items)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var track = new Border { Width = 28, Height = 15, CornerRadius = new CornerRadius(7.5), Background = on ? Hex("#0EA5E9") : Hex("#CBD5E1"), Padding = new Thickness(2) };
            track.Child = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(5.5), Background = Brushes.White, HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            DockPanel.SetDock(track, Dock.Right);
            row.Children.Add(track);
            var lbl = new TextBlock { Text = name, FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
            row.Children.Add(lbl);
            st.Children.Add(row);
        }
        return st;
    }

    private static UIElement MakeKeyboardGraphic()
    {
        var wp = new WrapPanel { Width = 132, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in new[] { "Q", "W", "E", "R", "A", "S", "D", "F" })
        {
            wp.Children.Add(new Border
            {
                Width = 26, Height = 24, CornerRadius = new CornerRadius(4), Margin = new Thickness(2),
                Background = Brushes.White, BorderBrush = Hex("#D4D4D8"), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = k, FontSize = 10, Foreground = Hex("#18181B"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
        }
        return wp;
    }

    private static UIElement MakeDeadPixelGraphic()
    {
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        st.Children.Add(new Border
        {
            Width = 96, Height = 54, CornerRadius = new CornerRadius(6),
            Background = Hex("#22C55E"), BorderBrush = Hex("#18181B"), BorderThickness = new Thickness(3)
        });
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) };
        foreach (var c in new[] { "#18181B", "#FFFFFF", "#EF4444", "#22C55E", "#3B82F6" })
            dots.Children.Add(new Border { Width = 12, Height = 8, CornerRadius = new CornerRadius(2), Background = Hex(c), Margin = new Thickness(2, 0, 2, 0) });
        st.Children.Add(dots);
        return st;
    }

    private static UIElement MakeJwtGraphic()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Pill("hdr", "#DC2626"));
        row.Children.Add(Pill("payload", "#7C3AED"));
        row.Children.Add(Pill("sig", "#0284C7"));
        return row;
    }

    private static UIElement MakeDiffGraphic()
    {
        var st = new StackPanel { Width = 148, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        st.Children.Add(new Border { Background = Hex("#FEE2E2"), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 2, 0, 2), Child = new TextBlock { Text = "- return null;", FontSize = 9.5, Foreground = Hex("#991B1B"), FontFamily = new FontFamily("Consolas") } });
        st.Children.Add(new Border { Background = Hex("#DCFCE7"), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 2, 0, 2), Child = new TextBlock { Text = "+ return result;", FontSize = 9.5, Foreground = Hex("#166534"), FontFamily = new FontFamily("Consolas") } });
        return st;
    }

    private static UIElement MakeCodePreview(string code, string accentHex)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 6, 8, 6),
            BorderBrush = Hex(accentHex), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        b.SetResourceReference(Border.BackgroundProperty, "AppCardBrush");
        var t = new TextBlock { Text = code, FontSize = 9.5, FontFamily = new FontFamily("Cascadia Mono, Consolas") };
        t.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        b.Child = t;
        return b;
    }

    private static UIElement MakeStatHero(string big, string sub)
    {
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new TextBlock { Text = big, FontSize = 18, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
        b.SetResourceReference(TextBlock.ForegroundProperty, "AppTextPrimaryBrush");
        var s = new TextBlock { Text = sub, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
        s.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        st.Children.Add(b); st.Children.Add(s);
        return st;
    }

    private static UIElement MakeBadgeHero(string glyph, string label, string hex)
    {
        var st = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var box = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(10),
            Background = Brushes.White, BorderBrush = Hex("#E4E4E8"), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var ico = new TextBlock { Text = glyph, FontSize = 19, Foreground = Hex(hex), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ico.SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
        box.Child = ico;
        st.Children.Add(box);
        var lbl = new TextBlock { Text = label, FontSize = 10, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "AppTextSecondaryBrush");
        st.Children.Add(lbl);
        return st;
    }
}
