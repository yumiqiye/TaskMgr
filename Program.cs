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
                    AppSettings.TestFilePath = Path.Combine(edir, "settings_test.json");
                    try { if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath); } catch { }
                    AppSettings.ThemeMode = "light";
                    AppSettings.StartupScheme = "";
                    AppSettings.WindowBounds = "";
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
                    HardwarePreset? srv = null;
                    using (var dlg = new EditDialog(p))
                    {
                        var secs = new List<string> { "运行计数", "系统", "CPU", "运行内存", "存储", "显卡", "网络", "配置方案", "添加硬件" };
                        if (p.Extras.Count > 0) secs.Add("扩展设备");
                        foreach (var sec in secs)
                            dlg.DebugSave(sec, Path.Combine(edir, sec + ".png"));
                        foreach (var cat in HardwarePresets.Categories)
                            dlg.DebugSaveAddCategory(cat, Path.Combine(edir, "添加硬件-" + cat + ".png"));
                        srv = HardwarePresets.For("服务器").FirstOrDefault(x => x.ApplyServer != null);
                        if (srv != null)
                        {
                            using (var sd1 = new ServerConfigDialog(srv))
                                sd1.DebugSave(Path.Combine(edir, "服务器-配置窗口-512GB-2卡.png"), 512, 2);
                            using (var sd2 = new ServerConfigDialog(srv))
                                sd2.DebugSave(Path.Combine(edir, "服务器-配置窗口-4096GB-8卡.png"), 4096, 8);
                        }
                        dlg.DebugSaveAddFilter("处理器", "AMD", "Ryzen 9000", Path.Combine(edir, "筛选-处理器-AMD-Ryzen9000.png"));
                        dlg.DebugSaveAddFilter("处理器", "Intel", "Core 14 代", Path.Combine(edir, "筛选-处理器-Intel-Core14.png"));
                        dlg.DebugSaveAddFilter("存储", "三星", "990 PRO", Path.Combine(edir, "筛选-存储-三星-990PRO.png"));
                        dlg.DebugSaveAddFilter("显卡", "NVIDIA", "GeForce RTX 50", Path.Combine(edir, "筛选-显卡-NVIDIA-RTX50.png"));
                        dlg.DebugSaveAddFilter("网络", "Intel", "Wi-Fi 7", Path.Combine(edir, "筛选-网络-Intel-WiFi7.png"));
                        dlg.DebugSaveAddFilter("品牌机", "联想", "拯救者 刃9000K", Path.Combine(edir, "筛选-品牌机-联想-拯救者.png"));
                        dlg.DebugSaveAddFilter("全家桶", "华硕", "ROG 全家桶", Path.Combine(edir, "筛选-全家桶-华硕-ROG.png"));
                        dlg.DebugSaveAddSearch("全家桶", "5090", Path.Combine(edir, "搜索-全家桶-5090.png"));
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

                    // 深色模式离屏验证（主窗 + 编辑窗）
                    AppSettings.ThemeMode = "dark";
                    T.ApplyTheme("dark");
                    using (var fd = new MainForm(p))
                    {
                        var _d = fd.Handle;
                        fd.FitClient();
                        for (int i = 0; i < 30; i++) fd.TickNow();
                        Save(fd, Path.Combine(edir, "深色-主窗-CPU.png"));
                        fd.Select(1); for (int i = 0; i < 20; i++) fd.TickNow();
                        Save(fd, Path.Combine(edir, "深色-主窗-内存.png"));
                        int gd = 2 + p.Disks.Count + p.Nets.Count;
                        if (p.Gpus.Count > 0) { fd.Select(gd); for (int i = 0; i < 10; i++) fd.TickNow(); Save(fd, Path.Combine(edir, "深色-主窗-显卡.png")); }
                    }
                    using (var dd = new EditDialog(p))
                    {
                        dd.DebugSave("处理器", Path.Combine(edir, "深色-编辑-处理器.png"));
                        dd.DebugSave("系统", Path.Combine(edir, "深色-编辑-系统.png"));
                        dd.DebugSave("配置方案", Path.Combine(edir, "深色-编辑-配置方案.png"));
                    }
                    if (srv != null)
                    {
                        using var sdd = new ServerConfigDialog(srv);
                        sdd.DebugSave(Path.Combine(edir, "深色-服务器-配置窗口.png"), 1024, 4);
                    }
                    AppSettings.ThemeMode = "light";
                    T.ApplyTheme("light");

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

                    // 服务器套用验证：9996 + 512 GB + 2 张显卡；9754 + 4096 GB + 8 张显卡
                    var psrv = new Profile();
                    psrv.NormalizeRanges();
                    var prSrv = HardwarePresets.For("服务器").FirstOrDefault(x => x.Title.Contains("9996"));
                    if (prSrv?.ApplyServer != null)
                    {
                        prSrv.ApplyServer(psrv, 512, 2);
                        psrv.NormalizeRanges();
                        using (var dlgSrv = new EditDialog(psrv))
                        {
                            dlgSrv.DebugSave("系统", Path.Combine(edir, "服务器-9996-512GB-2卡-系统.png"));
                            dlgSrv.DebugSave("运行内存", Path.Combine(edir, "服务器-9996-512GB-2卡-内存.png"));
                            dlgSrv.DebugSave("显卡", Path.Combine(edir, "服务器-9996-512GB-2卡-显卡.png"));
                        }
                        using (var fSrv = new MainForm(psrv))
                        {
                            var _s = fSrv.Handle;
                            fSrv.FitClient();
                            for (int i = 0; i < 30; i++) fSrv.TickNow();
                            Save(fSrv, Path.Combine(edir, "服务器-9996-512GB-2卡-主窗-CPU.png"));
                            fSrv.Select(1); for (int i = 0; i < 12; i++) fSrv.TickNow();
                            Save(fSrv, Path.Combine(edir, "服务器-9996-512GB-2卡-主窗-内存.png"));
                            int gpuSrv1 = psrv.Cpus.Count + 1 + psrv.Disks.Count + psrv.Nets.Count + 1;
                            if (gpuSrv1 < psrv.Cpus.Count + 1 + psrv.Disks.Count + psrv.Nets.Count + psrv.Gpus.Count)
                            {
                                fSrv.Select(gpuSrv1); for (int i = 0; i < 12; i++) fSrv.TickNow();
                                Save(fSrv, Path.Combine(edir, "服务器-9996-512GB-2卡-主窗-显卡1.png"));
                            }
                        }
                        File.WriteAllText(Path.Combine(edir, "服务器-9996-512GB-2卡-数据.txt"),
                            $"CPU={psrv.Cpu.Name} {psrv.Cpu.Cores}C/{psrv.Cpu.Threads}T\n" +
                            $"Mem={psrv.Mem.InstalledGb}GB total={psrv.Mem.TotalGb} used={psrv.Mem.UsedGb} speed={psrv.Mem.SpeedMhz} slots={psrv.Mem.SlotsUsed}/{psrv.Mem.Slots} type={psrv.Mem.Type} {psrv.Mem.FormFactor}\n" +
                            $"GPU={psrv.Gpus.Count} first={psrv.Gpus[0].Name} {psrv.Gpus[0].MemGb}GB shared={psrv.Gpus[0].SharedGb}\n" +
                            $"Nets={psrv.Nets.Count} Disks={psrv.Disks.Count} Extras={psrv.Extras.Count} Proc={psrv.Processes} Threads={psrv.Threads} Handles={psrv.Handles}\n");

                        var psrv2 = new Profile();
                        psrv2.NormalizeRanges();
                        var pr9754 = HardwarePresets.For("服务器").FirstOrDefault(x => x.Title.Contains("9754"));
                        if (pr9754?.ApplyServer != null)
                        {
                            pr9754.ApplyServer(psrv2, 4096, 8);
                            psrv2.NormalizeRanges();
                            File.WriteAllText(Path.Combine(edir, "服务器-9754-4096GB-8卡-数据.txt"),
                                $"CPU={psrv2.Cpu.Name} {psrv2.Cpu.Cores}C/{psrv2.Cpu.Threads}T\n" +
                                $"Mem={psrv2.Mem.InstalledGb}GB total={psrv2.Mem.TotalGb} used={psrv2.Mem.UsedGb} speed={psrv2.Mem.SpeedMhz} slots={psrv2.Mem.SlotsUsed}/{psrv2.Mem.Slots}\n" +
                                $"GPU={psrv2.Gpus.Count} idx={string.Join(",", psrv2.Gpus.Select(g => g.Index))} shared={psrv2.Gpus[0].SharedGb}\n" +
                                $"Nets={psrv2.Nets.Count} Disks={psrv2.Disks.Count} Extras={psrv2.Extras.Count} Proc={psrv2.Processes} Threads={psrv2.Threads}\n");
                            using (var fSrv2 = new MainForm(psrv2))
                            {
                                var _s2 = fSrv2.Handle;
                                fSrv2.FitClient();
                                for (int i = 0; i < 25; i++) fSrv2.TickNow();
                                int gpu0 = psrv2.Cpus.Count + 1 + psrv2.Disks.Count + psrv2.Nets.Count;
                                fSrv2.Select(gpu0); for (int i = 0; i < 12; i++) fSrv2.TickNow();
                                Save(fSrv2, Path.Combine(edir, "服务器-9754-4096GB-8卡-主窗-显卡0.png"));
                                fSrv2.Select(1); for (int i = 0; i < 12; i++) fSrv2.TickNow();
                                Save(fSrv2, Path.Combine(edir, "服务器-9754-4096GB-8卡-主窗-内存.png"));
                            }
                        }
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
                        // 方案增强：重命名 / 排序 / 启动默认 / 导出 / 导入
                        dlgS.DebugSaveScheme("华硕 ROG 全家桶");
                        dlgS.DebugMoveScheme("华硕 ROG 全家桶", 1);
                        dlgS.DebugRenameScheme("联想游戏主机", "联想刃9000K");
                        dlgS.DebugToggleStartupScheme("联想刃9000K");
                        string expJson = dlgS.DebugExportJson();
                        File.WriteAllText(Path.Combine(edir, "方案-导出配置.json"), expJson);
                        bool impOk = SchemeStore.ImportJson(expJson, "导入的配置", out string? impName);
                        File.WriteAllText(Path.Combine(edir, "方案-增强状态.txt"),
                            dlgS.DebugSchemeState() + Environment.NewLine + $"importOk={impOk} imported={impName}");
                        dlgS.DebugImportJson(expJson);
                        dlgS.DebugSave("配置方案", Path.Combine(edir, "方案-增强列表.png"));

                        // 留空自动计算验证：清空内存/显存/范围后自动推导
                        var pa = new Profile();
                        pa.Mem.InstalledGb = 64;
                        pa.Mem.TotalGb = double.NaN; pa.Mem.UsedGb = double.NaN; pa.Mem.CachedGb = double.NaN;
                        pa.Mem.CompressedGb = double.NaN; pa.Mem.CommittedGb = double.NaN; pa.Mem.CommitLimitGb = double.NaN;
                        pa.MemUsedMin = double.NaN; pa.MemUsedMax = double.NaN;
                        pa.Cpu.GhzMin = null; pa.Cpu.GhzMax = null;
                        pa.Gpus[0].MemGb = 24; pa.Gpus[0].SharedGb = double.NaN;
                        pa.Gpus[0].DedMin = null; pa.Gpus[0].DedMax = null; pa.Gpus[0].SharedMin = null; pa.Gpus[0].SharedMax = null;
                        pa.NormalizeRanges();
                        File.WriteAllText(Path.Combine(edir, "自动计算状态.txt"), dlgS.DebugAutoState(pa));
                    }
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(edir, "error.log"), ex.ToString()); }
                Environment.Exit(0);
            }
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
            return;
        }

        // 离屏自检：不显示窗口、不置顶、不抢焦点，直接渲染客户区到 1700x994 位图
        string dir = shots.Substring("--shots=".Length);
        Directory.CreateDirectory(dir);
        try
        {
            AppSettings.TestFilePath = Path.Combine(dir, "settings_test.json");
            try { if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.ThemeMode = "light";
            SchemeStore.TestFilePath = Path.Combine(dir, "schemes_test.json");
            var f = new MainForm(ProfileStore.Load());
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