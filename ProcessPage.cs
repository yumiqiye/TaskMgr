// TaskMgr — 仿 Windows 11 任务管理器（进程页 + 假蓝屏）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TaskMgr;

internal sealed class ProcEntry
{
    public string Name = "";
    public string Group = "bg";           // app / bg / win
    public string IconKey = "generic";
    public string Glyph = "";
    public Color FallbackColor = Color.FromArgb(92, 110, 132);
    public string StopCode = "CRITICAL_PROCESS_DIED";
    public double CpuWeight, MemWeight, DiskWeight, NetWeight, GpuWeight;
    public double Cpu, MemMb, DiskMbps, NetMbps, GpuPct;
    public double JWc, JWm, JWd, JWn, JWg;
    public bool Critical, Efficiency, Paused, Expanded;
    public int Pid;
    public double ChildShare;
    public ProcEntry? Parent;
    public readonly List<ProcEntry> Children = new();
}

// Windows 11“进程”页：按类型分组、热力图资源列、排序、展开应用、结束任务/效率模式，
// 结束核心进程（如 DCOM 服务器进程启动器）时进入全屏假蓝屏。
public sealed class ProcessPage : Control
{
    private const int HeaderHDip = 50;
    private const float GroupHDip = 34f;
    private const float RowHDip = 28f;
    private const float IndentDip = 18f;
    // 真机 125% 截图像素实测：列宽 291/150/91/140/91/91/91 px = 232.8/120/72.8/112/72.8/72.8/72.8 DIP
    private const float ColNameDip = 232.8f;
    private const float ColStatusDip = 120f;
    private const float ColCpuDip = 72.8f;
    private const float ColMemDip = 112f;
    private const float ColResDip = 72.8f;

    private readonly Profile _p;
    private readonly List<ProcEntry> _entries = new();
    private readonly List<VisRow> _rows = new();
    private readonly Dictionary<string, Image?> _icons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _rnd = new();

    private ProcEntry? _selected, _hover;
    private string _filter = "";
    private int _sortCol = 3;             // 默认按内存降序（真机进程页默认视图）
    private bool _sortAsc = false;
    private bool _groupByType = false;
    private float _scroll;
    private float _contentH;
    private bool _dragThumb;
    private float _dragThumbOffset;
    private int _tick;

    private double _cpuCur, _memCur, _diskPctCur, _diskMbpsTotal, _netPctCur, _netMbpsTotal, _gpuCur;
    private double _memPctCur;
    private bool _hasBase;

    private Font _fRow = null!, _fNum = null!, _fGroup = null!, _fGroupLatin = null!, _fHeadVal = null!, _fHeadCap = null!, _fHeadCjk = null!, _fCjkRow = null!, _fFallback = null!;
    private bool _fontsBuilt;

    internal MainForm? Host;

    private sealed class VisRow
    {
        public bool Header;
        public string Title = "";
        public ProcEntry? Entry;
        public int Depth;
        public float Y, H;
    }

    private sealed class Cols
    {
        public float NameW, StatusW, CpuW, MemW, DiskW, NetW, GpuW;
        public float TotalW => NameW + StatusW + CpuW + MemW + DiskW + NetW + GpuW;
        public bool ShowStatus => StatusW > 1f;
    }

    public ProcessPage(Profile p)
    {
        _p = p;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = T.Card;
        EnsureFonts();
        BuildEntries();
        UpdateValues(true);
        RebuildRows();
    }

    internal bool HasSelection => _selected != null;
    internal string SelectedName => _selected?.Name ?? "";

    public void ReloadProfile()
    {
        BuildEntries();
        UpdateValues(true);
        RebuildRows();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void Relayout()
    {
        ClampScroll();
        Invalidate();
    }

    public void SetFilter(string? query)
    {
        string q = (query ?? "").Trim();
        if (q == _filter) return;
        _filter = q;
        RebuildRows();
        Invalidate();
    }

    private void EnsureFonts()
    {
        if (_fontsBuilt) return;
        _fontsBuilt = true;
        // 进程页以 Segoe UI 为主字体（缺字由 GDI+ 自动回退 Microsoft YaHei UI），
        // 与真机 DirectUI/DirectWrite 一致：行文本 12.5 DIP、资源数值 12.5 DIP、
        // 分组标题 Segoe UI Semibold 16（中文回退雅黑 Bold 16）、列表头大数值 Semibold 16、列名 12。
        _fRow = T.Make(T.FamLatin, 12.5f);
        _fNum = T.Make(T.FamLatin, 12.5f);
        _fCjkRow = T.Make(T.FamCjk, 12f);
        _fGroup = T.Make(T.FamCjk, 16f, FontStyle.Bold);
        _fGroupLatin = T.Make(T.FamLatinSemi, 16f);
        _fHeadVal = T.Make(T.FamLatinSemi, 16f);
        _fHeadCap = T.Make(T.FamLatin, 12f);
        _fHeadCjk = T.Make(T.FamCjk, 12f);
        _fFallback = T.Make(T.FamLatinSemi, 7f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var img in _icons.Values) { try { img?.Dispose(); } catch { } }
            _icons.Clear();
            _fRow?.Dispose(); _fNum?.Dispose(); _fGroup?.Dispose(); _fGroupLatin?.Dispose();
            _fHeadVal?.Dispose(); _fHeadCap?.Dispose(); _fHeadCjk?.Dispose(); _fCjkRow?.Dispose(); _fFallback?.Dispose();
        }
        base.Dispose(disposing);
    }

    // ---------------- 进程数据 ----------------
    private static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

    private bool IsServerProfile()
    {
        string cpu = ((_p.Cpu?.Name ?? "") + " " + (_p.Processor ?? "")).ToUpperInvariant();
        return (_p.Mem?.TotalGb ?? 0) >= 256 || cpu.Contains("EPYC") || cpu.Contains("XEON");
    }

    private ProcEntry Add(string group, string name, string iconKey, double cpuW, double memW,
        double diskW, double netW, double gpuW, Color color, string glyph = "", bool critical = false, string stopCode = "CRITICAL_PROCESS_DIED")
    {
        // 按真机任务管理器的系统图标归类：服务主机 / 搜索 / 设置 / Windows 安全中心
        if (iconKey == "generic")
        {
            if (name.StartsWith("服务主机", StringComparison.Ordinal)) iconKey = "service";
            else if (name == "Search") iconKey = "search";
            else if (name == "SystemSettings") iconKey = "settings";
            else if (name.Contains("Security", StringComparison.OrdinalIgnoreCase) || name.Contains("Antimalware", StringComparison.OrdinalIgnoreCase)) iconKey = "shield";
            else if (name == "OneDrive") iconKey = "onedrive";
        }
        var e = new ProcEntry
        {
            Name = name, Group = group, IconKey = iconKey, FallbackColor = color, Glyph = glyph,
            CpuWeight = cpuW, MemWeight = memW, DiskWeight = diskW, NetWeight = netW, GpuWeight = gpuW,
            Critical = critical, StopCode = stopCode, Pid = _rnd.Next(600, 48000)
        };
        _entries.Add(e);
        return e;
    }

    private void AddChild(ProcEntry p, string name, double share)
    {
        var c = new ProcEntry
        {
            Name = name, Group = p.Group, IconKey = p.IconKey, FallbackColor = p.FallbackColor, Glyph = p.Glyph,
            Parent = p, ChildShare = share, Pid = _rnd.Next(600, 48000)
        };
        p.Children.Add(c);
    }

