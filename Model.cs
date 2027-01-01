// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskMgr;

public class CpuSpec
{
    public string Name { get; set; } = "Intel(R) Core(TM) i5-14600K";
    public int Cores { get; set; } = 14;
    public int Threads { get; set; } = 20;
    public double BaseGhz { get; set; } = 3.50;
    public double CurGhz { get; set; } = 4.95;
    public int Socket { get; set; } = 1;
    public string Virtualization { get; set; } = "已启用";
    public string L1 { get; set; } = "1.2 MB";
    public string L2 { get; set; } = "20.0 MB";
    public string L3 { get; set; } = "24.0 MB";
    // 每颗 CPU 自己的波动范围（旧配置为空时由 Profile 旧全局字段迁移）
    public double? LoadMin { get; set; }
    public double? LoadMax { get; set; }
    public double? GhzMin { get; set; }
    public double? GhzMax { get; set; }
    [JsonIgnore] public double LoadLo { get => LoadMin ?? 3; set => LoadMin = value; }
    [JsonIgnore] public double LoadHi { get => LoadMax ?? 9; set => LoadMax = value; }
    [JsonIgnore] public double GhzLo { get => GhzMin ?? 4.80; set => GhzMin = value; }
    [JsonIgnore] public double GhzHi { get => GhzMax ?? 5.10; set => GhzMax = value; }
}

public class MemSpec
{
    public double InstalledGb { get; set; } = 32.0;   // 安装总量（标题显示 32.0 GB DDR4）
    public double TotalGb { get; set; } = 31.8;       // 可用总量（为硬件保留后）
    public double UsedGb { get; set; } = 16.6;
    public int SpeedMhz { get; set; } = 3200;
    public int Slots { get; set; } = 2;
    public int SlotsUsed { get; set; } = 2;
    public string Type { get; set; } = "DDR4";
    public string FormFactor { get; set; } = "DIMM";
    public string HardwareReserved { get; set; } = "230 MB";
    public double CompressedGb { get; set; } = 1.5;
    public double CachedGb { get; set; } = 15.0;
    public double CommittedGb { get; set; } = 33.1;
    public double CommitLimitGb { get; set; } = 35.6;
}

public class DiskSpec
{
    public int Index { get; set; } = 0;
    public string Model { get; set; } = "WDC WD7500BPVT-24HXZT1";
    public string Letters { get; set; } = "F:";
    public string Type { get; set; } = "HDD (SATA)";
    public double CapacityGb { get; set; } = 698.6;     // GiB（1024 进制），界面按真机规则显示 698 GB
    public double FormattedGb { get; set; } = 698.6;    // 已格式化容量 GiB；<=0 时按 CapacityGb 显示
    public bool IsSystem { get; set; } = false;         // 系统磁盘
    public bool HasPageFile { get; set; } = false;      // 页面文件
    public double Load { get; set; } = 2;
    public double? LoadMin { get; set; }
    public double? LoadMax { get; set; }
    public double? RespMin { get; set; }
    public double? RespMax { get; set; }
    public double? ReadMin { get; set; }
    public double? ReadMax { get; set; }
    public double? WriteMin { get; set; }
    public double? WriteMax { get; set; }
    [JsonIgnore] public double LoadLo { get => LoadMin ?? 0; set => LoadMin = value; }
    [JsonIgnore] public double LoadHi { get => LoadMax ?? 4; set => LoadMax = value; }
    [JsonIgnore] public double RespLo { get => RespMin ?? 0; set => RespMin = value; }
    [JsonIgnore] public double RespHi { get => RespMax ?? 0.6; set => RespMax = value; }
    [JsonIgnore] public double ReadLo { get => ReadMin ?? 20; set => ReadMin = value; }
    [JsonIgnore] public double ReadHi { get => ReadMax ?? 420; set => ReadMax = value; }
    [JsonIgnore] public double WriteLo { get => WriteMin ?? 4; set => WriteMin = value; }
    [JsonIgnore] public double WriteHi { get => WriteMax ?? 160; set => WriteMax = value; }

    public double FormattedEffective => FormattedGb > 0 ? FormattedGb : CapacityGb;
}

public class GpuSpec
{
    public int Index { get; set; } = 0;
    public string Name { get; set; } = "NVIDIA GeForce RTX 5060 Ti";
    public double MemGb { get; set; } = 16.0;
    public double SharedGb { get; set; } = 15.9;
    public string Driver { get; set; } = "32.0.16.2101";
    public string DriverDate { get; set; } = "2026/10/19";
    public string DxVersion { get; set; } = "12 (FL 12.2)";
    public string Location { get; set; } = "PCI 总线 1、设备 0、功能 0";
    public string HardwareReserved { get; set; } = "332 MB";
    public double Load { get; set; } = 3;
    public int TempC { get; set; } = 44;
    public double? LoadMin { get; set; }
    public double? LoadMax { get; set; }
    public double? TempMin { get; set; }
    public double? TempMax { get; set; }
    public double? DedMin { get; set; }
    public double? DedMax { get; set; }
    public double? SharedMin { get; set; }
    public double? SharedMax { get; set; }
    [JsonIgnore] public double LoadLo { get => LoadMin ?? 1; set => LoadMin = value; }
    [JsonIgnore] public double LoadHi { get => LoadMax ?? 5; set => LoadMax = value; }
    [JsonIgnore] public double TempLo { get => TempMin ?? 40; set => TempMin = value; }
    [JsonIgnore] public double TempHi { get => TempMax ?? 48; set => TempMax = value; }
    [JsonIgnore] public double DedLo { get => DedMin ?? 4.6; set => DedMin = value; }
    [JsonIgnore] public double DedHi { get => DedMax ?? 5.4; set => DedMax = value; }
    [JsonIgnore] public double SharedLo { get => SharedMin ?? 0.08; set => SharedMin = value; }
    [JsonIgnore] public double SharedHi { get => SharedMax ?? 0.32; set => SharedMax = value; }
}

