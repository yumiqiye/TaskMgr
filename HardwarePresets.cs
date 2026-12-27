// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

namespace TaskMgr;

// “添加硬件”页面使用的硬件预设。每个预设都是一套完整、可用于界面的规格数据。
// Company / Series 用于按公司、系列筛选。
internal sealed class HardwarePreset
{
    public string Company { get; init; } = "";
    public string Series { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public string ActionText { get; init; } = "添加";
    public string NavigateTo { get; init; } = "";
    public bool ReplacesAll { get; init; }
    public Action<Profile> Apply { get; init; } = _ => { };

    // 服务器整机：点击后在二级窗口中选择内存容量与显卡数量
    public Action<Profile, double, int>? ApplyServer { get; init; }
    public double[] ServerMemoryChoicesGb { get; init; } = { 256, 512, 768, 1024, 4096 };
    public int[] ServerGpuChoices { get; init; } = { 1, 2, 4, 8 };
    public double ServerDefaultMemoryGb { get; init; } = 512;
    public int ServerDefaultGpuCount { get; init; } = 2;
    public string ServerCpuShort { get; init; } = "";
    public string ServerCpuSummary { get; init; } = "";
    public int ServerMemSpeedMhz { get; init; } = 8000;
    public string ServerGpuName { get; init; } = "NVIDIA RTX PRO 6000 Blackwell";
    public double ServerGpuMemGb { get; init; } = 96;
}

internal static class HardwarePresets
{
    public static readonly string[] Categories = { "品牌机", "服务器", "全家桶", "处理器", "运行内存", "存储", "显卡", "网络", "扩展设备" };

    public static List<HardwarePreset> For(string category) => category switch
    {
        "品牌机" => MachinePresets(),
        "服务器" => ServerPresets(),
        "全家桶" => FamilyPresets(),
        "处理器" => CpuPresets(),
        "运行内存" => MemoryPresets(),
        "存储" => DiskPresets(),
        "显卡" => GpuPresets(),
        "网络" => NetPresets(),
        "扩展设备" => ExtraPresets(),
        _ => new List<HardwarePreset>()
    };

