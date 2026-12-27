// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

namespace TaskMgr;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        AppSettings.EnsureLoaded();
        T.ApplyTheme(AppSettings.ThemeMode);
        var prof = ProfileStore.Load();
        prof.NormalizeRanges();
        string startupScheme = AppSettings.StartupScheme;
        if (!string.IsNullOrWhiteSpace(startupScheme))
        {
            var sc = SchemeStore.Load().FirstOrDefault(x => string.Equals(x.Name, startupScheme, StringComparison.OrdinalIgnoreCase));
            if (sc != null) SchemeStore.CopyInto(prof, SchemeStore.Clone(sc.Profile));
        }
        Application.Run(new MainForm(prof, true));
    }
}