public class NetSpec
{
    public string Title { get; set; } = "以太网";
    public string AdapterName { get; set; } = "以太网";
    public string Desc { get; set; } = "Realtek Gaming 2.5GbE Family Controller";
    public string ShortName { get; set; } = "以太网";
    public string ConnType { get; set; } = "以太网";
    public string IPv4 { get; set; } = "192.168.3.2";
    public string IPv6 { get; set; } = "2409:8a20:a13:4734:912b:aa50:d110:6bd4";
    public string LinkSpeed { get; set; } = "1 Gbps";
    public bool Active { get; set; } = true;
    public double MaxMbps { get; set; } = 5.0;
    public double PeakMbps { get; set; } = 3.6;
    public double? SendMin { get; set; }
    public double? SendMax { get; set; }
    public double? RecvMin { get; set; }
    public double? RecvMax { get; set; }
    [JsonIgnore] public double SendLo { get => SendMin ?? 42; set => SendMin = value; }
    [JsonIgnore] public double SendHi { get => SendMax ?? 70; set => SendMax = value; }
    [JsonIgnore] public double RecvLo { get => RecvMin ?? 66; set => RecvMin = value; }
    [JsonIgnore] public double RecvHi { get => RecvMax ?? 110; set => RecvMax = value; }
}

public class ExtraSpec
{
    public string Kind { get; set; } = "NPU";
    public int Index { get; set; } = 0;
    public string Name { get; set; } = "Intel(R) AI Boost";
    public string Model { get; set; } = "Intel(R) AI Boost";
    public string Tops { get; set; } = "45 TOPS";
    public string Driver { get; set; } = "32.0.101.6078";
    public string Memory { get; set; } = "共享";
    public double? LoadMin { get; set; }
    public double? LoadMax { get; set; }
    [JsonIgnore] public double LoadLo { get => LoadMin ?? 0; set => LoadMin = value; }
    [JsonIgnore] public double LoadHi { get => LoadMax ?? 6; set => LoadMax = value; }
}

public static class AutoCalc
{
    public static double R1(double v) => Math.Round(v, 1);
    public static double R2(double v) => Math.Round(v, 2);
    public static double MemTotal(MemSpec m)
    {
        double inst = m.InstalledGb > 0 ? m.InstalledGb : 32;
        return Math.Max(0.1, R1(inst - (inst >= 8 ? 0.4 : 0.1)));
    }
    public static double MemUsed(Profile p) => Math.Max(0.1, R1(p.Mem.TotalGb * 0.52));
    public static (double lo, double hi) MemUsedRange(Profile p)
    {
        double tot = Math.Max(0.1, p.Mem.TotalGb);
        return (R1(tot * 0.49), R1(tot * 0.55));
    }
    public static double MemCompressed(Profile p) => R1(Math.Max(0.1, p.Mem.TotalGb * 0.05));
    public static double MemCommitted(Profile p) => R1(Math.Max(0.1, p.Mem.UsedGb > 0 ? p.Mem.UsedGb * 1.8 : p.Mem.TotalGb * 0.85));
    public static double MemCommitLimit(Profile p) => R1(Math.Max(0.1, p.Mem.TotalGb * 1.12));
    public static double MemCached(Profile p) => R1(Math.Max(0.1, p.Mem.TotalGb * 0.46));
    public static (double lo, double hi) PoolRange(Profile p, bool paged)
    {
        double tot = Math.Max(0.1, p.Mem.TotalGb);
        double mid = Math.Max(0.2, R2(tot * 0.03));
        double half = Math.Max(0.01, R2(mid * 0.025));
        return (Math.Max(0, R2(mid - half)), R2(mid + half));
    }
    public static double GpuDedLo(double memGb) => R1(Math.Max(0.1, (memGb > 0 ? memGb : 8) * 0.28));
    public static double GpuDedHi(double memGb) => R1(Math.Max(0.2, (memGb > 0 ? memGb : 8) * 0.34));
    public static double GpuSharedLo(double sharedGb) => R2(Math.Max(0.02, (sharedGb > 0 ? sharedGb : 8) * 0.005));
    public static double GpuSharedHi(double sharedGb) => R2(Math.Max(0.05, (sharedGb > 0 ? sharedGb : 8) * 0.02));
    public static double CpuGhzLo(CpuSpec c)
    {
        double cur = c.CurGhz > 0 ? c.CurGhz : Math.Max(0.1, c.BaseGhz * 1.35);
        return R2(Math.Max(0.1, cur * 0.97));
    }
    public static double CpuGhzHi(CpuSpec c)
    {
        double cur = c.CurGhz > 0 ? c.CurGhz : Math.Max(0.1, c.BaseGhz * 1.35);
        return R2(Math.Max(0.1, cur * 1.03));
    }
    public static (double lo, double hi) DiskRange(DiskSpec d)
    {
        bool ssd = (d.Type ?? "").Contains("SSD", StringComparison.OrdinalIgnoreCase) || (d.Type ?? "").Contains("NVMe", StringComparison.OrdinalIgnoreCase);
        return ssd ? (0, 5) : (0, 3);
    }
    public static (double lo, double hi) DiskRespRange(DiskSpec d)
    {
        bool ssd = (d.Type ?? "").Contains("SSD", StringComparison.OrdinalIgnoreCase) || (d.Type ?? "").Contains("NVMe", StringComparison.OrdinalIgnoreCase);
        return ssd ? (0, 0.6) : (0, 2.4);
    }
    public static (double lo, double hi) DiskReadRange(DiskSpec d)
    {
        bool ssd = (d.Type ?? "").Contains("SSD", StringComparison.OrdinalIgnoreCase) || (d.Type ?? "").Contains("NVMe", StringComparison.OrdinalIgnoreCase);
        return ssd ? (20, 620) : (0, 180);
    }
    public static (double lo, double hi) DiskWriteRange(DiskSpec d)
    {
        bool ssd = (d.Type ?? "").Contains("SSD", StringComparison.OrdinalIgnoreCase) || (d.Type ?? "").Contains("NVMe", StringComparison.OrdinalIgnoreCase);
        return ssd ? (8, 320) : (0, 120);
    }
}

