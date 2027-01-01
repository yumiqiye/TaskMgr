// TaskMgr — 仿 Windows 11 任务管理器
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace TaskMgr;

// 新增页面共用绘制工具：矢量图标、仿 Fluent 字形、应用图标缓存与中英文混排文本
internal static class UiKit
{
    private static readonly Dictionary<string, Image?> IconCache = new(StringComparer.OrdinalIgnoreCase);
    private static string? _glyphFamily;

    public static readonly StringFormat SfLeft = new(StringFormat.GenericTypographic)
    {
        Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
    };
    public static readonly StringFormat SfRight = new(StringFormat.GenericTypographic)
    {
        Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
    };
    public static readonly StringFormat SfCenter = new(StringFormat.GenericTypographic)
    {
        Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
    };

    // 与进程页一致的正文纯黑（浅色）/ 白色（深色）
    public static Color RowText => T.Dark ? T.Text : Color.Black;

    public static string GlyphFamily()
    {
        if (_glyphFamily != null) return _glyphFamily;
        foreach (var fam in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
        {
            try { using var ff = new FontFamily(fam); _glyphFamily = fam; break; }
            catch { }
        }
        return _glyphFamily ??= "Segoe UI Symbol";
    }

    // 按字形路径填充绘制，避免字体自身度量造成的上下偏移
    public static void DrawGlyph(Graphics g, string glyph, float cxDip, float cyDip, float sizeDip, Color color)
    {
        if (string.IsNullOrEmpty(glyph)) return;
        try
        {
            using var ff = new FontFamily(GlyphFamily());
            using var sf = new StringFormat(StringFormat.GenericTypographic);
            using var path = new GraphicsPath();
            path.AddString(glyph, ff, (int)FontStyle.Regular, T.Q(sizeDip), new PointF(0, 0), sf);
            var b = path.GetBounds();
            if (b.Width <= 0 || b.Height <= 0) return;
            float tx = T.Q(cxDip) - (b.Left + b.Width / 2f);
            float ty = T.Q(cyDip) - (b.Top + b.Height / 2f);
            using var m = new Matrix();
            m.Translate(tx, ty);
            path.Transform(m);
            var oldS = g.SmoothingMode;
            var oldP = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var br = new SolidBrush(color)) g.FillPath(br, path);
            g.SmoothingMode = oldS;
            g.PixelOffsetMode = oldP;
        }
        catch { }
    }

    public static void DrawText(Graphics g, string text, Font f, Color color, RectangleF rect, StringFormat sf)
    {
        if (string.IsNullOrEmpty(text)) return;
        using var br = new SolidBrush(color);
        g.DrawString(text, f, br, rect, sf);
    }

