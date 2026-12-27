// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing.Imaging;

namespace TaskMgr;

static class Program
{
    [STAThread]
    static void Main(string[] argv)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string? shots = argv.FirstOrDefault(a => a.StartsWith("--shots="));
        if (shots == null)
        {
            string? ed = argv.FirstOrDefault(a => a.StartsWith("--editshots="));
            if (ed != null)
            {
                string edir = ed.Substring("--editshots=".Length);
                Directory.CreateDirectory(edir);
                try
                {
                    SchemeStore.TestFilePath = Path.Combine(edir, "schemes_test.json");
                    try { if (File.Exists(SchemeStore.FilePath)) File.Delete(SchemeStore.FilePath); } catch { }
                    var p = ProfileStore.Load();
                    p.NormalizeRanges();
                    p.Cpus.Add(new CpuSpec { Name = "AMD Ryzen 9 7950X", Cores = 16, Threads = 32, BaseGhz = 4.5, CurGhz = 5.2, Socket = 2, LoadMin = 4, LoadMax = 10, GhzMin = 4.9, GhzMax = 5.4 });
                    p.Gpus.Add(new GpuSpec { Index = p.Gpus.Count, Name = "Intel(R) Arc A770", MemGb = 16, Driver = "32.0.101.6078", DriverDate = "2024-11-01", DxVersion = "12 (FL 12.1)", Location = "PCI 总线 2", LoadMin = 1, LoadMax = 5, TempMin = 38, TempMax = 46, DedMin = 1.5, DedMax = 3.2, SharedMin = 0.05, SharedMax = 0.2 });
                    int nc = p.Nets.Count;
                    p.Nets.Add(new NetSpec { Title = $"以太网 {nc}", AdapterName = "以太网", ShortName = $"以太网 {nc}", Desc = "Ethernet Adapter", IPv4 = "", IPv6 = "", LinkSpeed = "2.5 Gbps", Active = true, MaxMbps = 5, PeakMbps = 3.6, SendMin = 42, SendMax = 70, RecvMin = 66, RecvMax = 110 });
                    p.Extras.Add(new ExtraSpec { Kind = "NPU", Index = p.Extras.Count, Name = "AMD Ryzen AI", Model = "AMD Ryzen AI", Tops = "50 TOPS", Driver = "1.0", Memory = "共享", LoadMin = 0, LoadMax = 8 });
                    p.Disks.Add(new DiskSpec { Index = p.Disks.Count, Model = "Samsung SSD 990 PRO 2TB", Letters = "G:", Type = "SSD (NVMe)", CapacityGb = 2048, FormattedGb = 2048, LoadMin = 0, LoadMax = 5, RespMin = 0, RespMax = 0.8, ReadMin = 30, ReadMax = 620, WriteMin = 10, WriteMax = 300 });
                    p.NormalizeRanges();
                    using (var dlg = new EditDialog(p))
                    {
                        var secs = new List<string> { "运行计数", "系统", "CPU", "运行内存", "存储", "显卡", "网络", "配置方案", "添加硬件" };
                        if (p.Extras.Count > 0) secs.Add("扩展设备");
                        foreach (var sec in secs)
                            dlg.DebugSave(sec, Path.Combine(edir, sec + ".png"));
                        foreach (var cat in HardwarePresets.Categories)
                            dlg.DebugSaveAddCategory(cat, Path.Combine(edir, "添加硬件-" + cat + ".png"));
                        dlg.DebugSaveAddFilter("处理器", "AMD", "Ryzen 9000", Path.Combine(edir, "筛选-处理器-AMD-Ryzen9000.png"));
                        dlg.DebugSaveAddFilter("处理器", "Intel", "Core 14 代", Path.Combine(edir, "筛选-处理器-Intel-Core14.png"));
                        dlg.DebugSaveAddFilter("存储", "三星", "990 PRO", Path.Combine(edir, "筛选-存储-三星-990PRO.png"));
                        dlg.DebugSaveAddFilter("显卡", "NVIDIA", "GeForce RTX 50", Path.Combine(edir, "筛选-显卡-NVIDIA-RTX50.png"));
                        dlg.DebugSaveAddFilter("网络", "Intel", "Wi-Fi 7", Path.Combine(edir, "筛选-网络-Intel-WiFi7.png"));
                        dlg.DebugSaveAddFilter("品牌机", "联想", "拯救者 刃9000K", Path.Combine(edir, "筛选-品牌机-联想-拯救者.png"));
                        dlg.DebugSaveAddSearch("品牌机", "4090", Path.Combine(edir, "搜索-全局-4090.png"));
                        dlg.DebugSaveAddSearch("显卡", "RTX 5090", Path.Combine(edir, "搜索-全局-RTX5090.png"));
                        dlg.DebugSaveAddSearch("处理器", "AMD 9950", Path.Combine(edir, "搜索-全局-AMD9950.png"));
                        dlg.DebugSaveAddSearch("显卡", "rtxpro6000", Path.Combine(edir, "搜索-全局-rtxpro6000.png"));
                    }
                    var f = new MainForm(p);
                    var _ = f.Handle;
                    f.FitClient();
                    for (int i = 0; i < 30; i++) f.TickNow();
                    Save(f, Path.Combine(edir, "主窗-多CPU.png"));
                    int gpu1 = 2 + p.Cpus.Count + p.Disks.Count + p.Nets.Count + 1;
                    f.Select(gpu1); for (int i = 0; i < 10; i++) f.TickNow();
                    Save(f, Path.Combine(edir, "主窗-显卡1.png"));
                    int extra = 2 + p.Cpus.Count + p.Disks.Count + p.Nets.Count + p.Gpus.Count;
                    f.Select(extra); for (int i = 0; i < 10; i++) f.TickNow();
                    Save(f, Path.Combine(edir, "主窗-扩展设备.png"));
                    f.Dispose();

                    // 预设验证：EPYC 9996 (256C/512T) + 一整套常见硬件
                    var pp = new Profile();
                    pp.NormalizeRanges();
                    pp.Cpus.Clear();
                    void ApplyPreset(string cat, string title)
                    {
                        var pr = HardwarePresets.For(cat).FirstOrDefault(x => x.Title == title);
                        if (pr == null) return;
                        pr.Apply(pp);
                        pp.NormalizeRanges();
                    }
                    ApplyPreset("处理器", "AMD EPYC 9996");
                    ApplyPreset("运行内存", "海盗船 Dominator Titanium 64 GB（32 GB × 2）");
                    ApplyPreset("存储", "Samsung SSD 990 PRO 2TB");
                    ApplyPreset("显卡", "NVIDIA GeForce RTX 5090");
                    ApplyPreset("网络", "Intel Wi-Fi 7 BE200");
                    ApplyPreset("扩展设备", "AMD Ryzen AI (XDNA 2)");
                    using (var dlg2 = new EditDialog(pp))
                    {
                        dlg2.DebugSave("CPU", Path.Combine(edir, "预设-CPU.png"));
                        dlg2.DebugSave("运行内存", Path.Combine(edir, "预设-运行内存.png"));
                        dlg2.DebugSave("扩展设备", Path.Combine(edir, "预设-扩展设备.png"));
                    }
                    using (var f2 = new MainForm(pp))
                    {
                        var _2 = f2.Handle;
                        f2.FitClient();
                        for (int i = 0; i < 30; i++) f2.TickNow();
                        Save(f2, Path.Combine(edir, "预设-主窗-CPU.png"));
                        f2.Select(1); for (int i = 0; i < 10; i++) f2.TickNow();
                        Save(f2, Path.Combine(edir, "预设-主窗-内存.png"));
                        f2.Select(0); f2.SetCpuView(true, false, false);
                        for (int i = 0; i < 10; i++) f2.TickNow();
                        Save(f2, Path.Combine(edir, "预设-逻辑处理器-512.png"));
                    }

                    // 品牌机整套套用验证：用带多 CPU/多扩展设备的配置套用，应清掉多余设备并重建页面
                    var pm = new Profile();
                    pm.NormalizeRanges();
                    pm.Cpus.Add(new CpuSpec { Name = "AMD Ryzen 9 7950X", Cores = 16, Threads = 32, BaseGhz = 4.5, CurGhz = 5.2, Socket = 2, LoadMin = 4, LoadMax = 10, GhzMin = 4.9, GhzMax = 5.4 });
                    pm.Gpus.Add(new GpuSpec { Index = pm.Gpus.Count, Name = "Intel(R) Arc A770", MemGb = 16, Driver = "32.0.101.6078", DriverDate = "2024-11-01", DxVersion = "12 (FL 12.1)", Location = "PCI 总线 2", LoadMin = 1, LoadMax = 5, TempMin = 38, TempMax = 46, DedMin = 1.5, DedMax = 3.2, SharedMin = 0.05, SharedMax = 0.2 });
                    pm.Nets.Add(new NetSpec { Title = "以太网 2", AdapterName = "以太网 2", ShortName = "以太网 2", Desc = "Ethernet Adapter", IPv4 = "", IPv6 = "", LinkSpeed = "2.5 Gbps", Active = true, MaxMbps = 5, PeakMbps = 3.6, SendMin = 42, SendMax = 70, RecvMin = 66, RecvMax = 110 });
                    pm.Extras.Add(new ExtraSpec { Kind = "NPU", Index = 0, Name = "AMD Ryzen AI", Model = "AMD Ryzen AI", Tops = "50 TOPS", Driver = "1.0", Memory = "共享", LoadMin = 0, LoadMax = 8 });
                    pm.Disks.Add(new DiskSpec { Index = pm.Disks.Count, Model = "Samsung SSD 990 PRO 2TB", Letters = "G:", Type = "SSD (NVMe)", CapacityGb = 2048, FormattedGb = 2048, LoadMin = 0, LoadMax = 5, RespMin = 0, RespMax = 0.8, ReadMin = 30, ReadMax = 620, WriteMin = 10, WriteMax = 300 });
                    pm.NormalizeRanges();
                    using (var dlg3 = new EditDialog(pm))
                    {
                        dlg3.DebugApplyPreset("品牌机", "刃9000K");
                        dlg3.DebugSave("系统", Path.Combine(edir, "预设-品牌机-系统.png"));
                        dlg3.DebugSave("CPU", Path.Combine(edir, "预设-品牌机-CPU.png"));
                        dlg3.DebugSave("显卡", Path.Combine(edir, "预设-品牌机-显卡.png"));
                        dlg3.DebugSave("添加硬件", Path.Combine(edir, "预设-品牌机-添加硬件.png"));
                    }
                    using (var f3 = new MainForm(pm))
                    {
                        var _3 = f3.Handle;
                        f3.FitClient();
                        for (int i = 0; i < 30; i++) f3.TickNow();
                        Save(f3, Path.Combine(edir, "预设-品牌机-主窗-CPU.png"));
                        f3.Select(1); for (int i = 0; i < 10; i++) f3.TickNow();
                        Save(f3, Path.Combine(edir, "预设-品牌机-主窗-内存.png"));
                        f3.Select(4); for (int i = 0; i < 10; i++) f3.TickNow();
                        Save(f3, Path.Combine(edir, "预设-品牌机-主窗-显卡.png"));
                    }

                    // 默认添加=覆盖同类已有配件；Shift 添加=追加新设备；
                    var pe = new Profile();
                    pe.NormalizeRanges();
                    using (var dlgR = new EditDialog(pe))
                    {
                        dlgR.DebugApplyPreset("显卡", "RTX 5090");
                        dlgR.DebugApplyPreset("显卡", "RTX PRO 6000", append: true);
                        File.WriteAllText(Path.Combine(edir, "操作-显卡-覆盖后Shift追加.txt"), dlgR.DebugDescribe());
                        dlgR.DebugSave("显卡", Path.Combine(edir, "操作-显卡-覆盖后Shift追加.png"));
                        dlgR.DebugApplyPreset("显卡", "RTX 4090");
                        File.WriteAllText(Path.Combine(edir, "操作-显卡-默认覆盖.txt"), dlgR.DebugDescribe());
                        dlgR.DebugSave("显卡", Path.Combine(edir, "操作-显卡-默认覆盖.png"));
                        dlgR.DebugApplyPreset("存储", "Samsung SSD 990 PRO 2TB");
                        File.WriteAllText(Path.Combine(edir, "操作-存储-默认覆盖.txt"), dlgR.DebugDescribe());
                        dlgR.DebugSave("存储", Path.Combine(edir, "操作-存储-默认覆盖.png"));
                        dlgR.DebugApplyPreset("存储", "WD_BLACK SN770 1TB", append: true);
                        File.WriteAllText(Path.Combine(edir, "操作-存储-覆盖后Shift追加.txt"), dlgR.DebugDescribe());
                        dlgR.DebugSave("存储", Path.Combine(edir, "操作-存储-覆盖后Shift追加.png"));
                    }

                    // 配置方案：保存两套、切换、删除
                    var ps = new Profile();
                    ps.NormalizeRanges();
                    using (var dlgS = new EditDialog(ps))
                    {
                        dlgS.DebugApplyPreset("品牌机", "刃9000K");
                        dlgS.DebugSaveScheme("联想游戏主机");
                        dlgS.DebugApplyPreset("品牌机", "Precision 7960");
                        dlgS.DebugSaveScheme("RTX PRO 工作站");
                        dlgS.DebugSave("显卡", Path.Combine(edir, "方案-RTXPRO6000-显卡.png"));
                        dlgS.DebugSave("配置方案", Path.Combine(edir, "方案-列表.png"));
                        dlgS.DebugSwitchScheme("联想游戏主机");
                        dlgS.DebugSave("配置方案", Path.Combine(edir, "方案-切换后列表.png"));
                        dlgS.DebugSave("系统", Path.Combine(edir, "方案-切换后系统.png"));
                        dlgS.DebugDeleteScheme("RTX PRO 工作站");
                        dlgS.DebugSave("配置方案", Path.Combine(edir, "方案-删除后列表.png"));
                    }
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(edir, "error.log"), ex.ToString()); }
                Environment.Exit(0);
            }
            Application.Run(new MainForm()); return;
        }

        // 离屏自检：不显示窗口、不置顶、不抢焦点，直接渲染客户区到 1700x994 位图
        string dir = shots.Substring("--shots=".Length);
        Directory.CreateDirectory(dir);
        try
        {
            var f = new MainForm();
            var _ = f.Handle;                       // 创建句柄：按当前 DPI 完成布局
            f.FitClient();                          // 句柄就绪后再锁一次客户区（1700×994），防止被非客户边框修正拉高
            for (int i = 0; i < 60; i++) f.TickNow();

            Save(f, Path.Combine(dir, "01-性能-CPU.png"));
            f.Select(1);
            f.TickNow();
            Save(f, Path.Combine(dir, "02-性能-内存.png"));

            var prof = ProfileStore.Load();
            int netIdx = 2 + prof.Disks.Count;
            int gpuIdx = netIdx + prof.Nets.Count;
            if (prof.Nets.Count > 0) { f.Select(netIdx); f.TickNow(); Save(f, Path.Combine(dir, "09-性能-网络.png")); }
            if (prof.Gpus.Count > 0) { f.Select(gpuIdx); f.TickNow(); Save(f, Path.Combine(dir, "10-性能-GPU.png")); }
            for (int di = 0; di < Math.Min(2, prof.Disks.Count); di++)
            {
                f.Select(2 + di);
                for (int i = 0; i < 8; i++) f.TickNow();
                Save(f, Path.Combine(dir, (11 + di) + "-性能-磁盘.png"));
            }

            f.Select(0);
            f.SetCpuView(true, false, false);
            for (int i = 0; i < 20; i++) f.TickNow();
            Save(f, Path.Combine(dir, "04-逻辑处理器.png"));
            f.SetCpuView(true, true, false);
            f.TickNow();
            Save(f, Path.Combine(dir, "05-逻辑处理器-摘要.png"));
            f.SetCpuView(false, false, true);
            f.TickNow();
            Save(f, Path.Combine(dir, "06-内核时间.png"));
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(dir, "error.log"), ex.ToString());
        }
        Environment.Exit(0);
    }

    private static void Save(MainForm f, string path)
    {
        using var bmp = f.RenderClient();
        bmp.Save(path, ImageFormat.Png);
    }
}