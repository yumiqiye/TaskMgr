// TaskMgr — 仿 Windows 11 任务管理器
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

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

    private static void DrawImageInRect(Graphics g, Image img, Rectangle r)
    {
        var old = g.InterpolationMode;
        var oldP = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(img, r);
        g.InterpolationMode = old;
        g.PixelOffsetMode = oldP;
    }

    // 把行图标画进 r（16 DIP）；key 特殊图标或应用可执行文件图标，找不到时用 glyph/fallback 色块
    public static void DrawIcon(Graphics g, string? key, string? glyph, Color fallback, Rectangle r)
    {
        key ??= "";
        if (key == "user")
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
        if (key == "generic" || key == "userapp" || key == "service")
        {
            var gimg = GetIcon(key);
            if (gimg != null) { DrawImageInRect(g, gimg, r); return; }
            if (string.IsNullOrEmpty(glyph) || key != "generic") { DrawGenericIcon(g, r); return; }
        }
        // 优先取真实 Shell 图标（UWP、系统组件、安装的桌面应用）
        var img = GetIcon(key);
        if (img != null) { DrawImageInRect(g, img, r); return; }
        if (DrawBrandFallback(g, key, r)) return;
        switch (key)
        {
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

    // 未安装应用时的手绘品牌图标（对应真机任务管理器里该应用的彩色图标，避免退化成字母色块）
    private static bool DrawBrandFallback(Graphics g, string key, Rectangle r)
    {
        if (key is not ("steam" or "vscode" or "wechat" or "obs" or "premiere" or "wallpaper" or
            "everything" or "armoury" or "sogou" or "todesk" or "powertoys" or "doubao" or "docker" or "sql" or "sqlservr" or "ssms" or "clock" or "xbox" or "nvidia" or "amd" or "realtek"))
            return false;
        var oldS = g.SmoothingMode;
        var oldP = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        try
        {
            switch (key)
            {
                case "steam":
                {
                    var rr = new RectangleF(x + w * 0.03f, y + h * 0.03f, w * 0.94f, h * 0.94f);
                    using (var path = RoundPath(rr, w * 0.47f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(66, 122, 156), Color.FromArgb(15, 30, 46), 55f))
                        g.FillPath(br, path);
                    using var pen = new Pen(Color.FromArgb(235, 240, 245), Math.Max(1.2f, w * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLine(pen, x + w * 0.22f, y + h * 0.72f, x + w * 0.66f, y + h * 0.42f);
                    using var wb = new SolidBrush(Color.FromArgb(240, 244, 248));
                    g.FillEllipse(wb, x + w * 0.18f, y + h * 0.64f, w * 0.20f, h * 0.20f);
                    g.FillEllipse(wb, x + w * 0.58f, y + h * 0.33f, w * 0.20f, h * 0.20f);
                    using var hub = new SolidBrush(Color.FromArgb(15, 30, 46));
                    g.FillEllipse(hub, x + w * 0.24f, y + h * 0.70f, w * 0.08f, h * 0.08f);
                    return true;
                }
                case "vscode":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.20f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(0, 130, 220), Color.FromArgb(0, 88, 170), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.3f, w * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLines(p, new[]
                    {
                        new PointF(x + w * 0.48f, y + h * 0.32f), new PointF(x + w * 0.24f, y + h * 0.50f),
                        new PointF(x + w * 0.48f, y + h * 0.68f)
                    });
                    g.DrawLine(p, x + w * 0.60f, y + h * 0.26f, x + w * 0.78f, y + h * 0.26f);
                    g.DrawLine(p, x + w * 0.60f, y + h * 0.74f, x + w * 0.78f, y + h * 0.74f);
                    g.DrawLine(p, x + w * 0.62f, y + h * 0.28f, x + w * 0.62f, y + h * 0.72f);
                    return true;
                }
                case "wechat":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(40, 215, 110), Color.FromArgb(6, 175, 80), 90f))
                        g.FillPath(br, path);
                    using var wb = new SolidBrush(Color.White);
                    g.FillEllipse(wb, x + w * 0.12f, y + h * 0.20f, w * 0.54f, h * 0.44f);
                    g.FillEllipse(wb, x + w * 0.40f, y + h * 0.40f, w * 0.48f, h * 0.38f);
                    using var dot = new SolidBrush(Color.FromArgb(7, 180, 85));
                    g.FillEllipse(dot, x + w * 0.27f, y + h * 0.35f, w * 0.075f, h * 0.075f);
                    g.FillEllipse(dot, x + w * 0.42f, y + h * 0.35f, w * 0.075f, h * 0.075f);
                    g.FillEllipse(dot, x + w * 0.52f, y + h * 0.53f, w * 0.065f, h * 0.065f);
                    g.FillEllipse(dot, x + w * 0.66f, y + h * 0.53f, w * 0.065f, h * 0.065f);
                    return true;
                }
                case "obs":
                {
                    var rr = new RectangleF(x + w * 0.03f, y + h * 0.03f, w * 0.94f, h * 0.94f);
                    using (var path = RoundPath(rr, w * 0.47f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(48, 48, 52), Color.FromArgb(12, 12, 14), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.FromArgb(240, 240, 240), Math.Max(1f, w * 0.075f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    float cx0 = x + w * 0.5f, cy0 = y + h * 0.5f;
                    for (int i = 0; i < 3; i++)
                    {
                        double a = (-90 + i * 120) * Math.PI / 180.0;
                        float px = cx0 + (float)Math.Cos(a) * w * 0.27f, py = cy0 + (float)Math.Sin(a) * h * 0.27f;
                        g.DrawLine(p, cx0, cy0, px, py);
                        g.FillEllipse(Brushes.White, px - w * 0.075f, py - h * 0.075f, w * 0.15f, h * 0.15f);
                    }
                    g.FillEllipse(Brushes.White, cx0 - w * 0.10f, cy0 - h * 0.10f, w * 0.20f, h * 0.20f);
                    return true;
                }
                case "premiere":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.20f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(58, 20, 102), Color.FromArgb(28, 8, 58), 90f))
                        g.FillPath(br, path);
                    using var f = T.Make(T.FamLatinSemi, w * 0.56f / T.Scale);
                    using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                    using var pb = new SolidBrush(Color.FromArgb(205, 170, 255));
                    g.DrawString("Pr", f, pb, new RectangleF(x, y - h * 0.02f, w, h), sf);
                    return true;
                }
                case "wallpaper":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(36, 150, 205), Color.FromArgb(14, 88, 140), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.1f, w * 0.085f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawRectangle(p, x + w * 0.20f, y + h * 0.25f, w * 0.60f, h * 0.46f);
                    g.DrawLine(p, x + w * 0.36f, y + h * 0.82f, x + w * 0.64f, y + h * 0.82f);
                    g.DrawLine(p, x + w * 0.50f, y + h * 0.71f, x + w * 0.50f, y + h * 0.82f);
                    return true;
                }
                case "everything":
                {
                    using var p = new Pen(Color.FromArgb(238, 122, 24), Math.Max(1.3f, w * 0.13f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawEllipse(p, x + w * 0.12f, y + h * 0.12f, w * 0.50f, h * 0.50f);
                    g.DrawLine(p, x + w * 0.55f, y + h * 0.55f, x + w * 0.86f, y + h * 0.86f);
                    return true;
                }
                case "armoury":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(64, 68, 76), Color.FromArgb(27, 29, 34), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.FromArgb(235, 54, 88), Math.Max(1.2f, w * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLines(p, new[]
                    {
                        new PointF(x + w * 0.20f, y + h * 0.68f), new PointF(x + w * 0.50f, y + h * 0.28f),
                        new PointF(x + w * 0.80f, y + h * 0.68f)
                    });
                    g.DrawLine(p, x + w * 0.34f, y + h * 0.58f, x + w * 0.66f, y + h * 0.58f);
                    return true;
                }
                case "sogou":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(255, 146, 22), Color.FromArgb(244, 92, 12), 90f))
                        g.FillPath(br, path);
                    using var f = T.Make(T.FamLatinSemi, w * 0.60f / T.Scale);
                    using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString("S", f, Brushes.White, new RectangleF(x, y - h * 0.02f, w, h), sf);
                    return true;
                }
                case "todesk":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(48, 142, 255), Color.FromArgb(15, 88, 212), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.2f, w * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawRectangle(p, x + w * 0.18f, y + h * 0.24f, w * 0.64f, h * 0.44f);
                    g.DrawLine(p, x + w * 0.36f, y + h * 0.81f, x + w * 0.64f, y + h * 0.81f);
                    g.DrawLine(p, x + w * 0.50f, y + h * 0.68f, x + w * 0.50f, y + h * 0.81f);
                    return true;
                }
                case "powertoys":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(38, 154, 240), Color.FromArgb(0, 102, 190), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.FromArgb(255, 178, 44), Math.Max(1.4f, w * 0.14f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLines(p, new[]
                    {
                        new PointF(x + w * 0.56f, y + h * 0.16f), new PointF(x + w * 0.34f, y + h * 0.52f),
                        new PointF(x + w * 0.52f, y + h * 0.52f), new PointF(x + w * 0.42f, y + h * 0.84f)
                    });
                    return true;
                }
                case "doubao":
                {
                    var rr = new RectangleF(x + w * 0.03f, y + h * 0.03f, w * 0.94f, h * 0.94f);
                    using (var path = RoundPath(rr, w * 0.47f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(70, 165, 255), Color.FromArgb(0, 105, 220), 55f))
                        g.FillPath(br, path);
                    using var wb = new SolidBrush(Color.White);
                    g.FillEllipse(wb, x + w * 0.22f, y + h * 0.28f, w * 0.56f, h * 0.42f);
                    g.FillPolygon(wb, new[]
                    {
                        new PointF(x + w * 0.35f, y + h * 0.60f), new PointF(x + w * 0.30f, y + h * 0.80f),
                        new PointF(x + w * 0.50f, y + h * 0.67f)
                    });
                    using var dot = new SolidBrush(Color.FromArgb(0, 110, 220));
                    g.FillEllipse(dot, x + w * 0.37f, y + h * 0.44f, w * 0.08f, h * 0.08f);
                    g.FillEllipse(dot, x + w * 0.55f, y + h * 0.44f, w * 0.08f, h * 0.08f);
                    return true;
                }
                case "docker":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.20f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(38, 180, 235), Color.FromArgb(0, 118, 188), 90f))
                        g.FillPath(br, path);
                    using var wb = new SolidBrush(Color.White);
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < 3; col++)
                            g.FillRectangle(wb, x + w * (0.26f + col * 0.15f), y + h * (0.34f + row * 0.16f), w * 0.12f, h * 0.12f);
                    using var wp = new Pen(Color.White, Math.Max(1.2f, w * 0.10f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLines(wp, new[]
                    {
                        new PointF(x + w * 0.16f, y + h * 0.68f), new PointF(x + w * 0.78f, y + h * 0.68f),
                        new PointF(x + w * 0.86f, y + h * 0.58f)
                    });
                    return true;
                }
                case "sql":
                case "sqlservr":
                case "ssms":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.20f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(196, 44, 50), Color.FromArgb(132, 22, 28), 90f))
                        g.FillPath(br, path);
                    using var f = T.Make(T.FamLatinSemi, w * 0.38f / T.Scale);
                    using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString(key == "ssms" ? "SSMS" : "SQL", f, Brushes.White, new RectangleF(x, y - h * 0.02f, w, h), sf);
                    return true;
                }
                case "nvidia":
                {
                    var rr = new RectangleF(x + w * 0.03f, y + h * 0.03f, w * 0.94f, h * 0.94f);
                    using (var path = RoundPath(rr, w * 0.20f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(28, 28, 28), Color.FromArgb(8, 8, 8), 90f))
                        g.FillPath(br, path);
                    using var eye = new Pen(Color.FromArgb(118, 185, 0), Math.Max(1.4f, w * 0.15f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawArc(eye, x + w * 0.16f, y + h * 0.28f, w * 0.68f, h * 0.50f, 195, 150);
                    using var dot = new SolidBrush(Color.FromArgb(118, 185, 0));
                    g.FillEllipse(dot, x + w * 0.41f, y + h * 0.38f, w * 0.18f, h * 0.18f);
                    return true;
                }
                case "amd":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.20f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(232, 46, 38), Color.FromArgb(164, 20, 18), 90f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.4f, w * 0.13f)) { StartCap = LineCap.Square, EndCap = LineCap.Square, LineJoin = LineJoin.Miter };
                    g.DrawLines(p, new[]
                    {
                        new PointF(x + w * 0.22f, y + h * 0.72f), new PointF(x + w * 0.50f, y + h * 0.30f),
                        new PointF(x + w * 0.78f, y + h * 0.72f)
                    });
                    g.DrawLine(p, x + w * 0.34f, y + h * 0.58f, x + w * 0.66f, y + h * 0.58f);
                    return true;
                }
                case "realtek":
                {
                    var tile = new RectangleF(x, y, w, h);
                    using (var path = RoundPath(tile, w * 0.22f))
                    using (var br = new LinearGradientBrush(tile, Color.FromArgb(24, 110, 170), Color.FromArgb(8, 62, 112), 90f))
                        g.FillPath(br, path);
                    using var f = T.Make(T.FamLatinSemi, w * 0.58f / T.Scale);
                    using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString("R", f, Brushes.White, new RectangleF(x, y - h * 0.02f, w, h), sf);
                    return true;
                }
                case "clock":
                {
                    var rr = new RectangleF(x + w * 0.04f, y + h * 0.04f, w * 0.92f, h * 0.92f);
                    using (var path = RoundPath(rr, w * 0.46f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(60, 160, 238), Color.FromArgb(0, 102, 196), 55f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.2f, w * 0.09f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(p, x + w * 0.50f, y + h * 0.50f, x + w * 0.50f, y + h * 0.24f);
                    g.DrawLine(p, x + w * 0.50f, y + h * 0.50f, x + w * 0.70f, y + h * 0.60f);
                    return true;
                }
                case "xbox":
                {
                    var rr = new RectangleF(x + w * 0.04f, y + h * 0.04f, w * 0.92f, h * 0.92f);
                    using (var path = RoundPath(rr, w * 0.46f))
                    using (var br = new LinearGradientBrush(rr, Color.FromArgb(46, 170, 60), Color.FromArgb(16, 122, 36), 55f))
                        g.FillPath(br, path);
                    using var p = new Pen(Color.White, Math.Max(1.3f, w * 0.11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(p, x + w * 0.30f, y + h * 0.28f, x + w * 0.70f, y + h * 0.72f);
                    g.DrawLine(p, x + w * 0.70f, y + h * 0.28f, x + w * 0.30f, y + h * 0.72f);
                    return true;
                }
            }
        }
        finally
        {
            g.SmoothingMode = oldS;
            g.PixelOffsetMode = oldP;
        }
        return false;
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

    // ---------------- 应用图标获取 ----------------
    // 统一从 Shell 取真实高分图标：优先 IShellItemImageFactory（支持 exe 与 UWP AppsFolder），
    // 失败再退回 SHDefExtractIconW(256) / Icon.ExtractAssociatedIcon，避免 32px 小图放大糊掉。
    private const int IconSize = 128;
    private static readonly Guid IID_IShellItemImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [Flags]
    private enum SIIGBF
    {
        ResizeToFit = 0x0,
        BiggerSizeOk = 0x1,
        MemoryOnly = 0x2,
        IconOnly = 0x4,
        ThumbnailOnly = 0x8,
        InCacheOnly = 0x10,
        CropToSquare = 0x20,
        WideThumbnails = 0x40,
        IconBackground = 0x80,
        ScaleUp = 0x100
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage([In] SIZE size, [In] SIIGBF flags, [Out] out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHDefExtractIconW(string pszIconFile, int iIndex, uint uFlags,
        out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern int GetObject(IntPtr hgdiobj, int cbBuffer, out BITMAP lpvObject);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint cLines,
        byte[] lpvBits, ref BITMAPINFOHEADER lpbmi, uint usage);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAP
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public IntPtr bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        [MarshalAs(UnmanagedType.Bool)] public bool fIcon;
        public int xHotspot, yHotspot;
        public IntPtr hbmMask, hbmColor;
    }

    // 读取 HBITMAP 的 32 位 BGRA 像素（保留 alpha；透明区不再变成黑色）
    private static byte[]? ReadHBitmapPixels(IntPtr hbm, int w, int h, bool premultiplied, out bool hasAlpha)
    {
        hasAlpha = false;
        if (w <= 0 || h <= 0) return null;
        var bi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32, biCompression = 0
        };
        var buf = new byte[w * h * 4];
        IntPtr hdc = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(hdc, hbm, 0, (uint)h, buf, ref bi, 0) == 0) return null;
        }
        finally { ReleaseDC(IntPtr.Zero, hdc); }
        for (int i = 3; i < buf.Length; i += 4)
            if (buf[i] != 0) { hasAlpha = true; break; }
        if (!hasAlpha)
        {
            for (int i = 3; i < buf.Length; i += 4) buf[i] = 255;
            return buf;
        }
        if (!premultiplied)
        {
            // 直通 alpha 需要 GDI+ 按 straight 处理，直接原样保留即可
        }
        return buf;
    }

    private static Bitmap? MakeIconBitmap(byte[] buf, int w, int h, bool hasAlpha, bool premultiplied)
    {
        var fmt = hasAlpha && premultiplied ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppArgb;
        var bmp = new Bitmap(w, h, fmt);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, fmt);
        try
        {
            int stride = w * 4;
            for (int y = 0; y < h; y++)
                Marshal.Copy(buf, y * stride, data.Scan0 + y * data.Stride, stride);
        }
        finally { bmp.UnlockBits(data); }
        return bmp;
    }

    // HBITMAP -> Bitmap（Shell GetImage 返回预乘 BGRA）
    private static Bitmap? HBitmapToBitmap(IntPtr hbm, bool premultiplied)
    {
        if (hbm == IntPtr.Zero) return null;
        if (GetObject(hbm, Marshal.SizeOf<BITMAP>(), out BITMAP bm) == 0) return null;
        int w = bm.bmWidth, h = bm.bmHeight;
        var buf = ReadHBitmapPixels(hbm, w, h, premultiplied, out bool hasAlpha);
        if (buf == null) return null;
        return MakeIconBitmap(buf, w, h, hasAlpha, premultiplied);
    }

    // HICON -> Bitmap（保留 32 位图标 alpha，必要时用 AND mask 补透明）
    private static Bitmap? HIconToBitmap(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero) return null;
        if (!GetIconInfo(hIcon, out ICONINFO ii)) return null;
        try
        {
            if (ii.hbmColor == IntPtr.Zero) return null;
            if (GetObject(ii.hbmColor, Marshal.SizeOf<BITMAP>(), out BITMAP bm) == 0) return null;
            int w = bm.bmWidth, h = bm.bmHeight;
            var buf = ReadHBitmapPixels(ii.hbmColor, w, h, false, out bool hasAlpha);
            if (buf == null) return null;
            if (!hasAlpha && ii.hbmMask != IntPtr.Zero)
            {
                var mask = ReadHBitmapPixels(ii.hbmMask, w, h, false, out _);
                if (mask != null)
                {
                    bool anyOpaque = false;
                    for (int i = 0; i < buf.Length; i += 4)
                    {
                        // AND mask：白色为透明，黑色为不透明
                        if (mask[i] > 127) buf[i + 3] = 0;
                        else { buf[i + 3] = 255; anyOpaque = true; }
                    }
                    hasAlpha = anyOpaque;
                }
            }
            return MakeIconBitmap(buf, w, h, hasAlpha, false);
        }
        finally
        {
            if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
            if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
        }
    }

    private static Image? LoadShellImage(string parsingName)
    {
        try
        {
            Guid iid = IID_IShellItemImageFactory;
            SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out var factory);
            try
            {
                int hr = factory.GetImage(new SIZE { cx = IconSize, cy = IconSize },
                    SIIGBF.IconOnly | SIIGBF.BiggerSizeOk, out IntPtr hbm);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                try
                {
                    var bmp = HBitmapToBitmap(hbm, true);
                    if (bmp != null) return bmp;
                    using var src = Image.FromHbitmap(hbm);
                    return new Bitmap(src);
                }
                finally { DeleteObject(hbm); }
            }
            finally { Marshal.ReleaseComObject(factory); }
        }
        catch { return null; }
    }

    private static Image? LoadExeIcon(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        // 原生 .ico 文件直接按高分尺寸载入
        if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var ico = new Icon(path, new Size(IconSize, IconSize));
                var hb = HIconToBitmap(ico.Handle);
                if (hb != null) return hb;
            }
            catch { }
        }
        // 先走 Shell 高分图像接口
        var shell = LoadShellImage(path);
        if (shell != null) return shell;
        // 再尝试从 PE 资源直接抽取 256px 图标（exe / dll 均可）
        try
        {
            uint sz = (uint)(256 | (256 << 16));
            int hr = SHDefExtractIconW(path, 0, 0, out IntPtr large, out IntPtr small, sz);
            if (small != IntPtr.Zero) DestroyIcon(small);
            // S_FALSE(1) 时也可能返回有效图标句柄，因此以句柄为准
            if (large != IntPtr.Zero)
            {
                try
                {
                    var b = HIconToBitmap(large);
                    if (b != null) return b;
                }
                finally { DestroyIcon(large); }
            }
        }
        catch { }
        // 最后退回关联图标（32px）
        try
        {
            using var ico = Icon.ExtractAssociatedIcon(path);
            if (ico != null)
            {
                var b = HIconToBitmap(ico.Handle);
                if (b != null) return b;
            }
        }
        catch { }
        return null;
    }

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    private static string? FirstFile(params string?[] paths)
    {
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            try
            {
                string path = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
                int comma = path.LastIndexOf(',');
                if (comma > 3 && int.TryParse(path[(comma + 1)..].Trim(), out _)) path = path[..comma].Trim().Trim('"');
                if (File.Exists(path)) return path;
            }
            catch { }
        }
        return null;
    }

    private static string? RegistryAppPath(string exeName)
    {
        try
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            using (var ap = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exeName))
            {
                var val = ap?.GetValue(null) as string;
                var hit = FirstFile(val);
                if (hit != null) return hit;
            }
        }
        catch { }
        return null;
    }

    private sealed class InstalledAppInfo
    {
        public string Name = "";
        public string IconPath = "";
        public int IconIndex;
        public string Loc = "";
    }

    private static List<InstalledAppInfo>? _installedApps;

    private static (string path, int index)? SplitIconLocation(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try
        {
            string s = Environment.ExpandEnvironmentVariables(raw.Trim());
            int index = 0;
            if (s.StartsWith("\""))
            {
                int close = s.IndexOf('"', 1);
                if (close > 0)
                {
                    string rest = s[(close + 1)..].Trim();
                    if (rest.StartsWith(",") && int.TryParse(rest[1..].Trim(), out int qi)) index = qi;
                    s = s[1..close];
                }
            }
            else
            {
                int comma = s.LastIndexOf(',');
                if (comma > 3 && int.TryParse(s[(comma + 1)..].Trim(), out int ci)) { index = ci; s = s[..comma].Trim(); }
            }
            s = s.Trim().Trim('"');
            return s.Length > 0 ? (s, index) : null;
        }
        catch { return null; }
    }

    private static List<InstalledAppInfo> InstalledApps()
    {
        if (_installedApps != null) return _installedApps;
        var list = new List<InstalledAppInfo>();
        string[] subKeys =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var sub in subKeys)
            {
                try
                {
                    using var baseKey = hive.OpenSubKey(sub);
                    if (baseKey == null) continue;
                    foreach (var name in baseKey.GetSubKeyNames())
                    {
                        try
                        {
                            using var k = baseKey.OpenSubKey(name);
                            if (k == null) continue;
                            string id = hive.Name + "\\" + sub + "\\" + name;
                            if (!seen.Add(id)) continue;
                            var info = new InstalledAppInfo
                            {
                                Name = (k.GetValue("DisplayName") as string ?? "").Trim()
                            };
                            string loc = k.GetValue("InstallLocation") as string ?? "";
                            if (loc.Trim().Length > 0)
                            {
                                try { info.Loc = Environment.ExpandEnvironmentVariables(loc.Trim().Trim('"')); } catch { }
                            }
                            var ic = SplitIconLocation(k.GetValue("DisplayIcon") as string);
                            if (ic != null)
                            {
                                info.IconPath = ic.Value.path;
                                info.IconIndex = ic.Value.index;
                            }
                            if (info.Name.Length > 0 || info.IconPath.Length > 0) list.Add(info);
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }
        _installedApps = list;
        return list;
    }

    private static string? RegistryUninstall(string exeName)
    {
        foreach (var app in InstalledApps())
        {
            try
            {
                if (app.IconPath.Length > 0 && File.Exists(app.IconPath) &&
                    app.IconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(app.IconPath).Equals(exeName, StringComparison.OrdinalIgnoreCase))
                    return app.IconPath;
                if (app.Loc.Length > 0)
                {
                    string p = Path.Combine(app.Loc, exeName);
                    if (File.Exists(p)) return p;
                }
            }
            catch { }
        }
        return null;
    }

    private static string? FindInstalledDisplayIcon(params string[] keywords)
    {
        foreach (var app in InstalledApps())
        {
            if (app.Name.Length == 0 || app.IconPath.Length == 0) continue;
            bool match = false;
            foreach (var kw in keywords)
                if (app.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)) { match = true; break; }
            if (!match) continue;
            if (!File.Exists(app.IconPath)) continue;
            if (app.IconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                app.IconPath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
                app.IconPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                return app.IconPath;
        }
        return null;
    }

    private static List<(string Name, string Target)>? _startMenuLinks;

    private static List<(string Name, string Target)> StartMenuLinks()
    {
        if (_startMenuLinks != null) return _startMenuLinks;
        var list = new List<(string Name, string Target)>();
        try
        {
            Type? t = Type.GetTypeFromProgID("WScript.Shell");
            object? sh = t == null ? null : Activator.CreateInstance(t);
            if (sh != null)
            {
                foreach (var special in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
                {
                    string dir = Path.Combine(Environment.GetFolderPath(special), "Programs");
                    if (!Directory.Exists(dir)) continue;
                    IEnumerable<string> files;
                    try { files = Directory.EnumerateFiles(dir, "*.lnk", SearchOption.AllDirectories); }
                    catch { continue; }
                    foreach (var f in files)
                    {
                        try
                        {
                            dynamic dsh = sh;
                            dynamic sc = dsh.CreateShortcut(f);
                            string target = (string)sc.TargetPath;
                            if (!string.IsNullOrWhiteSpace(target) && File.Exists(target))
                                list.Add((Path.GetFileNameWithoutExtension(f), target));
                        }
                        catch { }
                    }
                }
            }
        }
        catch { }
        _startMenuLinks = list;
        return list;
    }

    private static string? FindStartMenuExe(params string[] keywords)
    {
        foreach (var kw in keywords)
        {
            foreach (var (name, target) in StartMenuLinks())
            {
                if (name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFileName(target).Contains(kw, StringComparison.OrdinalIgnoreCase))
                    return target;
            }
        }
        return null;
    }

    private static List<string>? _steamLibraries;

    private static List<string> SteamLibraries()
    {
        if (_steamLibraries != null) return _steamLibraries;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (k?.GetValue("SteamPath") is string sp && sp.Length > 0) roots.Add(sp.Replace('/', '\\'));
            using var k2 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            if (k2?.GetValue("InstallPath") is string ip && ip.Length > 0) roots.Add(ip);
        }
        catch { }
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                string r = d.RootDirectory.FullName;
                roots.Add(Path.Combine(r, "Steam"));
                roots.Add(Path.Combine(r, "SteamLibrary"));
                roots.Add(Path.Combine(r, @"Program Files (x86)\Steam"));
                roots.Add(Path.Combine(r, @"Program Files\Steam"));
            }
        }
        catch { }
        foreach (var root in roots)
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                string apps = Path.Combine(root, "steamapps");
                if (Directory.Exists(Path.Combine(apps, "common"))) set.Add(root);
                string vdf = Path.Combine(apps, "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                string txt = File.ReadAllText(vdf);
                foreach (Match m in Regex.Matches(txt, @"""path""\s+""([^""]+)"""))
                {
                    string p = m.Groups[1].Value.Replace(@"\\", @"\");
                    if (Directory.Exists(Path.Combine(p, "steamapps", "common"))) set.Add(p);
                }
            }
            catch { }
        }
        _steamLibraries = set.ToList();
        return _steamLibraries;
    }

    private static string? FindSteamGameExe(string folder, params string[] exeNames)
    {
        foreach (var lib in SteamLibraries())
        {
            foreach (var exe in exeNames)
            {
                try
                {
                    string p = Path.Combine(lib, "steamapps", "common", folder, exe);
                    if (File.Exists(p)) return p;
                }
                catch { }
            }
        }
        return null;
    }

    private static string? FindSsmsExe()
    {
        foreach (var pf in new[] { Env("ProgramFiles"), Env("ProgramFiles(x86)") })
        {
            try
            {
                if (!Directory.Exists(pf)) continue;
                foreach (var d in Directory.GetDirectories(pf, "Microsoft SQL Server Management Studio*"))
                {
                    string exe = Path.Combine(d, @"Common7\IDE\Ssms.exe");
                    if (File.Exists(exe)) return exe;
                    exe = Path.Combine(d, "Ssms.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
            catch { }
        }
        return null;
    }

    private static string? FindSogouExe()
    {
        string root = Path.Combine(Env("ProgramFiles(x86)"), "SogouInput");
        try
        {
            if (Directory.Exists(root))
            {
                foreach (var f in Directory.EnumerateFiles(root, "SGTool.exe", SearchOption.AllDirectories)) return f;
                foreach (var f in Directory.EnumerateFiles(root, "SogouInput.exe", SearchOption.AllDirectories)) return f;
            }
        }
        catch { }
        return FindExe("SogouInput.exe",
                   Path.Combine(Env("ProgramFiles(x86)"), @"SogouInput\SGTool.exe"),
                   Path.Combine(Env("ProgramFiles"), @"SogouInput\SogouInput.exe"))
               ?? FindInstalledDisplayIcon("搜狗输入法", "Sogou")
               ?? FindStartMenuExe("搜狗输入法", "Sogou");
    }

    private static string? FindExe(string exeName, params string?[] candidates)
    {
        var direct = FirstFile(candidates);
        if (direct != null) return direct;
        return RegistryAppPath(exeName) ?? RegistryUninstall(exeName);
    }

    private static string AppsFolder(string aumid) => "shell:AppsFolder\\" + aumid;

    private static string? ResolveAppPath(string key)
    {
        string pf = Env("ProgramFiles"), pf86 = Env("ProgramFiles(x86)"), lad = Env("LOCALAPPDATA"),
               win = Env("SystemRoot"), sys = Environment.SystemDirectory;
        return key switch
        {
            "edge" => FindExe("msedge.exe",
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(lad, @"Microsoft\Edge\Application\msedge.exe")),
            "explorer" => FirstFile(Path.Combine(win, "explorer.exe")),
            "vscode" => FindExe("Code.exe",
                Path.Combine(lad, @"Programs\Microsoft VS Code\Code.exe"),
                Path.Combine(pf, @"Microsoft VS Code\Code.exe"),
                Path.Combine(pf86, @"Microsoft VS Code\Code.exe")),
            "steam" => FindExe("steam.exe",
                Path.Combine(pf86, @"Steam\steam.exe"),
                Path.Combine(pf, @"Steam\steam.exe"),
                @"D:\Steam\steam.exe", @"E:\Steam\steam.exe", @"D:\Program Files (x86)\Steam\steam.exe",
                @"E:\Program Files (x86)\Steam\steam.exe") ?? FindStartMenuExe("Steam"),
            "wechat" => FindExe("Weixin.exe",
                Path.Combine(pf, @"Tencent\Weixin\Weixin.exe"),
                Path.Combine(pf86, @"Tencent\Weixin\Weixin.exe"),
                Path.Combine(pf, @"Tencent\WeChat\WeChat.exe"),
                Path.Combine(pf86, @"Tencent\WeChat\WeChat.exe")),
            "obs" => FindExe("obs64.exe",
                Path.Combine(pf, @"obs-studio\bin\64bit\obs64.exe"),
                Path.Combine(pf86, @"obs-studio\bin\64bit\obs64.exe")),
            "premiere" => FindExe("Adobe Premiere Pro.exe",
                Path.Combine(pf, @"Adobe\Adobe Premiere Pro 2026\Adobe Premiere Pro.exe"),
                Path.Combine(pf, @"Adobe\Adobe Premiere Pro 2025\Adobe Premiere Pro.exe"),
                Path.Combine(pf, @"Adobe\Adobe Premiere Pro 2024\Adobe Premiere Pro.exe"))
                ?? FindStartMenuExe("Premiere Pro") ?? FindInstalledDisplayIcon("Adobe Premiere"),
            "terminal" => null, // 走 UWP AppsFolder，避免命中无图标的 wt.exe 别名
            "search" => null,   // 走搜索 App 的 AppsFolder，失败则由 Win11 风格放大镜字形兜底（SearchHost.exe 只有通用窗口图标）
            "nvidia" => FindExe("NVIDIA App.exe",
                Path.Combine(pf, @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"),
                Path.Combine(pf, @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe")),
            "amd" => FindExe("RadeonSoftware.exe",
                Path.Combine(sys, "amdfendrsr.exe"),
                Path.Combine(pf, @"AMD\CNext\CNext\RadeonSoftware.exe")),
            "wallpaper" => FindSteamGameExe("wallpaper_engine", "wallpaper64.exe", "wallpaper32.exe")
                ?? FindExe("wallpaper32.exe",
                    Path.Combine(pf86, @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe"),
                    Path.Combine(pf, @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe"))
                ?? FindInstalledDisplayIcon("Wallpaper Engine") ?? FindStartMenuExe("Wallpaper Engine"),
            "everything" => FindExe("Everything.exe",
                Path.Combine(pf, @"Everything\Everything.exe"),
                Path.Combine(pf86, @"Everything\Everything.exe"),
                Path.Combine(lad, @"Programs\Everything\Everything.exe"))
                ?? FindStartMenuExe("Everything") ?? FindInstalledDisplayIcon("Everything"),
            "onedrive" => FindExe("OneDrive.exe",
                Path.Combine(lad, @"Microsoft\OneDrive\OneDrive.App.exe"),
                Path.Combine(lad, @"Microsoft\OneDrive\OneDrive.exe"),
                Path.Combine(pf, @"Microsoft OneDrive\OneDrive.exe"),
                Path.Combine(pf86, @"Microsoft OneDrive\OneDrive.exe"),
                Path.Combine(win, @"System32\OneDriveSetup.exe"))
                ?? FindStartMenuExe("OneDrive") ?? FindInstalledDisplayIcon("OneDrive"),
            "armoury" => FindExe("ArmouryCrate.exe",
                Path.Combine(pf86, @"ASUS\ARMOURY CRATE Lite Service\ArmouryCrate.UserSessionHelper.exe"),
                Path.Combine(pf, @"ASUS\ARMOURY CRATE Lite Service\ArmouryCrate.UserSessionHelper.exe"),
                Path.Combine(pf, @"ASUS\ArmouryCrate\ArmouryCrate.exe"),
                Path.Combine(pf86, @"ASUS\ArmouryCrate\ArmouryCrate.exe"))
                ?? FindStartMenuExe("Armoury Crate", "ARMOURY CRATE") ?? FindInstalledDisplayIcon("Armoury Crate", "ASUS Armoury"),
            "doubao" => FindExe("Doubao.exe",
                Path.Combine(lad, @"Doubao\Application\Doubao.exe"),
                Path.Combine(lad, @"Programs\Doubao\Doubao.exe"),
                Path.Combine(pf, @"Doubao\Application\Doubao.exe")),
            "shield" => FindExe("SecurityHealthSystray.exe",
                Path.Combine(win, @"System32\SecurityHealthSystray.exe")),
            "todesk" => FindExe("ToDesk.exe",
                Path.Combine(pf, @"ToDesk\ToDesk.exe"),
                Path.Combine(pf86, @"ToDesk\ToDesk.exe")),
            "powertoys" => FindExe("PowerToys.exe",
                Path.Combine(lad, @"PowerToys\PowerToys.exe"),
                Path.Combine(lad, @"Programs\PowerToys\PowerToys.exe"),
                Path.Combine(pf, @"PowerToys\PowerToys.exe"))
                ?? FindStartMenuExe("PowerToys") ?? FindInstalledDisplayIcon("PowerToys"),
            "sogou" => FindSogouExe(),
            "sql" or "ssms" or "sqlservr" => FindExe("Ssms.exe")
                ?? FindSsmsExe()
                ?? FindStartMenuExe("SQL Server Management Studio", "SSMS")
                ?? FindInstalledDisplayIcon("SQL Server Management Studio", "SQL Server"),
            "eventvwr" => FirstFile(Path.Combine(sys, "eventvwr.exe")),
            "perfmon" => FirstFile(Path.Combine(sys, "perfmon.exe")),
            "docker" => FindExe("Docker Desktop.exe",
                Path.Combine(pf, @"Docker\Docker\Docker Desktop.exe"),
                Path.Combine(lad, @"Programs\Docker\Docker\Docker Desktop.exe"),
                Path.Combine(lad, @"Docker\Docker\Docker Desktop.exe"))
                ?? FindStartMenuExe("Docker Desktop") ?? FindInstalledDisplayIcon("Docker Desktop"),
            "wac" => FindExe("WindowsAdminCenter.exe",
                Path.Combine(pf, @"Windows Admin Center\WindowsAdminCenter.exe"),
                Path.Combine(pf, @"Windows Admin Center\sme.exe"),
                Path.Combine(pf86, @"Windows Admin Center\WindowsAdminCenter.exe"))
                ?? FindStartMenuExe("Windows Admin Center")
                ?? FindInstalledDisplayIcon("Windows Admin Center"),
            "realtek" => FirstFile(Path.Combine(sys, "RtkAudUService64.exe"),
                Path.Combine(pf, @"Realtek\Audio\HDA\RtkNGUI64.exe"),
                Path.Combine(pf86, @"Realtek\Audio\HDA\RtkNGUI64.exe"))
                ?? FindStartMenuExe("Realtek Audio", "Realtek") ?? FindInstalledDisplayIcon("Realtek", "Realtek High Definition Audio"),
            "settings" => FirstFile(Path.Combine(win, @"ImmersiveControlPanel\SystemSettings.exe")),
            "svchost" or "generic" or "service" or "userapp" => FirstFile(Path.Combine(sys, "svchost.exe"),
                Path.Combine(win, @"System32\svchost.exe")),
            _ => null
        };
    }

    private static string[] ResolveAumids(string key)
    {
        string[] ids = key switch
        {
            "store" => new[] { "Microsoft.WindowsStore_8wekyb3d8bbwe!App" },
            "photos" => new[] { "Microsoft.Windows.Photos_8wekyb3d8bbwe!App" },
            "xbox" => new[]
            {
                "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.XboxApp",
                "Microsoft.XboxApp_8wekyb3d8bbwe!Microsoft.XboxApp",
                "Microsoft.XboxGamingOverlay_8wekyb3d8bbwe!App"
            },
            "calc" => new[] { "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" },
            "notepad" => new[] { "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App" },
            "clock" => new[] { "Microsoft.WindowsClock_8wekyb3d8bbwe!App" },
            "paint" => new[] { "Microsoft.Paint_8wekyb3d8bbwe!App" },
            "settings" => new[] { "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel" },
            "terminal" => new[] { "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App" },
            "search" => new[] { "Microsoft.Windows.Search_cw5n1h2txyewy!App" },
            "media" => new[] { "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic" },
            "camera" => new[] { "Microsoft.WindowsCamera_8wekyb3d8bbwe!App" },
            "snipping" => new[] { "Microsoft.ScreenSketch_8wekyb3d8bbwe!App" },
            _ => Array.Empty<string>()
        };
        if (ids.Length == 0) return ids;
        var res = new string[ids.Length];
        for (int i = 0; i < ids.Length; i++) res[i] = AppsFolder(ids[i]);
        return res;
    }

    private static readonly Dictionary<string, Image?> NameIconCache = new(StringComparer.OrdinalIgnoreCase);

    // 按进程显示名自动检测本机已安装应用：开始菜单快捷方式 → 卸载注册表 DisplayIcon
    private static string? FindInstalledExeByName(string displayName)
    {
        string nm = (displayName ?? "").Trim();
        if (nm.Length < 2) return null;
        string baseName = Regex.Replace(nm, @"\s*\(\d+\)\s*$", "").Trim();
        string[] names = baseName.Length > 0 && !baseName.Equals(nm, StringComparison.OrdinalIgnoreCase)
            ? new[] { nm, baseName } : new[] { nm };

        foreach (var (name, target) in StartMenuLinks())
        {
            foreach (var n in names)
                if (name.Equals(n, StringComparison.OrdinalIgnoreCase)) return target;
        }
        foreach (var (name, target) in StartMenuLinks())
        {
            foreach (var n in names)
                if (n.Length >= 4 && (name.Contains(n, StringComparison.OrdinalIgnoreCase) ||
                                      Path.GetFileNameWithoutExtension(target).Contains(n, StringComparison.OrdinalIgnoreCase)))
                    return target;
        }
        foreach (var app in InstalledApps())
        {
            if (app.Name.Length == 0 || app.IconPath.Length == 0 || !File.Exists(app.IconPath)) continue;
            if (!app.IconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !app.IconPath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) &&
                !app.IconPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var n in names)
                if (app.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return app.IconPath;
        }
        foreach (var app in InstalledApps())
        {
            if (app.Name.Length == 0 || app.IconPath.Length == 0 || !File.Exists(app.IconPath)) continue;
            if (!app.IconPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !app.IconPath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) &&
                !app.IconPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var n in names)
                if (n.Length >= 4 && app.Name.Contains(n, StringComparison.OrdinalIgnoreCase)) return app.IconPath;
        }
        return null;
    }

    // 通用/未知进程先按显示名自动检测本机应用图标，检测不到再走内置键或矢量兜底
    public static Image? GetIconForName(string displayName, string key)
    {
        key = (key ?? "").Trim().ToLowerInvariant();
        if ((key.Length == 0 || key == "generic" || key == "service" || key == "userapp") &&
            !string.IsNullOrWhiteSpace(displayName))
        {
            string nm = displayName.Trim();
            if (NameIconCache.TryGetValue(nm, out var cached))
            {
                if (cached != null) return cached;
            }
            else
            {
                Image? found = null;
                try
                {
                    string? exe = FindInstalledExeByName(nm);
                    if (!string.IsNullOrEmpty(exe)) found = LoadExeIcon(exe);
                }
                catch { }
                NameIconCache[nm] = found;
                if (found != null) return found;
            }
        }
        return GetIcon(key);
    }

    public static Image? GetIcon(string key)
    {
        key = (key ?? "").Trim().ToLowerInvariant();
        if (IconCache.TryGetValue(key, out var cached)) return cached;
        Image? img = null;
        try
        {
            if (key == "taskmgr") img = MainForm.Res("app-icon");
            else
            {
                string? path = ResolveAppPath(key);
                if (!string.IsNullOrEmpty(path)) img = LoadExeIcon(path);
                // 本机未安装对应软件时，用内置的官方图标资源（SSMS 21 彩带 / Docker 鲸鱼）
                if (img == null && (key == "ssms" || key == "docker" || key == "wac")) img = MainForm.Res(key);
                if (img == null)
                {
                    foreach (var loc in ResolveAumids(key))
                    {
                        img = LoadShellImage(loc);
                        if (img != null) break;
                    }
                }
            }
        }
        catch { img = null; }
        IconCache[key] = img;
        return img;
    }

    public static bool HasRealIcon(string key) => GetIcon(key) != null;
}