public class Profile
{
    public int SchemaVersion { get; set; } = 0;   // 旧版 profile.json 缺失该字段 → 0 → 迁移时重新读取本机硬件
    public string DeviceName { get; set; } = "ZHAOYUXING_PC";
    public string Manufacturer { get; set; } = "Gigabyte Technology Co., Ltd.";
    public string Model { get; set; } = "B760M GAMING AC DDR4";
    public string SystemType { get; set; } = "64 位操作系统, 基于 x64 的处理器";
    public string OsName { get; set; } = "Microsoft Windows 11 专业工作站版 Insider Preview";
    public string OsVersion { get; set; } = "Dev";
    public string OsBuild { get; set; } = "29698.1000";
    public string Processor { get; set; } = "Intel(R) Core(TM) i5-14600K";
    // 最近一次套用的场景负载（custom / idle / office / gaming / render / full / download）
    public string Scenario { get; set; } = LoadScenarios.Custom;

    public CpuSpec Cpu { get; set; } = new();
    public List<CpuSpec> Cpus { get; set; } = new();
    public MemSpec Mem { get; set; } = new();
    public List<DiskSpec> Disks { get; set; } = new()
    {
        new DiskSpec { Index = 0, Model = "WDC WD7500BPVT-24HXZT1", Letters = "F:", Type = "HDD (SATA)", CapacityGb = 698.6, FormattedGb = 698.6, IsSystem = false, HasPageFile = false },
        new DiskSpec { Index = 1, Model = "ZHITAI Ti600 500GB", Letters = "D: E: C:", Type = "SSD (NVMe)", CapacityGb = 465.8, FormattedGb = 465.2, IsSystem = true, HasPageFile = true },
    };
    public List<NetSpec> Nets { get; set; } = new()
    {
        new NetSpec(),
        new NetSpec { AdapterName = "VMware Network Adapter VMnet8", Desc = "VMware Virtual Ethernet Adapter for VMnet8", ShortName = "VMware Network ...", IPv4 = "", IPv6 = "", Active = false, LinkSpeed = "100 Mbps" },
        new NetSpec { AdapterName = "VMware Network Adapter VMnet1", Desc = "VMware Virtual Ethernet Adapter for VMnet1", ShortName = "VMware Network ...", IPv4 = "", IPv6 = "", Active = false, LinkSpeed = "100 Mbps" },
    };
    public List<GpuSpec> Gpus { get; set; } = new() { new GpuSpec() };
    public List<ExtraSpec> Extras { get; set; } = new();

    public double Processes { get; set; } = 395;
    public double Threads { get; set; } = 8272;
    public double Handles { get; set; } = 223184;
    public long UptimeSeconds { get; set; } = 11507;

    // 波动范围（动态数值在 [Min, Max] 之间随机游走，触边反弹）
    public double CpuLoadMin { get; set; } = 3;
    public double CpuLoadMax { get; set; } = 9;
    public double CpuGhzMin { get; set; } = 4.80;
    public double CpuGhzMax { get; set; } = 5.10;
    public double MemUsedMin { get; set; } = 15.8;
    public double MemUsedMax { get; set; } = 17.4;
    public double DiskLoadMin { get; set; } = 0;
    public double DiskLoadMax { get; set; } = 4;
    public double GpuLoadMin { get; set; } = 1;
    public double GpuLoadMax { get; set; } = 5;
    public int GpuTempMin { get; set; } = 40;
    public int GpuTempMax { get; set; } = 48;
    public double ExtraLoadMin { get; set; } = 0;
    public double ExtraLoadMax { get; set; } = 6;
    public double NetSendMin { get; set; } = 42;
    public double NetSendMax { get; set; } = 70;
    public double NetRecvMin { get; set; } = 66;
    public double NetRecvMax { get; set; } = 110;

    // 计数类（旧配置缺省时按基准值自动推导，见 NormalizeRanges）
    public double? ProcMin { get; set; }
    public double? ProcMax { get; set; }
    public double? ThreadsMin { get; set; }
    public double? ThreadsMax { get; set; }
    public double? HandlesMin { get; set; }
    public double? HandlesMax { get; set; }
    // 内存缓冲池 (GB)
    public double PagedPoolMin { get; set; } = 0.93;
    public double PagedPoolMax { get; set; } = 0.975;
    public double NonPagedPoolMin { get; set; } = 0.95;
    public double NonPagedPoolMax { get; set; } = 0.974;
    // 磁盘平均响应时间 (毫秒)
    public double DiskRespMin { get; set; } = 0.0;
    public double DiskRespMax { get; set; } = 0.6;
    // 磁盘读取 / 写入速度 (KB/秒)
    public double DiskReadMin { get; set; } = 20;
    public double DiskReadMax { get; set; } = 420;
    public double DiskWriteMin { get; set; } = 4;
    public double DiskWriteMax { get; set; } = 160;
    // GPU 专用 / 共享内存已用 (GB)
    public double GpuDedMin { get; set; } = 4.6;
    public double GpuDedMax { get; set; } = 5.4;
    public double GpuSharedMin { get; set; } = 0.08;
    public double GpuSharedMax { get; set; } = 0.32;