    private void BuildEntries()
    {
        _entries.Clear();
        _selected = null; _hover = null;
        _scroll = 0;
        bool server = IsServerProfile();
        string gpu = (_p.Gpus != null && _p.Gpus.Count > 0 ? _p.Gpus[0].Name : "").ToUpperInvariant();
        bool nv = gpu.Contains("NVIDIA") || gpu.Contains("RTX") || gpu.Contains("GTX") || gpu.Contains("QUADRO");
        bool amd = gpu.Contains("AMD") || gpu.Contains("RADEON");
        int cores = _p.Cpu?.Cores ?? 8;
        double totalGb = _p.Mem?.TotalGb ?? 32;

        if (server)
        {
            var edge = Add("app", "Microsoft Edge (5)", "edge", 0.5, 1.8, 0.5, 1.2, 0.5, C(0, 120, 212), "e");
            AddChild(edge, "Microsoft Edge", 0.45); AddChild(edge, "Microsoft Edge (2)", 0.30); AddChild(edge, "Microsoft Edge (3)", 0.25);
            Add("app", "文件资源管理器", "explorer", 0.2, 1.0, 0.4, 0.2, 0.1, C(245, 190, 64), "\uE8B7");
            Add("app", "任务管理器", "taskmgr", 0.8, 0.4, 0.3, 0, 0.1, C(0, 120, 212), "\uE9D9");
            Add("app", "Windows Terminal", "terminal", 0.2, 0.35, 0.1, 0, 0, C(30, 30, 30), ">_");
            Add("app", "SQL Server Management Studio", "sql", 0.3, 2.8, 0.2, 0.1, 0, C(169, 29, 34), "SQL");
            Add("app", "Docker Desktop", "docker", 0.6, 4.5, 0.3, 0.3, 0.1, C(13, 183, 237), "D");
            Add("app", "事件查看器", "generic", 0.1, 0.7, 0.1, 0, 0, C(70, 110, 150), "\uE7BA");
            Add("app", "性能监视器", "generic", 0.2, 0.5, 0.1, 0, 0, C(38, 140, 92), "\uE9D9");
        }
        else
        {
            var edge = Add("app", "Microsoft Edge (17)", "edge", 1.7, 3.4, 0.9, 2.2, 1.0, C(0, 120, 212), "e");
            AddChild(edge, "Microsoft Edge", 0.42); AddChild(edge, "Microsoft Edge (2)", 0.33); AddChild(edge, "Microsoft Edge (3)", 0.25);
            edge.Efficiency = true;
            Add("app", "文件资源管理器", "explorer", 0.4, 1.5, 0.6, 0.2, 0.2, C(245, 190, 64), "\uE8B7");
            Add("app", "任务管理器", "taskmgr", 1.0, 0.6, 0.4, 0, 0.1, C(0, 120, 212), "\uE9D9");
            var code = Add("app", "Visual Studio Code (5)", "vscode", 0.8, 5.6, 0.3, 0.1, 0.1, C(0, 122, 204), "VS");
            AddChild(code, "Visual Studio Code", 0.62); AddChild(code, "Visual Studio Code (2)", 0.38);
            Add("app", "Steam", "steam", 0.4, 3.8, 0.2, 1.0, 0.3, C(23, 38, 56), "S");
            Add("app", "微信", "wechat", 0.4, 2.8, 0.2, 0.6, 0.1, C(7, 193, 96), "微");
            Add("app", "OBS Studio", "obs", 0.5, 2.3, 0.1, 0.4, 0.8, C(25, 25, 28), "O");
            Add("app", "Windows Terminal", "terminal", 0.1, 0.45, 0.1, 0, 0, C(30, 30, 30), ">_");
            if (cores >= 16 || totalGb >= 64 || (_p.Gpus?.Count > 0 && _p.Gpus[0].MemGb >= 16))
                Add("app", "Adobe Premiere Pro 2025", "premiere", 1.5, 9.0, 0.7, 0.1, 1.7, C(46, 10, 87), "Pr");
        }

        // ---- 后台进程 ----
        Add("bg", "Antimalware Service Executable", "generic", 0.35, 1.1, 0.3, 0, 0, C(48, 116, 188));
        Add("bg", "Application Frame Host", "generic", 0, 0.22, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Background Task Host", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "COM Surrogate", "generic", 0, 0.18, 0, 0, 0, C(64, 130, 190));
        Add("bg", "CTF Loader", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Desktop Window Manager", "generic", 0.35, 0.55, 0.1, 0, 1.15, C(40, 110, 180));
        Add("bg", "Microsoft Text Input Application", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Runtime Broker", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Security Health Service", "generic", 0.05, 0.34, 0, 0, 0, C(0, 120, 212));
        Add("bg", "Shell Infrastructure Host", "generic", 0.1, 0.48, 0.1, 0, 0.15, C(60, 120, 180));
        Add("bg", "Start", "generic", 0, 0.24, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Search", "generic", 0.25, 0.86, 0.5, 0, 0, C(64, 130, 190));
        Add("bg", "SystemSettings", "generic", 0, 0.26, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Task Host Window", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Userinit", "generic", 0, 0.06, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Windows Audio", "generic", 0.05, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Windows Audio Device Graph Isolation", "generic", 0.2, 0.26, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Windows Problem Reporting", "generic", 0, 0.2, 0.1, 0, 0, C(64, 130, 190));
        Add("bg", "WMI Provider Host", "generic", 0.2, 0.22, 0.1, 0, 0, C(64, 130, 190));
        Add("bg", "Print Spooler", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Spooler SubSystem App", "generic", 0, 0.1, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Microsoft IME", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "RtkAudUService64", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Realtek Audio Console", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("bg", "OneDrive", "generic", 0.1, 0.42, 0.1, 0.1, 0, C(0, 120, 212), "\uE753");
        Add("bg", "Microsoft Edge Update", "generic", 0, 0.1, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Microsoft Edge Update (32 位)", "generic", 0, 0.06, 0, 0, 0, C(64, 130, 190));
        Add("bg", "Xbox Game Bar", "generic", 0.1, 0.24, 0, 0, 0.1, C(16, 124, 16));
        Add("bg", "Xbox Game Bar Widgets", "generic", 0, 0.12, 0, 0, 0, C(16, 124, 16));
        Add("bg", "Windows Security notification icon", "generic", 0, 0.1, 0, 0, 0, C(0, 120, 212));
        Add("bg", "服务主机: SysMain", "generic", 0.2, 1.2, 0.5, 0, 0, C(64, 130, 190));
        if (nv)
        {
            Add("bg", "NVIDIA Container", "nvidia", 0.05, 0.24, 0, 0, 0, C(118, 185, 0), "N");
            Add("bg", "NVIDIA Display Container LS", "nvidia", 0, 0.22, 0, 0, 0, C(118, 185, 0), "N");
            Add("bg", "NVIDIA Share", "nvidia", 0, 0.2, 0, 0, 0.15, C(118, 185, 0), "N");
        }
        if (amd)
        {
            Add("bg", "AMD External Events Utility", "amd", 0, 0.18, 0, 0, 0, C(237, 28, 36), "A");
            Add("bg", "AMD Software: Adrenalin Edition", "amd", 0, 0.36, 0, 0, 0.1, C(237, 28, 36), "A");
        }
        if (!server)
        {
            Add("bg", "ArmouryCrate.Service", "generic", 0.05, 0.42, 0.1, 0, 0, C(49, 67, 91), "A");
            Add("bg", "ArmouryCrate.UserSessionHelper", "generic", 0, 0.14, 0, 0, 0, C(49, 67, 91), "A");
            Add("bg", "LightingService", "generic", 0, 0.12, 0, 0, 0, C(49, 67, 91), "L");
            Add("bg", "Wallpaper Engine", "wallpaper", 0.35, 0.62, 0.1, 0, 0.45, C(33, 93, 110), "\uE7F4");
            Add("bg", "Everything", "everything", 0, 0.15, 0, 0, 0, C(230, 126, 34), "\uE721");
            Add("bg", "Steam Client Service", "steam", 0, 0.13, 0, 0, 0, C(23, 38, 56), "S");
            Add("bg", "WeChatAppEx", "wechat", 0, 0.4, 0, 0, 0.05, C(7, 193, 96), "微");
        }
        if (server)
        {
            Add("bg", "SQL Server Windows NT - 64 Bit", "sql", 0.6, 64.0, 0.8, 0, 0, C(169, 29, 34), "SQL");
            Add("bg", "SQL Server 代理", "sql", 0, 4.0, 0.1, 0, 0, C(169, 29, 34), "SQL");
            Add("bg", "vmmem", "docker", 0.35, 13.0, 0.2, 0, 0, C(13, 183, 237), "D");
            Add("bg", "Docker Desktop Backend", "docker", 0.3, 3.0, 0.1, 0.2, 0, C(13, 183, 237), "D");
            Add("bg", "Windows Admin Center", "generic", 0.1, 0.8, 0, 0.1, 0, C(0, 120, 212));
        }
        if (server)
        {
            foreach (var e in _entries.Where(x => x.Group == "bg"))
                if (!e.Name.StartsWith("SQL Server Windows") && e.Name != "vmmem" && e.Name != "Docker Desktop Backend")
                    e.MemWeight *= 2.0;
        }

        // ---- Windows 进程 ----
        Add("win", "系统", "generic", 0.55, 0.55, 0.5, 0.15, 0, C(58, 108, 168), "", true);
        Add("win", "系统中断", "generic", 0.25, 0.05, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "内存压缩", "generic", 0.2, 0.35, 0, 0, 0, C(58, 108, 168));
        Add("win", "服务主机: DCOM 服务器进程启动器", "generic", 0.1, 0.36, 0, 0, 0, C(64, 130, 190), "", true);
        Add("win", "服务主机: 本地会话管理器", "generic", 0, 0.24, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 本地系统", "generic", 0.1, 0.62, 0.1, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 网络连接", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 网络列表服务", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 远程过程调用 (RPC)", "generic", 0.1, 0.3, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 安全中心", "generic", 0, 0.2, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 系统事件通知服务", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: Windows 更新", "generic", 0.25, 0.46, 0.4, 0.1, 0, C(64, 130, 190));
        Add("win", "服务主机: Windows 推送通知系统服务", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 任务计划程序", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 后台任务基础结构服务", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 设备关联基础结构服务", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 诊断策略服务", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 分布式链接跟踪客户端", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 加密服务", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 用户配置文件服务", "generic", 0, 0.14, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 即插即用", "generic", 0, 0.18, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 电源", "generic", 0, 0.16, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: 组策略客户端", "generic", 0, 0.12, 0, 0, 0, C(64, 130, 190));
        Add("win", "服务主机: Windows 时间", "generic", 0, 0.1, 0, 0, 0, C(64, 130, 190));
        Add("win", "Windows 会话管理器", "generic", 0, 0.12, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "本地安全机构进程", "generic", 0.1, 0.28, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "服务控制管理器", "generic", 0, 0.24, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "Windows 启动应用程序", "generic", 0, 0.2, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "客户端服务器运行时进程", "generic", 0.15, 0.18, 0, 0, 0, C(58, 108, 168), "", true);
        Add("win", "Windows 登录应用程序", "generic", 0.1, 0.22, 0, 0, 0, C(58, 108, 168), "", true);
        if (server)
            foreach (var e in _entries.Where(x => x.Group == "win")) e.MemWeight *= 2.2;
    }

    // ---------------- 数值模拟 ----------------
    private double AvgCpuTarget()
    {
        double sum = 0; int n = 0;
        if (_p.Cpus != null)
            foreach (var c in _p.Cpus) { sum += (c.LoadLo + c.LoadHi) * 0.5; n++; }
        if (n == 0) sum = (_p.CpuLoadMin + _p.CpuLoadMax) * 0.5;
        else sum /= n;
        return Math.Clamp(sum < 0.2 ? 2.4 : sum, 0, 100);
    }

    private double AvgDiskLoadTarget()
    {
        double sum = 0; int n = 0;
        if (_p.Disks != null)
            foreach (var d in _p.Disks) { sum += (d.LoadLo + d.LoadHi) * 0.5; n++; }
        return n == 0 ? 2 : Math.Clamp(sum / n, 0, 100);
    }

    private double AvgDiskThroughputTargetMb()
    {
        double sum = 0; int n = 0;
        if (_p.Disks != null)
            foreach (var d in _p.Disks)
            {
                sum += (d.ReadLo + d.ReadHi + d.WriteLo + d.WriteHi) * 0.25 / 1024.0;
                n++;
            }
        return n == 0 ? 0.3 : Math.Clamp(sum / n, 0, 4096);
    }

    private double AvgGpuTarget()
    {
        double sum = 0; int n = 0;
        if (_p.Gpus != null)
            foreach (var g in _p.Gpus) { sum += (g.LoadLo + g.LoadHi) * 0.5; n++; }
        return n == 0 ? 0 : Math.Clamp(sum / n, 0, 100);
    }

    private double LinkMbps()
    {
        string s = (_p.Nets?.FirstOrDefault(n => n.Active)?.LinkSpeed ?? "1 Gbps").ToUpperInvariant();
        try
        {
            if (s.Contains("GBPS") || s.Contains("GB/S")) return double.Parse(s.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture) * 1000;
            if (s.Contains("MBPS") || s.Contains("MB/S")) return double.Parse(s.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
        }
        catch { }
        return 1000;
    }

    private double NetTotalTarget()
    {
        double link = Math.Max(10, LinkMbps());
        string sc = LoadScenarios.Normalize(_p.Scenario);
        double mbps = sc switch
        {
            "download" => Math.Min(link * 0.12, 180),
            "full" => Math.Min(link * 0.02, 25),
            "gaming" => Math.Min(link * 0.005, 4),
            "office" => 1.2,
            "idle" => 0.15,
            "render" => 0.3,
            _ => 0.85
        };
        return mbps;
    }

    private double MemUsedTargetMb()
    {
        double totalGb = Math.Max(0.5, _p.Mem?.TotalGb ?? 32);
        double usedGb = (_p.MemUsedMin + _p.MemUsedMax) * 0.5;
        if (usedGb <= 0.1 || double.IsNaN(usedGb)) usedGb = _p.Mem?.UsedGb ?? totalGb * 0.4;
        usedGb = Math.Clamp(usedGb, totalGb * 0.05, totalGb * 0.97);
        return usedGb * 1024.0;
    }

    public void Tick()
    {
        if (!Visible) return;
        _tick++;
        UpdateValues(false);
        if (_sortCol >= 2) RebuildRows();
        Invalidate();
    }

    private void UpdateValues(bool first)
    {
        double totalMem = Math.Max(0.5, _p.Mem?.TotalGb ?? 32) * 1024.0;
        double cpuT = AvgCpuTarget();
        double memT = MemUsedTargetMb();
        double diskT = AvgDiskThroughputTargetMb();
        double diskPct = AvgDiskLoadTarget();
        double gpuT = AvgGpuTarget();
        double netT = NetTotalTarget();
        double link = Math.Max(10, LinkMbps());
        double netPct = Math.Clamp(netT / link * 100.0, 0, 100);

        if (first || !_hasBase)
        {
            _cpuCur = cpuT; _memCur = memT; _diskMbpsTotal = diskT; _diskPctCur = diskPct;
            _gpuCur = gpuT; _netMbpsTotal = netT; _netPctCur = netPct;
            _hasBase = true;
        }
        else
        {
            double j = 0.985 + _rnd.NextDouble() * 0.03;
            _cpuCur = Math.Clamp(_cpuCur * 0.62 + cpuT * 0.38 * j, 0, 100);
            _memCur = _memCur * 0.86 + memT * 0.14;
            _diskMbpsTotal = Math.Max(0, _diskMbpsTotal * 0.65 + diskT * 0.35 * j);
            _diskPctCur = Math.Clamp(_diskPctCur * 0.7 + diskPct * 0.3, 0, 100);
            _gpuCur = Math.Clamp(_gpuCur * 0.65 + gpuT * 0.35 * j, 0, 100);
            _netMbpsTotal = Math.Max(0.02, _netMbpsTotal * 0.6 + netT * 0.4 * j);
            _netPctCur = Math.Clamp(netT / link * 100.0, 0, 100);
        }
        _memPctCur = totalMem > 0 ? _memCur / totalMem * 100.0 : 0;

        // 按权重把总 CPU / 内存 / 磁盘 / 网络 / GPU 分摊到顶层进程
        double sc = 0, sm = 0, sd = 0, sn = 0, sg = 0;
        foreach (var e in _entries)
        {
            e.JWc = e.CpuWeight <= 0 ? 0 : e.CpuWeight * (0.55 + _rnd.NextDouble() * 0.9);
            e.JWm = e.MemWeight <= 0 ? 0 : e.MemWeight * (0.98 + _rnd.NextDouble() * 0.04);
            e.JWd = e.DiskWeight <= 0 ? 0 : e.DiskWeight * (0.4 + _rnd.NextDouble() * 1.2);
            e.JWn = e.NetWeight <= 0 ? 0 : e.NetWeight * (0.3 + _rnd.NextDouble() * 1.4);
            e.JWg = e.GpuWeight <= 0 ? 0 : e.GpuWeight * (0.5 + _rnd.NextDouble() * 1.0);
            sc += e.JWc; sm += e.JWm; sd += e.JWd; sn += e.JWn; sg += e.JWg;
        }
        double memBudget = _memCur * 0.94;
        foreach (var e in _entries)
        {
            e.Cpu = e.Paused || sc <= 0 ? 0 : _cpuCur * e.JWc / sc;
            e.MemMb = sm <= 0 ? 0 : memBudget * e.JWm / sm;
            e.DiskMbps = sd <= 0 ? 0 : _diskMbpsTotal * e.JWd / sd;
            e.NetMbps = sn <= 0 ? 0 : _netMbpsTotal * e.JWn / sn;
            e.GpuPct = sg <= 0 ? 0 : _gpuCur * e.JWg / sg;
            // 子进程只展示父进程的占比，不重复计入总和
            foreach (var c in e.Children)
            {
                c.Cpu = e.Cpu * c.ChildShare;
                c.MemMb = e.MemMb * c.ChildShare;
                c.DiskMbps = e.DiskMbps * c.ChildShare;
                c.NetMbps = e.NetMbps * c.ChildShare;
                c.GpuPct = e.GpuPct * c.ChildShare;
            }
        }
    }

    // ---------------- 行构建 / 排序 ----------------
    private string GroupTitle(string g) => g switch { "app" => "应用", "win" => "Windows 进程", _ => "后台进程" };

    private float ViewHDip => Math.Max(1f, Height / Math.Max(0.01f, T.Scale) - HeaderHDip);
    private float MaxScroll => Math.Max(0, _contentH - ViewHDip);

    private void ClampScroll()
    {
        if (_scroll < 0) _scroll = 0;
        if (_scroll > MaxScroll) _scroll = MaxScroll;
    }

    private int CompareEntries(ProcEntry a, ProcEntry b)
    {
        int r;
        switch (_sortCol)
        {
            case 1:
                r = (a.Paused ? 2 : a.Efficiency ? 1 : 0).CompareTo(b.Paused ? 2 : b.Efficiency ? 1 : 0);
                break;
            case 2: r = a.Cpu.CompareTo(b.Cpu); break;
            case 3: r = a.MemMb.CompareTo(b.MemMb); break;
            case 4: r = a.DiskMbps.CompareTo(b.DiskMbps); break;
            case 5: r = a.NetMbps.CompareTo(b.NetMbps); break;
            case 6: r = a.GpuPct.CompareTo(b.GpuPct); break;
            default: r = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); break;
        }
        if (!_sortAsc) r = -r;
        if (r == 0) r = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
        return r;
    }

    private bool FilterActive => _filter.Length > 0;

    private bool EntryMatches(ProcEntry e)
        => !FilterActive
           || e.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)
           || e.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(_filter, StringComparison.Ordinal);

    private bool EntryOrChildMatches(ProcEntry e)
        => EntryMatches(e) || e.Children.Any(EntryMatches);

    private void RebuildRows()
    {
        _rows.Clear();
        float y = 0;
        if (_groupByType)
        {
            foreach (string g in new[] { "app", "bg", "win" })
            {
                var list = _entries.Where(e => e.Group == g && EntryOrChildMatches(e)).ToList();
                if (list.Count == 0) continue;
                list.Sort(CompareEntries);
                _rows.Add(new VisRow { Header = true, Title = $"{GroupTitle(g)} ({list.Count})", Y = y, H = GroupHDip });
                y += GroupHDip;
                foreach (var e in list) AddEntryRows(e, 0, ref y);
            }
        }
        else
        {
            var list = _entries.Where(EntryOrChildMatches).ToList();
            list.Sort(CompareEntries);
            foreach (var e in list) AddEntryRows(e, 0, ref y);
        }
        _contentH = y;
        ClampScroll();
    }

    private void AddEntryRows(ProcEntry e, int depth, ref float y)
    {
        _rows.Add(new VisRow { Entry = e, Depth = depth, Y = y, H = RowHDip });
        y += RowHDip;
        if (e.Children.Count > 0 && (e.Expanded || FilterActive))
            foreach (var c in e.Children)
                if (!FilterActive || EntryMatches(c)) AddEntryRows(c, depth + 1, ref y);
    }

    private void EnsureVisible(ProcEntry e)
    {
        var row = _rows.FirstOrDefault(r => ReferenceEquals(r.Entry, e));
        if (row == null) return;
        float vh = ViewHDip;
        if (row.Y < _scroll) _scroll = Math.Max(0, row.Y - 2);
        else if (row.Y + row.H > _scroll + vh) _scroll = Math.Min(MaxScroll, row.Y + row.H - vh + 2);
        ClampScroll();
    }

    private void SelectEntry(ProcEntry? e, bool ensure = true)
    {
        bool changed = !ReferenceEquals(_selected, e);
        _selected = e;
        if (e != null && ensure) EnsureVisible(e);
        if (changed) Host?.RefreshChrome();
        Invalidate();
    }

    // ---------------- 列布局 ----------------
    // 真机任务管理器列宽固定、靠左排列，宽窗口右侧留白；窗口过窄时才收缩名称列/隐藏状态列。
    private Cols ComputeCols()
    {
        float w = Width / Math.Max(0.01f, T.Scale);
        bool showStatus = w >= 980f;
        float status = showStatus ? ColStatusDip : 0f;
        float name = ColNameDip;
        float fixedW = status + ColCpuDip + ColMemDip + ColResDip * 3f;
        if (name + fixedW > w)
            name = Math.Max(120f, w - fixedW);
        return new Cols
        {
            NameW = name, StatusW = status,
            CpuW = ColCpuDip, MemW = ColMemDip,
            DiskW = ColResDip, NetW = ColResDip, GpuW = ColResDip
        };
    }

    // ---------------- 绘制 ----------------
    private static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    // 24H2 真机浅色热力图实测为双档青色：底色 #DFF5F7，高负载格 #B1E7EB
    // （相对列内最大值 >=35% 且数值达到可感知阈值时高亮）；深色用同色相暗青。
    private static Color HeatColor(double ratio, int col, double value)
    {
        double minVal = col == 1 ? 100.0 : 0.5; // 内存按 MB，其余按 % / MB/秒 / Mbps
        bool hot = ratio >= 0.30 && value >= minVal;
        if (T.Dark) return hot ? Color.FromArgb(46, 96, 102) : Color.FromArgb(30, 54, 58);
        return hot ? Color.FromArgb(177, 231, 235) : Color.FromArgb(223, 245, 247);
    }

    private static readonly StringFormat SfLeft = new(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
    private static readonly StringFormat SfRight = new(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
    private static readonly StringFormat SfCenter = new(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };

    private void DrawTextRect(Graphics g, string text, Font f, Color c, RectangleF r, StringFormat sf)
    {
        using var br = new SolidBrush(c);
        g.DrawString(text, f, br, r, sf);
    }

    // 真机 DirectUI 进程列表正文为纯黑（浅色）；WinUI 页头标题才是 #1B1B1B
    private static Color ProcText => T.Dark ? T.Text : Color.Black;

    // 进程名按中英文分 run 绘制：西文用 Segoe UI 12.5 DIP，中文用 Microsoft YaHei UI 12 DIP，
    // 与真机字体链接后的实测字宽一致（"Doubao (16)" 87px、"任务管理器" 72px @125%）。
    private void DrawNameText(Graphics g, string text, RectangleF rect)
    {
        if (string.IsNullOrEmpty(text)) return;
        var runs = new List<(string s, Font f)>();
        int i = 0;
        while (i < text.Length)
        {
            bool cjk = text[i] >= 0x2E80;
            int j = i + 1;
            while (j < text.Length && (text[j] >= 0x2E80) == cjk) j++;
            runs.Add((text.Substring(i, j - i), cjk ? _fCjkRow : _fRow));
            i = j;
        }
        using var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap };
        float total = 0;
        foreach (var run in runs) total += g.MeasureString(run.s, run.f, PointF.Empty, sf).Width;
        if (total > rect.Width)
        {
            // 超长名称按原逻辑做省略号截断
            DrawTextRect(g, text, _fRow, ProcText, rect, SfLeft);
            return;
        }
        using var br = new SolidBrush(ProcText);
        float x = rect.X;
        foreach (var run in runs)
        {
            float w = g.MeasureString(run.s, run.f, PointF.Empty, sf).Width;
            g.DrawString(run.s, run.f, br, new RectangleF(x, rect.Y, w + 4f, rect.Height), SfLeft);
            x += w;
        }
    }

    // 分组标题按中英文分段取字体：西文/数字用 Segoe UI Semibold 16，中文用 Microsoft YaHei UI Bold 16
    private void DrawGroupTitle(Graphics g, string text, RectangleF r)
    {
        using var br = new SolidBrush(ProcText);
        float x = r.X;
        int i = 0;
        while (i < text.Length && x < r.Right)
        {
            bool cjk = text[i] >= 0x2E80;
            int j = i + 1;
            while (j < text.Length && ((text[j] >= 0x2E80) == cjk)) j++;
            string run = text.Substring(i, j - i);
            var f = cjk ? _fGroup : _fGroupLatin;
            g.DrawString(run, f, br, new RectangleF(x, r.Y, Math.Max(0f, r.Right - x), r.Height), SfLeft);
            x += g.MeasureString(run, f, 10000, StringFormat.GenericTypographic).Width;
            i = j;
        }
    }

    private static string FormatCpu(double v)
    {
        if (v < 0.05) return "0%";
        if (v < 10) return v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";
        return Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    private static string FormatMem(double mb)
    {
        if (mb < 0.05) return "0 MB";
        return mb.ToString("#,##0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
    }

    private static string FormatDisk(double mb)
    {
        if (mb < 0.05) return "0 MB/秒";
        if (mb < 10) return mb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB/秒";
        return mb.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " MB/秒";
    }

    private static string FormatNet(double mbps)
    {
        if (mbps < 0.05) return "0 Mbps";
        return mbps.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " Mbps";
    }

    private static string FormatGpu(double pct)
    {
        if (pct < 0.05) return "0%";
        return Math.Round(pct).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(T.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var cols = ComputeCols();
        DrawTableHeader(g, cols);
        if (_rows.Count == 0) return;

        double maxCpu = 0.01, maxMem = 0.01, maxDisk = 0.01, maxNet = 0.01, maxGpu = 0.01;
        foreach (var row0 in _rows)
        {
            var en0 = row0.Entry;
            if (en0 == null) continue;
            maxCpu = Math.Max(maxCpu, en0.Cpu); maxMem = Math.Max(maxMem, en0.MemMb);
            maxDisk = Math.Max(maxDisk, en0.DiskMbps); maxNet = Math.Max(maxNet, en0.NetMbps);
            maxGpu = Math.Max(maxGpu, en0.GpuPct);
        }

        int headerPx = T.P(HeaderHDip);
        var savedState = g.Save();
        g.SetClip(new Rectangle(0, headerPx, Width, Math.Max(0, Height - headerPx)), CombineMode.Intersect);

        foreach (var row in _rows)
        {
            int y = T.P(HeaderHDip + row.Y - _scroll);
            int h = T.P(row.H);
            if (y + h < headerPx || y > Height) continue;
            if (row.Header)
            {
                DrawGroupTitle(g, row.Title, new RectangleF(T.P(18), y, Width - T.P(28), h));
                continue;
            }
            var en = row.Entry!;
            bool sel = ReferenceEquals(en, _selected);
            bool hov = ReferenceEquals(en, _hover);
            float indent = row.Depth * IndentDip;

            // 名称 / 状态列背景
            float leftW = cols.NameW + cols.StatusW;
            if (sel)
            {
                using var sb = new SolidBrush(T.Pill);
                g.FillRectangle(sb, 0, y, T.P(leftW), h);
            }
            else if (hov)
            {
                using var hb = new SolidBrush(T.HoverRow);
                g.FillRectangle(hb, 0, y, T.P(leftW), h);
            }

            // 资源列热力图背景 + 数值
            float[] xs = { cols.NameW + cols.StatusW, cols.NameW + cols.StatusW + cols.CpuW,
                cols.NameW + cols.StatusW + cols.CpuW + cols.MemW,
                cols.NameW + cols.StatusW + cols.CpuW + cols.MemW + cols.DiskW,
                cols.NameW + cols.StatusW + cols.CpuW + cols.MemW + cols.DiskW + cols.NetW };
            float[] ws = { cols.CpuW, cols.MemW, cols.DiskW, cols.NetW, cols.GpuW };
            double[] ratios = { en.Cpu / maxCpu, en.MemMb / maxMem, en.DiskMbps / maxDisk, en.NetMbps / maxNet, en.GpuPct / maxGpu };
            double[] rawVals = { en.Cpu, en.MemMb, en.DiskMbps, en.NetMbps, en.GpuPct };
            string[] vals = { FormatCpu(en.Cpu), FormatMem(en.MemMb), FormatDisk(en.DiskMbps), FormatNet(en.NetMbps), FormatGpu(en.GpuPct) };
            Color selTint = T.Pill;
            for (int c = 0; c < 5; c++)
            {
                Color hc = HeatColor(ratios[c], c, rawVals[c]);
                if (sel) hc = Lerp(hc, selTint, 0.38);
                using var b = new SolidBrush(hc);
                g.FillRectangle(b, T.P(xs[c]), y, T.P(ws[c]) + 1, h);
                // 真机数值右对齐，距列右边线约 7 DIP
                var tr = new RectangleF(T.P(xs[c]), y, T.P(ws[c] - 7f), h);
                DrawTextRect(g, vals[c], _fNum, ProcText, tr, SfRight);
            }

            // 展开箭头
            float cyDip = (HeaderHDip + row.Y - _scroll) + row.H * 0.5f;
            if (en.Children.Count > 0)
                DrawGlyph(g, en.Expanded ? "\uE70D" : "\uE76C", 22f + indent, cyDip, 10f, T.Sub);

            // 图标
            float iconX = 36f + indent;
            DrawProcessIcon(g, en, iconX, cyDip);

            // 名称
            float nameX = 60f + indent;
            float nameW = Math.Max(20, cols.NameW - nameX - 4f);
            DrawNameText(g, en.Name, new RectangleF(T.P(nameX), y, T.P(nameW), h));

            // 状态（效率模式 / 已暂停）：真机靠状态列右侧，距右边线约 19 DIP（中心）
            if (cols.ShowStatus && (en.Efficiency || en.Paused))
            {
                Color sc = en.Paused ? T.Accent : (T.Dark ? Color.FromArgb(110, 205, 125) : Color.FromArgb(47, 133, 62));
                string glyph = en.Paused ? "\uE769" : "\uF1E8";
                DrawGlyph(g, glyph, cols.NameW + cols.StatusW - 19f, cyDip, 14f, sc);
            }
        }

        g.Restore(savedState);
        DrawScrollbar(g, headerPx, cols);
        DrawGridLines(g, cols);
    }

    // 真机列分隔线贯穿表头与所有行（1px 浅灰竖线，名称/状态/各资源列之间以及 GPU 右边界）
    private void DrawGridLines(Graphics g, Cols cols)
    {
        var xs = new List<float>();
        if (cols.ShowStatus)
        {
            xs.Add(cols.NameW);
            xs.Add(cols.NameW + cols.StatusW);
        }
        else xs.Add(cols.NameW);
        float x = cols.NameW + cols.StatusW + cols.CpuW;
        xs.Add(x); x += cols.MemW; xs.Add(x); x += cols.DiskW; xs.Add(x); x += cols.NetW; xs.Add(x); x += cols.GpuW; xs.Add(x);
        using var pen = new Pen(T.HeaderSep, 1);
        int limit = Width - T.P(14);
        foreach (float xd in xs)
        {
            int xp = T.P(xd);
            if (xp <= 0 || xp >= limit) continue;
            g.DrawLine(pen, xp, 0, xp, Height);
        }
    }

    private void DrawTableHeader(Graphics g, Cols cols)
    {
        int headerPx = T.P(HeaderHDip);
        using (var line = new Pen(T.HeaderSep, 1))
            g.DrawLine(line, 0, headerPx - 1, Width, headerPx - 1);

        // 真机表头：大百分比在上、说明在下；资源列均右对齐（右侧留白 8 DIP），名称左对齐、状态左对齐
        float yTop = 4f, hTop = 24f, yBot = 31.5f, hBot = 15f;
        DrawTextRect(g, "名称", _fHeadCjk, T.Sub, new RectangleF(T.P(14), T.P(yBot), T.P(Math.Max(40, cols.NameW - 20)), T.P(hBot)), SfLeft);
        if (_sortCol == 0) DrawSortMark(g, 15.2f, 9.2f);

        if (cols.ShowStatus)
        {
            DrawTextRect(g, "状态", _fHeadCjk, T.Sub, new RectangleF(T.P(cols.NameW + 7f), T.P(yBot), T.P(Math.Max(40, cols.StatusW - 12)), T.P(hBot)), SfLeft);
            if (_sortCol == 1) DrawSortMark(g, cols.NameW + 15.2f, 9.2f);
        }

        float baseX = cols.NameW + cols.StatusW;
        (float x, float w, string cap, string val, int col)[] defs =
        {
            (baseX, cols.CpuW, "CPU", Math.Round(_cpuCur).ToString("0") + "%", 2),
            (baseX + cols.CpuW, cols.MemW, "内存", Math.Round(_memPctCur).ToString("0") + "%", 3),
            (baseX + cols.CpuW + cols.MemW, cols.DiskW, "磁盘", Math.Round(_diskPctCur).ToString("0") + "%", 4),
            (baseX + cols.CpuW + cols.MemW + cols.DiskW, cols.NetW, "网络", Math.Round(_netPctCur).ToString("0") + "%", 5),
            (baseX + cols.CpuW + cols.MemW + cols.DiskW + cols.NetW, cols.GpuW, "GPU", Math.Round(_gpuCur).ToString("0") + "%", 6)
        };
        foreach (var d in defs)
        {
            const float rightPad = 8f;
            float w = Math.Max(20f, d.w - rightPad);
            DrawTextRect(g, d.val, _fHeadVal, ProcText, new RectangleF(T.P(d.x), T.P(yTop), T.P(w), T.P(hTop)), SfRight);
            DrawTextRect(g, d.cap, T.HasCjk(d.cap) ? _fHeadCjk : _fHeadCap, T.Sub, new RectangleF(T.P(d.x), T.P(yBot), T.P(w), T.P(hBot)), SfRight);
            if (_sortCol == d.col) DrawSortMark(g, d.x + 15.2f, 9.2f);
        }
    }

    private float MeasureDip(Graphics g, string s, Font f)
    {
        return g.MeasureString(s, f, 10000, StringFormat.GenericTypographic).Width / Math.Max(0.01f, T.Scale);
    }

    private void DrawSortMark(Graphics g, float cxDip, float cyDip)
    {
        string glyph = _sortAsc ? "\uE70E" : "\uE70D";
        DrawGlyph(g, glyph, cxDip, cyDip, 8f, T.Sub);
    }

    private void DrawScrollbar(Graphics g, int headerPx, Cols cols)
    {
        if (MaxScroll <= 0.01f) return;
        float trackTop = HeaderHDip + 2, trackH = ViewHDip - 4;
        if (trackH <= 4) return;
        float viewH = ViewHDip;
        float thumbH = Math.Max(24f, trackH * Math.Min(1f, viewH / Math.Max(viewH, _contentH)));
        float thumbY = trackTop + (trackH - thumbH) * (_scroll / MaxScroll);
        var r = new RectangleF(Width - T.P(9), T.P(thumbY), T.P(4), T.P(thumbH));
        using var path = new GraphicsPath();
        float d = Math.Max(2f, r.Width);
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var br = new SolidBrush(Color.FromArgb(170, T.ScrollThumb));
        g.FillPath(br, path);
    }

    private void DrawProcessIcon(Graphics g, ProcEntry e, float xDip, float cyDip)
    {
        var rect = new Rectangle(T.P(xDip), T.P(cyDip - 8f), T.P(16f), T.P(16f));
        float cx = xDip + 8f;
        switch (e.IconKey)
        {
            case "service": DrawServiceHostIcon(g, rect); return;
            case "search": DrawGlyph(g, "\uE721", cx, cyDip, 13f, Color.FromArgb(107, 107, 107)); return;
            case "settings": DrawSettingsIcon(g, rect); return;
            case "shield": DrawShieldIcon(g, rect); return;
            case "onedrive": DrawGlyph(g, "\uE753", cx, cyDip, 14.5f, Color.FromArgb(0, 120, 212)); return;
        }
        if (e.IconKey == "generic" || e.IconKey == "userapp")
        {
            if (e.IconKey == "userapp" || string.IsNullOrEmpty(e.Glyph)) { DrawGenericIcon(g, rect); return; }
            DrawFallbackIcon(g, e, rect);
            return;
        }
        var img = GetIcon(e.IconKey);
        if (img != null)
        {
            var old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, rect);
            g.InterpolationMode = old;
        }
        else DrawFallbackIcon(g, e, rect);
    }

    // 与真机 24H2 进程页一致的“通用应用窗口”占位图标：灰框白窗、灰色标题条、中央蓝色方块、两侧灰线
    private static void DrawGenericIcon(Graphics g, Rectangle r)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        float wx = x + w * 0.06f, wy = y + h * 0.14f, ww = w * 0.88f, wh = h * 0.72f;
        using (var body = new SolidBrush(Color.FromArgb(248, 248, 248))) g.FillRectangle(body, wx, wy, ww, wh);
        float th = h * 0.19f;
        using (var bar = new SolidBrush(Color.FromArgb(154, 154, 154))) g.FillRectangle(bar, wx + 1, wy + 1, ww - 1, th);
        // 标题栏右侧三个小按钮
        float bw = ww * 0.055f, gap = ww * 0.025f, bx = wx + ww - 3 * bw - 3 * gap;
        using (var b = new SolidBrush(Color.FromArgb(232, 232, 232)))
            for (int i = 0; i < 3; i++) g.FillRectangle(b, bx + i * (bw + gap), wy + th * 0.32f, bw, th * 0.36f);
        using (var frame = new Pen(Color.FromArgb(123, 123, 123), Math.Max(1f, T.Q(1.1f))))
            g.DrawRectangle(frame, wx, wy, ww, wh);
        // 中央蓝色方块
        float blue = ww * 0.40f;
        float bx0 = wx + (ww - blue) / 2f;
        float by0 = wy + th + (wh - th - blue) / 2f - h * 0.03f;
        using (var bb = new LinearGradientBrush(new RectangleF(bx0, by0, blue, blue),
                   Color.FromArgb(24, 134, 210), Color.FromArgb(0, 102, 184), 90f))
            g.FillRectangle(bb, bx0, by0, blue, blue);
        // 左右灰色文本线
        using (var line = new Pen(Color.FromArgb(148, 148, 148), Math.Max(1f, T.Q(1.0f))))
        {
            float lx = wx + ww * 0.07f, lw = ww * 0.17f;
            for (int i = 0; i < 4; i++)
            {
                float ly = wy + th + (wh - th) * (0.16f + i * 0.21f);
                g.DrawLine(line, lx, ly, lx + lw, ly);
            }
            float rx = wx + ww * 0.76f, rw = ww * 0.17f;
            for (int i = 0; i < 3; i++)
            {
                float ly = wy + th + (wh - th) * (0.20f + i * 0.28f);
                g.DrawLine(line, rx, ly, rx + rw, ly);
            }
        }
        g.SmoothingMode = oldS;
    }

    private static GraphicsPath RoundRectF(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Max(0.5f, radius * 2f);
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // 真机“服务主机: ...”图标：浅蓝渐变方块 + 白色齿轮
    private void DrawServiceHostIcon(Graphics g, Rectangle r)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        var rr = new RectangleF(x + w * 0.02f, y + h * 0.02f, w * 0.96f, h * 0.96f);
        using (var path = RoundRectF(rr, T.Q(1.1f)))
        {
            using var br = new LinearGradientBrush(rr, Color.FromArgb(188, 222, 247), Color.FromArgb(98, 160, 220), 55f);
            g.FillPath(br, path);
            using var pen = new Pen(Color.FromArgb(176, 202, 227), Math.Max(1f, T.Q(0.8f)));
            g.DrawPath(pen, path);
        }
        g.SmoothingMode = oldS;
        DrawGlyph(g, "\uE713", (r.X + w * 0.5f) / T.Scale, (r.Y + h * 0.5f) / T.Scale, 12.4f, Color.White);
    }

    // 真机“设置”图标：灰色齿轮 + 蓝色圆心
    private void DrawSettingsIcon(Graphics g, Rectangle r)
    {
        float cxPx = r.X + r.Width * 0.5f, cyPx = r.Y + r.Height * 0.5f;
        DrawGlyph(g, "\uE713", cxPx / T.Scale, cyPx / T.Scale, 14.8f, Color.FromArgb(102, 108, 116));
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float rw = r.Width * 0.21f;
        using (var wb = new SolidBrush(Color.White)) g.FillEllipse(wb, cxPx - rw, cyPx - rw, rw * 2f, rw * 2f);
        using (var bb = new SolidBrush(Color.FromArgb(0, 120, 212))) g.FillEllipse(bb, cxPx - rw * 0.70f, cyPx - rw * 0.70f, rw * 1.40f, rw * 1.40f);
        g.SmoothingMode = oldS;
    }

    // Windows 安全中心盾牌图标：蓝色渐变盾 + 白色对勾
    private static void DrawShieldIcon(Graphics g, Rectangle r)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        using var path = new GraphicsPath();
        path.AddLines(new[]
        {
            new PointF(x + w * 0.50f, y + h * 0.10f),
            new PointF(x + w * 0.82f, y + h * 0.21f),
            new PointF(x + w * 0.80f, y + h * 0.55f),
            new PointF(x + w * 0.50f, y + h * 0.90f),
            new PointF(x + w * 0.20f, y + h * 0.55f),
            new PointF(x + w * 0.18f, y + h * 0.21f)
        });
        path.CloseFigure();
        var b = new RectangleF(x, y, w, h);
        using (var br = new LinearGradientBrush(b, Color.FromArgb(56, 150, 228), Color.FromArgb(0, 99, 177), 90f))
            g.FillPath(br, path);
        using (var pen = new Pen(Color.FromArgb(0, 82, 150), Math.Max(1f, T.Q(0.8f)))) g.DrawPath(pen, path);
        using (var check = new Pen(Color.White, Math.Max(1.4f, T.Q(1.7f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(check, new[]
            {
                new PointF(x + w * 0.33f, y + h * 0.50f),
                new PointF(x + w * 0.45f, y + h * 0.62f),
                new PointF(x + w * 0.69f, y + h * 0.36f)
            });
        g.SmoothingMode = oldS;
    }

    private void DrawFallbackIcon(Graphics g, ProcEntry e, Rectangle r)
    {
        using var path = new GraphicsPath();
        float d = Math.Max(2f, r.Width * 0.22f);
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var br = new SolidBrush(e.FallbackColor);
        g.FillPath(br, path);
        if (!string.IsNullOrEmpty(e.Glyph) && e.Glyph.Length == 1 && e.Glyph[0] >= 0xE000)
        {
            DrawGlyph(g, e.Glyph, (r.X + r.Width * 0.5f) / T.Scale, (r.Y + r.Height * 0.5f) / T.Scale, 9f, Color.White);
            return;
        }
        string txt = string.IsNullOrEmpty(e.Glyph) ? "?" : e.Glyph;
        using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var tb = new SolidBrush(Color.White);
        using var f = T.Make(T.FamLatinSemi, txt.Length >= 3 ? 5.2f : txt.Length == 2 ? 7f : 9f);
        g.DrawString(txt, f, tb, new RectangleF(r.X, r.Y, r.Width, r.Height), sf);
    }

    private Image? GetIcon(string key)
    {
        if (_icons.TryGetValue(key, out var cached)) return cached;
        Image? img = null;
        try
        {
            if (key == "taskmgr") img = MainForm.Res("app-icon");
            else
            {
                string? path = key switch
                {
                    "edge" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe")),
                    "explorer" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")),
                    "vscode" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\Code.exe")),
                    "steam" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steam.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Steam\steam.exe")),
                    "wechat" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tencent\WeChat\WeChat.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Tencent\WeChat\WeChat.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tencent\Weixin\Weixin.exe")),
                    "obs" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"obs-studio\bin\64bit\obs64.exe")),
                    "premiere" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Adobe\Adobe Premiere Pro 2025\Adobe Premiere Pro.exe")),
                    "terminal" => FirstFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\WindowsTerminal.exe")),
                    "nvidia" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe")),
                    "amd" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"amdfendrsr.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"AMD\CNext\CNext\RadeonSoftware.exe")),
                    "wallpaper" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Steam\steamapps\common\wallpaper_engine\wallpaper32.exe")),
                    "everything" => FirstFile(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Everything\Everything.exe"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Everything\Everything.exe")),
                    _ => null
                };
                if (!string.IsNullOrEmpty(path))
                {
                    using var ico = Icon.ExtractAssociatedIcon(path);
                    if (ico != null) img = ico.ToBitmap();
                }
            }
        }
        catch { img = null; }
        _icons[key] = img;
        return img;
    }

    private static string? FirstFile(params string[] paths)
    {
        foreach (var p in paths) { try { if (File.Exists(p)) return p; } catch { } }
        return null;
    }

    private void DrawGlyph(Graphics g, string glyph, float cxDip, float cyDip, float sizeDip, Color color)
    {
        string fam = GlyphFamily();
        using var ff = new FontFamily(fam);
        using var sf = new StringFormat(StringFormat.GenericTypographic);
        using var path = new GraphicsPath();
        path.AddString(glyph, ff, (int)FontStyle.Regular, T.Q(sizeDip), new PointF(0, 0), sf);
        var b = path.GetBounds();
        float tx = T.Q(cxDip) - (b.Left + b.Width / 2f);
        float ty = T.Q(cyDip) - (b.Top + b.Height / 2f);
        using var m = new Matrix();
        m.Translate(tx, ty);
        path.Transform(m);
        var oldS = g.SmoothingMode; var oldP = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var br = new SolidBrush(color)) g.FillPath(br, path);
        g.SmoothingMode = oldS; g.PixelOffsetMode = oldP;
    }

    private string? _glyphFamily;
    private string GlyphFamily()
    {
        if (_glyphFamily != null) return _glyphFamily;
        foreach (var fam in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
        {
            try { using var ff = new FontFamily(fam); _glyphFamily = fam; break; }
            catch { }
        }
        return _glyphFamily ??= "Segoe UI Symbol";
    }

    // ---------------- 鼠标 / 键盘 ----------------
    private VisRow? RowAt(Point p)
    {
        if (p.Y < T.P(HeaderHDip) || p.Y > Height) return null;
        float yd = (p.Y / Math.Max(0.01f, T.Scale) - HeaderHDip) + _scroll;
        foreach (var r in _rows)
            if (yd >= r.Y && yd < r.Y + r.H) return r;
        return null;
    }

    private int EdgeAt(MouseEventArgs e)
    {
        if (Host == null || !Host.IsHandleCreated) return 0;
        try { return Host.HitTestEdge(Host.PointToClient(PointToScreen(e.Location))); }
        catch { return 0; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragThumb)
        {
            float trackTop = HeaderHDip + 2, trackH = ViewHDip - 4;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, _contentH)));
            float yd = e.Y / Math.Max(0.01f, T.Scale);
            float frac = Math.Clamp((yd - _dragThumbOffset - trackTop) / Math.Max(0.01f, trackH - thumbH), 0, 1);
            _scroll = frac * MaxScroll;
            Invalidate();
            return;
        }
        int edge = EdgeAt(e);
        Cursor = edge == 0 || Host == null ? Cursors.Default : Host.CursorForEdge(edge);
        var row = RowAt(e.Location);
        var ne = row?.Entry;
        if (!ReferenceEquals(ne, _hover))
        {
            _hover = ne;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!Capture)
        {
            Cursor = Cursors.Default;
            if (_hover != null) { _hover = null; Invalidate(); }
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right) return; // 右键菜单在松开时弹出，避免被紧随其后的 Up 消息立刻关掉
        if (e.Button != MouseButtons.Left) return;
        int edge = EdgeAt(e);
        if (edge != 0) { Host!.BeginManualResize(edge); return; }

        if (e.Y < T.P(HeaderHDip))
        {
            float xd = e.X / Math.Max(0.01f, T.Scale);
            var cols = ComputeCols();
            int col = -1;
            if (xd <= cols.NameW) col = 0;
            else if (cols.ShowStatus && xd <= cols.NameW + cols.StatusW) col = 1;
            else
            {
                float x = cols.NameW + cols.StatusW;
                float[] ws = { cols.CpuW, cols.MemW, cols.DiskW, cols.NetW, cols.GpuW };
                for (int i = 0; i < ws.Length; i++) { x += ws[i]; if (xd <= x) { col = i + 2; break; } }
            }
            if (col >= 0)
            {
                if (_sortCol == col) _sortAsc = !_sortAsc;
                else { _sortCol = col; _sortAsc = col == 0; }
                if (_sortCol >= 2) RebuildRows();
                Invalidate();
            }
            return;
        }

        if (MaxScroll > 0.01f && e.X >= Width - T.P(18))
        {
            float trackTop = HeaderHDip + 2, trackH = ViewHDip - 4;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, _contentH)));
            float thumbY = trackTop + (trackH - thumbH) * (_scroll / MaxScroll);
            float yd = e.Y / Math.Max(0.01f, T.Scale);
            if (yd >= thumbY && yd <= thumbY + thumbH)
            {
                _dragThumb = true;
                _dragThumbOffset = yd - thumbY;
                Capture = true;
                return;
            }
            if (trackH > thumbH)
            {
                float frac = Math.Clamp((yd - trackTop - thumbH / 2f) / (trackH - thumbH), 0, 1);
                _scroll = frac * MaxScroll;
                Invalidate();
                return;
            }
        }

        var row = RowAt(e.Location);
        if (row?.Entry == null) return;
        var en = row.Entry;
        float xdip = e.X / Math.Max(0.01f, T.Scale);
        float leftIndent = row.Depth * IndentDip;
        if (en.Children.Count > 0 && xdip >= 8f + leftIndent && xdip <= 34f + leftIndent)
        {
            en.Expanded = !en.Expanded;
            RebuildRows();
            Invalidate();
            return;
        }
        Focus();
        SelectEntry(en, false);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right)
        {
            var rr = RowAt(e.Location);
            if (rr?.Entry != null && !_dragThumb)
            {
                SelectEntry(rr.Entry, false);
                ShowContextMenu(rr.Entry, PointToScreen(e.Location));
            }
            return;
        }
        if (_dragThumb && e.Button == MouseButtons.Left)
        {
            _dragThumb = false;
            Capture = false;
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (MaxScroll <= 0.01f) return;
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * RowHDip * 3f, 0, MaxScroll);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode;
        if (k is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Delete or Keys.Enter or Keys.Escape)
            return true;
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (HandleKey(e.KeyData)) e.Handled = true;
    }

    public bool HandleKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        var items = _rows.Where(r => r.Entry != null).Select(r => r.Entry!).ToList();
        if (items.Count == 0) return false;
        if (key is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End)
        {
            int idx = _selected == null ? -1 : items.IndexOf(_selected);
            int delta = key switch
            {
                Keys.Up => -1,
                Keys.Down => 1,
                Keys.PageUp => -10,
                Keys.PageDown => 10,
                Keys.Home => -99999,
                _ => 99999
            };
            int ni = idx < 0 ? (key == Keys.Home ? 0 : key == Keys.End ? items.Count - 1 : 0) : Math.Clamp(idx + delta, 0, items.Count - 1);
            SelectEntry(items[ni]);
            return true;
        }
        if (key == Keys.Delete && _selected != null) { EndEntry(_selected); return true; }
        if (key == Keys.Escape && _selected != null) { SelectEntry(null); return true; }
        if (key == Keys.Left && _selected != null && _selected.Expanded)
        {
            _selected.Expanded = false; RebuildRows(); Invalidate(); return true;
        }
        if (key == Keys.Right && _selected != null && _selected.Children.Count > 0 && !_selected.Expanded)
        {
            _selected.Expanded = true; RebuildRows(); Invalidate(); return true;
        }
        return false;
    }

