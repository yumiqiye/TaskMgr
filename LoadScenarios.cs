// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

namespace TaskMgr;

// 场景负载：按当前硬件规格（核心数、内存总量、显存、硬盘类型、网卡速率）整体改写各设备的波动范围。
// 所有结果都只是“范围”，实时数值仍由 PerfPage 的平滑随机游走产生；切换时由 PerfPage 做 12 秒过渡。
public static class LoadScenarios
{
    public const string Custom = "custom";
    public const string Idle = "idle";
    public const string Office = "office";
    public const string Gaming = "gaming";
    public const string Render = "render";
    public const string Full = "full";
    public const string Download = "download";

    public static readonly (string Key, string Name)[] All =
    {
        (Custom, "自定义"),
        (Idle, "空闲"),
        (Office, "办公"),
        (Gaming, "游戏"),
        (Render, "渲染"),
        (Full, "满载"),
        (Download, "下载")
    };

    public static string Normalize(string? key)
    {
        switch ((key ?? "").Trim().ToLowerInvariant())
        {
            case Idle: case "空载": return Idle;
            case Office: case "日常": return Office;
            case Gaming: case "game": return Gaming;
            case Render: case "rendering": return Render;
            case Full: case "stress": case "满载测试": return Full;
            case Download: case "downloading": return Download;
            case Custom: case "": return Custom;
            default: return Custom;
        }
    }

    public static string Label(string? key)
    {
        key = Normalize(key);
        foreach (var (k, n) in All) if (k == key) return n;
        return "自定义";
    }

    public static void Apply(Profile p, string? key)
    {
        key = Normalize(key);
        p.Scenario = key;
        if (key == Custom) return;

        ApplyCpu(p, key);
        ApplyMem(p, key);
        ApplyDisks(p, key);
        ApplyGpus(p, key);
        ApplyNets(p, key);
        ApplyExtras(p, key);
        ApplyCounts(p, key);
        p.NormalizeRanges();
    }

    private static double R1(double v) => Math.Round(v, 1);
    private static double R2(double v) => Math.Round(v, 2);

    private static (double lo, double hi) Pair(double a, double b)
    {
        a = Math.Max(0, a); b = Math.Max(0, b);
        return a <= b ? (a, b) : (b, a);
    }

    private static void ApplyCpu(Profile p, string key)
    {
        // 利用率（截图取整后的百分比范围）
        var (loadLo, loadHi) = key switch
        {
            Idle => (1.0, 5.0),
            Office => (6.0, 18.0),
            Gaming => (32.0, 62.0),
            Render => (82.0, 99.0),
            Full => (92.0, 100.0),
            Download => (3.0, 12.0),
            _ => (3.0, 9.0)
        };
        // 运行速度相对“当前速度 / 最大睿频”的比例
        var (gLo, gHi) = key switch
        {
            Idle => (0.68, 0.84),
            Office => (0.78, 0.93),
            Gaming => (0.94, 1.00),
            Render => (0.97, 1.01),
            Full => (1.00, 1.02),
            Download => (0.76, 0.90),
            _ => (0.95, 1.02)
        };
        foreach (var c in p.Cpus)
        {
            double cur = c.CurGhz > 0.05 ? c.CurGhz : Math.Max(0.5, c.BaseGhz * 1.25);
            var (g1, g2) = Pair(R2(cur * gLo), R2(cur * gHi));
            if (Math.Abs(g2 - g1) < 0.02) g2 = R2(g1 + 0.05);
            c.LoadMin = Math.Clamp(loadLo, 0, 100);
            c.LoadMax = Math.Clamp(loadHi, 0, 100);
            c.GhzMin = Math.Max(0.05, g1);
            c.GhzMax = Math.Max(c.GhzMin!.Value + 0.02, g2);
        }
    }

    private static void ApplyMem(Profile p, string key)
    {
        double total = Math.Max(0.1, p.Mem.TotalGb);
        var (pLo, pHi, cacheLo, cacheHi) = key switch
        {
            Idle => (0.12, 0.18, 0.44, 0.50),
            Office => (0.30, 0.42, 0.43, 0.48),
            Gaming => (0.50, 0.64, 0.38, 0.44),
            Render => (0.62, 0.78, 0.30, 0.36),
            Full => (0.84, 0.94, 0.20, 0.26),
            Download => (0.26, 0.38, 0.46, 0.52),
            _ => (0.48, 0.58, 0.40, 0.46)
        };
        var (lo, hi) = Pair(R1(total * pLo), R1(total * pHi));
        lo = Math.Clamp(lo, 0.1, Math.Max(0.2, total - 0.2));
        hi = Math.Clamp(Math.Max(hi, lo + 0.1), lo, Math.Max(lo, total * 0.97));
        p.MemUsedMin = lo;
        p.MemUsedMax = hi;

        double used = R1((lo + hi) / 2);
        p.Mem.UsedGb = used;
        p.Mem.CachedGb = Math.Clamp(R1(total * (cacheLo + cacheHi) / 2), 0, total * 0.75);
        p.Mem.CompressedGb = Math.Clamp(R1(used * 0.16), 0, total * 0.2);
        p.Mem.CommittedGb = R1(Math.Max(used * 1.35, used + total * 0.05));
        p.Mem.CommitLimitGb = R1(Math.Max(p.Mem.CommittedGb * 1.12, total * 1.12));

        double pool = key switch
        {
            Full => 1.28,
            Render => 1.12,
            Gaming => 1.05,
            Office => 0.98,
            Download => 0.96,
            Idle => 0.86,
            _ => 1.0
        };
        var (p1, p2) = Pair(R2(total * 0.027 * pool), R2(total * 0.033 * pool));
        p.PagedPoolMin = p1; p.PagedPoolMax = Math.Max(p1 + 0.01, p2);
        var (n1, n2) = Pair(R2(total * 0.023 * pool), R2(total * 0.028 * pool));
        p.NonPagedPoolMin = n1; p.NonPagedPoolMax = Math.Max(n1 + 0.01, n2);
    }