    public void NormalizeRanges()
    {
        static double Nz(double v, double fallback) => double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;
        static double R1Half(double v) => Math.Round(v / 2.0, 1);
        Scenario = LoadScenarios.Normalize(Scenario);
        // ---- CPU：支持多颗，旧配置的全局 CPU 范围迁移进第一颗 ----
        if (Cpus == null) Cpus = new();
        Cpus = Cpus.Where(c => c != null).ToList();
        if (Cpus.Count == 0) Cpus.Add(Cpu ?? new CpuSpec());
        if (Cpu == null) Cpu = Cpus[0];
        Cpu = Cpus[0];
        if (CpuLoadMax < CpuLoadMin) (CpuLoadMin, CpuLoadMax) = (CpuLoadMax, CpuLoadMin);
        if (CpuGhzMax < CpuGhzMin) (CpuGhzMin, CpuGhzMax) = (CpuGhzMax, CpuGhzMin);
        foreach (var c in Cpus)
        {
            c.Threads = Math.Clamp(c.Threads, 1, 1024);
            c.Cores = Math.Clamp(c.Cores, 1, c.Threads);
            c.BaseGhz = Nz(c.BaseGhz, 3.5);
            c.CurGhz = Nz(c.CurGhz, c.BaseGhz * 1.35);
            c.LoadMin ??= CpuLoadMin; c.LoadMax ??= CpuLoadMax;
            c.GhzMin ??= AutoCalc.CpuGhzLo(c); c.GhzMax ??= AutoCalc.CpuGhzHi(c);
            if (c.LoadMax < c.LoadMin) (c.LoadMin, c.LoadMax) = (c.LoadMax, c.LoadMin);
            if (c.GhzMax < c.GhzMin) (c.GhzMin, c.GhzMax) = (c.GhzMax, c.GhzMin);
            c.LoadMin = Math.Clamp(c.LoadMin!.Value, 0, 100); c.LoadMax = Math.Clamp(c.LoadMax!.Value, 0, 100);
            c.GhzMin = Math.Max(0, c.GhzMin!.Value); c.GhzMax = Math.Max(0, c.GhzMax!.Value);
        }

        // ---- 内存：空白 / NaN 自动推导可用量、剩余量相关的默认值 ----
        if (Mem == null) Mem = new MemSpec();
        if (double.IsNaN(Mem.InstalledGb) || Mem.InstalledGb <= 0) Mem.InstalledGb = Mem.TotalGb > 0 && !double.IsNaN(Mem.TotalGb) ? Mem.TotalGb : 32;
        if (double.IsNaN(Mem.TotalGb) || Mem.TotalGb <= 0) Mem.TotalGb = AutoCalc.MemTotal(Mem);
        Mem.InstalledGb = Math.Max(Mem.InstalledGb, Mem.TotalGb);
        if (double.IsNaN(Mem.CachedGb)) Mem.CachedGb = AutoCalc.MemCached(this);
        if (double.IsNaN(Mem.CompressedGb)) Mem.CompressedGb = AutoCalc.MemCompressed(this);
        if (double.IsNaN(Mem.UsedGb)) Mem.UsedGb = AutoCalc.MemUsed(this);
        if (double.IsNaN(Mem.CommittedGb)) Mem.CommittedGb = AutoCalc.MemCommitted(this);
        if (double.IsNaN(Mem.CommitLimitGb)) Mem.CommitLimitGb = AutoCalc.MemCommitLimit(this);
        Mem.UsedGb = Nz(Mem.UsedGb, AutoCalc.MemUsed(this));
        Mem.CachedGb = Nz(Mem.CachedGb, AutoCalc.MemCached(this));
        Mem.CompressedGb = Nz(Mem.CompressedGb, AutoCalc.MemCompressed(this));
        Mem.CommittedGb = Nz(Mem.CommittedGb, AutoCalc.MemCommitted(this));
        Mem.CommitLimitGb = Nz(Mem.CommitLimitGb, AutoCalc.MemCommitLimit(this));
        Mem.CachedGb = Math.Clamp(Mem.CachedGb, 0, Mem.TotalGb);
        Mem.CompressedGb = Math.Max(0, Mem.CompressedGb);
        Mem.CommittedGb = Math.Max(0, Mem.CommittedGb);
        Mem.CommitLimitGb = Math.Max(0, Mem.CommitLimitGb);

        // ---- 磁盘：每块磁盘独立范围；列表为空时补一块默认磁盘，保证所有页面都有可显示的数据 ----
        if (Disks == null) Disks = new();
        Disks = Disks.Where(d => d != null).ToList();
        if (Disks.Count == 0)
            Disks.Add(new DiskSpec { Index = 0, Model = "未知磁盘", Letters = "C:", Type = "SSD (NVMe)", CapacityGb = 512, FormattedGb = 512, IsSystem = true, HasPageFile = true });
        if (DiskReadMax < DiskReadMin) (DiskReadMin, DiskReadMax) = (DiskReadMax, DiskReadMin);
        if (DiskWriteMax < DiskWriteMin) (DiskWriteMin, DiskWriteMax) = (DiskWriteMax, DiskWriteMin);
        DiskReadMin = Math.Max(0, DiskReadMin); DiskReadMax = Math.Max(0, DiskReadMax);
        DiskWriteMin = Math.Max(0, DiskWriteMin); DiskWriteMax = Math.Max(0, DiskWriteMax);
        for (int i = 0; i < Disks.Count; i++)
        {
            var d = Disks[i];
            d.Index = i;
            if (string.IsNullOrWhiteSpace(d.Type)) d.Type = "HDD";
            d.CapacityGb = Nz(d.CapacityGb, 512); if (d.CapacityGb <= 0) d.CapacityGb = 512;
            if (double.IsNaN(d.FormattedGb) || d.FormattedGb <= 0) d.FormattedGb = d.CapacityGb;
            d.FormattedGb = Math.Min(d.FormattedGb, d.CapacityGb);
            var dl = AutoCalc.DiskRange(d); var dr = AutoCalc.DiskRespRange(d);
            var dread = AutoCalc.DiskReadRange(d); var dwrite = AutoCalc.DiskWriteRange(d);
            d.LoadMin ??= dl.lo; d.LoadMax ??= dl.hi;
            d.RespMin ??= dr.lo; d.RespMax ??= dr.hi;
            d.ReadMin ??= dread.lo; d.ReadMax ??= dread.hi;
            d.WriteMin ??= dwrite.lo; d.WriteMax ??= dwrite.hi;
            if (d.LoadMax < d.LoadMin) (d.LoadMin, d.LoadMax) = (d.LoadMax, d.LoadMin);
            if (d.RespMax < d.RespMin) (d.RespMin, d.RespMax) = (d.RespMax, d.RespMin);
            if (d.ReadMax < d.ReadMin) (d.ReadMin, d.ReadMax) = (d.ReadMax, d.ReadMin);
            if (d.WriteMax < d.WriteMin) (d.WriteMin, d.WriteMax) = (d.WriteMax, d.WriteMin);
            d.LoadMin = Math.Clamp(d.LoadMin!.Value, 0, 100); d.LoadMax = Math.Clamp(d.LoadMax!.Value, 0, 100);
            d.RespMin = Math.Max(0, d.RespMin!.Value); d.RespMax = Math.Max(0, d.RespMax!.Value);
            d.ReadMin = Math.Max(0, d.ReadMin!.Value); d.ReadMax = Math.Max(0, d.ReadMax!.Value);
            d.WriteMin = Math.Max(0, d.WriteMin!.Value); d.WriteMax = Math.Max(0, d.WriteMax!.Value);
        }

        if (ProcMin == null || ProcMax == null)
        {
            double d1 = Math.Max(3, Math.Round(Processes * 0.02)), d2 = Math.Max(4, Math.Round(Processes * 0.025));
            ProcMin = Math.Max(0, Processes - d1); ProcMax = Processes + d2;
        }
        if (ThreadsMin == null || ThreadsMax == null)
        {
            double d1 = Math.Max(30, Math.Round(Threads * 0.006)), d2 = Math.Round(d1 * 1.25);
            ThreadsMin = Math.Max(0, Threads - d1); ThreadsMax = Threads + d2;
        }
        if (HandlesMin == null || HandlesMax == null)
        {
            double d1 = Math.Max(400, Math.Round(Handles * 0.004)), d2 = Math.Round(d1 * 1.3);
            HandlesMin = Math.Max(0, Handles - d1); HandlesMax = Handles + d2;
        }
        if (string.IsNullOrEmpty(Mem.Type)) Mem.Type = "DDR4";
        if (Mem.InstalledGb <= 0) Mem.InstalledGb = Mem.TotalGb;
        if (double.IsNaN(PagedPoolMin)) PagedPoolMin = 0; if (double.IsNaN(PagedPoolMax)) PagedPoolMax = 0;
        if (double.IsNaN(NonPagedPoolMin)) NonPagedPoolMin = 0; if (double.IsNaN(NonPagedPoolMax)) NonPagedPoolMax = 0;
        if (PagedPoolMax <= 0 && PagedPoolMin <= 0) (PagedPoolMin, PagedPoolMax) = AutoCalc.PoolRange(this, true);
        if (NonPagedPoolMax <= 0 && NonPagedPoolMin <= 0) (NonPagedPoolMin, NonPagedPoolMax) = AutoCalc.PoolRange(this, false);
        // 波动范围按中点对齐显示基准，保证界面上的“已压缩/已提交/已缓存”与手填数值一致
        if (double.IsNaN(MemUsedMin) || double.IsNaN(MemUsedMax))
        {
            var mr = AutoCalc.MemUsedRange(this);
            if (double.IsNaN(MemUsedMin)) MemUsedMin = mr.lo;
            if (double.IsNaN(MemUsedMax)) MemUsedMax = mr.hi;
        }
        if (MemUsedMax < MemUsedMin) (MemUsedMin, MemUsedMax) = (MemUsedMax, MemUsedMin);
        MemUsedMin = Math.Clamp(MemUsedMin, 0, Mem.TotalGb); MemUsedMax = Math.Clamp(MemUsedMax, MemUsedMin, Mem.TotalGb);
        double memMid = (MemUsedMin + MemUsedMax) / 2;
        if (memMid > 0) Mem.UsedGb = Math.Round(memMid, 1);
        // 压缩内存属于“使用中”的一部分；已提交不可能小于使用中，提交上限也不可能小于已提交
        Mem.CompressedGb = Math.Clamp(Mem.CompressedGb, 0, Math.Max(0, Mem.UsedGb));
        Mem.CommittedGb = Math.Max(Mem.CommittedGb, Mem.UsedGb);
        if (Mem.CommitLimitGb < Mem.CommittedGb)
            Mem.CommitLimitGb = Math.Round(Math.Max(Mem.CommittedGb * 1.12, Mem.TotalGb * 1.12), 1);
        if (PagedPoolMax < PagedPoolMin) (PagedPoolMin, PagedPoolMax) = (PagedPoolMax, PagedPoolMin);
        if (NonPagedPoolMax < NonPagedPoolMin) (NonPagedPoolMin, NonPagedPoolMax) = (NonPagedPoolMax, NonPagedPoolMin);
        PagedPoolMin = Math.Max(0, PagedPoolMin); PagedPoolMax = Math.Max(0, PagedPoolMax);
        NonPagedPoolMin = Math.Max(0, NonPagedPoolMin); NonPagedPoolMax = Math.Max(0, NonPagedPoolMax);
        if (Nets == null) Nets = new();
        Nets = Nets.Where(n => n != null).ToList();
        if (Gpus == null) Gpus = new();
        Gpus = Gpus.Where(g => g != null).ToList();
        if (Gpus.Count == 0) Gpus.Add(new GpuSpec());
        if (Extras == null) Extras = new();
        Extras = Extras.Where(e => e != null).ToList();
        for (int i = 0; i < Gpus.Count; i++)
        {
            var g = Gpus[i];
            g.Index = i;
            g.MemGb = Nz(g.MemGb, 8); if (g.MemGb <= 0) g.MemGb = 8;
            if (double.IsNaN(g.SharedGb) || g.SharedGb <= 0) g.SharedGb = R1Half(Mem.TotalGb);
            g.LoadMin ??= GpuLoadMin; g.LoadMax ??= GpuLoadMax;
            g.TempMin ??= GpuTempMin; g.TempMax ??= GpuTempMax;
            g.DedMin ??= AutoCalc.GpuDedLo(g.MemGb); g.DedMax ??= AutoCalc.GpuDedHi(g.MemGb);
            g.SharedMin ??= AutoCalc.GpuSharedLo(g.SharedGb); g.SharedMax ??= AutoCalc.GpuSharedHi(g.SharedGb);
            if (g.LoadMax < g.LoadMin) (g.LoadMin, g.LoadMax) = (g.LoadMax, g.LoadMin);
            if (g.TempMax < g.TempMin) (g.TempMin, g.TempMax) = (g.TempMax, g.TempMin);
            if (g.DedMax < g.DedMin) (g.DedMin, g.DedMax) = (g.DedMax, g.DedMin);
            if (g.SharedMax < g.SharedMin) (g.SharedMin, g.SharedMax) = (g.SharedMax, g.SharedMin);
            g.LoadMin = Math.Clamp(g.LoadMin!.Value, 0, 100); g.LoadMax = Math.Clamp(g.LoadMax!.Value, 0, 100);
            g.TempMin = Math.Clamp(g.TempMin!.Value, 0, 120); g.TempMax = Math.Clamp(g.TempMax!.Value, 0, 120);
            g.DedMin = Math.Clamp(g.DedMin!.Value, 0, g.MemGb); g.DedMax = Math.Clamp(g.DedMax!.Value, 0, g.MemGb);
            g.SharedMin = Math.Clamp(g.SharedMin!.Value, 0, g.SharedGb); g.SharedMax = Math.Clamp(g.SharedMax!.Value, 0, g.SharedGb);
        }
        for (int i = 0; i < Nets.Count; i++)
        {
            var n = Nets[i];
            n.SendMin ??= NetSendMin; n.SendMax ??= NetSendMax;
            n.RecvMin ??= NetRecvMin; n.RecvMax ??= NetRecvMax;
            if (n.SendMax < n.SendMin) (n.SendMin, n.SendMax) = (n.SendMax, n.SendMin);
            if (n.RecvMax < n.RecvMin) (n.RecvMin, n.RecvMax) = (n.RecvMax, n.RecvMin);
            n.SendMin = Math.Max(0, n.SendMin!.Value); n.SendMax = Math.Max(0, n.SendMax!.Value);
            n.RecvMin = Math.Max(0, n.RecvMin!.Value); n.RecvMax = Math.Max(0, n.RecvMax!.Value);
            n.MaxMbps = Nz(n.MaxMbps, 5); if (n.MaxMbps <= 0) n.MaxMbps = 5;
            n.PeakMbps = Math.Clamp(Nz(n.PeakMbps, 0), 0, n.MaxMbps);
        }
        for (int i = 0; i < Extras.Count; i++)
        {
            var e = Extras[i];
            e.Index = i;
            e.LoadMin ??= ExtraLoadMin; e.LoadMax ??= ExtraLoadMax;
            if (e.LoadMax < e.LoadMin) (e.LoadMin, e.LoadMax) = (e.LoadMax, e.LoadMin);
            e.LoadMin = Math.Clamp(e.LoadMin!.Value, 0, 100); e.LoadMax = Math.Clamp(e.LoadMax!.Value, 0, 100);
        }
    }

