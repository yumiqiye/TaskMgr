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
                        foreach (var sec in new[] { "运行计数", "系统", "CPU", "运行内存", "存储", "显卡", "网络" })
                            dlg.DebugSave(sec, Path.Combine(edir, sec + ".png"));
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