    // ---------------- 操作 ----------------
    internal void EndSelectedTask()
    {
        if (_selected != null) EndEntry(_selected);
    }

    private void EndEntry(ProcEntry e)
    {
        if (e.Critical)
        {
            if (Host != null) Host.BsodOpen = true;
            BsodForm.OpenCount++;
            try
            {
                var screen = Screen.FromControl(this);
                using var bsod = new BsodForm(screen, e.StopCode);
                var owner = FindForm();
                if (owner != null) bsod.ShowDialog(owner); else bsod.ShowDialog();
            }
            finally
            {
                BsodForm.OpenCount = Math.Max(0, BsodForm.OpenCount - 1);
                if (Host != null) Host.BsodOpen = false;
                Focus();
                Host?.RefreshChrome();
            }
            return;
        }
        if (e.Parent != null)
        {
            e.Parent.Children.Remove(e);
            if (e.Parent.Children.Count == 0) e.Parent.Expanded = false;
        }
        else _entries.Remove(e);
        if (ReferenceEquals(_selected, e)) _selected = null;
        if (ReferenceEquals(_hover, e)) _hover = null;
        UpdateValues(false);
        RebuildRows();
        Host?.RefreshChrome();
        Invalidate();
    }

    internal void ToggleEfficiencySelected()
    {
        if (_selected == null) return;
        _selected.Efficiency = !_selected.Efficiency;
        Invalidate();
    }