    private static void ApplyDisks(Profile p, string key)
    {
        // 基于 SSD / HDD 区分速度量级；顺序：活动时间 %、响应 ms、读取 KB/s、写入 KB/s
        foreach (var d in p.Disks)
        {
            bool ssd = (d.Type ?? "").IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0
                       || (d.Model ?? "").IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0
                       || (d.Model ?? "").IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0;
            double k = ssd ? 1.0 : 0.16;
            double loadLo, loadHi, respLo, respHi, readLo, readHi, writeLo, writeHi;
            switch (key)
            {
                case Idle:
                    loadLo = 0; loadHi = 2; respLo = 0; respHi = ssd ? 0.4 : 2.5;
                    readLo = 0; readHi = 40 * k; writeLo = 0; writeHi = 18 * k; break;
                case Office:
                    loadLo = 2; loadHi = 12; respLo = 0.1; respHi = ssd ? 1.2 : 6.5;
                    readLo = 50 * k; readHi = 1500 * k; writeLo = 20 * k; writeHi = 650 * k; break;
                case Gaming:
                    loadLo = 8; loadHi = 38; respLo = 0.2; respHi = ssd ? 2.4 : 12;
                    readLo = 650 * k; readHi = 24000 * k; writeLo = 120 * k; writeHi = 5200 * k; break;
                case Render:
                    loadLo = 34; loadHi = 78; respLo = 0.4; respHi = ssd ? 4.5 : 18;
                    readLo = 1800 * k; readHi = 65000 * k; writeLo = 600 * k; writeHi = 18000 * k; break;
                case Full:
                    loadLo = 72; loadHi = 100; respLo = 0.8; respHi = ssd ? 6.5 : 25;
                    readLo = 5200 * k; readHi = 120000 * k; writeLo = 1500 * k; writeHi = 42000 * k; break;
                case Download:
                    loadLo = 18; loadHi = 58; respLo = 0.1; respHi = ssd ? 2.0 : 9.5;
                    readLo = 100 * k; readHi = 1500 * k; writeLo = 1800 * k; writeHi = 46000 * k; break;
                default:
                    continue;
            }
            d.LoadMin = loadLo; d.LoadMax = loadHi;
            d.RespMin = R1(respLo); d.RespMax = R1(respHi);
            d.ReadMin = R1(readLo); d.ReadMax = R1(Math.Max(readLo + 1, readHi));
            d.WriteMin = R1(writeLo); d.WriteMax = R1(Math.Max(writeLo + 1, writeHi));
        }
    }

    private static void ApplyGpus(Profile p, string key)
    {
        // 顺序：利用率 %、温度 °C、专用显存占总量比例、共享显存占总量比例
        foreach (var g in p.Gpus)
        {
            double loadLo, loadHi, tempLo, tempHi, dedLo, dedHi, shLo, shHi;
            switch (key)
            {
                case Idle:
                    loadLo = 0; loadHi = 3; tempLo = 34; tempHi = 42; dedLo = 0.02; dedHi = 0.04; shLo = 0.002; shHi = 0.008; break;
                case Office:
                    loadLo = 3; loadHi = 12; tempLo = 38; tempHi = 46; dedLo = 0.06; dedHi = 0.12; shLo = 0.004; shHi = 0.014; break;
                case Gaming:
                    loadLo = 82; loadHi = 99; tempLo = 62; tempHi = 76; dedLo = 0.62; dedHi = 0.78; shLo = 0.03; shHi = 0.07; break;
                case Render:
                    loadLo = 65; loadHi = 95; tempLo = 66; tempHi = 80; dedLo = 0.55; dedHi = 0.75; shLo = 0.04; shHi = 0.09; break;
                case Full:
                    loadLo = 96; loadHi = 100; tempLo = 78; tempHi = 88; dedLo = 0.82; dedHi = 0.95; shLo = 0.08; shHi = 0.16; break;
                case Download:
                    loadLo = 1; loadHi = 6; tempLo = 36; tempHi = 44; dedLo = 0.03; dedHi = 0.06; shLo = 0.004; shHi = 0.014; break;
                default:
                    continue;
            }
            double vram = Math.Max(0.5, g.MemGb);
            double shared = Math.Max(0.1, g.SharedGb);
            g.LoadMin = loadLo; g.LoadMax = loadHi;
            g.TempMin = tempLo; g.TempMax = tempHi;
            var (dl, dh) = Pair(R2(vram * dedLo), R2(vram * dedHi));
            var (sl, sh) = Pair(R2(shared * shLo), R2(shared * shHi));
            g.DedMin = Math.Clamp(dl, 0, vram); g.DedMax = Math.Clamp(Math.Max(dh, dl + 0.01), 0, vram);
            g.SharedMin = Math.Clamp(sl, 0, shared); g.SharedMax = Math.Clamp(Math.Max(sh, sl + 0.01), 0, shared);
        }
    }

