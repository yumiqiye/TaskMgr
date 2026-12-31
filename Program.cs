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
        bool hadProfile = File.Exists(ProfileStore.FilePath);
        var prof = ProfileStore.Load();
        prof.NormalizeRanges();
        string startupScheme = AppSettings.StartupScheme;
        if (!string.IsNullOrWhiteSpace(startupScheme))
        {
            var sc = SchemeStore.Load().FirstOrDefault(x => string.Equals(x.Name, startupScheme, StringComparison.OrdinalIgnoreCase));
            if (sc != null) SchemeStore.CopyInto(prof, SchemeStore.Clone(sc.Profile));
        }
        // 续接上次退出期间的正常运行时间，让关机时长像真机一样持续推进
        long lastExit = AppSettings.LastExitUtcTicks;
        if (hadProfile && lastExit > 0)
        {
            long gap = DateTime.UtcNow.Ticks - lastExit;
            if (gap > 0 && gap <= TimeSpan.FromDays(14).Ticks)
                prof.UptimeSeconds += gap / TimeSpan.TicksPerSecond;
        }
        Application.Run(new MainForm(prof, true));
    }
}