    private void ShowContextMenu(ProcEntry e, Point screen)
    {
        var items = new List<ChartMenuItem>
        {
            new() { Text = "结束任务", Shortcut = "Del", OnClick = () => EndEntry(e) },
            new() { Text = "结束进程树", OnClick = () => EndEntry(e) },
            ChartMenuItem.Sep(),
            new() { Text = e.Paused ? "恢复任务" : "挂起任务", OnClick = () => { e.Paused = !e.Paused; UpdateValues(false); Invalidate(); } },
            new() { Text = "重新启动", OnClick = () => { e.Paused = false; e.Efficiency = false; Invalidate(); } },
            ChartMenuItem.Sep(),
            new() { Text = "效率模式", Checked = e.Efficiency, OnClick = () => { e.Efficiency = !e.Efficiency; Invalidate(); } },
            new() { Text = "创建转储文件", Enabled = false },
            new() { Text = "转到详细信息", Enabled = false },
            new() { Text = "属性", Enabled = false }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }

    internal void ShowViewMenu(Point screen)
    {
        var items = new List<ChartMenuItem>
        {
            new() { Text = "按类型分组", Checked = _groupByType, OnClick = () => { _groupByType = !_groupByType; RebuildRows(); Invalidate(); } },
            new() { Text = "全部展开", OnClick = () => { foreach (var e in _entries) if (e.Children.Count > 0) e.Expanded = true; RebuildRows(); Invalidate(); } },
            new() { Text = "全部折叠", OnClick = () => { foreach (var e in _entries) e.Expanded = false; RebuildRows(); Invalidate(); } }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }

    internal void ShowNewTaskDialog(MainForm owner)
    {
        using var dlg = new NewTaskDialog();
        if (dlg.ShowDialog(owner) != DialogResult.OK) return;
        string raw = (dlg.TaskName ?? "").Trim().Trim('"');
        if (raw.Length == 0) return;
        string name = raw;
        try
        {
            if (name.Contains('\\') || name.Contains('/')) name = Path.GetFileName(name);
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
            int sp = name.IndexOf(' ');
            if (sp > 0 && Path.GetExtension(name[..sp]).Equals(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..sp];
        }
        catch { }
        name = name.Trim();
        if (name.Length == 0) name = "新任务";
        if (name.Length > 1) name = char.ToUpperInvariant(name[0]) + name[1..];
        var en = new ProcEntry
        {
            Name = name, Group = "app", IconKey = "userapp", Glyph = "\uE756", FallbackColor = C(0, 120, 212),
            CpuWeight = 0.5, MemWeight = 0.9, DiskWeight = 0.2, NetWeight = 0.1, GpuWeight = 0.1, Pid = _rnd.Next(1000, 48000)
        };
        _entries.Add(en);
        UpdateValues(false);
        RebuildRows();
        SelectEntry(en);
        Focus();
        Host?.RefreshChrome();
        Invalidate();
    }
}

// 假蓝屏：全屏经典蓝色停止屏幕（Windows 10/11 旧版布局：:( + 二维码 + 停止代码），强制置顶，屏蔽所有按键，仅 F5+F6 关闭
public sealed class BsodForm : Form
{
    internal static int OpenCount;
    private readonly string _stopCode;
    private readonly Rectangle _screenBounds;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 120 };
    private float _progress;
    private bool _escaped;
    private bool _cursorHidden;
    private bool _f5Down, _f6Down;
    private Font _fFace = null!, _fMsg = null!, _fProg = null!, _fSmall = null!;
    private const string StopUrl = "https://www.windows.com/stopcode";

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
    private const int WH_KEYBOARD_LL = 13;
    private readonly LowLevelKeyboardProc _kbProc;
    private IntPtr _kbHook = IntPtr.Zero;

    private static readonly Color Blue = Color.FromArgb(0, 120, 215);

    public BsodForm(Screen screen, string stopCode) : this(screen.Bounds, stopCode) { }

    public BsodForm(Rectangle bounds, string stopCode)
    {
        _stopCode = string.IsNullOrWhiteSpace(stopCode) ? "CRITICAL_PROCESS_DIED" : stopCode.Trim();
        _screenBounds = bounds;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = _screenBounds;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Blue;
        DoubleBuffered = true;
        Text = "Windows";
        try { Cursor = Cursors.Default; } catch { }
        _kbProc = KeyboardHookProc;
        _timer.Tick += (_, _) =>
        {
            if (!_escaped && IsHandleCreated && !TopMost) TopMost = true;
            if (_progress >= 100f) { _timer.Stop(); return; }
            _progress = Math.Min(100f, _progress + 0.85f);
            Invalidate();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            Bounds = _screenBounds;
        }
        catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateFonts();
        TopMost = true;
        BringToFront();
        Activate();
        Focus();
        try { Cursor.Hide(); _cursorHidden = true; } catch { }
        InstallKeyboardHook();
        _timer.Start();
    }

    private void InstallKeyboardHook()
    {
        if (_kbHook != IntPtr.Zero) return;
        try
        {
            _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, GetModuleHandle(null), 0);
        }
        catch { _kbHook = IntPtr.Zero; }
    }

    private void UninstallKeyboardHook()
    {
        if (_kbHook == IntPtr.Zero) return;
        try { UnhookWindowsHookEx(_kbHook); } catch { }
        _kbHook = IntPtr.Zero;
    }

    // 底层键盘钩子：在系统分发前吞掉全部按键，彻底拦截 Win+Tab / Alt+Tab / Win 键 / Ctrl+Esc 等系统快捷键
    private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_escaped)
        {
            int msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vk = (int)info.vkCode;
            bool down = msg == 0x0100 || msg == 0x0104; // WM_KEYDOWN / WM_SYSKEYDOWN
            bool up = msg == 0x0101 || msg == 0x0105;   // WM_KEYUP / WM_SYSKEYUP
            if (down)
            {
                if (vk == (int)Keys.F5) _f5Down = true;
                else if (vk == (int)Keys.F6) _f6Down = true;
                if (_f5Down && _f6Down)
                {
                    _escaped = true;
                    try { BeginInvoke(new Action(Close)); } catch { Close(); }
                }
            }
            else if (up)
            {
                if (vk == (int)Keys.F5) _f5Down = false;
                else if (vk == (int)Keys.F6) _f6Down = false;
            }
            return (IntPtr)1; // 阻止事件继续传递
        }
        return CallNextHookEx(_kbHook, nCode, wParam, lParam);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (_escaped || IsDisposed || !IsHandleCreated) return;
        // 强制保持置顶并夺回焦点，避免被其他窗口盖住或抢走输入
        BeginInvoke(new Action(() =>
        {
            if (_escaped || IsDisposed) return;
            TopMost = true;
            BringToFront();
            Activate();
            Focus();
        }));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UninstallKeyboardHook();
        if (_cursorHidden) { try { Cursor.Show(); } catch { } _cursorHidden = false; }
        base.OnFormClosed(e);
    }

    private void UpdateFonts()
    {
        // 参照旧版蓝屏 1605×901 官方截图比例：:( 约占画面高 17%，正文约 3.6%，进度约 4.0%，小字约 1.9%
        float s = Math.Max(0.55f, Math.Min(Height / 1080f, Width / 1920f * 1.05f));
        _fFace = MakePx("Segoe UI", 205f * s, FontStyle.Regular);
        _fMsg = MakePx("Microsoft YaHei UI", 38.5f * s, FontStyle.Regular);
        _fProg = MakePx("Microsoft YaHei UI", 37.5f * s, FontStyle.Regular);
        _fSmall = MakePx("Microsoft YaHei UI", 18f * s, FontStyle.Regular);
    }

    private static Font MakePx(string family, float px, FontStyle style)
    {
        try { return new Font(family, Math.Max(6f, px), style, GraphicsUnit.Pixel); }
        catch { return new Font("Segoe UI", Math.Max(6f, px), style, GraphicsUnit.Pixel); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // 吞掉所有按键（含 Alt+F4 / ESC / Win 键），仅同时按下 F5+F6 关闭蓝屏
        var code = keyData & Keys.KeyCode;
        if (code == Keys.F5) _f5Down = true;
        else if (code == Keys.F6) _f6Down = true;
        if (_f5Down && _f6Down)
        {
            _escaped = true;
            Close();
        }
        return true;
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_KEYUP = 0x0101, WM_SYSKEYUP = 0x0105;
        const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
        switch (m.Msg)
        {
            case WM_KEYDOWN:
            case WM_SYSKEYDOWN:
            {
                int vk = (int)m.WParam;
                if (vk == (int)Keys.F5) _f5Down = true;
                else if (vk == (int)Keys.F6) _f6Down = true;
                if (_f5Down && _f6Down) { _escaped = true; Close(); }
                return;
            }
            case WM_KEYUP:
            case WM_SYSKEYUP:
            {
                int vk = (int)m.WParam;
                if (vk == (int)Keys.F5) _f5Down = false;
                else if (vk == (int)Keys.F6) _f6Down = false;
                return;
            }
            // 屏蔽字符输入、系统命令（关闭/最小化/任务切换）、右键菜单、鼠标按键与滚轮
            case 0x0102: // WM_CHAR
            case 0x0106: // WM_SYSCHAR
            case 0x0107: // WM_SYSCOMMAND
            case 0x007B: // WM_CONTEXTMENU
            case 0x0201: // WM_LBUTTONDOWN
            case 0x0202: // WM_LBUTTONUP
            case 0x0203: // WM_LBUTTONDBLCLK
            case 0x0204: // WM_RBUTTONDOWN
            case 0x0205: // WM_RBUTTONUP
            case 0x0206: // WM_RBUTTONDBLCLK
            case 0x0207: // WM_MBUTTONDOWN
            case 0x0208: // WM_MBUTTONUP
            case 0x0209: // WM_MBUTTONDBLCLK
            case 0x020A: // WM_MOUSEWHEEL
            case 0x020E: // WM_MOUSEHWHEEL
            case 0x00A0: // WM_NCMOUSEMOVE
            case 0x00A1: // WM_NCLBUTTONDOWN
            case 0x00A2: // WM_NCLBUTTONUP
            case 0x00A4: // WM_NCRBUTTONDOWN
            case 0x00A5: // WM_NCRBUTTONUP
                return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_escaped && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.ApplicationExitCall)
        {
            e.Cancel = true;
            return;
        }
        _timer.Stop();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UninstallKeyboardHook();
            _timer.Dispose();
            _fFace?.Dispose(); _fMsg?.Dispose(); _fProg?.Dispose(); _fSmall?.Dispose();
        }
        base.Dispose(disposing);
    }

    private string StopCodeLine() => $"停止代码: {_stopCode}";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Blue);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_fFace is null) UpdateFonts();
        var fFace = _fFace!; var fMsg = _fMsg!; var fProg = _fProg!; var fSmall = _fSmall!;
        using var white = new SolidBrush(Color.White);
        using var typo = (StringFormat)StringFormat.GenericTypographic.Clone();
        typo.FormatFlags |= StringFormatFlags.NoWrap;

        float left = Width * 0.107f;
        float textLeft = left + Width * 0.002f;

        // 悲伤表情 :( 左上角，占画面高度约 1/6（Segoe UI 常规字重，与真机一致）
        g.DrawString(":(", fFace, white, left - Width * 0.0078f, Height * 0.1015f, typo);

        // 主提示（两行，与真机中文版断行一致）
        float msgY = Height * 0.374f;
        float msgStep = Height * 0.0535f;
        string[] msgLines =
        {
            "你的设备遇到问题，需要重启。我们只收集某些",
            "错误信息，然后为你重新启动。"
        };
        for (int i = 0; i < msgLines.Length; i++)
            g.DrawString(msgLines[i], fMsg, white, textLeft, msgY + i * msgStep, typo);

        // 进度百分比
        string prog = $"{(int)_progress}% 完成";
        g.DrawString(prog, fProg, white, textLeft, Height * 0.566f, typo);

        // 二维码 + 小字说明
        float qrSize = Height * 0.115f;
        float qx = left, qy = Height * 0.652f;
        DrawQr(g, qx, qy, qrSize);
        float tx = qx + qrSize + qrSize * 0.10f;
        float ty = Height * 0.648f;
        float lineH = Height * 0.030f;
        string[] lines =
        {
            $"有关此问题的详细信息和可能的解决方法，请访问 {StopUrl}",
            "",
            "如果致电支持人员，请向他们提供以下信息:",
            StopCodeLine()
        };
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].Length > 0)
                g.DrawString(lines[i], fSmall, white, tx, ty + i * lineH, typo);
    }

    private static void DrawQr(Graphics g, float x, float y, float size)
    {
        var oldS = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using (var bg = new SolidBrush(Color.White)) g.FillRectangle(bg, x, y, size, size);
        int n = 33; // Version 4 尺寸，贴近真机 QR 密度
        float quiet = size * 0.055f;
        float cell = (size - quiet * 2) / n;
        bool[,] m = new bool[n, n];
        uint seed = 0x9E3779B9u;
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                m[r, c] = (seed & 1) == 1;
            }
        void Finder(int ox, int oy)
        {
            for (int r = -1; r <= 7; r++)
                for (int c = -1; c <= 7; c++)
                {
                    int rr = oy + r, cc = ox + c;
                    if (rr < 0 || cc < 0 || rr >= n || cc >= n) continue;
                    bool outer = r >= 0 && r <= 6 && c >= 0 && c <= 6 && (r == 0 || r == 6 || c == 0 || c == 6);
                    bool inner = r >= 2 && r <= 4 && c >= 2 && c <= 4;
                    m[rr, cc] = outer || inner;
                }
        }
        void Alignment(int cx, int cy)
        {
            for (int r = -2; r <= 2; r++)
                for (int c = -2; c <= 2; c++)
                    m[cy + r, cx + c] = Math.Abs(r) == 2 || Math.Abs(c) == 2 || (r == 0 && c == 0);
        }
        Finder(0, 0); Finder(n - 7, 0); Finder(0, n - 7);
        Alignment(n - 7, n - 7);
        for (int i = 8; i < n - 8; i++) { m[6, i] = i % 2 == 0; m[i, 6] = i % 2 == 0; }
        using (var b = new SolidBrush(Blue))
        {
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                    if (m[r, c]) g.FillRectangle(b, x + quiet + c * cell, y + quiet + r * cell, cell + 0.6f, cell + 0.6f);
        }
        g.SmoothingMode = oldS;
    }
}

