// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Microsoft.Win32;

namespace TaskMgr;

// 颜色/字号全部取自真实 taskmgr.exe 性能页截图（125% 缩放实测），支持浅色 / 深色主题
public static class T
{
    public static float Scale = 1f;
    public static bool Dark { get; private set; }
    public static string ThemeMode { get; private set; } = "system";

    public static void Init(float scale) => Scale = scale;
    public static int P(float dip) => (int)Math.Round(dip * Scale);
    public static float Q(float dip) => dip * Scale;

    // 浅色（默认），具体色值由 ApplyTheme 统一维护
    public static Color Bg, Card, Rail, RailLine, HeaderLine, Text, Sub, TileBorder, HeaderSep, TileSel;
    public static Color ThumbBorder, Grid, Fill, LineCol, Accent, Pill, FieldLine, Save, InputBg, HoverRow;
    public static Color WindowBorder, MenuBg, MenuBorder, MenuSep, MenuHover, MenuPressed, MenuDisabled, MenuShortcut, ScrollThumb;
    static T() => ApplyTheme("light");

    // 逆向自 C:\Windows\System32\taskmgr.exe（10.0.29698）：
    // 1) 性能详情页不是 XAML，而是 DirectUI 原生视图（源码路径 base\diagnosis\pdui\atm\main\cpuview.cpp、
    //    chart.cpp、memoryview.cpp…，经 view\xaml\customdrawingextension.cpp 嵌进 XAML 外壳）。
    // 2) 内嵌 DirectUI 布局资源 UIFILE #30001 / #30024（"duib"）全部用 gtf(TASKMANAGER, n, 0) 取主题字体；
    //    taskmgr.exe .rdata 0x2FE740 处的 DirectUI 字体表为：Segoe UI Light / Segoe UI SemiBold / Segoe UI、
    //    Microsoft YaHei UI Light / Bold / Microsoft YaHei UI —— 即经典 Segoe UI，不是 Segoe UI Variable。
    // 3) 真机截图像素实测："5.12 GHz" 105×19 px 与 Segoe UI Regular 21.5 DIP 完全一致（Variable Text 仅 101px）；
    //    页面大标题 “CPU” 64×27 更接近 WinUI 的 Segoe UI Variable Display Semibold 27~28。
    public const string FamCjk = "Microsoft YaHei UI";
    public const string FamLatin = "Segoe UI";
    public const string FamLatinSemi = "Segoe UI Semibold";