    public string UptimeText()
    {
        long s = Math.Max(0, UptimeSeconds);
        return $"{s / 86400}:{s % 86400 / 3600:00}:{s % 3600 / 60:00}:{s % 60:00}";
    }
}

public static class ProfileStore
{
    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskMgrProfile");
    public static string FilePath => Path.Combine(Dir, "profile.json");

    private static readonly JsonSerializerOptions Opt = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static Profile Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(FilePath), Opt);
                if (p != null && p.SchemaVersion >= 3) { p.NormalizeRanges(); return p; }
                // 旧版配置（缺少磁盘型号/已格式化/系统磁盘/页面文件/读写速度等字段）→ 备份后按本机真实硬件重新生成
                try { File.Copy(FilePath, Path.Combine(Dir, (p?.SchemaVersion ?? 0) >= 2 ? "profile.v2.bak" : "profile.v1.bak"), true); } catch { }
            }
        }
        catch { }
        // 现有 profile.json 无法读取/解析时，先留一份 profile.bak，再按本机硬件重建，避免直接覆盖用户配置
        try { if (File.Exists(FilePath)) File.Copy(FilePath, Path.Combine(Dir, "profile.bak"), true); } catch { }
        var def = HardwareDetect.Detect();
        def.NormalizeRanges();
        Save(def);
        return def;
    }

    public static void Save(Profile p)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(p, Opt));
        }
        catch { }
    }

    public static string ToJson(Profile p)
    {
        p.NormalizeRanges();
        return JsonSerializer.Serialize(p, Opt);
    }

    public static Profile? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(json, Opt);
            if (p == null) return null;
            p.SchemaVersion = Math.Max(3, p.SchemaVersion);
            if (p.Cpus == null) p.Cpus = new();
            if (p.Gpus == null) p.Gpus = new();
            if (p.Disks == null) p.Disks = new();
            if (p.Nets == null) p.Nets = new();
            if (p.Mem == null) p.Mem = new();
            p.NormalizeRanges();
            return p;
        }
        catch { return null; }
    }

    public static Profile? LoadFile(string path)
    {
        try { return FromJson(File.ReadAllText(path)); }
        catch { return null; }
    }

    public static bool SaveFile(string path, Profile p)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, ToJson(p));
            return true;
        }
        catch { return false; }
    }
}