    // 中英文分段取字体绘制（西文 Segoe UI，中文 Microsoft YaHei UI）
    public static void DrawMixed(Graphics g, string text, Font lat, Font cjk, Color color, RectangleF rect, StringAlignment align = StringAlignment.Near)
    {
        if (string.IsNullOrEmpty(text)) return;
        var runs = SplitRuns(text, lat, cjk);
        using var sfMeasure = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap };
        float total = 0f;
        foreach (var run in runs) total += g.MeasureString(run.s, run.f, PointF.Empty, sfMeasure).Width;
        if (total > rect.Width)
        {
            using var br0 = new SolidBrush(color);
            g.DrawString(text, lat, br0, rect, align == StringAlignment.Far ? SfRight : align == StringAlignment.Center ? SfCenter : SfLeft);
            return;
        }
        float x = align switch
        {
            StringAlignment.Far => rect.Right - total,
            StringAlignment.Center => rect.X + (rect.Width - total) / 2f,
            _ => rect.X
        };
        using var br = new SolidBrush(color);
        foreach (var run in runs)
        {
            float w = g.MeasureString(run.s, run.f, PointF.Empty, sfMeasure).Width;
            using var sf = new StringFormat(SfLeft) { Alignment = align };
            g.DrawString(run.s, run.f, br, new RectangleF(x, rect.Y, w + 4f, rect.Height), SfLeft);
            x += w;
        }
    }

    private static List<(string s, Font f)> SplitRuns(string text, Font lat, Font cjk)
    {
        var runs = new List<(string s, Font f)>();
        int i = 0;
        while (i < text.Length)
        {
            bool isCjk = text[i] >= 0x2E80;
            int j = i + 1;
            while (j < text.Length && (text[j] >= 0x2E80) == isCjk) j++;
            runs.Add((text.Substring(i, j - i), isCjk ? cjk : lat));
            i = j;
        }
        return runs;
    }

    public static float MeasureDip(Graphics g, string text, Font f)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        return g.MeasureString(text, f, 10000, StringFormat.GenericTypographic).Width / Math.Max(0.01f, T.Scale);
    }

    public static void RoundRect(Graphics g, RectangleF r, float radius)
    {
        using var path = RoundPath(r, radius);
        using var br = new SolidBrush(T.Card);
        g.FillPath(br, path);
    }

    public static GraphicsPath RoundPath(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
        if (d <= 1.01f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, RectangleF r, float radius, Color fill)
    {
        using var path = RoundPath(r, radius);
        using var br = new SolidBrush(fill);
        g.FillPath(br, path);
    }

    public static void StrokeRound(Graphics g, RectangleF r, float radius, Color stroke, float width = 1f)
    {
        using var path = RoundPath(r, radius);
        using var pen = new Pen(stroke, Math.Max(1f, T.Q(width)));
        g.DrawPath(pen, path);
    }

    // 把行图标画进 r（16 DIP）；key 特殊图标或应用可执行文件图标，找不到时用 glyph/fallback 色块
    public static void DrawIcon(Graphics g, string? key, string? glyph, Color fallback, Rectangle r)
    {
        key ??= "";
        if (key == "generic" || key == "userapp")
        {
            if (string.IsNullOrEmpty(glyph) || key == "userapp") { DrawGenericIcon(g, r); return; }
        }
        switch (key)
        {
            case "user":
            {
                var oldS = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = fallback.IsEmpty ? Color.FromArgb(0, 120, 212) : fallback;
                using (var br = new SolidBrush(bg))
                    g.FillEllipse(br, new RectangleF(r.X + r.Width * 0.06f, r.Y + r.Height * 0.06f, r.Width * 0.88f, r.Height * 0.88f));
                DrawGlyph(g, "\uE77B", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, r.Height * 0.58f / T.Scale, Color.White);
                g.SmoothingMode = oldS;
                return;
            }
            case "service": DrawServiceIcon(g, r); return;
            case "search": DrawGlyph(g, "\uE721", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 13f, Color.FromArgb(107, 107, 107)); return;
            case "settings": DrawGlyph(g, "\uE713", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(108, 108, 108)); return;
            case "shield":
                DrawGlyph(g, "\uEA18", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 15.5f, Color.FromArgb(0, 120, 212));
                return;
            case "onedrive": DrawGlyph(g, "\uE753", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "store": DrawGlyph(g, "\uE719", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "photos": DrawGlyph(g, "\uE91B", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "xbox": DrawGlyph(g, "\uE7FC", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 15f, Color.FromArgb(16, 124, 16)); return;
            case "calc": DrawGlyph(g, "\uE8EF", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "notepad": DrawGlyph(g, "\uE70B", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "clock": DrawGlyph(g, "\uE823", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
            case "paint": DrawGlyph(g, "\uE790", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, 14.5f, Color.FromArgb(0, 120, 212)); return;
        }
        var img = GetIcon(key);
        if (img != null)
        {
            var old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, r);
            g.InterpolationMode = old;
            return;
        }
        if (!string.IsNullOrEmpty(glyph) && glyph.Length == 1 && glyph[0] >= 0xE000)
        {
            DrawGlyph(g, glyph, (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, r.Height * 0.72f / T.Scale, fallback);
            return;
        }
        if (string.IsNullOrEmpty(glyph))
        {
            var brand = key switch
            {
                "edge" => ("e", Color.FromArgb(0, 120, 212)),
                "steam" => ("S", Color.FromArgb(27, 40, 56)),
                "wechat" => ("W", Color.FromArgb(7, 193, 96)),
                "vscode" => ("VS", Color.FromArgb(0, 122, 204)),
                "obs" => ("OBS", Color.FromArgb(48, 48, 48)),
                "premiere" => ("Pr", Color.FromArgb(47, 0, 110)),
                "terminal" => (">_", Color.FromArgb(24, 24, 24)),
                "nvidia" => ("NV", Color.FromArgb(118, 185, 0)),
                "amd" => ("AMD", Color.FromArgb(220, 40, 32)),
                "doubao" => ("D", Color.FromArgb(0, 120, 212)),
                "explorer" => ("E", Color.FromArgb(240, 190, 60)),
                _ => (null, Color.Empty)
            };
            if (brand.Item1 != null)
            {
                DrawFallbackTile(g, brand.Item1, brand.Item2, r);
                return;
            }
        }
        DrawFallbackTile(g, glyph, fallback, r);
    }

    private static void DrawFallbackTile(Graphics g, string? glyph, Color color, Rectangle r)
    {
        float rad = Math.Max(2f, r.Width * 0.18f);
        using var path = new GraphicsPath();
        float d = rad * 2f;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using (var br = new SolidBrush(color)) g.FillPath(br, path);
        if (!string.IsNullOrEmpty(glyph) && glyph.Length == 1 && glyph[0] >= 0xE000)
        {
            DrawGlyph(g, glyph, (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, r.Height * 0.7f / T.Scale, Color.White);
            return;
        }
        string txt = string.IsNullOrEmpty(glyph) ? "?" : glyph;
        using var sf = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap
        };
        using var tb = new SolidBrush(Color.White);
        using var f = T.Make(T.FamLatinSemi, txt.Length >= 3 ? 5.2f : txt.Length == 2 ? 7f : 9f);
        g.DrawString(txt, f, tb, new RectangleF(r.X, r.Y, r.Width, r.Height), sf);
    }

    private static void DrawGenericIcon(Graphics g, Rectangle r)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        float wx = x + w * 0.06f, wy = y + h * 0.14f, ww = w * 0.88f, wh = h * 0.72f;
        using (var body = new SolidBrush(Color.FromArgb(248, 248, 248))) g.FillRectangle(body, wx, wy, ww, wh);
        float th = h * 0.19f;
        using (var bar = new SolidBrush(Color.FromArgb(154, 154, 154))) g.FillRectangle(bar, wx + 1, wy + 1, ww - 1, th);
        float bw = ww * 0.055f, gap = ww * 0.025f, bx = wx + ww - 3 * bw - 3 * gap;
        using (var b = new SolidBrush(Color.FromArgb(232, 232, 232)))
            for (int i = 0; i < 3; i++) g.FillRectangle(b, bx + i * (bw + gap), wy + th * 0.32f, bw, th * 0.36f);
        using (var frame = new Pen(Color.FromArgb(123, 123, 123), Math.Max(1f, T.Q(1.1f))))
            g.DrawRectangle(frame, wx, wy, ww, wh);
        float blue = ww * 0.40f;
        float bx0 = wx + (ww - blue) / 2f;
        float by0 = wy + th + (wh - th - blue) / 2f - h * 0.03f;
        using (var bb = new LinearGradientBrush(new RectangleF(bx0, by0, blue, blue),
                   Color.FromArgb(24, 134, 210), Color.FromArgb(0, 102, 184), 90f))
            g.FillRectangle(bb, bx0, by0, blue, blue);
        using (var line = new Pen(Color.FromArgb(148, 148, 148), Math.Max(1f, T.Q(1.0f))))
        {
            float lx = wx + ww * 0.07f, lw = ww * 0.17f;
            for (int i = 0; i < 4; i++)
            {
                float ly = wy + th + (wh - th) * (0.16f + i * 0.21f);
                g.DrawLine(line, lx, ly, lx + lw, ly);
            }
            float rx = wx + ww * 0.76f, rw = ww * 0.17f;
            for (int i = 0; i < 3; i++)
            {
                float ly = wy + th + (wh - th) * (0.20f + i * 0.28f);
                g.DrawLine(line, rx, ly, rx + rw, ly);
            }
        }
        g.SmoothingMode = oldS;
    }

    private static void DrawServiceIcon(Graphics g, Rectangle r)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        float d = Math.Max(2f, r.Width * 0.24f);
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using (var br = new LinearGradientBrush(new RectangleF(r.X, r.Y, r.Width, r.Height),
                   Color.FromArgb(203, 232, 247), Color.FromArgb(150, 204, 232), 90f))
            g.FillPath(br, path);
        DrawGlyph(g, "\uE713", (r.X + r.Width / 2f) / T.Scale, (r.Y + r.Height / 2f) / T.Scale, r.Height * 0.56f / T.Scale, Color.FromArgb(255, 255, 255));
        g.SmoothingMode = oldS;
    }

    public static Image? GetIcon(string key)
    {
        if (IconCache.TryGetValue(key, out var cached)) return cached;
        Image? img = null;
        try
        {
            if (key == "taskmgr") img = MainForm.Res("app-icon");
            else
            {
                string? path = key switch
                {
                    "edge" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe")),
                    "explorer" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")),
                    "vscode" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\Code.exe")),
                    "steam" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steam.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Steam\steam.exe")),
                    "wechat" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tencent\WeChat\WeChat.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Tencent\WeChat\WeChat.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tencent\Weixin\Weixin.exe")),
                    "obs" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"obs-studio\bin\64bit\obs64.exe")),
                    "premiere" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Adobe\Adobe Premiere Pro 2025\Adobe Premiere Pro.exe")),
                    "terminal" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\WindowsTerminal.exe")),
                    "nvidia" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe")),
                    "amd" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"amdfendrsr.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"AMD\CNext\CNext\RadeonSoftware.exe")),
                    "wallpaper" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe")),
                    "everything" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Everything\Everything.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Everything\Everything.exe")),
                    "onedrive" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\OneDrive\OneDrive.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft OneDrive\OneDrive.exe")),
                    "armoury" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"ASUS\ARMOURY CRATE Lite Service\ArmouryCrate.UserSessionHelper.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"ASUS\ArmouryCrate\ArmouryCrate.exe")),
                    "doubao" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Doubao\Application\Doubao.exe")),
                    _ => null
                };
                if (!string.IsNullOrEmpty(path))
                {
                    using var ico = Icon.ExtractAssociatedIcon(path);
                    if (ico != null) img = ico.ToBitmap();
                }
            }
        }
        catch { img = null; }
        IconCache[key] = img;
        return img;
    }

    private static string? FirstFile(params string[] paths)
    {
        foreach (var p in paths) { try { if (File.Exists(p)) return p; } catch { } }
        return null;
    }
}