    public static bool SystemUsesDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (k?.GetValue("AppsUseLightTheme") is int v) return v == 0;
        }
        catch { }
        return false;
    }

    public static string NormalizeMode(string? mode)
    {
        mode = (mode ?? "").Trim().ToLowerInvariant();
        return mode is "light" or "dark" or "system" ? mode : "system";
    }

    public static string ModeFromLabel(string label) => label switch
    {
        "浅色" or "Light" => "light",
        "深色" or "Dark" => "dark",
        _ => "system"
    };

    public static string LabelFromMode(string mode) => NormalizeMode(mode) switch
    {
        "light" => "浅色",
        "dark" => "深色",
        _ => "跟随系统"
    };

    // 返回实际明暗是否发生变化，供“跟随系统”实时切换判断
    public static bool ApplyTheme(string? mode)
    {
        bool oldDark = Dark;
        ThemeMode = NormalizeMode(mode);
        Dark = ThemeMode == "dark" || (ThemeMode == "system" && SystemUsesDark());
        if (!Dark)
        {
            Bg = Color.FromArgb(255, 255, 255);
            Card = Color.FromArgb(255, 255, 255);
            Rail = Color.FromArgb(238, 244, 249);
            RailLine = Color.FromArgb(224, 230, 234);
            HeaderLine = Color.FromArgb(240, 240, 240);
            Text = Color.FromArgb(27, 27, 27);
            Sub = Color.FromArgb(95, 95, 95);
            TileBorder = Color.FromArgb(45, 45, 45);
            HeaderSep = Color.FromArgb(232, 232, 232);
            TileSel = Color.FromArgb(246, 246, 246);
            ThumbBorder = Color.FromArgb(117, 117, 117);
            Grid = Color.FromArgb(235, 235, 235);
            Fill = Color.FromArgb(195, 236, 250);
            LineCol = Color.FromArgb(28, 128, 159);
            Accent = Color.FromArgb(41, 113, 127);
            Pill = Color.FromArgb(230, 235, 240);
            FieldLine = Color.FromArgb(180, 180, 180);
            Save = Color.FromArgb(0, 103, 192);
            InputBg = Color.FromArgb(255, 255, 255);
            HoverRow = Color.FromArgb(245, 247, 249);
            WindowBorder = Color.FromArgb(210, 210, 210);
            // WinUI 3 MenuFlyout 令牌（Common_themeresources_any / MenuFlyout_themeresources）
            // 菜单底色为桌面亚克力浅色近似；边框/分隔线 #0F000000、悬停 #09000000、按下 #06000000 合成到菜单底色
            MenuBg = Color.FromArgb(249, 249, 249);
            MenuBorder = Color.FromArgb(234, 234, 234);
            MenuSep = Color.FromArgb(234, 234, 234);
            MenuHover = Color.FromArgb(240, 240, 240);
            MenuPressed = Color.FromArgb(243, 243, 243);
            MenuDisabled = Color.FromArgb(159, 159, 159);
            MenuShortcut = Color.FromArgb(95, 95, 95);
            ScrollThumb = Color.FromArgb(150, 150, 150);
        }
        else
        {
            // Windows 11 24H2 任务管理器深色（Mica Dark 近似色）
            Bg = Color.FromArgb(32, 32, 32);
            Card = Color.FromArgb(32, 32, 32);
            Rail = Color.FromArgb(28, 28, 28);
            RailLine = Color.FromArgb(52, 52, 52);
            HeaderLine = Color.FromArgb(56, 56, 56);
            Text = Color.FromArgb(255, 255, 255);
            Sub = Color.FromArgb(176, 176, 176);
            TileBorder = Color.FromArgb(120, 120, 120);
            HeaderSep = Color.FromArgb(62, 62, 62);
            TileSel = Color.FromArgb(45, 45, 45);
            ThumbBorder = Color.FromArgb(118, 118, 118);
            Grid = Color.FromArgb(58, 58, 58);
            Fill = Color.FromArgb(37, 74, 88);
            LineCol = Color.FromArgb(76, 194, 255);
            Accent = Color.FromArgb(76, 194, 255);
            Pill = Color.FromArgb(58, 58, 58);
            FieldLine = Color.FromArgb(105, 105, 105);
            Save = Color.FromArgb(0, 120, 212);
            InputBg = Color.FromArgb(48, 48, 48);
            HoverRow = Color.FromArgb(58, 58, 58);
            WindowBorder = Color.FromArgb(58, 58, 58);
            MenuBg = Color.FromArgb(44, 44, 44);
            MenuBorder = Color.FromArgb(35, 35, 35);
            MenuSep = Color.FromArgb(61, 61, 61);
            MenuHover = Color.FromArgb(56, 56, 56);
            MenuPressed = Color.FromArgb(51, 51, 51);
            MenuDisabled = Color.FromArgb(120, 120, 120);
            MenuShortcut = Color.FromArgb(207, 207, 207);
            ScrollThumb = Color.FromArgb(108, 108, 108);
        }
        return oldDark != Dark;
    }

    // 深色模式下把浅色图表填充压暗、折线提亮，保持各设备原本色相
    public static Color ChartFill(Color c)
    {
        if (!Dark) return c;
        return Color.FromArgb(
            Math.Min(255, (int)(c.R * 0.30 + 18)),
            Math.Min(255, (int)(c.G * 0.30 + 18)),
            Math.Min(255, (int)(c.B * 0.30 + 18)));
    }

    public static Color ChartLine(Color c)
    {
        if (!Dark) return c;
        int r = Math.Min(255, (int)(c.R * 1.15 + 55));
        int g = Math.Min(255, (int)(c.G * 1.15 + 55));
        int b = Math.Min(255, (int)(c.B * 1.15 + 55));
        return Color.FromArgb(r, g, b);
    }

    private static readonly HashSet<string> Installed = LoadInstalled();
    private static HashSet<string> LoadInstalled()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var fc = new InstalledFontCollection();
            foreach (var ff in fc.Families) set.Add(ff.Name);
        }
        catch { }
        return set;
    }

    private static string Pick(string preferred, string fallback) => Installed.Count == 0 || Installed.Contains(preferred) ? preferred : fallback;

    public static bool HasCjk(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (var ch in s) if (ch >= 0x2E80) return true;
        return false;
    }

    // 以 DIP 描述字号（pt = dip*0.75），保证 100%/125% 下与真机视觉大小一致
    public static Font Make(string family, float dip, FontStyle style = FontStyle.Regular)
        => new(Pick(family, "Segoe UI"), dip * 0.75f, style, GraphicsUnit.Point);

    // 中文界面（编辑对话框等）默认用雅黑 UI；按 (字号, 字重) 复用同一个 Font 实例，
    // 避免频繁重建控件（如搜索过滤/切换主题）时不断 new Font 造成 GDI 字体句柄泄漏。
    private static readonly Dictionary<(float dip, FontStyle style), Font> FCache = new();
    public static Font F(float dip, FontStyle style = FontStyle.Regular)
    {
        lock (FCache)
        {
            if (FCache.TryGetValue((dip, style), out var f)) return f;
            var nf = Make(FamCjk, dip, style);
            FCache[(dip, style)] = nf;
            return nf;
        }
    }
}