// 应用设置（主题 / 启动默认方案 / 窗口位置）
public static class AppSettings
{
    private sealed class Data
    {
        public string ThemeMode { get; set; } = "system";
        public string StartupScheme { get; set; } = "";
        public string WindowBounds { get; set; } = "";
        public double WindowScale { get; set; } = 0;
        public string LastDevice { get; set; } = "";
        public int LastCpuView { get; set; } = 0;
        public string LastPage { get; set; } = "perf";
        public long LastExitUtcTicks { get; set; } = 0;
        public string DefaultStartPage { get; set; } = "proc";
        public string UpdateSpeed { get; set; } = "normal";
        public bool AlwaysOnTop { get; set; } = false;
        public bool MinimizeOnUse { get; set; } = false;
        public bool HideWhenMinimized { get; set; } = false;
        public bool ShowFullAccountName { get; set; } = false;
        public bool ShowHistory { get; set; } = false;
        public bool ShowEcoModeConfirm { get; set; } = true;
        public bool DumpAbortOnLowMemory { get; set; } = false;
        public bool DumpCaptureHypervisor { get; set; } = false;
        public bool DumpCaptureNonEssential { get; set; } = false;
        public bool DumpCaptureUserPages { get; set; } = false;
    }

    private static bool _loaded;
    private static Data _d = new();

