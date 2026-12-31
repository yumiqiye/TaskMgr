// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace TaskMgr;

// 首次启动（或旧配置迁移）时从本机读取真实硬件；读取失败则回落到与本机一致的默认值
public static class HardwareDetect
{
    private const string Script = @"
$ErrorActionPreference='SilentlyContinue'
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$r=@{}
$c=Get-CimInstance Win32_Processor | Select-Object -First 1
$r.cpu=@{name=[string]$c.Name; cores=[int]$c.NumberOfCores; threads=[int]$c.NumberOfLogicalProcessors; maxMhz=[int]$c.MaxClockSpeed; l2=[double]$c.L2CacheSize; l3=[double]$c.L3CacheSize}
$r.mem=@(Get-CimInstance Win32_PhysicalMemory | ForEach-Object { @{cap=[double]$_.Capacity; speed=[int]$_.ConfiguredClockSpeed; rated=[int]$_.Speed; smbios=[int]$_.SMBIOSMemoryType; form=[int]$_.FormFactor} })
$ma=Get-CimInstance Win32_PhysicalMemoryArray | Select-Object -First 1
$r.slots=[int]$ma.MemoryDevices
$os=Get-CimInstance Win32_OperatingSystem
$r.visibleKb=[double]$os.TotalVisibleMemorySize; $r.freeKb=[double]$os.FreePhysicalMemory; $r.osName=[string]$os.Caption; $r.osVer=[string]$os.Version; $r.osBuild=[string]$os.BuildNumber; $r.device=[string]$os.CSName
if($os.LastBootUpTime){ $r.uptime=[int64]((Get-Date)-$os.LastBootUpTime).TotalSeconds }
$cv=Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$r.osUbr=[int]$cv.UBR
$cs=Get-CimInstance Win32_ComputerSystem
$r.maker=[string]$cs.Manufacturer; $r.model=[string]$cs.Model
$r.gpus=@(Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Oray|Todesk|Parsec|Virtual Display|Remote' } | ForEach-Object { $d=''; if($_.DriverDate){ $d=([datetime]$_.DriverDate).ToString('yyyy/M/d') }; @{name=[string]$_.Name; driver=[string]$_.DriverVersion; date=$d; ram=[double]$_.AdapterRAM; pnp=[string]$_.PNPDeviceID; status=[string]$_.Status} })
$r.gpuReg=@(Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' | ForEach-Object { $p=Get-ItemProperty $_.PSPath; if($p.DriverDesc){ @{desc=[string]$p.DriverDesc; qw=[double]($p.'HardwareInformation.qwMemorySize')} } })
$r.nics=@(Get-NetAdapter | ForEach-Object { @{name=[string]$_.Name; desc=[string]$_.InterfaceDescription; status=[string]$_.Status; speed=[string]$_.LinkSpeed; media=[string]$_.MediaType} })
$r.ips=@(Get-NetIPAddress -AddressFamily IPv4,IPv6 | ForEach-Object { @{alias=[string]$_.InterfaceAlias; fam=[string]$_.AddressFamily; ip=[string]$_.IPAddress; prefix=[int]$_.PrefixLength} })
$r.drives=@(Get-CimInstance Win32_DiskDrive | Sort-Object Index | ForEach-Object { @{index=[int]$_.Index; model=[string]$_.Model; size=[double]$_.Size; iface=[string]$_.InterfaceType; media=[string]$_.MediaType} })
$r.phys=@(Get-PhysicalDisk | ForEach-Object { @{id=[int]$_.DeviceId; name=[string]$_.FriendlyName; media=[string]$_.MediaType; bus=[string]$_.BusType; size=[double]$_.Size} })
$r.ldp=@(Get-CimInstance Win32_LogicalDiskToPartition | ForEach-Object { @{part=[string]$_.Antecedent; letter=[string]$_.Dependent} })
$r.vols=@(Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' | ForEach-Object { @{letter=[string]$_.DeviceID; size=[double]$_.Size} })
$r.pagefiles=@(Get-CimInstance Win32_PageFileUsage | ForEach-Object { @{name=[string]$_.Name} })
$r.sysdrive=[string]$env:SystemDrive
$r | ConvertTo-Json -Depth 6 -Compress
";

    public static Profile Detect()
    {
        var p = new Profile { SchemaVersion = 3 };
        try
        {
            string b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes(Script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b64,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var proc = Process.Start(psi)!;
            // 异步读完 stdout/stderr 再等退出，避免 WMI/PowerShell 卡住时同步 ReadToEnd 永久阻塞 UI 线程
            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(15000))
            {
                try { proc.Kill(true); proc.WaitForExit(1000); } catch { }
                return p;
            }
            string output = outTask.GetAwaiter().GetResult();
            _ = errTask.Exception;
            if (string.IsNullOrWhiteSpace(output)) return p;
            int start = output.IndexOf('{');
            if (start < 0) return p;
            using var doc = JsonDocument.Parse(output.Substring(start));
            Apply(p, doc.RootElement);
        }
        catch { }
        ApplyPerfCounters(p);
        p.NormalizeRanges();
        return p;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PERF_INFO
    {
        public uint cb;
        public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache;
        public UIntPtr KernelTotal, KernelPaged, KernelNonpaged, PageSize;
        public uint HandleCount, ProcessCount, ThreadCount;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetPerformanceInfo(out PERF_INFO info, uint size);

    // Windows 性能信息 API：进程/线程/句柄/提交量/缓冲池与任务管理器同源，首次启动直接对齐本机
    private static void ApplyPerfCounters(Profile p)
    {
        try
        {
            if (!GetPerformanceInfo(out var pi, (uint)Marshal.SizeOf<PERF_INFO>())) return;
            double page = Math.Max(1.0, pi.PageSize.ToUInt64());
            double pagesPerGb = 1073741824.0 / page;
            if (pi.ProcessCount > 0) p.Processes = pi.ProcessCount;
            if (pi.ThreadCount > 0) p.Threads = pi.ThreadCount;
            if (pi.HandleCount > 0) p.Handles = pi.HandleCount;
            if (p.Mem == null) p.Mem = new MemSpec();
            double commit = pi.CommitTotal.ToUInt64() / pagesPerGb;
            double limit = pi.CommitLimit.ToUInt64() / pagesPerGb;
            if (commit > 0 && limit >= commit)
            {
                p.Mem.CommittedGb = Math.Round(commit, 1);
                p.Mem.CommitLimitGb = Math.Round(limit, 1);
            }
            double paged = pi.KernelPaged.ToUInt64() / pagesPerGb;
            double nonpaged = pi.KernelNonpaged.ToUInt64() / pagesPerGb;
            if (paged > 0)
            {
                p.PagedPoolMin = Math.Max(0, Math.Round(paged * 0.985, 2));
                p.PagedPoolMax = Math.Max(p.PagedPoolMin + 0.02, Math.Round(paged * 1.015, 2));
            }
            if (nonpaged > 0)
            {
                p.NonPagedPoolMin = Math.Max(0, Math.Round(nonpaged * 0.985, 2));
                p.NonPagedPoolMax = Math.Max(p.NonPagedPoolMin + 0.02, Math.Round(nonpaged * 1.015, 2));
            }
        }
        catch { }
    }

    private static string S(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static double D(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : 0;
    private static int I(JsonElement e, string name) => (int)Math.Round(D(e, name));

    private static void Apply(Profile p, JsonElement root)
    {
        // CPU
        if (root.TryGetProperty("cpu", out var cpu) && cpu.ValueKind == JsonValueKind.Object)
        {
            string name = S(cpu, "name").Trim();
            int cores = I(cpu, "cores"), threads = I(cpu, "threads");
            if (name.Length > 0) { p.Cpu.Name = name; p.Processor = name; }
            if (cores > 0) p.Cpu.Cores = cores;
            if (threads > 0) p.Cpu.Threads = threads;
            double mhz = D(cpu, "maxMhz");
            if (mhz > 0) { p.Cpu.BaseGhz = Math.Round(mhz / 1000.0, 2); p.CpuGhzMin = Math.Round(Math.Max(0.5, p.Cpu.BaseGhz + 1.3), 2); p.CpuGhzMax = Math.Round(Math.Max(p.CpuGhzMin + 0.2, p.Cpu.BaseGhz + 1.6), 2); }
            double l2 = D(cpu, "l2"), l3 = D(cpu, "l3");
            if (l2 > 0) p.Cpu.L2 = (l2 / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            if (l3 > 0) p.Cpu.L3 = (l3 / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        // 系统
        string dev = S(root, "device"), maker = S(root, "maker"), model = S(root, "model");
        if (dev.Length > 0) p.DeviceName = dev;
        if (maker.Length > 0) p.Manufacturer = maker;
        if (model.Length > 0) p.Model = model;
        string osName = S(root, "osName"), osVer = S(root, "osVer"), osBuild = S(root, "osBuild");
        if (osName.Length > 0) p.OsName = osName;
        if (osVer.Length > 0) p.OsVersion = osVer;
        if (osBuild.Length > 0)
        {
            int ubr = I(root, "osUbr");
            p.OsBuild = osBuild + "." + (ubr > 0 ? ubr : 1000);
        }

        // 内存
        double totalCap = 0, speed = 0, ratedSpeed = 0, visibleKb = D(root, "visibleKb"), freeKb = D(root, "freeKb");
        int count = 0, smbios = 0, form = 0;
        if (root.TryGetProperty("mem", out var mem) && mem.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in mem.EnumerateArray())
            {
                if (m.ValueKind != JsonValueKind.Object) continue;
                totalCap += D(m, "cap");
                speed = Math.Max(speed, D(m, "speed"));
                ratedSpeed = Math.Max(ratedSpeed, D(m, "rated"));
                if (smbios == 0) smbios = I(m, "smbios");
                if (form == 0) form = I(m, "form");
                if (D(m, "cap") > 0) count++;
            }
        }
        if (speed <= 0) speed = ratedSpeed;
        if (totalCap > 0)
        {
            p.Mem.InstalledGb = Math.Round(totalCap / 1073741824.0, 1);
            p.Mem.SlotsUsed = count;
            int slots = I(root, "slots");
            p.Mem.Slots = Math.Max(slots, count);
            if (speed > 0) p.Mem.SpeedMhz = (int)Math.Round(speed);
            p.Mem.Type = smbios switch
            {
                34 => "DDR5", 26 => "DDR4", 24 => "DDR3", 21 => "DDR2", 20 => "DDR",
                _ => speed >= 4400 ? "DDR5" : p.Mem.Type
            };
            p.Mem.FormFactor = form switch { 12 => "SODIMM", 8 => "DIMM", _ => p.Mem.FormFactor };
        }
        if (visibleKb > 0)
        {
            p.Mem.TotalGb = Math.Round(visibleKb / 1048576.0, 1);
            if (totalCap > 0)
            {
                double reservedMb = (totalCap - visibleKb * 1024.0) / 1048576.0;
                p.Mem.HardwareReserved = $"{Math.Max(0, Math.Round(reservedMb)):0} MB";
            }
        }
        double memUsed = 0;
        if (freeKb > 0 && visibleKb > freeKb)
            memUsed = Math.Round((visibleKb - freeKb) / 1048576.0, 1);
        if (memUsed <= 0) memUsed = Math.Round(p.Mem.TotalGb * 0.522, 1);
        p.Mem.UsedGb = Math.Clamp(memUsed, 0.1, Math.Max(0.1, p.Mem.TotalGb - 0.1));
        p.MemUsedMin = Math.Round(Math.Max(0, p.Mem.UsedGb - 0.8), 1);
        p.MemUsedMax = Math.Round(Math.Min(p.Mem.TotalGb, p.Mem.UsedGb + 0.8), 1);
        // 其余内存项先按本机容量估算，随后 ApplyPerfCounters 用真实提交量/缓冲池覆盖
        p.Mem.CachedGb = Math.Round(Math.Max(0.1, p.Mem.TotalGb * 0.47), 1);
        p.Mem.CompressedGb = Math.Round(Math.Max(0.1, p.Mem.UsedGb * 0.09), 1);
        p.Mem.CommittedGb = Math.Round(Math.Max(p.Mem.UsedGb * 1.8, p.Mem.UsedGb + 0.5), 1);
        p.Mem.CommitLimitGb = Math.Round(Math.Max(p.Mem.CommittedGb * 1.12, p.Mem.TotalGb * 1.12), 1);
        long up = (long)Math.Round(D(root, "uptime"));
        p.UptimeSeconds = up > 0 ? up : Environment.TickCount64 / 1000;

        // GPU：取状态正常且非虚拟显示器的独显
        if (root.TryGetProperty("gpus", out var gpus) && gpus.ValueKind == JsonValueKind.Array)
        {
            var regs = new List<(string desc, double qw)>();
            if (root.TryGetProperty("gpuReg", out var gr) && gr.ValueKind == JsonValueKind.Array)
                foreach (var r in gr.EnumerateArray())
                    if (r.ValueKind == JsonValueKind.Object) regs.Add((S(r, "desc"), D(r, "qw")));

            JsonElement? best = null;
            foreach (var g in gpus.EnumerateArray())
            {
                if (g.ValueKind != JsonValueKind.Object) continue;
                string st = S(g, "status");
                if (!string.Equals(st, "OK", StringComparison.OrdinalIgnoreCase)) continue;
                best = g;
                if (S(g, "name").Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || S(g, "name").Contains("AMD", StringComparison.OrdinalIgnoreCase)) break;
            }
            if (best != null)
            {
                var g = best.Value;
                string name = S(g, "name");
                double qw = 0;
                foreach (var r in regs) if (string.Equals(r.desc, name, StringComparison.OrdinalIgnoreCase)) { qw = r.qw; break; }
                if (qw <= 0)
                {
                    double ram = D(g, "ram");
                    // AdapterRAM 在 32 位字段里超过 4GB 会被截断，仅在合理区间内作为兜底
                    if (ram > 0 && ram < 4.2e9) qw = ram;
                }
                double memGb = p.Gpus[0].MemGb;
                if (qw > 0)
                {
                    double v = qw / 1073741824.0;
                    memGb = Math.Abs(v - Math.Round(v)) < 0.15 ? Math.Round(v) : Math.Round(v, 1);
                }
                var spec = new GpuSpec
                {
                    Index = 0,
                    Name = name.Length > 0 ? name : p.Gpus[0].Name,
                    MemGb = memGb,
                    SharedGb = Math.Round(p.Mem.TotalGb / 2.0, 1),
                };
                string drv = S(g, "driver"), date = S(g, "date");
                if (drv.Length > 0) spec.Driver = drv;
                if (date.Length > 0) spec.DriverDate = date;
                p.Gpus = new List<GpuSpec> { spec };
            }
        }

        // 网络：物理以太网 + VMware 虚拟网卡（与任务管理器性能页一致）
        if (root.TryGetProperty("nics", out var nics) && nics.ValueKind == JsonValueKind.Array)
        {
            var ips = new List<(string alias, string fam, string ip, int prefix)>();
            if (root.TryGetProperty("ips", out var ipArr) && ipArr.ValueKind == JsonValueKind.Array)
                foreach (var x in ipArr.EnumerateArray())
                    if (x.ValueKind == JsonValueKind.Object) ips.Add((S(x, "alias"), S(x, "fam"), S(x, "ip"), I(x, "prefix")));
            var primary = new List<NetSpec>();
            var vm = new List<NetSpec>();
            foreach (var n in nics.EnumerateArray())
            {
                if (n.ValueKind != JsonValueKind.Object) continue;
                string name = S(n, "name"), desc = S(n, "desc"), status = S(n, "status"), linkSpeed = S(n, "speed"), media = S(n, "media");
                if (media != "802.3" && media != "Unspecified") continue;
                if (desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) || desc.Contains("Tailscale", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) || name.StartsWith("vEthernet", StringComparison.OrdinalIgnoreCase)) continue;
                bool isVm = desc.Contains("VMnet", StringComparison.OrdinalIgnoreCase);
                if (!isVm && media != "802.3") continue;
                if (status != "Up" && status != "Disconnected") continue;
                var spec = new NetSpec { Title = "以太网", ConnType = "以太网", Active = false, ShortName = isVm ? "VMware Network ..." : name };
                spec.AdapterName = isVm ? name : name;
                spec.Desc = desc;
                if (isVm)
                {
                    spec.IPv4 = ""; spec.IPv6 = "";
                    vm.Add(spec);
                }
                else
                {
                    string v6 = "", v6Other = "";
                    foreach (var ip in ips)
                    {
                        if (!string.Equals(ip.alias, name, StringComparison.OrdinalIgnoreCase)) continue;
                        if (ip.fam == "IPv4" && spec.IPv4 == "" && !ip.ip.StartsWith("169.254")) spec.IPv4 = ip.ip;
                        if (ip.fam == "IPv6" && !ip.ip.StartsWith("fe80", StringComparison.OrdinalIgnoreCase))
                        {
                            // 优先选前缀长度为 64 的全局 IPv6，不选临时 /128 地址
                            if (ip.prefix == 64) v6 = ip.ip;
                            else if (v6Other == "") v6Other = ip.ip;
                        }
                    }
                    spec.IPv6 = v6 != "" ? v6 : v6Other;
                    spec.Active = true;
                    spec.LinkSpeed = string.IsNullOrEmpty(linkSpeed) ? spec.LinkSpeed : linkSpeed;
                    spec.ShortName = string.IsNullOrEmpty(spec.AdapterName) ? "以太网" : spec.AdapterName;
                    primary.Add(spec);
                }
            }
            vm.Sort((a, b) => string.CompareOrdinal(b.AdapterName, a.AdapterName)); // VMnet8 在前
            var list = new List<NetSpec>();
            list.AddRange(primary);
            list.AddRange(vm);
            if (list.Count > 0)
            {
                bool anyActive = list.Any(x => x.Active);
                if (!anyActive) { list[0].Active = true; list[0].ShortName = "以太网"; list[0].IPv4 = "192.168.3.2"; }
                p.Nets = list;
            }
        }

        // 磁盘：型号 / 媒体类型 / 总线 / 容量 / 分区盘符 / 已格式化 / 系统磁盘 / 页面文件
        ApplyDisks(p, root);

        // 本机没有 NPU，默认不显示扩展设备
        p.Extras = new List<ExtraSpec>();
        p.SchemaVersion = 3;
    }

    private static void ApplyDisks(Profile p, JsonElement root)
    {
        if (!root.TryGetProperty("drives", out var drives) || drives.ValueKind != JsonValueKind.Array) return;
        var phys = new Dictionary<int, (string media, string bus, string name, double size)>();
        if (root.TryGetProperty("phys", out var ph) && ph.ValueKind == JsonValueKind.Array)
        {
            foreach (var x in ph.EnumerateArray())
            {
                if (x.ValueKind != JsonValueKind.Object) continue;
                phys[I(x, "id")] = (S(x, "media"), S(x, "bus"), S(x, "name"), D(x, "size"));
            }
        }
        // 逻辑盘 → 物理磁盘 / 分区号 / 盘符
        var diskLetters = new Dictionary<int, List<(int part, string letter)>>();
        if (root.TryGetProperty("ldp", out var ldp) && ldp.ValueKind == JsonValueKind.Array)
        {
            foreach (var x in ldp.EnumerateArray())
            {
                if (x.ValueKind != JsonValueKind.Object) continue;
                string part = S(x, "part"), letter = S(x, "letter");
                var dm = System.Text.RegularExpressions.Regex.Match(part, @"Disk #(\d+)");
                var pm = System.Text.RegularExpressions.Regex.Match(part, @"Partition #(\d+)");
                var lm = System.Text.RegularExpressions.Regex.Match(letter, @"DeviceID = ""([A-Z]:)""");
                if (!dm.Groups[1].Success || !pm.Groups[1].Success || !lm.Groups[1].Success) continue;
                int disk = int.Parse(dm.Groups[1].Value), pnum = int.Parse(pm.Groups[1].Value);
                string lt = lm.Groups[1].Value;
                if (!diskLetters.TryGetValue(disk, out var list)) diskLetters[disk] = list = new();
                list.Add((pnum, lt));
            }
        }
        var volSize = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("vols", out var vols) && vols.ValueKind == JsonValueKind.Array)
            foreach (var x in vols.EnumerateArray())
                if (x.ValueKind == JsonValueKind.Object) volSize[S(x, "letter")] = D(x, "size");
        var pageLetters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("pagefiles", out var pf) && pf.ValueKind == JsonValueKind.Array)
            foreach (var x in pf.EnumerateArray())
                if (x.ValueKind == JsonValueKind.Object)
                {
                    string n = S(x, "name");
                    if (n.Length >= 2 && n[1] == ':') pageLetters.Add(n.Substring(0, 2));
                }
        string sysDrive = S(root, "sysdrive");
        if (sysDrive.Length < 2) sysDrive = "C:";

        var listOut = new List<DiskSpec>();
        foreach (var d in drives.EnumerateArray())
        {
            if (d.ValueKind != JsonValueKind.Object) continue;
            int idx = I(d, "index");
            string model = S(d, "model").Trim();
            string physMedia = "", physBus = "", physName = "";
            double physSize = 0;
            if (phys.TryGetValue(idx, out var pp)) { physMedia = pp.media; physBus = pp.bus; physName = pp.name; physSize = pp.size; }
            if (model.Length == 0) model = physName;
            double size = D(d, "size"); if (size <= 0) size = physSize; if (size <= 0) continue;
            string mediaType = S(d, "media");
            string type;
            if (physBus.Equals("USB", StringComparison.OrdinalIgnoreCase) || mediaType.Contains("External", StringComparison.OrdinalIgnoreCase) || mediaType.Contains("Removable", StringComparison.OrdinalIgnoreCase))
                type = "USB";
            else if (physMedia.Equals("SSD", StringComparison.OrdinalIgnoreCase) || mediaType.Equals("SSD", StringComparison.OrdinalIgnoreCase))
                type = string.IsNullOrEmpty(physBus) ? "SSD" : physBus.Equals("NVMe", StringComparison.OrdinalIgnoreCase) ? "SSD (NVMe)" : $"SSD ({physBus})";
            else if (physMedia.Equals("HDD", StringComparison.OrdinalIgnoreCase) || mediaType.Equals("HDD", StringComparison.OrdinalIgnoreCase))
                type = string.IsNullOrEmpty(physBus) ? "HDD" : $"HDD ({physBus})";
            else type = S(d, "iface") is string it && it.Length > 0 ? $"HDD ({it})" : "HDD";

            var letters = new List<string>();
            if (diskLetters.TryGetValue(idx, out var ls))
            {
                ls.Sort((a, b) => a.part.CompareTo(b.part));   // 分区号升序：Disk 1 → D: E: C:
                foreach (var l in ls) letters.Add(l.letter);
            }
            double formatted = 0;
            foreach (var l in letters) if (volSize.TryGetValue(l, out var vs)) formatted += vs;
            if (formatted <= 0) formatted = size;
            bool isSystem = letters.Any(l => string.Equals(l, sysDrive, StringComparison.OrdinalIgnoreCase));
            bool hasPage = letters.Any(l => pageLetters.Contains(l));

            listOut.Add(new DiskSpec
            {
                Index = idx,
                Model = model,
                Letters = string.Join(" ", letters),
                Type = type,
                CapacityGb = Math.Round(size / 1073741824.0, 1),
                FormattedGb = Math.Round(formatted / 1073741824.0, 1),
                IsSystem = isSystem,
                HasPageFile = hasPage,
            });
        }
        if (listOut.Count > 0) p.Disks = listOut;
    }
}