// 仿 Windows 11“创建新任务”对话框（只生成假进程，不执行任何命令）
public sealed class NewTaskDialog : Form
{
    private readonly TextBox _box;
    private readonly CheckBox _admin;
    public string TaskName => _box.Text;

    public NewTaskDialog()
    {
        Text = "创建新任务";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false; MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = T.Bg;
        ForeColor = T.Text;
        Font = T.Make(T.FamCjk, 12f);
        ClientSize = new Size(T.P(420), T.P(196));

        var lbl = new Label { Text = "打开(O):", AutoSize = true, Location = new Point(T.P(16), T.P(18)), ForeColor = T.Text, BackColor = Color.Transparent, Font = Font };
        _box = new TextBox
        {
            Location = new Point(T.P(16), T.P(42)), Size = new Size(T.P(388), T.P(26)), Font = Font,
            BackColor = T.InputBg, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle
        };
        _admin = new CheckBox
        {
            Text = "使用管理权限创建此任务", AutoSize = true, Location = new Point(T.P(16), T.P(82)),
            ForeColor = T.Text, BackColor = Color.Transparent, Checked = false, Font = Font
        };
        var ok = new Button
        {
            Text = "确定", Size = new Size(T.P(86), T.P(30)), Location = new Point(T.P(212), T.P(142)), Font = Font,
            FlatStyle = FlatStyle.Flat, BackColor = T.Pill, ForeColor = T.Text, DialogResult = DialogResult.OK
        };
        ok.FlatAppearance.BorderColor = T.FieldLine;
        var cancel = new Button
        {
            Text = "取消", Size = new Size(T.P(86), T.P(30)), Location = new Point(T.P(302), T.P(142)), Font = Font,
            FlatStyle = FlatStyle.Flat, BackColor = T.Pill, ForeColor = T.Text, DialogResult = DialogResult.Cancel
        };
        cancel.FlatAppearance.BorderColor = T.FieldLine;
        ok.Click += (_, _) => { if (string.IsNullOrWhiteSpace(_box.Text)) DialogResult = DialogResult.None; };
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { lbl, _box, _admin, ok, cancel });
        Shown += (_, _) => _box.Focus();
    }
}