    public static string FilePath => Path.Combine(ProfileStore.Dir, "settings.json");

    private static readonly JsonSerializerOptions Opt = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (File.Exists(FilePath))
            {
                var d = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath), Opt);
                if (d != null) _d = d;
            }
        }
        catch { }
        _d.ThemeMode = T.NormalizeMode(_d.ThemeMode);
        _d.StartupScheme ??= "";
        _d.WindowBounds ??= "";
        if (_d.WindowScale < 0.5 || _d.WindowScale > 8) _d.WindowScale = 0;
        _d.LastDevice ??= "";
        if (_d.LastCpuView < 0 || _d.LastCpuView > 7) _d.LastCpuView = 0;
        _d.LastPage = NormalizePage(_d.LastPage);
        if (_d.LastExitUtcTicks < 0) _d.LastExitUtcTicks = 0;
        _d.DefaultStartPage = NormalizeStartPage(_d.DefaultStartPage);
        _d.UpdateSpeed = NormalizeSpeed(_d.UpdateSpeed);
    }

    private static string NormalizePage(string? page)
    {
        page = (page ?? "").Trim().ToLowerInvariant();
        return page is "proc" or "perf" or "hist" or "startup" or "users" or "details" or "services" or "settings" ? page : "perf";
    }

    private static string NormalizeStartPage(string? page)
    {
        page = (page ?? "").Trim().ToLowerInvariant();
        return page is "proc" or "perf" or "hist" or "startup" or "users" or "details" or "services" ? page : "proc";
    }

    private static string NormalizeSpeed(string? speed)
    {
        speed = (speed ?? "").Trim().ToLowerInvariant();
        return speed is "high" or "normal" or "low" or "paused" ? speed : "normal";
    }

    public static string ThemeMode
    {
        get { EnsureLoaded(); return _d.ThemeMode; }
        set { EnsureLoaded(); _d.ThemeMode = T.NormalizeMode(value); }
    }

    public static string StartupScheme
    {
        get { EnsureLoaded(); return _d.StartupScheme ?? ""; }
        set { EnsureLoaded(); _d.StartupScheme = (value ?? "").Trim(); }
    }

    public static string WindowBounds
    {
        get { EnsureLoaded(); return _d.WindowBounds ?? ""; }
        set { EnsureLoaded(); _d.WindowBounds = value ?? ""; }
    }

    public static double WindowScale
    {
        get { EnsureLoaded(); return _d.WindowScale; }
        set { EnsureLoaded(); _d.WindowScale = value; }
    }

    public static string LastDevice
    {
        get { EnsureLoaded(); return _d.LastDevice ?? ""; }
        set { EnsureLoaded(); _d.LastDevice = (value ?? "").Trim(); }
    }

    public static int LastCpuView
    {
        get { EnsureLoaded(); return _d.LastCpuView; }
        set { EnsureLoaded(); _d.LastCpuView = value < 0 || value > 7 ? 0 : value; }
    }

    public static string LastPage
    {
        get { EnsureLoaded(); return _d.LastPage; }
        set { EnsureLoaded(); _d.LastPage = NormalizePage(value); }
    }

    public static string DefaultStartPage
    {
        get { EnsureLoaded(); return _d.DefaultStartPage; }
        set { EnsureLoaded(); _d.DefaultStartPage = NormalizeStartPage(value); }
    }

    public static string UpdateSpeed
    {
        get { EnsureLoaded(); return _d.UpdateSpeed; }
        set { EnsureLoaded(); _d.UpdateSpeed = NormalizeSpeed(value); }
    }

    public static bool AlwaysOnTop
    {
        get { EnsureLoaded(); return _d.AlwaysOnTop; }
        set { EnsureLoaded(); _d.AlwaysOnTop = value; }
    }

    public static bool MinimizeOnUse
    {
        get { EnsureLoaded(); return _d.MinimizeOnUse; }
        set { EnsureLoaded(); _d.MinimizeOnUse = value; }
    }

    public static bool HideWhenMinimized
    {
        get { EnsureLoaded(); return _d.HideWhenMinimized; }
        set { EnsureLoaded(); _d.HideWhenMinimized = value; }
    }

    public static bool ShowFullAccountName
    {
        get { EnsureLoaded(); return _d.ShowFullAccountName; }
        set { EnsureLoaded(); _d.ShowFullAccountName = value; }
    }

    public static bool ShowHistory
    {
        get { EnsureLoaded(); return _d.ShowHistory; }
        set { EnsureLoaded(); _d.ShowHistory = value; }
    }

    public static bool ShowEcoModeConfirm
    {
        get { EnsureLoaded(); return _d.ShowEcoModeConfirm; }
        set { EnsureLoaded(); _d.ShowEcoModeConfirm = value; }
    }

    public static bool DumpAbortOnLowMemory
    {
        get { EnsureLoaded(); return _d.DumpAbortOnLowMemory; }
        set { EnsureLoaded(); _d.DumpAbortOnLowMemory = value; }
    }

    public static bool DumpCaptureHypervisor
    {
        get { EnsureLoaded(); return _d.DumpCaptureHypervisor; }
        set { EnsureLoaded(); _d.DumpCaptureHypervisor = value; }
    }

    public static bool DumpCaptureNonEssential
    {
        get { EnsureLoaded(); return _d.DumpCaptureNonEssential; }
        set { EnsureLoaded(); _d.DumpCaptureNonEssential = value; }
    }

    public static bool DumpCaptureUserPages
    {
        get { EnsureLoaded(); return _d.DumpCaptureUserPages; }
        set { EnsureLoaded(); _d.DumpCaptureUserPages = value; }
    }

    // 上次正常退出时的 UTC 时间戳（仅用于续接正常运行时间，不参与配置导出）
    public static long LastExitUtcTicks
    {
        get { EnsureLoaded(); return _d.LastExitUtcTicks; }
        set { EnsureLoaded(); _d.LastExitUtcTicks = Math.Max(0, value); }
    }

    public static void Save()
    {
        try
        {
            EnsureLoaded();
            Directory.CreateDirectory(ProfileStore.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_d, Opt));
        }
        catch { }
    }
}

