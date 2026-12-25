// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskMgr;

// 颜色/字号全部取自真实 taskmgr.exe 性能页截图（125% 缩放实测）
public static class T
{
    public static float Scale = 1f;

    public static void Init(float scale) => Scale = scale;
    public static int P(float dip) => (int)Math.Round(dip * Scale);
    public static float Q(float dip) => dip * Scale;

    public static readonly Color Bg = Color.FromArgb(255, 255, 255);
    public static readonly Color Rail = Color.FromArgb(238, 244, 249);
    public static readonly Color RailLine = Color.FromArgb(224, 230, 234);
    public static readonly Color HeaderLine = Color.FromArgb(240, 240, 240);
    public static readonly Color Text = Color.FromArgb(27, 27, 27);
    public static readonly Color Sub = Color.FromArgb(95, 95, 95);
    public static readonly Color TileBorder = Color.FromArgb(45, 45, 45);
    public static readonly Color HeaderSep = Color.FromArgb(232, 232, 232);
    public static readonly Color TileSel = Color.FromArgb(246, 246, 246);
    public static readonly Color ThumbBorder = Color.FromArgb(117, 117, 117);
    public static readonly Color Grid = Color.FromArgb(235, 235, 235);
    public static readonly Color Fill = Color.FromArgb(195, 236, 250);
    public static readonly Color LineCol = Color.FromArgb(28, 128, 159);
    public static readonly Color Accent = Color.FromArgb(41, 113, 127);
    public static readonly Color Pill = Color.FromArgb(230, 235, 240);
    public static readonly Color FieldLine = Color.FromArgb(180, 180, 180);
    public static readonly Color Save = Color.FromArgb(0, 103, 192);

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
    public const string FamDisplaySemi = "Segoe UI Variable Display Semib";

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

    // 中文界面（编辑对话框等）默认用雅黑 UI
    public static Font F(float dip, FontStyle style = FontStyle.Regular) => Make(FamCjk, dip, style);
}