    private static void ApplyNets(Profile p, string key)
    {
        // 发送/接收占网卡速率的比例，数值单位 Kbps
        foreach (var n in p.Nets)
        {
            if (!n.Active) continue;
            double fS0, fS1, fR0, fR1;
            switch (key)
            {
                case Idle: fS0 = 0.002; fS1 = 0.008; fR0 = 0.004; fR1 = 0.015; break;
                case Office: fS0 = 0.010; fS1 = 0.040; fR0 = 0.040; fR1 = 0.120; break;
                case Gaming: fS0 = 0.030; fS1 = 0.100; fR0 = 0.120; fR1 = 0.350; break;
                case Render: fS0 = 0.015; fS1 = 0.050; fR0 = 0.030; fR1 = 0.100; break;
                case Full: fS0 = 0.060; fS1 = 0.180; fR0 = 0.300; fR1 = 0.720; break;
                case Download: fS0 = 0.020; fS1 = 0.080; fR0 = 0.550; fR1 = 0.880; break;
                default: continue;
            }
            double cap = Math.Max(0.1, n.MaxMbps) * 1000.0;
            double sl = Math.Max(1, R1(cap * fS0)), sh = Math.Max(sl + 1, R1(cap * fS1));
            double rl = Math.Max(1, R1(cap * fR0)), rh = Math.Max(rl + 1, R1(cap * fR1));
            n.SendMin = sl; n.SendMax = sh;
            n.RecvMin = rl; n.RecvMax = rh;
            n.PeakMbps = Math.Clamp(rh / 1000.0 * 0.9, 0.05, Math.Max(0.1, n.MaxMbps) * 0.98);
        }
    }

    private static void ApplyExtras(Profile p, string key)
    {
        var (lo, hi) = key switch
        {
            Idle => (0.0, 2.0),
            Office => (3.0, 12.0),
            Gaming => (1.0, 8.0),
            Render => (10.0, 28.0),
            Full => (72.0, 96.0),
            Download => (1.0, 5.0),
            _ => (0.0, 5.0)
        };
        foreach (var e in p.Extras)
        {
            e.LoadMin = lo; e.LoadMax = hi;
        }
    }

    private static void ApplyCounts(Profile p, string key)
    {
        double p0, p1, t0, t1, h0, h1;
        switch (key)
        {
            case Idle: p0 = 0.95; p1 = 1.00; t0 = 0.88; t1 = 0.96; h0 = 0.86; h1 = 0.94; break;
            case Office: p0 = 0.98; p1 = 1.04; t0 = 0.96; t1 = 1.08; h0 = 0.94; h1 = 1.08; break;
            case Gaming: p0 = 1.00; p1 = 1.08; t0 = 1.02; t1 = 1.18; h0 = 0.98; h1 = 1.14; break;
            case Render: p0 = 0.98; p1 = 1.06; t0 = 1.12; t1 = 1.45; h0 = 1.06; h1 = 1.34; break;
            case Full: p0 = 1.05; p1 = 1.16; t0 = 1.28; t1 = 1.70; h0 = 1.18; h1 = 1.52; break;
            case Download: p0 = 0.98; p1 = 1.05; t0 = 0.98; t1 = 1.10; h0 = 0.96; h1 = 1.10; break;
            default: return;
        }
        double bp = Math.Max(1, p.Processes), bt = Math.Max(1, p.Threads), bh = Math.Max(1, p.Handles);
        var (pl, ph) = Pair(Math.Round(bp * p0), Math.Round(bp * p1));
        var (tl, th) = Pair(Math.Round(bt * t0), Math.Round(bt * t1));
        var (hl, hh) = Pair(Math.Round(bh * h0), Math.Round(bh * h1));
        p.ProcMin = pl; p.ProcMax = Math.Max(pl + 1, ph);
        p.ThreadsMin = tl; p.ThreadsMax = Math.Max(tl + 1, th);
        p.HandlesMin = hl; p.HandlesMax = Math.Max(hl + 1, hh);
    }
}