// 多套配置方案：独立保存在配置目录 schemes.json，不影响当前 profile.json
internal sealed class ConfigScheme
{
    public string Name { get; set; } = "";
    public string SavedAt { get; set; } = "";
    public Profile Profile { get; set; } = new();
}

internal static class SchemeStore
{
    private static readonly JsonSerializerOptions Opt = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string FilePath => Path.Combine(ProfileStore.Dir, "schemes.json");

    public static List<ConfigScheme> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var list = JsonSerializer.Deserialize<List<ConfigScheme>>(File.ReadAllText(FilePath), Opt);
                if (list != null)
                {
                    // 逐项归一化：单个方案损坏时只跳过该方案，不连累其他正常方案，也避免后续保存把整份 schemes.json 清空
                    var good = new List<ConfigScheme>();
                    foreach (var s in list)
                    {
                        if (s == null || string.IsNullOrWhiteSpace(s.Name)) continue;
                        try
                        {
                            if (s.Profile == null) s.Profile = new Profile();
                            s.Profile.NormalizeRanges();
                            good.Add(s);
                        }
                        catch { }
                    }
                    return good;
                }
            }
        }
        catch { }
        return new List<ConfigScheme>();
    }

    public static void SaveAll(List<ConfigScheme> list)
    {
        try
        {
            Directory.CreateDirectory(ProfileStore.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(list, Opt));
        }
        catch { }
    }

    public static bool Save(string name, Profile profile)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return false;
        var list = Load();
        var snap = Clone(profile);
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        var existing = list.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        bool replaced = existing != null;
        if (existing != null)
        {
            existing.Name = name;
            existing.SavedAt = now;
            existing.Profile = snap;
        }
        else
        {
            list.Insert(0, new ConfigScheme { Name = name, SavedAt = now, Profile = snap });
        }
        SaveAll(list);
        return replaced;
    }

    public static void Delete(string name)
    {
        var list = Load();
        int removed = list.RemoveAll(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (removed > 0) SaveAll(list);
        if (string.Equals(AppSettings.StartupScheme, name, StringComparison.OrdinalIgnoreCase))
        {
            AppSettings.StartupScheme = "";
            AppSettings.Save();
        }
    }

    public static bool Rename(string oldName, string newName)
    {
        oldName = (oldName ?? "").Trim(); newName = (newName ?? "").Trim();
        if (oldName.Length == 0 || newName.Length == 0) return false;
        if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase)) return true;
        var list = Load();
        var it = list.FirstOrDefault(x => string.Equals(x.Name, oldName, StringComparison.OrdinalIgnoreCase));
        if (it == null) return false;
        if (list.Any(x => !ReferenceEquals(x, it) && string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase))) return false;
        it.Name = newName;
        SaveAll(list);
        if (string.Equals(AppSettings.StartupScheme, oldName, StringComparison.OrdinalIgnoreCase))
        {
            AppSettings.StartupScheme = newName;
            AppSettings.Save();
        }
        return true;
    }

    public static bool Move(string name, int delta)
    {
        var list = Load();
        int idx = list.FindIndex(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        int ni = idx + delta;
        if (idx < 0 || ni < 0 || ni >= list.Count) return false;
        (list[idx], list[ni]) = (list[ni], list[idx]);
        SaveAll(list);
        return true;
    }

    public static Profile Clone(Profile p)
    {
        var json = JsonSerializer.Serialize(p, Opt);
        var c = JsonSerializer.Deserialize<Profile>(json, Opt) ?? new Profile();
        c.SchemaVersion = Math.Max(3, c.SchemaVersion);
        c.NormalizeRanges();
        return c;
    }

    // 把方案内容原地写入当前 Profile，保持调用方持有的 Profile 引用不变
    public static void CopyInto(Profile dst, Profile src)
    {
        foreach (var prop in typeof(Profile).GetProperties())
        {
            if (!prop.CanRead || !prop.CanWrite) continue;
            try { prop.SetValue(dst, prop.GetValue(src)); } catch { }
        }
        dst.SchemaVersion = Math.Max(3, dst.SchemaVersion);
        dst.NormalizeRanges();
    }
}