    // ---------------- 品牌机（整套套用） ----------------
    private static List<HardwarePreset> MachinePresets() => new()
    {
        Machine("联想", "拯救者 刃9000K", "联想 拯救者 刃9000K 2024",
            "整机套用 · i9-14900K · 64 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "LEGION-9000K", "LENOVO", "90V7000ACD",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 20.0, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 24.0, CommittedGb = 30.5, CommitLimitGb = 69.5
            }, 17.5, 22.5,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 66, 62, 106) },
            345, 4980, 148000),

        Machine("联想", "拯救者 刃7000P", "联想 拯救者 刃7000P 2025",
            "整机套用 · Ryzen 9 9950X3D · 32 GB DDR5 · RX 9070 XT 16 GB · 1 TB NVMe · 2.5GbE",
            "LEGION-7000P", "LENOVO", "90W0000ACD",
            BrandCpu("AMD Ryzen 9 9950X3D 16-Core Processor", 16, 32, 4.30, 5.70, "1.3 MB", "16.0 MB", "128.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.8, SpeedMhz = 6000, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.2, CachedGb = 12.0, CommittedGb = 17.0, CommitLimitGb = 35.6
            }, 10.2, 13.4,
            BrandDisk("Samsung SSD 990 PRO 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("AMD Radeon RX 9070 XT", 16.0, 15.9, AmdDriver, AmdDate, "256 MB", 1.2, 2.6),
            new[] { BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 40, 68, 64, 108) },
            330, 4720, 139000),

        Machine("联想", "天逸 510S", "联想 天逸 510S 2024",
            "整机套用 · i5-14400 · 16 GB DDR5 · RTX 4060 8 GB · 1 TB SSD · 1GbE",
            "TIANYI-510S", "LENOVO", "90V4000ACD",
            BrandCpu("Intel(R) Core(TM) i5-14400", 10, 16, 2.50, 4.70, "0.9 MB", "9.5 MB", "20.0 MB"),
            new MemSpec
            {
                InstalledGb = 16.0, TotalGb = 15.8, UsedGb = 7.1, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 0.8, CachedGb = 8.2, CommittedGb = 10.4, CommitLimitGb = 18.8
            }, 5.9, 8.3,
            BrandDisk("WD Blue SA510 1TB", "SSD (SATA)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4060", 8.0, 7.9, NvDriver, NvDate, "332 MB", 0.7, 1.6),
            new[] { BrandEth("Realtek PCIe GbE Family Controller", "1 Gbps", 1.0, 0.58, 28, 52, 40, 82) },
            260, 3120, 98200),

        Machine("戴尔", "Alienware Aurora R16", "戴尔 Alienware Aurora R16",
            "整机套用 · i9-14900K · 64 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "ALIENWARE-R16", "Alienware", "Aurora R16",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 21.0, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.1, CachedGb = 25.0, CommittedGb = 32.0, CommitLimitGb = 69.5
            }, 18.4, 23.6,
            BrandDisk("WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 102) },
            360, 5220, 156000),

        Machine("戴尔", "XPS 8960", "戴尔 XPS 8960",
            "整机套用 · i7-14700K · 32 GB DDR5 · RTX 4070 SUPER 12 GB · 1 TB NVMe · 2.5GbE",
            "DELL-XPS8960", "Dell Inc.", "XPS 8960",
            BrandCpu("Intel(R) Core(TM) i7-14700K", 20, 28, 3.40, 5.60, "2.0 MB", "28.0 MB", "33.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.2, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.2, CachedGb = 12.5, CommittedGb = 16.0, CommitLimitGb = 35.6
            }, 9.6, 12.8,
            BrandDisk("WD_BLACK SN770 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4070 SUPER", 12.0, 15.9, NvDriver, NvDate, "332 MB", 1.0, 2.2),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 34, 60, 54, 98) },
            300, 3920, 119000),

        Machine("惠普", "OMEN 暗影精灵", "惠普 OMEN 暗影精灵 10 台式机",
            "整机套用 · i9-14900K · 32 GB DDR5 · RTX 4080 SUPER 16 GB · 2 TB NVMe · 2.5GbE",
            "OMEN-DESKTOP", "HP", "OMEN 35L GT16",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 12.5, SpeedMhz = 6000, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.3, CachedGb = 13.5, CommittedGb = 18.5, CommitLimitGb = 35.6
            }, 10.6, 14.4,
            BrandDisk("WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4080 SUPER", 16.0, 15.9, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[] { BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 66, 62, 106) },
            330, 4760, 143000),

        Machine("惠普", "战99", "惠普 战99 工作站",
            "整机套用 · i7-14700K · 32 GB DDR5 · RTX 4060 8 GB · 1 TB NVMe · 2.5GbE",
            "HP-ZHAN99", "HP", "Zhan 99 Desktop",
            BrandCpu("Intel(R) Core(TM) i7-14700K", 20, 28, 3.40, 5.60, "2.0 MB", "28.0 MB", "33.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 10.8, SpeedMhz = 4800, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.1, CachedGb = 11.5, CommittedGb = 15.5, CommitLimitGb = 35.6
            }, 9.2, 12.4,
            BrandDisk("KIOXIA EXCERIA PLUS G3 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4060", 8.0, 15.9, NvDriver, NvDate, "332 MB", 0.7, 1.6),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 32, 58, 52, 94) },
            285, 3710, 113000),

        Machine("华硕", "ROG 冰刃 X", "华硕 ROG 冰刃 X",
            "整机套用 · i9-14900K · 64 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "ROG-ICEX", "ASUSTeK COMPUTER INC.", "ROG Ice X",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 20.5, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 24.5, CommittedGb = 31.0, CommitLimitGb = 69.5
            }, 18.0, 23.0,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 102) },
            350, 5080, 151000),

        Machine("微星", "宙斯盾 Ti 5", "微星 宙斯盾 Ti 5",
            "整机套用 · i7-14700K · 32 GB DDR5 · RTX 4070 Ti SUPER 16 GB · 1 TB NVMe · 2.5GbE",
            "MSI-AEGIS", "Micro-Star International Co., Ltd.", "Aegis Ti 5 14NVM",
            BrandCpu("Intel(R) Core(TM) i7-14700K", 20, 28, 3.40, 5.60, "2.0 MB", "28.0 MB", "33.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.0, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.2, CachedGb = 12.0, CommittedGb = 16.2, CommitLimitGb = 35.6
            }, 9.4, 12.6,
            BrandDisk("WD_BLACK SN770 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4070 Ti SUPER", 16.0, 15.9, NvDriver, NvDate, "332 MB", 1.2, 2.6),
            new[] { BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 36, 62, 56, 100) },
            310, 4140, 124000),

        Machine("宏碁", "掠夺者 Orion 7000", "宏碁 掠夺者 Orion 7000",
            "整机套用 · i9-14900K · 32 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "PREDATOR-ORION", "Acer", "Predator Orion 7000 PO7-650",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 12.0, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.3, CachedGb = 13.0, CommittedGb = 18.0, CommitLimitGb = 35.6
            }, 10.2, 13.8,
            BrandDisk("WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 15.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 38, 68, 62, 108) },
            340, 4860, 146000),

        // ---- 工作站（RTX PRO 6000） ----
        Machine("戴尔", "Precision 7960", "戴尔 Precision 7960 Tower",
            "整机套用 · Xeon w9-3495X · 128 GB DDR5 ECC · RTX PRO 6000 96 GB · 2 TB NVMe · 10GbE",
            "PRECISION-7960", "Dell Inc.", "Precision 7960 Tower",
            BrandCpu("Intel(R) Xeon(R) w9-3495X", 56, 112, 1.90, 4.80, "3.5 MB", "112.0 MB", "105.0 MB"),
            new MemSpec
            {
                InstalledGb = 128.0, TotalGb = 127.4, UsedGb = 42.0, SpeedMhz = 4800, Slots = 8, SlotsUsed = 4,
                Type = "DDR5", FormFactor = "RDIMM", HardwareReserved = "600 MB",
                CompressedGb = 3.2, CachedGb = 48.0, CommittedGb = 56.0, CommitLimitGb = 132.0
            }, 37.5, 46.5,
            BrandDisk("KIOXIA EXCERIA PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA RTX PRO 6000 Blackwell", 96.0, 63.7, NvDriver, NvDate, "332 MB", 2.5, 5.0),
            new[] { BrandEth("Intel(R) Ethernet Converged Network Adapter X550-T2", "10 Gbps", 10, 5.0, 55, 100, 80, 160) },
            380, 5700, 172000),

        Machine("惠普", "Z8 Fury", "惠普 Z8 Fury G5 工作站",
            "整机套用 · Xeon w9-3495X · 128 GB DDR5 ECC · RTX PRO 6000 96 GB · 2 TB NVMe · 10GbE",
            "HP-Z8-FURY", "HP", "Z8 Fury G5",
            BrandCpu("Intel(R) Xeon(R) w9-3495X", 56, 112, 1.90, 4.80, "3.5 MB", "112.0 MB", "105.0 MB"),
            new MemSpec
            {
                InstalledGb = 128.0, TotalGb = 127.4, UsedGb = 43.0, SpeedMhz = 4800, Slots = 8, SlotsUsed = 4,
                Type = "DDR5", FormFactor = "RDIMM", HardwareReserved = "600 MB",
                CompressedGb = 3.3, CachedGb = 49.0, CommittedGb = 58.0, CommitLimitGb = 132.0
            }, 38.0, 48.0,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA RTX PRO 6000 Blackwell", 96.0, 63.7, NvDriver, NvDate, "332 MB", 2.5, 5.0),
            new[] { BrandEth("Marvell AQtion AQC113 10GbE", "10 Gbps", 10, 5.0, 55, 100, 80, 160) },
            395, 5900, 178000),

        Machine("联想", "ThinkStation P8", "联想 ThinkStation P8",
            "整机套用 · Threadripper PRO 7995WX · 256 GB DDR5 ECC · RTX PRO 6000 96 GB · 2 TB NVMe · 10GbE",
            "THINKSTATION-P8", "LENOVO", "ThinkStation P8",
            BrandCpu("AMD Ryzen Threadripper PRO 7995WX 96-Core Processor", 96, 192, 2.50, 5.10, "6.0 MB", "96.0 MB", "384.0 MB"),
            new MemSpec
            {
                InstalledGb = 256.0, TotalGb = 254.6, UsedGb = 70.0, SpeedMhz = 5600, Slots = 8, SlotsUsed = 8,
                Type = "DDR5", FormFactor = "RDIMM", HardwareReserved = "1.4 GB",
                CompressedGb = 6.0, CachedGb = 88.0, CommittedGb = 96.0, CommitLimitGb = 264.0
            }, 62.0, 78.0,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA RTX PRO 6000 Blackwell", 96.0, 127.3, NvDriver, NvDate, "332 MB", 2.5, 5.0),
            new[] { BrandEth("Intel(R) Ethernet Converged Network Adapter X550-T2", "10 Gbps", 10, 5.0, 58, 104, 84, 166) },
            410, 6100, 185000),

        // ---- 游戏本 ----
        Machine("联想", "拯救者 Y9000P", "联想 拯救者 Y9000P 2024",
            "整机套用 · i9-14900HX · 32 GB DDR5 · RTX 4090 Laptop 16 GB · 1 TB NVMe · Wi-Fi 7",
            "LEGION-Y9000P", "LENOVO", "Legion Y9000P IAH7H",
            BrandCpu("Intel(R) Core(TM) i9-14900HX", 24, 32, 2.20, 5.80, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.9, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "SODIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.3, CachedGb = 13.5, CommittedGb = 18.0, CommitLimitGb = 35.6
            }, 9.8, 14.0,
            BrandDisk("Samsung SSD 990 PRO 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4090 Laptop GPU", 16.0, 15.9, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 66, 62, 106, false, ""),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            320, 4700, 136000),

        Machine("华硕", "ROG 枪神 8 Plus", "华硕 ROG 枪神 8 Plus 超竞版",
            "整机套用 · i9-14900HX · 32 GB DDR5 · RTX 4090 Laptop 16 GB · 2 TB NVMe · Wi-Fi 7",
            "ROG-SCAR-18", "ASUSTeK COMPUTER INC.", "ROG Strix SCAR 18 G834JYR",
            BrandCpu("Intel(R) Core(TM) i9-14900HX", 24, 32, 2.20, 5.80, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 12.5, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "SODIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.4, CachedGb = 14.0, CommittedGb = 19.0, CommitLimitGb = 35.6
            }, 10.2, 14.8,
            BrandDisk("WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090 Laptop GPU", 16.0, 15.9, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 42, 72, 68, 114, false, ""),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            330, 4820, 142000),

        Machine("惠普", "OMEN 暗影精灵 10 游戏本", "惠普 OMEN 暗影精灵 10 游戏本",
            "整机套用 · i9-14900HX · 32 GB DDR5 · RTX 4080 Laptop 12 GB · 1 TB NVMe · Wi-Fi 7",
            "OMEN-16-2024", "HP", "OMEN 16-wf1099TX",
            BrandCpu("Intel(R) Core(TM) i9-14900HX", 24, 32, 2.20, 5.80, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.6, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "SODIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.2, CachedGb = 13.0, CommittedGb = 17.5, CommitLimitGb = 35.6
            }, 9.4, 13.8,
            BrandDisk("WD_BLACK SN770 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4080 Laptop GPU", 12.0, 15.9, NvDriver, NvDate, "332 MB", 1.2, 2.4),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 102, false, ""),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            315, 4580, 134000),

        Machine("戴尔", "Alienware m18 R2", "戴尔 Alienware m18 R2",
            "整机套用 · i9-14900HX · 32 GB DDR5 · RTX 4090 Laptop 16 GB · 2 TB NVMe · Wi-Fi 7",
            "ALIENWARE-M18", "Alienware", "Alienware m18 R2",
            BrandCpu("Intel(R) Core(TM) i9-14900HX", 24, 32, 2.20, 5.80, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 12.8, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "SODIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.4, CachedGb = 14.5, CommittedGb = 19.5, CommitLimitGb = 35.6
            }, 10.5, 15.1,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090 Laptop GPU", 16.0, 15.9, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[]
            {
                BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 40, 68, 64, 110, false, ""),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            335, 4880, 146000),

        // ---- 2025 新增品牌机 ----
        Machine("戴尔", "Precision 3690", "戴尔 Precision 3690 Tower",
            "整机套用 · i9-14900K · 64 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "PRECISION-3690", "Dell Inc.", "Precision 3690 Tower",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 21.5, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.1, CachedGb = 25.5, CommittedGb = 32.5, CommitLimitGb = 69.5
            }, 18.8, 24.2,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 36, 64, 60, 104) },
            340, 4950, 150000),

        Machine("惠普", "Z2 Tower G9", "惠普 Z2 Tower G9 工作站",
            "整机套用 · i7-14700K · 32 GB DDR5 · RTX 4060 8 GB · 1 TB NVMe · 2.5GbE",
            "HP-Z2-G9", "HP", "Z2 Tower G9",
            BrandCpu("Intel(R) Core(TM) i7-14700K", 20, 28, 3.40, 5.60, "2.0 MB", "28.0 MB", "33.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.4, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.2, CachedGb = 12.5, CommittedGb = 16.5, CommitLimitGb = 35.6
            }, 9.6, 12.8,
            BrandDisk("WD_BLACK SN770 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 4060", 8.0, 15.9, NvDriver, NvDate, "332 MB", 0.7, 1.6),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 32, 58, 52, 94) },
            300, 4020, 121000),

        Machine("联想", "ThinkCentre P900", "联想 ThinkCentre P900",
            "整机套用 · i9-14900K · 64 GB DDR5 · RTX 4090 24 GB · 2 TB NVMe · 2.5GbE",
            "THINKCENTRE-P900", "LENOVO", "ThinkCentre P900",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 19.8, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 24.0, CommittedGb = 30.0, CommitLimitGb = 69.5
            }, 17.2, 22.6,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[] { BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 34, 62, 56, 100) },
            330, 4810, 144000),

        Machine("华硕", "魔霸新锐 2025", "华硕 ROG 魔霸新锐 2025",
            "整机套用 · Ryzen 9 9955HX · 32 GB DDR5 · RTX 5070 Ti Laptop 12 GB · 1 TB NVMe · Wi-Fi 7",
            "ROG-STRIX-G16", "ASUSTeK COMPUTER INC.", "ROG Strix G16 2025",
            BrandCpu("AMD Ryzen 9 9955HX 16-Core Processor", 16, 32, 2.50, 5.40, "1.3 MB", "16.0 MB", "64.0 MB"),
            new MemSpec
            {
                InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 11.8, SpeedMhz = 5600, Slots = 2, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "SODIMM", HardwareReserved = "230 MB",
                CompressedGb = 1.3, CachedGb = 13.0, CommittedGb = 17.8, CommitLimitGb = 35.6
            }, 9.8, 13.8,
            BrandDisk("Samsung SSD 990 PRO 1TB", "SSD (NVMe)", 931.5, 930.5),
            BrandGpu("NVIDIA GeForce RTX 5070 Ti Laptop GPU", 12.0, 15.9, NvDriver, NvDate, "332 MB", 1.1, 2.2),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 68, 62, 108, false, ""),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            310, 4520, 130000)
    };

    // ---------------- 服务器（点击后弹出二级窗口选择内存容量与显卡数量） ----------------
    private static List<HardwarePreset> ServerPresets() => new()
    {
        ServerPreset(
            "Supermicro", "EPYC 9006", "Supermicro EPYC 9996 GPU 服务器",
            "服务器 · 256 核 / 512 线程 · 2.55 / 4.10 GHz · 1024 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "SMC-9996-GPU", "Supermicro", "AS-4125GS-TNRT2",
            ServerCpu("AMD EPYC 9996 256-Core Processor", 256, 512, 2.55, 4.10, "20.0 MB", "256.0 MB", "1024.0 MB", 3, 9),
            "AMD EPYC 9996", "256 核 / 512 线程 · 2.55 / 4.10 GHz · 1024 MB L3 · SP7",
            8000, 512, 2),

        ServerPreset(
            "Supermicro", "EPYC 9006", "Supermicro EPYC 9686F 服务器",
            "服务器 · 96 核 / 192 线程 · 4.05 / 5.30 GHz · 384 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "SMC-9686F", "Supermicro", "AS-2126HS-TN",
            ServerCpu("AMD EPYC 9686F 96-Core Processor", 96, 192, 4.05, 5.30, "7.5 MB", "96.0 MB", "384.0 MB", 4, 11),
            "AMD EPYC 9686F", "96 核 / 192 线程 · 4.05 / 5.30 GHz · 384 MB L3 · SP7",
            8000, 512, 1),

        ServerPreset(
            "Dell", "EPYC 9005", "Dell PowerEdge R7725（EPYC 9965）",
            "服务器 · 192 核 / 384 线程 · 2.25 / 3.70 GHz · 384 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "DELL-R7725", "Dell Inc.", "PowerEdge R7725",
            ServerCpu("AMD EPYC 9965 192-Core Processor", 192, 384, 2.25, 3.70, "12.0 MB", "192.0 MB", "384.0 MB", 3, 9),
            "AMD EPYC 9965", "192 核 / 384 线程 · 2.25 / 3.70 GHz · 384 MB L3 · SP5",
            6400, 512, 2),

        ServerPreset(
            "浪潮", "EPYC 9005", "浪潮 NF5280M7（EPYC 9755）",
            "服务器 · 128 核 / 256 线程 · 2.70 / 4.10 GHz · 512 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "INSPUR-NF5280M7", "Inspur", "NF5280M7",
            ServerCpu("AMD EPYC 9755 128-Core Processor", 128, 256, 2.70, 4.10, "8.0 MB", "128.0 MB", "512.0 MB", 3, 9),
            "AMD EPYC 9755", "128 核 / 256 线程 · 2.70 / 4.10 GHz · 512 MB L3 · SP5",
            6400, 512, 2),

        ServerPreset(
            "Dell", "EPYC 9004", "Dell PowerEdge R7625（EPYC 9754）",
            "服务器 · 128 核 / 256 线程 · 2.25 / 3.10 GHz · 256 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "DELL-R7625", "Dell Inc.", "PowerEdge R7625",
            ServerCpu("AMD EPYC 9754 128-Core Processor", 128, 256, 2.25, 3.10, "8.0 MB", "128.0 MB", "256.0 MB", 3, 9),
            "AMD EPYC 9754", "128 核 / 256 线程 · 2.25 / 3.10 GHz · 256 MB L3 · SP5",
            4800, 1024, 2),

        ServerPreset(
            "联想", "Xeon 6", "联想 ThinkSystem SR650 V3（Xeon 6980P）",
            "服务器 · 128 核 / 256 线程 · 2.00 / 3.30 GHz · 504 MB L3 · 内存 256–4096 GB · 1/2/4/8 张显卡",
            "LENOVO-SR650V3", "LENOVO", "ThinkSystem SR650 V3",
            ServerCpu("Intel(R) Xeon(R) 6980P", 128, 256, 2.00, 3.30, "8.0 MB", "256.0 MB", "504.0 MB", 3, 9),
            "Intel Xeon 6980P", "128 核 / 256 线程 · 2.00 / 3.30 GHz · 504 MB L3",
            6400, 512, 2)
    };

    private static CpuSpec ServerCpu(string name, int cores, int threads, double baseGhz, double boostGhz,
        string l1, string l2, string l3, double loadLo, double loadHi)
        => Cpu(name, cores, threads, baseGhz, boostGhz, l1, l2, l3, loadLo, loadHi);

    private static DiskSpec ServerBootDisk() => BrandDisk("Samsung SSD PM1743 3.84TB", "SSD (NVMe)", 3576.0, 3575.0);

    private static NetSpec ServerNet() =>
        BrandEth("Broadcom NetXtreme-E BCM57454 25GbE", "25 Gbps", 25, 12.5, 90, 150, 140, 260);

    private static HardwarePreset ServerPreset(
        string company, string series, string title, string detail,
        string deviceName, string manufacturer, string model,
        CpuSpec cpu, string cpuShort, string cpuSummary, int memSpeedMhz,
        double defaultMemGb, int defaultGpuCount)
    {
        const string gpuName = "NVIDIA RTX PRO 6000 Blackwell";
        const double gpuMemGb = 96.0;
        const double uptimeSeconds = 18 * 86400 + 7 * 3600 + 42 * 60 + 18;
        return new HardwarePreset
        {
            Company = company, Series = series, Title = title, Detail = detail,
            ActionText = "配置", NavigateTo = "系统", ReplacesAll = true,
            ServerCpuShort = cpuShort, ServerCpuSummary = cpuSummary,
            ServerMemSpeedMhz = memSpeedMhz,
            ServerGpuName = gpuName, ServerGpuMemGb = gpuMemGb,
            ServerDefaultMemoryGb = defaultMemGb, ServerDefaultGpuCount = defaultGpuCount,
            ApplyServer = (p, memGb, gpuCount) =>
            {
                p.DeviceName = deviceName;
                p.Manufacturer = manufacturer;
                p.Model = model;
                p.SystemType = "64 位操作系统, 基于 x64 的处理器";
                p.OsName = "Microsoft Windows Server 2025 数据中心版";
                p.OsVersion = "24H2";
                p.OsBuild = "26100.2894";
                p.Processor = cpu.Name;

                // 每颗 CPU 独立实例，避免重复套用时共享旧范围
                var c = CloneServerCpu(cpu);
                c.Socket = 1;
                p.Cpus.Clear();
                p.Cpus.Add(c);
                p.Cpu = c;
                p.CpuLoadMin = c.LoadLo; p.CpuLoadMax = c.LoadHi;

                var (mem, usedLo, usedHi, pagedLo, pagedHi, nonLo, nonHi) = ServerMemory(memGb, memSpeedMhz);
                p.Mem = mem;
                p.MemUsedMin = usedLo; p.MemUsedMax = usedHi;
                p.PagedPoolMin = pagedLo; p.PagedPoolMax = pagedHi;
                p.NonPagedPoolMin = nonLo; p.NonPagedPoolMax = nonHi;

                var disk = ServerBootDisk();
                disk.Index = 0;
                p.Disks.Clear();
                p.Disks.Add(disk);

                p.Gpus.Clear();
                int count = Math.Max(1, gpuCount);
                for (int i = 0; i < count; i++)
                    p.Gpus.Add(ServerGpu(i, gpuName, gpuMemGb, mem.TotalGb));

                p.Nets.Clear();
                p.Nets.Add(ServerNet());
                p.Extras.Clear();

                p.Processes = 240 + count * 8;
                p.Threads = Math.Round(c.Threads * 12.4 + count * 160 + 860);
                p.Handles = Math.Round(p.Threads * 44 + 52000);
                p.ProcMin = null; p.ProcMax = null;
                p.ThreadsMin = null; p.ThreadsMax = null;
                p.HandlesMin = null; p.HandlesMax = null;
                p.UptimeSeconds = (long)uptimeSeconds;
            }
        };
    }

    private static CpuSpec CloneServerCpu(CpuSpec src) => new()
    {
        Name = src.Name, Cores = src.Cores, Threads = src.Threads,
        BaseGhz = src.BaseGhz, CurGhz = src.CurGhz, Socket = 1,
        Virtualization = src.Virtualization, L1 = src.L1, L2 = src.L2, L3 = src.L3,
        LoadMin = src.LoadMin, LoadMax = src.LoadMax, GhzMin = src.GhzMin, GhzMax = src.GhzMax
    };

    private static (MemSpec mem, double usedLo, double usedHi, double pagedLo, double pagedHi, double nonLo, double nonHi)
        ServerMemory(double installedGb, int speedMhz)
    {
        double reserved = installedGb >= 4096 ? 4.2 : installedGb > 512 ? 2.2 : 1.4;
        double total = Math.Round(installedGb - reserved, 1);
        int slots = 24;
        int used = installedGb switch
        {
            256 => 8,    // 32 GB × 8
            512 => 8,    // 64 GB × 8
            768 => 12,   // 64 GB × 12
            1024 => 16,  // 64 GB × 16
            4096 => 16,  // 256 GB × 16
            _ => Math.Clamp((int)Math.Ceiling(installedGb / 64.0), 1, slots)
        };
        double usedMid = Math.Round(total * 0.24, 1);
        double half = Math.Max(0.8, Math.Round(total * 0.02, 1));
        double usedLo = Math.Max(0, Math.Round(usedMid - half, 1));
        double usedHi = Math.Round(usedMid + half, 1);
        double pagedMid = Math.Max(1.2, total * 0.019);
        double pagedHalf = Math.Max(0.2, pagedMid * 0.075);
        double nonMid = Math.Max(0.8, total * 0.011);
        double nonHalf = Math.Max(0.15, nonMid * 0.09);
        var mem = new MemSpec
        {
            InstalledGb = installedGb, TotalGb = total, UsedGb = usedMid,
            SpeedMhz = speedMhz, Slots = slots, SlotsUsed = used,
            Type = "DDR5", FormFactor = "RDIMM", HardwareReserved = $"{reserved:0.0} GB",
            CompressedGb = Math.Round(usedMid * 0.16, 1),
            CachedGb = Math.Round(total * 0.30, 1),
            CommittedGb = Math.Round(usedMid * 1.35, 1),
            CommitLimitGb = Math.Round(total * 1.18, 1)
        };
        return (mem, usedLo, usedHi,
            Math.Round(pagedMid - pagedHalf, 2), Math.Round(pagedMid + pagedHalf, 2),
            Math.Round(nonMid - nonHalf, 2), Math.Round(nonMid + nonHalf, 2));
    }

    private static GpuSpec ServerGpu(int index, string name, double memGb, double memTotalGb)
    {
        double shared = Math.Max(0.1, Math.Round(memTotalGb / 2.0, 1));
        return new GpuSpec
        {
            Index = index, Name = name, MemGb = memGb, SharedGb = shared,
            Driver = NvDriver, DriverDate = NvDate, DxVersion = "12 (FL 12.2)",
            Location = $"PCI 总线 {index + 1}、设备 0、功能 0",
            HardwareReserved = "332 MB", Load = 5, TempC = 46,
            LoadMin = 3, LoadMax = 11, TempMin = 40, TempMax = 54,
            DedMin = AutoCalc.GpuDedLo(memGb), DedMax = AutoCalc.GpuDedHi(memGb),
            SharedMin = AutoCalc.GpuSharedLo(shared), SharedMax = AutoCalc.GpuSharedHi(shared)
        };
    }

    // ---------------- 全家桶（整套品牌生态配置） ----------------
    private static List<HardwarePreset> FamilyPresets() => new()
    {
        Machine("华硕", "ROG 全家桶", "ROG 全家桶（i9-14900K + RTX 4090）",
            "全家桶套用 · i9-14900K · ROG STRIX Z790-E · 64 GB DDR5 · RTX 4090 24 GB · 990 PRO 2 TB · 龙神 III 360 水冷 · 雷神 II 1200W · 创世神 GR701 机箱 · PG32UCDM 显示器",
            "ROG-GR701", "ASUSTeK COMPUTER INC.", "ROG STRIX Z790-E GAMING WIFI II",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 21.0, SpeedMhz = 6400, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.1, CachedGb = 26.0, CommittedGb = 32.0, CommitLimitGb = 69.5
            }, 18.4, 23.6,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[]
            {
                BrandEth("Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 38, 68, 62, 108),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            350, 5120, 152000),

        Machine("华硕", "ROG 全家桶", "ROG 全家桶 2026（9950X3D + RTX 5090）",
            "全家桶套用 · Ryzen 9 9950X3D · ROG CROSSHAIR X870E HERO · 64 GB DDR5 6000 · RTX 5090 32 GB · 990 PRO 2 TB · 龙神 III 360 ARGB · 雷神 III 1200W · 创世神 GR701 · PG32UCDM",
            "ROG-GR701-2026", "ASUSTeK COMPUTER INC.", "ROG CROSSHAIR X870E HERO",
            BrandCpu("AMD Ryzen 9 9950X3D 16-Core Processor", 16, 32, 4.30, 5.70, "1.3 MB", "16.0 MB", "128.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 20.5, SpeedMhz = 6000, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 25.0, CommittedGb = 31.5, CommitLimitGb = 69.5
            }, 18.2, 23.2,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 5090", 32.0, 31.9, NvDriver, NvDate, "332 MB", 2.2, 4.0),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 40, 72, 66, 114),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 40, 24, 100)
            },
            365, 5480, 165000),

        Machine("微星", "MPG 全家桶", "微星 MPG 全家桶（14900K + RTX 4080 SUPER）",
            "全家桶套用 · i9-14900K · MPG Z790 CARBON WIFI · 64 GB DDR5 6000 · RTX 4080 SUPER 16 GB · SN850X 2 TB · MPG CORELIQUID D360 · MPG A1000G PCIE5 · MPG VELOX 100R · MPG 274URF QD",
            "MSI-MPG-VELOX", "Micro-Star International Co., Ltd.", "MPG Z790 CARBON WIFI",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 20.0, SpeedMhz = 6000, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 24.0, CommittedGb = 30.5, CommitLimitGb = 69.5
            }, 17.6, 22.4,
            BrandDisk("WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4080 SUPER", 16.0, 31.9, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 104),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            335, 4980, 146000),

        Machine("海盗船", "iCUE 全家桶", "海盗船 iCUE 全家桶（9950X3D + RTX 4090）",
            "全家桶套用 · Ryzen 9 9950X3D · 64 GB Dominator Titanium DDR5 6000 · RTX 4090 24 GB · MP600 PRO XT 2 TB · iCUE LINK TITAN 360 RX LCD 水冷 · HX1200i 电源 · 5000D AIRFLOW 机箱 · K100 RGB 键盘",
            "CORSAIR-5000D", "Corsair", "5000D AIRFLOW",
            BrandCpu("AMD Ryzen 9 9950X3D 16-Core Processor", 16, 32, 4.30, 5.70, "1.3 MB", "16.0 MB", "128.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 21.5, SpeedMhz = 6000, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.1, CachedGb = 25.5, CommittedGb = 32.5, CommitLimitGb = 69.5
            }, 18.8, 24.2,
            BrandDisk("Corsair MP600 PRO XT 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 66, 62, 106),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            345, 5060, 150000),

        Machine("联想", "拯救者全家桶", "联想拯救者全家桶（14900K + RTX 4090）",
            "全家桶套用 · i9-14900K · 拯救者刃9000K 2024 平台 · 64 GB DDR5 · RTX 4090 24 GB · 990 PRO 2 TB · 拯救者 360 水冷 · 拯救者 1000W 电源 · 27Q-10 显示器 · K7 机械键盘 · M7 无线鼠标",
            "LEGION-9000K", "LENOVO", "90V7000ACD",
            BrandCpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 6.00, "2.3 MB", "32.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 20.5, SpeedMhz = 5600, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.0, CachedGb = 24.5, CommittedGb = 31.0, CommitLimitGb = 69.5
            }, 18.0, 23.0,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 4090", 24.0, 31.9, NvDriver, NvDate, "332 MB", 1.8, 3.4),
            new[]
            {
                BrandEth("Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 38, 66, 62, 106),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            340, 4980, 148000),

        Machine("联力", "O11D 全家桶", "联力 O11D 全家桶（9950X3D + RTX 5090）",
            "全家桶套用 · Ryzen 9 9950X3D · 64 GB DDR5 6400 · RTX 5090 32 GB · 990 PRO 2 TB · O11D EVO RGB 机箱 · 隐流 360 水冷 · EDGE 1200W 电源 · UNI FAN TL 120 × 7 · Strimer Wireless",
            "LIANLI-O11D", "LIAN LI", "O11D EVO RGB",
            BrandCpu("AMD Ryzen 9 9950X3D 16-Core Processor", 16, 32, 4.30, 5.70, "1.3 MB", "16.0 MB", "128.0 MB"),
            new MemSpec
            {
                InstalledGb = 64.0, TotalGb = 63.7, UsedGb = 22.0, SpeedMhz = 6400, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "300 MB",
                CompressedGb = 2.2, CachedGb = 26.5, CommittedGb = 33.0, CommitLimitGb = 69.5
            }, 19.2, 24.8,
            BrandDisk("Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0),
            BrandGpu("NVIDIA GeForce RTX 5090", 32.0, 31.9, NvDriver, NvDate, "332 MB", 2.2, 4.0),
            new[]
            {
                BrandEth("Realtek PCIe 5GbE Family Controller", "5 Gbps", 5.0, 2.6, 48, 88, 82, 144),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 40, 24, 100)
            },
            370, 5560, 168000),

        Machine("华硕", "ProArt 全家桶", "华硕 ProArt 全家桶（Ultra 9 285K + RTX 4080 SUPER）",
            "全家桶套用 · Core Ultra 9 285K · ProArt Z890-CREATOR WIFI · 96 GB DDR5 6400 · RTX 4080 SUPER 16 GB · 990 PRO 4 TB · ProArt LC 360 水冷 · ProArt PA602 机箱 · ProArt 32 4K 显示器",
            "PROART-PA602", "ASUSTeK COMPUTER INC.", "ProArt Z890-CREATOR WIFI",
            BrandCpu("Intel(R) Core(TM) Ultra 9 285K", 24, 24, 3.70, 5.70, "2.4 MB", "40.0 MB", "36.0 MB"),
            new MemSpec
            {
                InstalledGb = 96.0, TotalGb = 95.6, UsedGb = 29.0, SpeedMhz = 6400, Slots = 4, SlotsUsed = 2,
                Type = "DDR5", FormFactor = "DIMM", HardwareReserved = "450 MB",
                CompressedGb = 2.8, CachedGb = 38.0, CommittedGb = 44.0, CommitLimitGb = 107.0
            }, 25.5, 33.0,
            BrandDisk("Samsung SSD 990 PRO 4TB", "SSD (NVMe)", 3726.0, 3725.0),
            BrandGpu("NVIDIA GeForce RTX 4080 SUPER", 16.0, 47.8, NvDriver, NvDate, "332 MB", 1.4, 2.8),
            new[]
            {
                BrandEth("Marvell AQtion AQC113 10GbE", "10 Gbps", 10, 5.0, 55, 100, 80, 160),
                BrandWifi("Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96)
            },
            340, 5020, 149000)
    };

    private const string NvDriver = "32.0.16.2101";
    private const string NvDate = "2026/10/19";
    private const string AmdDriver = "32.0.21025.1024";
    private const string AmdDate = "2026/10/12";

    private static HardwarePreset Machine(string company, string series, string title, string detail,
        string deviceName, string manufacturer, string model,
        CpuSpec cpu, MemSpec mem, double usedLo, double usedHi,
        DiskSpec disk, GpuSpec gpu, NetSpec[] nets, double processes, double threads, double handles) => new()
    {
        Company = company, Series = series, Title = title, Detail = detail,
        ActionText = "套用", NavigateTo = "系统", ReplacesAll = true,
        Apply = p =>
        {
            p.DeviceName = deviceName;
            p.Manufacturer = manufacturer;
            p.Model = model;
            p.SystemType = "64 位操作系统, 基于 x64 的处理器";
            p.OsName = "Microsoft Windows 11 专业版";
            p.OsVersion = "24H2";
            p.OsBuild = "26100.2894";
            p.Processor = cpu.Name;

            p.Cpus.Clear();
            cpu.LoadMin ??= 2; cpu.LoadMax ??= 7;
            p.Cpus.Add(cpu);
            p.Cpu = cpu;

            p.Mem = mem;
            p.MemUsedMin = usedLo;
            p.MemUsedMax = usedHi;
            p.PagedPoolMin = 0.93; p.PagedPoolMax = 0.975;
            p.NonPagedPoolMin = 0.95; p.NonPagedPoolMax = 0.974;

            disk.Index = 0;
            p.Disks.Clear();
            p.Disks.Add(disk);

            gpu.Index = 0;
            p.Gpus.Clear();
            p.Gpus.Add(gpu);

            p.Nets.Clear();
            p.Nets.AddRange(nets);
            p.Extras.Clear();

            p.Processes = processes;
            p.Threads = threads;
            p.Handles = handles;
            p.ProcMin = null; p.ProcMax = null;
            p.ThreadsMin = null; p.ThreadsMax = null;
            p.HandlesMin = null; p.HandlesMax = null;
            p.UptimeSeconds = 6 * 3600 + 42 * 60 + 18;
        }
    };

    private static CpuSpec BrandCpu(string name, int cores, int threads, double baseGhz, double boostGhz,
        string l1, string l2, string l3)
    {
        var c = Cpu(name, cores, threads, baseGhz, boostGhz, l1, l2, l3, 2, 7);
        c.GhzMin = Math.Round(Math.Max(2.0, baseGhz * 0.85), 2);
        c.GhzMax = boostGhz;
        return c;
    }

    private static DiskSpec BrandDisk(string model, string type, double capacityGb, double formattedGb) => new()
    {
        Index = 0, Model = model, Letters = "C:", Type = type,
        CapacityGb = capacityGb, FormattedGb = formattedGb,
        IsSystem = true, HasPageFile = true,
        Load = 2, LoadMin = 0, LoadMax = 4,
        RespMin = 0.0, RespMax = 0.6,
        ReadMin = 40, ReadMax = 650,
        WriteMin = 12, WriteMax = 380
    };

    private static GpuSpec BrandGpu(string name, double memGb, double sharedGb, string driver, string driverDate,
        string reserved, double dedLo, double dedHi) => new()
    {
        Index = 0, Name = name, MemGb = memGb, SharedGb = sharedGb,
        Driver = driver, DriverDate = driverDate, DxVersion = "12 (FL 12.2)",
        Location = "PCI 总线 1、设备 0、功能 0", HardwareReserved = reserved,
        Load = 3, TempC = 44,
        LoadMin = 1, LoadMax = 5, TempMin = 38, TempMax = 46,
        DedMin = dedLo, DedMax = dedHi,
        SharedMin = 0.08, SharedMax = 0.32
    };

    private static NetSpec BrandEth(string desc, string linkSpeed, double maxMbps, double peakMbps,
        double sendLo, double sendHi, double recvLo, double recvHi, bool active = true, string ipv4 = "192.168.1.100") => new()
    {
        Title = "以太网", AdapterName = "以太网", ShortName = "以太网", Desc = desc,
        ConnType = "以太网", IPv4 = ipv4, IPv6 = "", LinkSpeed = linkSpeed, Active = active,
        MaxMbps = maxMbps, PeakMbps = peakMbps,
        SendMin = sendLo, SendMax = sendHi, RecvMin = recvLo, RecvMax = recvHi
    };

    private static NetSpec BrandWifi(string desc, string linkSpeed, double maxMbps, double peakMbps,
        double sendLo, double sendHi, double recvLo, double recvHi) => new()
    {
        Title = "Wi-Fi", AdapterName = "WLAN", ShortName = "Wi-Fi", Desc = desc,
        ConnType = "WLAN", IPv4 = "192.168.1.100", IPv6 = "", LinkSpeed = linkSpeed, Active = true,
        MaxMbps = maxMbps, PeakMbps = peakMbps,
        SendMin = sendLo, SendMax = sendHi, RecvMin = recvLo, RecvMax = recvHi
    };

    // ---------------- 处理器 ----------------
    private static List<HardwarePreset> CpuPresets() => new()
    {
        // AMD EPYC
        CpuItem("AMD", "EPYC 9006", "AMD EPYC 9996",
            "256 核 / 512 线程 · 2.55 GHz 基准 / 4.10 GHz 加速 · 1024 MB L3 · SP7",
            Cpu("AMD EPYC 9996 256-Core Processor", 256, 512, 2.55, 4.10, "20.0 MB", "256.0 MB", "1024.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9006", "AMD EPYC 9686F",
            "96 核 / 192 线程 · 4.05 GHz 基准 / 5.30 GHz 加速 · 384 MB L3 · SP7",
            Cpu("AMD EPYC 9686F 96-Core Processor", 96, 192, 4.05, 5.30, "7.5 MB", "96.0 MB", "384.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9005", "AMD EPYC 9965",
            "192 核 / 384 线程 · 2.25 GHz 基准 / 3.70 GHz 加速 · 384 MB L3 · SP5",
            Cpu("AMD EPYC 9965 192-Core Processor", 192, 384, 2.25, 3.70, "12.0 MB", "192.0 MB", "384.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9005", "AMD EPYC 9755",
            "128 核 / 256 线程 · 2.70 GHz 基准 / 4.10 GHz 加速 · 512 MB L3 · SP5",
            Cpu("AMD EPYC 9755 128-Core Processor", 128, 256, 2.70, 4.10, "8.0 MB", "128.0 MB", "512.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9004", "AMD EPYC 9754",
            "128 核 / 256 线程 · 2.25 GHz 基准 / 3.10 GHz 加速 · 256 MB L3 · SP5",
            Cpu("AMD EPYC 9754 128-Core Processor", 128, 256, 2.25, 3.10, "8.0 MB", "128.0 MB", "256.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9004", "AMD EPYC 9684X",
            "96 核 / 192 线程 · 2.55 GHz 基准 / 3.70 GHz 加速 · 1152 MB L3 · SP5",
            Cpu("AMD EPYC 9684X 96-Core Processor", 96, 192, 2.55, 3.70, "6.0 MB", "96.0 MB", "1152.0 MB", 2, 7)),
        CpuItem("AMD", "EPYC 9004", "AMD EPYC 9654",
            "96 核 / 192 线程 · 2.40 GHz 基准 / 3.70 GHz 加速 · 384 MB L3 · SP5",
            Cpu("AMD EPYC 9654 96-Core Processor", 96, 192, 2.40, 3.35, "6.0 MB", "96.0 MB", "384.0 MB", 2, 7)),

        // AMD Ryzen
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 9 9950X3D",
            "16 核 / 32 线程 · 4.30 GHz 基准 / 5.70 GHz 加速 · 128 MB L3 · AM5",
            Cpu("AMD Ryzen 9 9950X3D 16-Core Processor", 16, 32, 4.30, 5.40, "1.3 MB", "16.0 MB", "128.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 9 9950X3D2",
            "16 核 / 32 线程 · 4.30 GHz 基准 / 5.60 GHz 加速 · 192 MB L3 · AM5",
            Cpu("AMD Ryzen 9 9950X3D2 Dual Edition 16-Core Processor", 16, 32, 4.30, 5.30, "1.3 MB", "16.0 MB", "192.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 9 9950X",
            "16 核 / 32 线程 · 4.30 GHz 基准 / 5.70 GHz 加速 · 64 MB L3 · AM5",
            Cpu("AMD Ryzen 9 9950X 16-Core Processor", 16, 32, 4.30, 5.40, "1.3 MB", "16.0 MB", "64.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 9 9900X3D",
            "12 核 / 24 线程 · 4.40 GHz 基准 / 5.50 GHz 加速 · 128 MB L3 · AM5",
            Cpu("AMD Ryzen 9 9900X3D 12-Core Processor", 12, 24, 4.40, 5.20, "0.9 MB", "12.0 MB", "128.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 9 9900X",
            "12 核 / 24 线程 · 4.40 GHz 基准 / 5.60 GHz 加速 · 64 MB L3 · AM5",
            Cpu("AMD Ryzen 9 9900X 12-Core Processor", 12, 24, 4.40, 5.30, "0.9 MB", "12.0 MB", "64.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 7 9800X3D",
            "8 核 / 16 线程 · 4.70 GHz 基准 / 5.20 GHz 加速 · 96 MB L3 · AM5",
            Cpu("AMD Ryzen 7 9800X3D 8-Core Processor", 8, 16, 4.70, 5.10, "0.6 MB", "8.0 MB", "96.0 MB", 3, 8)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 7 9700X",
            "8 核 / 16 线程 · 3.80 GHz 基准 / 5.50 GHz 加速 · 32 MB L3 · AM5",
            Cpu("AMD Ryzen 7 9700X 8-Core Processor", 8, 16, 3.80, 5.25, "0.6 MB", "8.0 MB", "32.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 9000", "AMD Ryzen 5 9600X",
            "6 核 / 12 线程 · 3.90 GHz 基准 / 5.40 GHz 加速 · 32 MB L3 · AM5",
            Cpu("AMD Ryzen 5 9600X 6-Core Processor", 6, 12, 3.90, 5.15, "0.5 MB", "6.0 MB", "32.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 7000", "AMD Ryzen 9 7950X3D",
            "16 核 / 32 线程 · 4.20 GHz 基准 / 5.70 GHz 加速 · 128 MB L3 · AM5",
            Cpu("AMD Ryzen 9 7950X3D 16-Core Processor", 16, 32, 4.20, 5.40, "1.3 MB", "16.0 MB", "128.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 7000", "AMD Ryzen 9 7950X",
            "16 核 / 32 线程 · 4.50 GHz 基准 / 5.70 GHz 加速 · 64 MB L3 · AM5",
            Cpu("AMD Ryzen 9 7950X 16-Core Processor", 16, 32, 4.50, 5.40, "1.3 MB", "16.0 MB", "64.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 7000", "AMD Ryzen 7 7800X3D",
            "8 核 / 16 线程 · 4.20 GHz 基准 / 5.00 GHz 加速 · 96 MB L3 · AM5",
            Cpu("AMD Ryzen 7 7800X3D 8-Core Processor", 8, 16, 4.20, 4.95, "0.6 MB", "8.0 MB", "96.0 MB", 3, 8)),
        CpuItem("AMD", "Ryzen 7000", "AMD Ryzen 7 7700X",
            "8 核 / 16 线程 · 4.50 GHz 基准 / 5.40 GHz 加速 · 32 MB L3 · AM5",
            Cpu("AMD Ryzen 7 7700X 8-Core Processor", 8, 16, 4.50, 5.25, "0.6 MB", "8.0 MB", "32.0 MB", 3, 9)),
        CpuItem("AMD", "Ryzen 7000", "AMD Ryzen 5 7600X",
            "6 核 / 12 线程 · 4.70 GHz 基准 / 5.30 GHz 加速 · 32 MB L3 · AM5",
            Cpu("AMD Ryzen 5 7600X 6-Core Processor", 6, 12, 4.70, 5.20, "0.5 MB", "6.0 MB", "32.0 MB", 3, 9)),

        // Intel Core / Xeon
        CpuItem("Intel", "Core Ultra 200S", "Intel Core Ultra 9 285K",
            "24 核 / 24 线程 · 3.70 GHz 基准 / 5.70 GHz 加速 · 36 MB L3 · LGA1851",
            Cpu("Intel(R) Core(TM) Ultra 9 285K", 24, 24, 3.70, 5.40, "2.4 MB", "40.0 MB", "36.0 MB", 3, 9)),
        CpuItem("Intel", "Core Ultra 200S", "Intel Core Ultra 7 265K",
            "20 核 / 20 线程 · 3.90 GHz 基准 / 5.50 GHz 加速 · 30 MB L3 · LGA1851",
            Cpu("Intel(R) Core(TM) Ultra 7 265K", 20, 20, 3.90, 5.20, "2.0 MB", "36.0 MB", "30.0 MB", 3, 9)),
        CpuItem("Intel", "Core Ultra 200S", "Intel Core Ultra 5 245K",
            "14 核 / 14 线程 · 4.20 GHz 基准 / 5.20 GHz 加速 · 24 MB L3 · LGA1851",
            Cpu("Intel(R) Core(TM) Ultra 5 245K", 14, 14, 4.20, 4.95, "1.3 MB", "26.0 MB", "24.0 MB", 3, 9)),
        CpuItem("Intel", "Core 14 代", "Intel Core i9-14900K",
            "24 核 / 32 线程 · 3.20 GHz 基准 / 6.00 GHz 加速 · 36 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i9-14900K", 24, 32, 3.20, 5.50, "2.3 MB", "32.0 MB", "36.0 MB", 3, 9)),
        CpuItem("Intel", "Core 14 代", "Intel Core i7-14700K",
            "20 核 / 28 线程 · 3.40 GHz 基准 / 5.60 GHz 加速 · 33 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i7-14700K", 20, 28, 3.40, 5.35, "2.0 MB", "28.0 MB", "33.0 MB", 3, 9)),
        CpuItem("Intel", "Core 14 代", "Intel Core i5-14600K",
            "14 核 / 20 线程 · 3.50 GHz 基准 / 5.30 GHz 加速 · 24 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i5-14600K", 14, 20, 3.50, 5.15, "1.2 MB", "20.0 MB", "24.0 MB", 3, 9)),
        CpuItem("Intel", "Core 13 代", "Intel Core i9-13900K",
            "24 核 / 32 线程 · 3.00 GHz 基准 / 5.80 GHz 加速 · 36 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i9-13900K", 24, 32, 3.00, 5.50, "2.3 MB", "32.0 MB", "36.0 MB", 3, 9)),
        CpuItem("Intel", "Core 13 代", "Intel Core i7-13700K",
            "16 核 / 24 线程 · 3.40 GHz 基准 / 5.40 GHz 加速 · 30 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i7-13700K", 16, 24, 3.40, 5.15, "1.9 MB", "24.0 MB", "30.0 MB", 3, 9)),
        CpuItem("Intel", "Core 13 代", "Intel Core i5-13600K",
            "14 核 / 20 线程 · 3.50 GHz 基准 / 5.10 GHz 加速 · 24 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i5-13600K", 14, 20, 3.50, 4.95, "1.2 MB", "20.0 MB", "24.0 MB", 3, 9)),
        CpuItem("Intel", "Core 12 代", "Intel Core i9-12900K",
            "16 核 / 24 线程 · 3.20 GHz 基准 / 5.20 GHz 加速 · 30 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i9-12900K", 16, 24, 3.20, 4.95, "1.9 MB", "14.0 MB", "30.0 MB", 3, 9)),
        CpuItem("Intel", "Core 12 代", "Intel Core i5-12600K",
            "10 核 / 16 线程 · 3.70 GHz 基准 / 4.90 GHz 加速 · 20 MB L3 · LGA1700",
            Cpu("Intel(R) Core(TM) i5-12600K", 10, 16, 3.70, 4.75, "0.9 MB", "9.5 MB", "20.0 MB", 3, 9)),
        CpuItem("Intel", "Xeon W-3400", "Intel Xeon w9-3495X",
            "56 核 / 112 线程 · 1.90 GHz 基准 / 4.80 GHz 加速 · 105 MB L3 · LGA4677",
            Cpu("Intel(R) Xeon(R) w9-3495X", 56, 112, 1.90, 3.60, "3.5 MB", "112.0 MB", "105.0 MB", 2, 7)),
        CpuItem("Intel", "Xeon 6", "Intel Xeon 6980P",
            "128 核 / 256 线程 · 2.00 GHz 基准 / 3.90 GHz 加速 · 504 MB L3 · LGA7529",
            Cpu("Intel(R) Xeon(R) 6980P", 128, 256, 2.00, 3.30, "8.0 MB", "256.0 MB", "504.0 MB", 2, 7)),

        new HardwarePreset
        {
            Company = "自定义",
            Series = "自定义",
            Title = "自定义处理器",
            Detail = "添加通用处理器模板，添加后可在 CPU 页修改核心、线程、缓存和波动范围",
            ActionText = "添加",
            NavigateTo = "CPU",
            Apply = p =>
            {
                var spec = new CpuSpec
                {
                    Name = "Intel(R) Core(TM) i5-14600K", Cores = 14, Threads = 20, BaseGhz = 3.50,
                    CurGhz = 4.95, Socket = 1, Virtualization = "已启用",
                    L1 = "1.2 MB", L2 = "20.0 MB", L3 = "24.0 MB",
                    LoadMin = 3, LoadMax = 9, GhzMin = 4.20, GhzMax = 5.10
                };
                p.Cpus.Add(spec);
                p.Cpu = p.Cpus[0];
                p.Processor = p.Cpus[0].Name;
            }
        }
    };

    private static HardwarePreset CpuItem(string company, string series, string title, string detail, CpuSpec spec) => new()
    {
        Company = company,
        Series = series,
        Title = title,
        Detail = detail,
        ActionText = "添加",
        NavigateTo = "CPU",
        Apply = p =>
        {
            p.Cpus.Add(spec);
            p.Cpu = p.Cpus[0];
            p.Processor = p.Cpus[0].Name;
        }
    };

    private static CpuSpec Cpu(string name, int cores, int threads, double baseGhz, double ghzHi,
        string l1, string l2, string l3, double loadLo, double loadHi) => new()
    {
        Name = name,
        Cores = cores,
        Threads = threads,
        BaseGhz = baseGhz,
        CurGhz = Math.Round((baseGhz + ghzHi) / 2, 2),
        Socket = 1,
        Virtualization = "已启用",
        L1 = l1,
        L2 = l2,
        L3 = l3,
        LoadMin = loadLo,
        LoadMax = loadHi,
        GhzMin = baseGhz,
        GhzMax = ghzHi
    };

    // ---------------- 运行内存 ----------------
    private static List<HardwarePreset> MemoryPresets() => new()
    {
        MemItem("芝奇", "幻锋戟 Z5", "芝奇 幻锋戟 Z5 RGB 32 GB（16 GB × 2）",
            "DDR5 · 6000 MT/s · 16 GB × 2 · 2/4 插槽 · 使用中约 10 GB",
            new MemSpec { InstalledGb = 32.0, TotalGb = 31.8, Type = "DDR5", SpeedMhz = 6000, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "230 MB", CompressedGb = 1.1, CachedGb = 10.5, CommittedGb = 14.5, CommitLimitGb = 35.6 },
            8.8, 11.2, 0.93, 0.975, 0.95, 0.974),
        MemItem("芝奇", "幻锋戟 Z5", "芝奇 幻锋戟 Z5 RGB 64 GB（32 GB × 2）",
            "DDR5 · 6400 MT/s · 32 GB × 2 · 2/4 插槽 · 使用中约 19 GB",
            new MemSpec { InstalledGb = 64.0, TotalGb = 63.7, Type = "DDR5", SpeedMhz = 6400, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "300 MB", CompressedGb = 2.1, CachedGb = 22.5, CommittedGb = 28.5, CommitLimitGb = 68.0 },
            16.5, 21.5, 1.35, 1.55, 1.10, 1.30),
        MemItem("金士顿", "骇客神条 Renegade", "金士顿 FURY Renegade 32 GB（16 GB × 2）",
            "DDR5 · 6400 MT/s · 16 GB × 2 · 2/4 插槽 · 使用中约 10 GB",
            new MemSpec { InstalledGb = 32.0, TotalGb = 31.8, Type = "DDR5", SpeedMhz = 6400, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "230 MB", CompressedGb = 1.2, CachedGb = 10.8, CommittedGb = 14.8, CommitLimitGb = 35.6 },
            8.8, 11.2, 0.93, 0.975, 0.95, 0.974),
        MemItem("金士顿", "骇客神条 Renegade", "金士顿 FURY Renegade 64 GB（32 GB × 2）",
            "DDR5 · 6000 MT/s · 32 GB × 2 · 2/4 插槽 · 使用中约 19 GB",
            new MemSpec { InstalledGb = 64.0, TotalGb = 63.7, Type = "DDR5", SpeedMhz = 6000, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "300 MB", CompressedGb = 2.1, CachedGb = 22.0, CommittedGb = 28.5, CommitLimitGb = 68.0 },
            16.5, 21.5, 1.35, 1.55, 1.10, 1.30),
        MemItem("海盗船", "统治者 Titanium", "海盗船 Dominator Titanium 64 GB（32 GB × 2）",
            "DDR5 · 6400 MT/s · 32 GB × 2 · 2/4 插槽 · 使用中约 19 GB",
            new MemSpec { InstalledGb = 64.0, TotalGb = 63.7, Type = "DDR5", SpeedMhz = 6400, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "300 MB", CompressedGb = 2.2, CachedGb = 23.0, CommittedGb = 29.0, CommitLimitGb = 68.0 },
            16.5, 21.5, 1.35, 1.55, 1.10, 1.30),
        MemItem("海盗船", "复仇者 Vengeance", "海盗船 Vengeance 32 GB（16 GB × 2）",
            "DDR5 · 6000 MT/s · 16 GB × 2 · 2/4 插槽 · 使用中约 10 GB",
            new MemSpec { InstalledGb = 32.0, TotalGb = 31.8, Type = "DDR5", SpeedMhz = 6000, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "230 MB", CompressedGb = 1.1, CachedGb = 10.5, CommittedGb = 14.5, CommitLimitGb = 35.6 },
            8.8, 11.2, 0.93, 0.975, 0.95, 0.974),
        MemItem("三星", "服务器 ECC", "三星 DDR5 ECC RDIMM 128 GB（32 GB × 4）",
            "DDR5 RDIMM · 4800 MT/s · 32 GB × 4 · 4/8 插槽 · 使用中约 35 GB",
            new MemSpec { InstalledGb = 128.0, TotalGb = 127.4, Type = "DDR5", SpeedMhz = 4800, Slots = 8, SlotsUsed = 4, FormFactor = "RDIMM", HardwareReserved = "600 MB", CompressedGb = 3.4, CachedGb = 46.0, CommittedGb = 52.0, CommitLimitGb = 133.0 },
            30.5, 39.5, 2.60, 3.00, 1.80, 2.20),
        MemItem("SK 海力士", "服务器 ECC", "SK 海力士 DDR5 ECC RDIMM 256 GB（32 GB × 8）",
            "DDR5 RDIMM · 5600 MT/s · 32 GB × 8 · 8/8 插槽 · 使用中约 58 GB",
            new MemSpec { InstalledGb = 256.0, TotalGb = 254.6, Type = "DDR5", SpeedMhz = 5600, Slots = 8, SlotsUsed = 8, FormFactor = "RDIMM", HardwareReserved = "1.4 GB", CompressedGb = 6.0, CachedGb = 88.0, CommittedGb = 96.0, CommitLimitGb = 264.0 },
            51.5, 64.5, 4.60, 5.20, 2.60, 3.20),
        MemItem("美光", "服务器 ECC", "美光 DDR5 ECC RDIMM 512 GB（64 GB × 8）",
            "DDR5 RDIMM · 5600 MT/s · 64 GB × 8 · 8/16 插槽 · 使用中约 105 GB",
            new MemSpec { InstalledGb = 512.0, TotalGb = 510.2, Type = "DDR5", SpeedMhz = 5600, Slots = 16, SlotsUsed = 8, FormFactor = "RDIMM", HardwareReserved = "1.8 GB", CompressedGb = 12.0, CachedGb = 180.0, CommittedGb = 195.0, CommitLimitGb = 530.0 },
            92.0, 118.0, 8.50, 10.00, 4.50, 5.50),
        new HardwarePreset
        {
            Company = "自定义", Series = "自定义", Title = "自定义 DDR5 配置",
            Detail = "套用一套通用 DDR5 模板，套用后可在运行内存页手动填写全部参数",
            ActionText = "套用", NavigateTo = "运行内存",
            Apply = p =>
            {
                p.Mem = new MemSpec { InstalledGb = 32.0, TotalGb = 31.8, UsedGb = 10.0, Type = "DDR5", SpeedMhz = 6000, Slots = 4, SlotsUsed = 2, FormFactor = "DIMM", HardwareReserved = "230 MB", CompressedGb = 1.1, CachedGb = 10.5, CommittedGb = 14.5, CommitLimitGb = 35.6 };
                p.MemUsedMin = 8.8; p.MemUsedMax = 11.2;
                p.PagedPoolMin = 0.93; p.PagedPoolMax = 0.975;
                p.NonPagedPoolMin = 0.95; p.NonPagedPoolMax = 0.974;
            }
        }
    };

    private static HardwarePreset MemItem(string company, string series, string title, string detail, MemSpec mem,
        double usedLo, double usedHi, double pagedLo, double pagedHi, double nonPagedLo, double nonPagedHi) => new()
    {
        Company = company, Series = series, Title = title, Detail = detail,
        ActionText = "套用", NavigateTo = "运行内存",
        Apply = p =>
        {
            mem.UsedGb = Math.Round((usedLo + usedHi) / 2, 1);
            p.Mem = mem;
            p.MemUsedMin = usedLo; p.MemUsedMax = usedHi;
            p.PagedPoolMin = pagedLo; p.PagedPoolMax = pagedHi;
            p.NonPagedPoolMin = nonPagedLo; p.NonPagedPoolMax = nonPagedHi;
        }
    };

    // ---------------- 存储 ----------------
    private static List<HardwarePreset> DiskPresets() => new()
    {
        // 三星
        DiskItem("三星", "990 PRO", "Samsung SSD 990 PRO 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "Samsung SSD 990 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 650, 4, 320),
        DiskItem("三星", "990 PRO", "Samsung SSD 990 PRO 4TB", "SSD (NVMe) · 4 TB · PCIe 4.0", "Samsung SSD 990 PRO 4TB", "SSD (NVMe)", 3726.0, 3725.0, 0, 2, 0, 0.5, 10, 750, 8, 420),
        DiskItem("三星", "9100 PRO", "Samsung SSD 9100 PRO 2TB", "SSD (NVMe) · 2 TB · PCIe 5.0", "Samsung SSD 9100 PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.4, 20, 1400, 10, 800),
        DiskItem("三星", "870 EVO", "Samsung SSD 870 EVO 1TB", "SSD (SATA) · 1 TB", "Samsung SSD 870 EVO 1TB", "SSD (SATA)", 931.5, 930.5, 0, 3, 0, 0.8, 5, 120, 2, 60),
        DiskItem("三星", "870 QVO", "Samsung SSD 870 QVO 2TB", "SSD (SATA) · 2 TB", "Samsung SSD 870 QVO 2TB", "SSD (SATA)", 1863.0, 1862.0, 0, 3, 0, 1.2, 0, 110, 0, 55),
        // 西部数据
        DiskItem("西部数据", "WD_BLACK", "WD_BLACK SN850X 4TB", "SSD (NVMe) · 4 TB · PCIe 4.0", "WD_BLACK SN850X 4TB", "SSD (NVMe)", 3726.0, 3725.0, 0, 2, 0, 0.5, 10, 800, 8, 420),
        DiskItem("西部数据", "WD_BLACK", "WD_BLACK SN850X 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "WD_BLACK SN850X 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 720, 6, 380),
        DiskItem("西部数据", "WD_BLACK", "WD_BLACK SN770 1TB", "SSD (NVMe) · 1 TB · PCIe 4.0", "WD_BLACK SN770 1TB", "SSD (NVMe)", 931.5, 930.5, 0, 2, 0, 0.6, 10, 500, 4, 240),
        DiskItem("西部数据", "WD Blue", "WD Blue SA510 1TB", "SSD (SATA) · 1 TB", "WD Blue SA510 1TB", "SSD (SATA)", 931.5, 930.5, 0, 3, 0, 0.8, 5, 100, 2, 50),
        DiskItem("西部数据", "Ultrastar", "WD Ultrastar DC HC570 22TB", "HDD (SATA) · 22 TB · 7200 RPM", "WD Ultrastar DC HC570 22TB", "HDD (SATA)", 20489.0, 20480.0, 0, 3, 0, 2.5, 0, 210, 0, 110),
        // 英睿达
        DiskItem("英睿达", "T705", "Crucial T705 2TB", "SSD (NVMe) · 2 TB · PCIe 5.0", "Crucial T705 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.4, 20, 1400, 10, 800),
        DiskItem("英睿达", "T500", "Crucial T500 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "Crucial T500 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 600, 6, 300),
        DiskItem("英睿达", "P3 Plus", "Crucial P3 Plus 1TB", "SSD (NVMe) · 1 TB · PCIe 4.0", "Crucial P3 Plus 1TB", "SSD (NVMe)", 931.5, 930.5, 0, 3, 0, 0.8, 5, 420, 3, 200),
        DiskItem("英睿达", "MX500", "Crucial MX500 1TB", "SSD (SATA) · 1 TB", "Crucial MX500 1TB", "SSD (SATA)", 931.5, 930.5, 0, 3, 0, 0.8, 5, 110, 2, 55),
        // 致态
        DiskItem("致态", "TiPlus7100", "ZHITAI TiPlus7100 1TB", "SSD (NVMe) · 1 TB · PCIe 4.0", "ZHITAI TiPlus7100 1TB", "SSD (NVMe)", 931.5, 930.5, 0, 2, 0, 0.5, 10, 450, 4, 220),
        DiskItem("致态", "TiPlus7100", "ZHITAI TiPlus7100 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "ZHITAI TiPlus7100 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 600, 6, 300),
        DiskItem("致态", "TiPro9000", "ZHITAI TiPro9000 2TB", "SSD (NVMe) · 2 TB · PCIe 5.0", "ZHITAI TiPro9000 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.4, 20, 1300, 10, 750),
        DiskItem("致态", "Ti600", "ZHITAI Ti600 500GB", "SSD (NVMe) · 500 GB · PCIe 4.0", "ZHITAI Ti600 500GB", "SSD (NVMe)", 465.8, 465.0, 0, 3, 0, 0.7, 5, 300, 2, 180),
        // 希捷
        DiskItem("希捷", "IronWolf", "Seagate IronWolf 8TB", "HDD (SATA) · 8 TB · 7200 RPM", "Seagate IronWolf 8TB", "HDD (SATA)", 7452.0, 7451.0, 0, 3, 0, 2.2, 0, 160, 0, 80),
        DiskItem("希捷", "Barracuda", "Seagate Barracuda 2TB", "HDD (SATA) · 2 TB · 7200 RPM", "Seagate Barracuda 2TB", "HDD (SATA)", 1863.0, 1862.0, 0, 3, 0, 2.0, 0, 140, 0, 70),
        DiskItem("希捷", "FireCuda", "Seagate FireCuda 530 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "Seagate FireCuda 530 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 650, 6, 320),
        // 铠侠
        DiskItem("铠侠", "EXCERIA PRO", "KIOXIA EXCERIA PRO 2TB", "SSD (NVMe) · 2 TB · PCIe 4.0", "KIOXIA EXCERIA PRO 2TB", "SSD (NVMe)", 1863.0, 1862.0, 0, 2, 0, 0.5, 10, 720, 6, 380),
        DiskItem("铠侠", "EXCERIA PLUS", "KIOXIA EXCERIA PLUS G3 1TB", "SSD (NVMe) · 1 TB · PCIe 4.0", "KIOXIA EXCERIA PLUS G3 1TB", "SSD (NVMe)", 931.5, 930.5, 0, 2, 0, 0.6, 10, 500, 4, 240),
        new HardwarePreset
        {
            Company = "自定义", Series = "自定义", Title = "自定义磁盘",
            Detail = "添加一块通用 SSD，添加后可在存储页修改型号、容量、盘符和波动范围",
            ActionText = "添加", NavigateTo = "存储",
            Apply = p =>
            {
                bool first = p.Disks.Count == 0;
                string letter = NextDriveLetter(p);
                p.Disks.Add(new DiskSpec
                {
                    Index = p.Disks.Count, Model = "New Disk", Letters = letter, Type = "SSD (NVMe)",
                    CapacityGb = 1024, FormattedGb = 1023, IsSystem = first, HasPageFile = first,
                    Load = 1, LoadMin = 0, LoadMax = 4, RespMin = 0, RespMax = 0.6,
                    ReadMin = 10, ReadMax = 420, WriteMin = 4, WriteMax = 180
                });
            }
        }
    };

    private static HardwarePreset DiskItem(string company, string series, string title, string detail, string model, string type,
        double capacityGb, double formattedGb, double loadLo, double loadHi, double respLo, double respHi,
        double readLo, double readHi, double writeLo, double writeHi) => new()
    {
        Company = company, Series = series, Title = title, Detail = detail,
        ActionText = "添加", NavigateTo = "存储",
        Apply = p =>
        {
            bool first = p.Disks.Count == 0;
            p.Disks.Add(new DiskSpec
            {
                Index = p.Disks.Count,
                Model = model,
                Letters = NextDriveLetter(p),
                Type = type,
                CapacityGb = capacityGb,
                FormattedGb = formattedGb,
                IsSystem = first,
                HasPageFile = first,
                Load = Math.Round((loadLo + loadHi) / 2, 1),
                LoadMin = loadLo,
                LoadMax = loadHi,
                RespMin = respLo,
                RespMax = respHi,
                ReadMin = readLo,
                ReadMax = readHi,
                WriteMin = writeLo,
                WriteMax = writeHi
            });
        }
    };

    private static string NextDriveLetter(Profile p)
    {
        if (p.Disks.Count == 0) return "C:";
        var used = new HashSet<char>();
        foreach (var d in p.Disks)
            foreach (char c in (d.Letters ?? "").ToUpperInvariant())
                if (c >= 'A' && c <= 'Z') used.Add(c);
        for (char c = 'G'; c <= 'Z'; c++) if (!used.Contains(c)) return c + ":";
        for (char c = 'D'; c <= 'F'; c++) if (!used.Contains(c)) return c + ":";
        return $"{Math.Max(1, p.Disks.Count + 1)}:";
    }

    // ---------------- 显卡 ----------------
    private static List<HardwarePreset> GpuPresets() => new()
    {
        // NVIDIA GeForce RTX 50
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5090", 32, 2.2, 4.0, "32 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5080", 16, 1.4, 2.8, "16 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5070 Ti", 16, 1.2, 2.6, "16 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5070", 12, 1.0, 2.2, "12 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5060 Ti", 16, 1.2, 2.6, "16 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50", "NVIDIA GeForce RTX 5060", 8, 0.7, 1.6, "8 GB GDDR7 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        // NVIDIA GeForce RTX 40
        GpuItem("NVIDIA", "GeForce RTX 40", "NVIDIA GeForce RTX 4090", 24, 1.8, 3.4, "24 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 40", "NVIDIA GeForce RTX 4080 SUPER", 16, 1.4, 2.8, "16 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 40", "NVIDIA GeForce RTX 4070 Ti SUPER", 16, 1.2, 2.6, "16 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 40", "NVIDIA GeForce RTX 4070 SUPER", 12, 1.0, 2.2, "12 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 40", "NVIDIA GeForce RTX 4060", 8, 0.7, 1.6, "8 GB GDDR6 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        // NVIDIA GeForce RTX 30
        GpuItem("NVIDIA", "GeForce RTX 30", "NVIDIA GeForce RTX 3090 Ti", 24, 1.8, 3.4, "24 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 30", "NVIDIA GeForce RTX 3080", 12, 1.4, 2.8, "12 GB GDDR6X · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 30", "NVIDIA GeForce RTX 3060", 12, 1.0, 2.2, "12 GB GDDR6 · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        // NVIDIA 专业卡
        GpuItem("NVIDIA", "RTX PRO", "NVIDIA RTX PRO 6000 Blackwell", 96, 2.5, 5.0, "Workstation Edition · 96 GB GDDR7 ECC · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "RTX PRO", "NVIDIA RTX PRO 5000 Blackwell", 48, 1.8, 3.6, "Workstation Edition · 48 GB GDDR7 ECC · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50 Laptop", "NVIDIA GeForce RTX 5090 Laptop GPU", 24, 1.6, 3.2, "24 GB GDDR7 · Laptop GPU · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "GeForce RTX 50 Laptop", "NVIDIA GeForce RTX 5080 Laptop GPU", 16, 1.3, 2.6, "16 GB GDDR7 · Laptop GPU · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),
        GpuItem("NVIDIA", "RTX A", "NVIDIA RTX A6000", 48, 2.5, 5.0, "48 GB GDDR6 ECC · 驱动 32.0.16.2101", "32.0.16.2101", "2026/10/19", "12 (FL 12.2)", "332 MB"),

        // AMD
        GpuItem("AMD", "Radeon RX 9000", "AMD Radeon RX 9070 XT", 16, 1.2, 2.6, "16 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 9000", "AMD Radeon RX 9070", 16, 1.2, 2.6, "16 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 9000", "AMD Radeon RX 9060 XT", 16, 1.0, 2.2, "16 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 7000", "AMD Radeon RX 7900 XTX", 24, 1.8, 3.4, "24 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 7000", "AMD Radeon RX 7900 XT", 20, 1.6, 3.2, "20 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 7000", "AMD Radeon RX 7800 XT", 16, 1.2, 2.6, "16 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 7000", "AMD Radeon RX 7700 XT", 12, 1.0, 2.2, "12 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 7000", "AMD Radeon RX 7600", 8, 0.7, 1.6, "8 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 6000", "AMD Radeon RX 6750 XT", 12, 1.0, 2.2, "12 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),
        GpuItem("AMD", "Radeon RX 6000", "AMD Radeon RX 6600", 8, 0.7, 1.6, "8 GB GDDR6 · 驱动 32.0.21025.1024", "32.0.21025.1024", "2026/10/12", "12 (FL 12.2)", "256 MB"),

        // Intel
        GpuItem("Intel", "Arc B", "Intel Arc B580", 12, 1.0, 2.2, "12 GB GDDR6 · 驱动 32.0.101.7026", "32.0.101.7026", "2026/09/18", "12 (FL 12.2)", "128 MB"),
        GpuItem("Intel", "Arc B", "Intel Arc B570", 10, 0.8, 1.8, "10 GB GDDR6 · 驱动 32.0.101.7026", "32.0.101.7026", "2026/09/18", "12 (FL 12.2)", "128 MB"),
        GpuItem("Intel", "Arc A", "Intel Arc A770", 16, 1.2, 2.6, "16 GB GDDR6 · 驱动 32.0.101.7026", "32.0.101.7026", "2026/09/18", "12 (FL 12.2)", "128 MB"),
        GpuItem("Intel", "Arc A", "Intel Arc A750", 8, 0.7, 1.6, "8 GB GDDR6 · 驱动 32.0.101.7026", "32.0.101.7026", "2026/09/18", "12 (FL 12.2)", "128 MB"),
        GpuItem("Intel", "Arc A", "Intel Arc A380", 6, 0.5, 1.2, "6 GB GDDR6 · 驱动 32.0.101.7026", "32.0.101.7026", "2026/09/18", "12 (FL 12.2)", "128 MB"),

        new HardwarePreset
        {
            Company = "自定义", Series = "自定义", Title = "自定义显卡",
            Detail = "添加一张通用显卡，添加后可在显卡页修改型号、显存和波动范围",
            ActionText = "添加", NavigateTo = "显卡",
            Apply = p =>
            {
                p.Gpus.Add(new GpuSpec
                {
                    Index = p.Gpus.Count, Name = "NVIDIA GeForce RTX 5060 Ti", MemGb = 16.0,
                    SharedGb = Math.Round(p.Mem.TotalGb / 2, 1), Driver = "32.0.16.2101", DriverDate = "2026/10/19",
                    DxVersion = "12 (FL 12.2)", Location = $"PCI 总线 {p.Gpus.Count + 1}、设备 0、功能 0",
                    HardwareReserved = "332 MB", Load = 3, TempC = 44,
                    LoadMin = 1, LoadMax = 5, TempMin = 38, TempMax = 46,
                    DedMin = 1.2, DedMax = 2.8, SharedMin = 0.08, SharedMax = 0.32
                });
            }
        }
    };

    private static HardwarePreset GpuItem(string company, string series, string name, double memGb, double dedLo, double dedHi,
        string detail, string driver, string driverDate, string dxVersion, string reserved) => new()
    {
        Company = company, Series = series, Title = name, Detail = detail,
        ActionText = "添加", NavigateTo = "显卡",
        Apply = p =>
        {
            int idx = p.Gpus.Count;
            p.Gpus.Add(new GpuSpec
            {
                Index = idx,
                Name = name,
                MemGb = memGb,
                SharedGb = Math.Round(p.Mem.TotalGb / 2, 1),
                Driver = driver,
                DriverDate = driverDate,
                DxVersion = dxVersion,
                Location = $"PCI 总线 {idx + 1}、设备 0、功能 0",
                HardwareReserved = reserved,
                Load = 3,
                TempC = 44,
                LoadMin = 1,
                LoadMax = 5,
                TempMin = 38,
                TempMax = 46,
                DedMin = dedLo,
                DedMax = dedHi,
                SharedMin = 0.08,
                SharedMax = 0.32
            });
        }
    };

    // ---------------- 网络 ----------------
    private static List<HardwarePreset> NetPresets() => new()
    {
        NetItem("瑞昱", "2.5GbE", "Realtek Gaming 2.5GbE", "以太网 · 2.5 Gbps · Realtek Gaming 2.5GbE Family Controller",
            "以太网", "以太网", "以太网", "以太网", "Realtek Gaming 2.5GbE Family Controller", "2.5 Gbps", 2.5, 1.6, 42, 70, 66, 110),
        NetItem("瑞昱", "5GbE", "Realtek PCIe 5GbE", "以太网 · 5 Gbps · Realtek PCIe 5GbE Family Controller",
            "以太网", "以太网", "以太网", "以太网", "Realtek PCIe 5GbE Family Controller", "5 Gbps", 5.0, 2.8, 48, 80, 72, 125),
        NetItem("瑞昱", "Wi-Fi 7", "Realtek RTL8922AE Wi-Fi 7", "Wi-Fi · 2882 Mbps · Realtek RTL8922AE Wireless LAN 802.11be",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "Realtek RTL8922AE Wireless LAN 802.11be", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96),
        NetItem("Intel", "2.5GbE", "Intel Ethernet I226-V", "以太网 · 2.5 Gbps · Intel(R) Ethernet Controller I226-V",
            "以太网", "以太网", "以太网", "以太网", "Intel(R) Ethernet Controller I226-V", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 102),
        NetItem("Intel", "2.5GbE", "Intel Ethernet I225-V", "以太网 · 2.5 Gbps · Intel(R) Ethernet Controller I225-V",
            "以太网", "以太网", "以太网", "以太网", "Intel(R) Ethernet Controller I225-V", "2.5 Gbps", 2.5, 1.6, 36, 64, 58, 102),
        NetItem("Intel", "10GbE", "Intel X550-T2 10GbE", "以太网 · 10 Gbps · Intel(R) Ethernet Converged Network Adapter X550-T2",
            "以太网", "以太网", "以太网", "以太网", "Intel(R) Ethernet Converged Network Adapter X550-T2", "10 Gbps", 10, 5.0, 55, 100, 80, 160),
        NetItem("Intel", "Wi-Fi 7", "Intel Wi-Fi 7 BE200", "Wi-Fi · 2882 Mbps · Intel(R) Wi-Fi 7 BE200 320MHz",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "Intel(R) Wi-Fi 7 BE200 320MHz", "2882 Mbps", 2882, 0.3, 8, 38, 22, 96),
        NetItem("Intel", "Wi-Fi 6E", "Intel Wi-Fi 6E AX211", "Wi-Fi · 2402 Mbps · Intel(R) Wi-Fi 6E AX211 160MHz",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "Intel(R) Wi-Fi 6E AX211 160MHz", "2402 Mbps", 2402, 0.3, 8, 36, 20, 90),
        NetItem("联发科", "Wi-Fi 7", "MediaTek Wi-Fi 7 MT7927", "Wi-Fi · 2882 Mbps · MediaTek Wi-Fi 7 MT7927 Wireless LAN Card",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "MediaTek Wi-Fi 7 MT7927 Wireless LAN Card", "2882 Mbps", 2882, 0.3, 8, 36, 20, 90),
        NetItem("联发科", "Wi-Fi 6E", "MediaTek Wi-Fi 6E MT7922", "Wi-Fi · 2402 Mbps · MediaTek Wi-Fi 6E MT7922 Wireless LAN Card",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "MediaTek Wi-Fi 6E MT7922 Wireless LAN Card", "2402 Mbps", 2402, 0.3, 8, 34, 20, 86),
        NetItem("高通", "FastConnect", "Qualcomm FastConnect 7800", "Wi-Fi · 5800 Mbps · Qualcomm FastConnect 7800 Wi-Fi 7",
            "Wi-Fi", "WLAN", "Wi-Fi", "WLAN", "Qualcomm FastConnect 7800 Wi-Fi 7", "5800 Mbps", 5800, 0.5, 8, 40, 24, 100),
        NetItem("Marvell", "Aqtion", "Marvell AQtion 10GbE", "以太网 · 10 Gbps · Marvell AQtion AQC113 10GbE",
            "以太网", "以太网", "以太网", "以太网", "Marvell AQtion AQC113 10GbE", "10 Gbps", 10, 5.0, 55, 100, 80, 160),
        NetItem("博通", "NetXtreme", "Broadcom NetXtreme BCM57416 10GbE", "以太网 · 10 Gbps · Broadcom NetXtreme BCM57416",
            "以太网", "以太网", "以太网", "以太网", "Broadcom NetXtreme BCM57416", "10 Gbps", 10, 5.0, 55, 100, 80, 160),
        new HardwarePreset
        {
            Company = "自定义", Series = "自定义", Title = "自定义网卡",
            Detail = "添加一个通用以太网适配器，添加后可在网络页修改名称、地址和波动范围",
            ActionText = "添加", NavigateTo = "网络",
            Apply = p =>
            {
                string baseName = "以太网";
                string title = UniqueName(baseName, p.Nets.Select(n => n.Title));
                string adapter = UniqueName(baseName, p.Nets.Select(n => n.AdapterName));
                string shortName = UniqueName(baseName, p.Nets.Select(n => n.ShortName));
                p.Nets.Add(new NetSpec
                {
                    Title = title, AdapterName = adapter, ShortName = shortName, Desc = "Ethernet Adapter",
                    ConnType = "以太网", IPv4 = "", IPv6 = "", LinkSpeed = "1 Gbps", Active = true,
                    MaxMbps = 1.0, PeakMbps = 0.6, SendMin = 30, SendMax = 60, RecvMin = 46, RecvMax = 96
                });
            }
        }
    };

    private static HardwarePreset NetItem(string company, string series, string title, string detail, string baseName, string adapterBase,
        string shortBase, string connType, string desc, string linkSpeed, double maxMbps, double peakMbps,
        double sendLo, double sendHi, double recvLo, double recvHi) => new()
    {
        Company = company, Series = series, Title = title, Detail = detail,
        ActionText = "添加", NavigateTo = "网络",
        Apply = p =>
        {
            string t = UniqueName(baseName, p.Nets.Select(n => n.Title));
            string a = UniqueName(adapterBase, p.Nets.Select(n => n.AdapterName));
            string s = UniqueName(shortBase, p.Nets.Select(n => n.ShortName));
            p.Nets.Add(new NetSpec
            {
                Title = t, AdapterName = a, ShortName = s, Desc = desc, ConnType = connType,
                IPv4 = "192.168.1.100", IPv6 = "", LinkSpeed = linkSpeed, Active = true,
                MaxMbps = maxMbps, PeakMbps = peakMbps,
                SendMin = sendLo, SendMax = sendHi, RecvMin = recvLo, RecvMax = recvHi
            });
        }
    };

    private static string UniqueName(string baseName, IEnumerable<string> existing)
    {
        var used = new HashSet<string>(existing ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        if (!used.Contains(baseName)) return baseName;
        for (int i = 2; i < 100; i++)
        {
            string candidate = $"{baseName} {i}";
            if (!used.Contains(candidate)) return candidate;
        }
        return baseName;
    }

    // ---------------- 扩展设备 ----------------
    private static List<HardwarePreset> ExtraPresets() => new()
    {
        ExtraItem("AMD", "Ryzen AI 300", "AMD Ryzen AI (XDNA 2)", "NPU · 50 TOPS · AMD XDNA 2 · 共享内存",
            "AMD Ryzen AI", "50 TOPS", "32.0.203.280", "共享", 0, 8),
        ExtraItem("AMD", "Ryzen 8000", "AMD Ryzen AI (XDNA)", "NPU · 16 TOPS · AMD XDNA · 共享内存",
            "AMD Ryzen AI", "16 TOPS", "10.0.2106.1", "共享", 0, 6),
        ExtraItem("Intel", "Core Ultra 200V", "Intel AI Boost (Lunar Lake)", "NPU · 48 TOPS · Intel(R) AI Boost · 共享内存",
            "Intel(R) AI Boost", "48 TOPS", "32.0.100.3104", "共享", 0, 6),
        ExtraItem("Intel", "Core Ultra 100", "Intel AI Boost (Meteor Lake)", "NPU · 11 TOPS · Intel(R) AI Boost · 共享内存",
            "Intel(R) AI Boost", "11 TOPS", "32.0.100.2777", "共享", 0, 5),
        ExtraItem("高通", "Snapdragon X", "Qualcomm Hexagon NPU", "NPU · 45 TOPS · Qualcomm Hexagon · 共享内存",
            "Qualcomm Hexagon NPU", "45 TOPS", "1.0.0.1", "共享", 0, 6),
        ExtraItem("Hailo", "Hailo-8", "Hailo-8 AI Accelerator", "NPU · 26 TOPS · Hailo-8 M.2 · 专用内存",
            "Hailo-8 AI Accelerator", "26 TOPS", "4.19.0", "专用", 0, 7),
        new HardwarePreset
        {
            Company = "自定义", Series = "自定义", Title = "自定义扩展设备",
            Detail = "添加一个 NPU 模板，添加后可在扩展设备页修改类型、型号、算力和波动范围",
            ActionText = "添加", NavigateTo = "扩展设备",
            Apply = p =>
            {
                p.Extras.Add(new ExtraSpec
                {
                    Kind = "NPU", Index = p.Extras.Count, Name = "Intel(R) AI Boost", Model = "Intel(R) AI Boost",
                    Tops = "45 TOPS", Driver = "32.0.101.6078", Memory = "共享", LoadMin = 0, LoadMax = 6
                });
            }
        }
    };

    private static HardwarePreset ExtraItem(string company, string series, string title, string detail, string name, string tops,
        string driver, string memory, double loadLo, double loadHi) => new()
    {
        Company = company, Series = series, Title = title, Detail = detail,
        ActionText = "添加", NavigateTo = "扩展设备",
        Apply = p =>
        {
            p.Extras.Add(new ExtraSpec
            {
                Kind = "NPU", Index = p.Extras.Count, Name = name, Model = name, Tops = tops,
                Driver = driver, Memory = memory, LoadMin = loadLo, LoadMax = loadHi
            });
        }
    };
}