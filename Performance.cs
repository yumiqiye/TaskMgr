// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskMgr;

public class Device
{
    public string Kind = "cpu";
    public int Ref = 0;
    public string Title = "";
    public string Sub1 = "";
    public string Sub2 = "";
    public string Model = "";
    public List<float> Series = new();
    public List<float> Series2 = new();   // 网络：发送（虚线）；磁盘：读取速度
    public List<float> Series3 = new();   // 磁盘：写入速度
    public List<float> Series4 = new();   // GPU：专用显存占用比例（相对总显存）
    public List<float> Series5 = new();   // GPU：共享显存占用比例（相对共享总量）
    public Color Line = T.LineCol;
    public Color Fill = T.Fill;
}

// 性能页：按真实 Win11 任务管理器性能页逐像素校准（125% 实测坐标换算 DIP；客户区约 1679x983 px）
public class PerfPage : Control
{
    public Profile P;
    public List<Device> Devices = new();
    public int Selected = 0;
    private float _scroll = 0;   // 左侧设备列表滚动（DIP）
    private float _detailScroll = 0; // 右侧详情页纵向滚动（DIP）
    private bool _dragDetailScroll;
    private float _dragDetailOffset;
    private const float DetailContentHDip = 696f;
    private float _detailContentHDip = DetailContentHDip;

    // 布局（DIP，相对本控件；本控件从窗口 (48, 99) DIP 开始）
    public const int ListX = 4;
    public const float TileW = 200.8f, TileTop = 10.6f, TileH2 = 59.2f, TileH3 = 68.4f;
    public const int DetailX = 235;
    private const int BigTitleX = 235;
    private const int ChartTop = 73;
    private const float ChartBottom = 487.4f;
    private int ChartRight => Width - T.P(24) > 0 ? Width - T.P(24) : 1334;
    // 窗口收窄时右侧详情宽度不足，硬件信息行改为在下方重新排布，避免文字重叠或被裁切
    private bool IsNarrowDetail => Width - T.P(24) - T.P(DetailX) < T.P(620f);

    // 实时模拟值（每颗 CPU / 每张网卡独立）
    public double[] CpuLoad = Array.Empty<double>(), CpuGhz = Array.Empty<double>();
    public double MemUsed = 15.2;
    public double[] DiskLoad = Array.Empty<double>();
    public double[] DiskResp = Array.Empty<double>();
    public double[] DiskRead = Array.Empty<double>();    // KB/秒
    public double[] DiskWrite = Array.Empty<double>();   // KB/秒
    public double[] GpuLoad = Array.Empty<double>();
    public int[] GpuTemp = Array.Empty<int>();
    public double[] GpuDed = Array.Empty<double>();
    public double[] GpuShared = Array.Empty<double>();
    public double[] ExtraLoad = Array.Empty<double>();
    public double[] NetSend = Array.Empty<double>(), NetRecv = Array.Empty<double>();
    public double Proc = 395, Threads = 8272, Handles = 223184;
    public double PagedPool = 1.2, NonPagedPool = 0.8;

    // CPU 图表模式（每颗 CPU 独立）
    public enum CpuGraph { Overall, Logical }
    private sealed class CpuState
    {
        public Drift DLoad = new(), DGhz = new(), DKernel = new();
        public double KernelRatio = 0.4, KernelLoad;
        public List<float> KernelSeries = new();
        public CpuGraph Mode = CpuGraph.Overall;
        public bool ShowKernel, SummaryView;
        public int CoreCount, ThreadsSeen = -1;
        public float[][] CoreSeries = Array.Empty<float[]>();
        public double[] CoreDev = Array.Empty<double>(), CoreVel = Array.Empty<double>();
    }
    private CpuState[] _cpuStates = Array.Empty<CpuState>();
    private int _lastCpuView = 0;

    public event Action? ViewStateChanged;

    // 场景切换过渡：把旧范围和新范围做 12 秒平滑插值，避免实时数值瞬间跳变
    private sealed class LoadRanges
    {
        public double[] CpuLo = Array.Empty<double>(), CpuHi = Array.Empty<double>(), GhzLo = Array.Empty<double>(), GhzHi = Array.Empty<double>();
        public double MemLo, MemHi, PagedLo, PagedHi, NonPagedLo, NonPagedHi;
        public double MemBaseUsed, MemCached, MemCompressed, MemCommitted, MemCommitLimit;
        public double[] DiskLdLo = Array.Empty<double>(), DiskLdHi = Array.Empty<double>();
        public double[] RespLo = Array.Empty<double>(), RespHi = Array.Empty<double>();
        public double[] ReadLo = Array.Empty<double>(), ReadHi = Array.Empty<double>();
        public double[] WriteLo = Array.Empty<double>(), WriteHi = Array.Empty<double>();
        public double[] GpuLdLo = Array.Empty<double>(), GpuLdHi = Array.Empty<double>(), TempLo = Array.Empty<double>(), TempHi = Array.Empty<double>();
        public double[] DedLo = Array.Empty<double>(), DedHi = Array.Empty<double>(), SharedLo = Array.Empty<double>(), SharedHi = Array.Empty<double>();
        public double[] NetSLo = Array.Empty<double>(), NetSHi = Array.Empty<double>(), NetRLo = Array.Empty<double>(), NetRHi = Array.Empty<double>();
        public double[] ExtraLo = Array.Empty<double>(), ExtraHi = Array.Empty<double>();
        public double ProcLo, ProcHi, ThreadsLo, ThreadsHi, HandlesLo, HandlesHi;
    }
    private sealed class RangeTransition
    {
        public LoadRanges From = null!, To = null!;
        public int Step;
    }
    private RangeTransition? _rangeTransition;
    private const int ScenarioTicks = 12;

    private readonly Random rnd = new();

    // 平滑随机游走：带惯性的 Ornstein-Uhlenbeck 过程（噪声→速度→位置），
    // 不会像纯随机那样每秒乱跳，整体呈连续起伏的波浪，触边时软反弹。
    private sealed class Drift
    {
        public double V, Vel;
        public double Next(Random r, double a, double b, double lo, double hi, double agility = 1.0, double burstProb = 0, double burstAmt = 0)
        {
            a = Clamp(a, lo, hi); b = Clamp(b, lo, hi);
            double min = Math.Min(a, b), max = Math.Max(a, b);
            if (max - min < 1e-9) { V = min; Vel = 0; return V; }
            if (V < min || V > max) { V = Clamp(V, min, max); Vel = 0; }
            double span = max - min, mid = (min + max) / 2;
            double n = r.NextDouble() * 2 - 1;
            Vel = Vel * 0.60 + n * span * 0.050 * agility;
            Vel += (mid - V) * 0.025;            // 向区间中部缓慢回归
            V += Vel;
            if (burstProb > 0 && r.NextDouble() < burstProb)
            {
                V += span * burstAmt * (0.4 + r.NextDouble() * 0.7);
                Vel += span * 0.05 * agility;
            }
            if (V < min) { V = min + (min - V) * 0.45; Vel = -Vel * 0.5; }
            if (V > max) { V = max - (V - max) * 0.45; Vel = -Vel * 0.5; }
            V = Clamp(V, min, max);
            return V;
        }
    }

    private readonly Drift _dMem = new();
    private readonly Drift _dProc = new(), _dThreads = new(), _dHandles = new(), _dPaged = new(), _dNonPaged = new();
    private Drift[] _dCpu = Array.Empty<Drift>(), _dGhz = Array.Empty<Drift>();
    private Drift[] _dNetS = Array.Empty<Drift>(), _dNetR = Array.Empty<Drift>();
    private Drift[] _dDisk = Array.Empty<Drift>(), _dDiskResp = Array.Empty<Drift>(), _dDiskRead = Array.Empty<Drift>(), _dDiskWrite = Array.Empty<Drift>();
    private Drift[] _dGpu = Array.Empty<Drift>();
    private Drift[] _dGpuTemp = Array.Empty<Drift>(), _dGpuDed = Array.Empty<Drift>(), _dGpuShared = Array.Empty<Drift>(), _dExtra = Array.Empty<Drift>();
    // 拉丁文本用 Segoe UI Variable（常规 / 命名 Semibold 实例），含中文的文本用 Microsoft YaHei UI
    private Font _fBigL = null!, _fBigC = null!, _fBigTitleL = null!, _fBigTitleC = null!, _fModelL = null!, _fModelC = null!;
    private Font _fLabelL = null!, _fLabelC = null!, _fValueL = null!, _fValueC = null!, _fCapL = null!, _fCapC = null!;
    private Font _fTileL = null!, _fTileC = null!, _fSubL = null!, _fSubC = null!, _fAxisL = null!, _fAxisC = null!, _fNetBigL = null!, _fNetBigC = null!;
    private bool _fonts;
    internal MainForm? Host;

    public PerfPage(Profile p)
    {
        P = p;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = T.Bg;
        EnsureArrays();
        Build();
    }

    private void EnsureFonts()
    {
        if (_fonts) return;
        _fonts = true;
        // 字体来自逆向 taskmgr.exe：详情页为 DirectUI 视图，UIFILE #30001 用 gtf(TASKMANAGER,…) 主题字体，
        // 二进制内字体表（0x2FE740）为经典 Segoe UI（Regular / SemiBold）+ Microsoft YaHei UI。
        // 大标题 “CPU” 28 DIP（真机 64×27 px；Segoe UI Variable Display Semibold 27–28 最接近）
        // 真机 24H2 截图核对：
        //  - 拉丁大标题 “CPU” 64×27 ≈ Segoe UI Semibold 28 DIP；中文大标题 “内存” 65×33 ≈ 雅黑 UI Bold 28
        //  - 右上型号 “32.0 GB DDR4” 135×15 ≈ Segoe UI Semibold 16.8 DIP
        //  - 大数值 “5.12 GHz” 103×19、竖笔 2px ≈ Segoe UI Semibold 21.5 DIP（Regular 太细）
        //  - 磁贴中文标题 “内存” 38×17 ≈ 雅黑 UI Regular 16 DIP；标签/副行/右侧值 Regular
        _fBigTitleL = T.Make(T.FamLatinSemi, 28f); _fBigTitleC = T.Make(T.FamCjk, 28.4f, FontStyle.Bold);
        _fBigL = T.Make(T.FamLatinSemi, 21.5f); _fBigC = T.Make(T.FamCjk, 21.5f, FontStyle.Bold);
        _fModelL = T.Make(T.FamLatinSemi, 16.8f); _fModelC = T.Make(T.FamCjk, 17f);
        // 右侧信息标签 12 DIP Regular
        _fLabelL = T.Make(T.FamLatin, 12); _fLabelC = T.Make(T.FamCjk, 12);
        // 详情左列小标签 / 图表副标题 10.2 DIP
        _fCapL = T.Make(T.FamLatin, 10.2f); _fCapC = T.Make(T.FamCjk, 10.2f);
        // 右侧值 12.5 DIP Regular（真机 “3.50 GHz” 61×11 px、竖笔 1px = Segoe UI Regular 12.5）
        _fValueL = T.Make(T.FamLatin, 12.5f); _fValueC = T.Make(T.FamCjk, 12.5f);
        // 磁贴标题 16 DIP：拉丁 Segoe UI Semibold / 中文雅黑 UI Regular（墨迹比对 38×17 完全一致）
        _fTileL = T.Make(T.FamLatinSemi, 16); _fTileC = T.Make(T.FamCjk, 16);
        // 磁贴副行 12 DIP Regular
        _fSubL = T.Make(T.FamLatin, 12); _fSubC = T.Make(T.FamCjk, 12);
        // 轴标签 11 DIP Regular
        _fAxisL = T.Make(T.FamLatin, 11); _fAxisC = T.Make(T.FamCjk, 11);
        // 网络页发送/接收大数值 20 DIP Semibold（与大数值同一字重）
        _fNetBigL = T.Make(T.FamLatinSemi, 20f); _fNetBigC = T.Make(T.FamCjk, 20f, FontStyle.Bold);
    }

    private static Drift[] NewDrifts(int n) { var a = new Drift[n]; for (int i = 0; i < n; i++) a[i] = new Drift(); return a; }

    private void EnsureArrays()
    {
        int ncpu = Math.Max(1, P.Cpus.Count);
        if (CpuLoad.Length != ncpu || CpuGhz.Length != ncpu)
        { CpuLoad = new double[ncpu]; CpuGhz = new double[ncpu]; }
        if (_dCpu.Length != ncpu) { _dCpu = NewDrifts(ncpu); _dGhz = NewDrifts(ncpu); }
        if (_cpuStates.Length != ncpu)
        {
            var arr = new CpuState[ncpu];
            for (int i = 0; i < ncpu; i++) arr[i] = i < _cpuStates.Length ? _cpuStates[i] : new CpuState();
            _cpuStates = arr;
        }
        int nn = Math.Max(1, P.Nets.Count);
        if (NetSend.Length != nn || NetRecv.Length != nn) { NetSend = new double[nn]; NetRecv = new double[nn]; }
        if (_dNetS.Length != nn) { _dNetS = NewDrifts(nn); _dNetR = NewDrifts(nn); }
        int nd = Math.Max(1, P.Disks.Count);
        if (DiskLoad.Length != nd || DiskResp.Length != nd || DiskRead.Length != nd || DiskWrite.Length != nd)
        { DiskLoad = new double[nd]; DiskResp = new double[nd]; DiskRead = new double[nd]; DiskWrite = new double[nd]; }
        if (_dDisk.Length != nd) { _dDisk = NewDrifts(nd); _dDiskResp = NewDrifts(nd); _dDiskRead = NewDrifts(nd); _dDiskWrite = NewDrifts(nd); }
        int ng = Math.Max(1, P.Gpus.Count);
        if (GpuLoad.Length != ng || GpuTemp.Length != ng || GpuDed.Length != ng || GpuShared.Length != ng)
        { GpuLoad = new double[ng]; GpuTemp = new int[ng]; GpuDed = new double[ng]; GpuShared = new double[ng]; }
        if (_dGpu.Length != ng) { _dGpu = NewDrifts(ng); _dGpuTemp = NewDrifts(ng); _dGpuDed = NewDrifts(ng); _dGpuShared = NewDrifts(ng); }
        int ne = Math.Max(1, P.Extras.Count);
        if (ExtraLoad.Length != ne) ExtraLoad = new double[ne];
        if (_dExtra.Length != ne) _dExtra = NewDrifts(ne);
        for (int i = 0; i < ncpu; i++) EnsureCores(i);
    }

    private CpuSpec CpuAt(int idx) => P.Cpus.Count == 0 ? P.Cpu : P.Cpus[Math.Clamp(idx, 0, P.Cpus.Count - 1)];
    private CpuState CpuStateAt(int idx) => _cpuStates.Length == 0 ? new CpuState() : _cpuStates[Math.Clamp(idx, 0, _cpuStates.Length - 1)];

    private void EnsureCores(int cpuIdx)
    {
        if (cpuIdx < 0 || cpuIdx >= _cpuStates.Length) return;
        var st = _cpuStates[cpuIdx];
        int threads = Math.Clamp(CpuAt(cpuIdx).Threads, 1, 1024);
        if (st.ThreadsSeen == threads && st.CoreSeries.Length == threads) return;
        st.ThreadsSeen = threads;
        st.CoreCount = threads;
        st.CoreSeries = new float[threads][];
        st.CoreDev = new double[threads];
        st.CoreVel = new double[threads];
        for (int i = 0; i < threads; i++)
        {
            st.CoreSeries[i] = new float[60];
            st.CoreDev[i] = (rnd.NextDouble() - 0.5) * 0.9;
        }
    }

    public string CurrentDeviceKey
    {
        get
        {
            if (Selected < 0 || Selected >= Devices.Count) return "";
            var d = Devices[Selected];
            return d.Kind == "mem" ? "mem" : $"{d.Kind}:{d.Ref}";
        }
    }

    public int CurrentCpuViewFlags
    {
        get
        {
            if (Selected < 0 || Selected >= Devices.Count || Devices[Selected].Kind != "cpu") return 0;
            if (_cpuStates.Length == 0) return 0;
            var st = CpuStateAt(Devices[Selected].Ref);
            int f = 0;
            if (st.Mode == CpuGraph.Logical) f |= 1;
            if (st.SummaryView) f |= 2;
            if (st.ShowKernel) f |= 4;
            return f;
        }
    }

    private int FindDeviceIndex(string? key)
    {
        key = (key ?? "").Trim();
        if (key.Length == 0 || Devices.Count == 0) return -1;
        if (key == "mem") return Devices.FindIndex(x => x.Kind == "mem");
        int colon = key.IndexOf(':');
        if (colon <= 0 || !int.TryParse(key[(colon + 1)..], out int r)) return -1;
        string kind = key[..colon];
        return Devices.FindIndex(x => x.Kind == kind && x.Ref == r);
    }

    public void RestoreView(string? deviceKey, int cpuFlags)
    {
        int idx = FindDeviceIndex(deviceKey);
        if (idx >= 0) Selected = idx;
        Selected = Math.Max(0, Math.Min(Selected, Math.Max(0, Devices.Count - 1)));
        int cpuRef = -1;
        if (idx >= 0 && Devices[idx].Kind == "cpu") cpuRef = Devices[idx].Ref;
        else if (idx < 0 && Devices.Count > 0 && Devices[Selected].Kind == "cpu") cpuRef = Devices[Selected].Ref;
        if (cpuRef >= 0 && _cpuStates.Length > 0)
        {
            int ci = Math.Clamp(cpuRef, 0, _cpuStates.Length - 1);
            var st = _cpuStates[ci];
            st.Mode = (cpuFlags & 1) != 0 ? CpuGraph.Logical : CpuGraph.Overall;
            st.SummaryView = (cpuFlags & 2) != 0;
            st.ShowKernel = (cpuFlags & 4) != 0;
            _lastCpuView = ci;
        }
        EnsureVisible(Selected);
        Invalidate();
    }

    public void Select(int i)
    {
        Selected = Math.Max(0, Math.Min(i, Math.Max(0, Devices.Count - 1)));
        _detailScroll = 0;
        EnsureVisible(Selected);
        Invalidate();
        ViewStateChanged?.Invoke();
    }

    public void Reload()
    {
        string key = CurrentDeviceKey;
        EnsureArrays();
        Proc = P.Processes; Threads = P.Threads; Handles = P.Handles;
        Build();
        int idx = FindDeviceIndex(key);
        if (idx >= 0) Selected = idx;
        Selected = Math.Max(0, Math.Min(Selected, Math.Max(0, Devices.Count - 1)));
        _detailScroll = 0;
        _dragDetailScroll = false;
        EnsureVisible(Selected);
        Invalidate();
    }

    // 一键切换场景负载：先把“当前实际生效的范围”（含进行中的过渡）记下来，再按新场景改写 Profile，
    // 随后 12 个刷新周期内把范围插值过去，数值/曲线自然爬升或回落。
    public void ApplyScenario(string key)
    {
        var from = CurrentRanges();
        LoadScenarios.Apply(P, key);
        var to = CaptureProfileRanges();
        _rangeTransition = new RangeTransition { From = from, To = to, Step = 0 };
        Invalidate();
    }

    private LoadRanges CaptureProfileRanges()
    {
        int nc = Math.Max(1, P.Cpus.Count), nd = Math.Max(1, P.Disks.Count), ng = Math.Max(1, P.Gpus.Count);
        int nn = Math.Max(1, P.Nets.Count), ne = Math.Max(1, P.Extras.Count);
        var r = new LoadRanges
        {
            CpuLo = new double[nc], CpuHi = new double[nc], GhzLo = new double[nc], GhzHi = new double[nc],
            DiskLdLo = new double[nd], DiskLdHi = new double[nd], RespLo = new double[nd], RespHi = new double[nd],
            ReadLo = new double[nd], ReadHi = new double[nd], WriteLo = new double[nd], WriteHi = new double[nd],
            GpuLdLo = new double[ng], GpuLdHi = new double[ng], TempLo = new double[ng], TempHi = new double[ng],
            DedLo = new double[ng], DedHi = new double[ng], SharedLo = new double[ng], SharedHi = new double[ng],
            NetSLo = new double[nn], NetSHi = new double[nn], NetRLo = new double[nn], NetRHi = new double[nn],
            ExtraLo = new double[ne], ExtraHi = new double[ne],
            MemLo = P.MemUsedMin, MemHi = P.MemUsedMax,
            PagedLo = P.PagedPoolMin, PagedHi = P.PagedPoolMax, NonPagedLo = P.NonPagedPoolMin, NonPagedHi = P.NonPagedPoolMax,
            MemBaseUsed = P.Mem.UsedGb, MemCached = P.Mem.CachedGb, MemCompressed = P.Mem.CompressedGb,
            MemCommitted = P.Mem.CommittedGb, MemCommitLimit = P.Mem.CommitLimitGb,
            ProcLo = P.ProcMin ?? P.Processes, ProcHi = P.ProcMax ?? P.Processes,
            ThreadsLo = P.ThreadsMin ?? P.Threads, ThreadsHi = P.ThreadsMax ?? P.Threads,
            HandlesLo = P.HandlesMin ?? P.Handles, HandlesHi = P.HandlesMax ?? P.Handles
        };
        for (int i = 0; i < nc; i++)
        {
            var c = CpuAt(i);
            r.CpuLo[i] = c.LoadLo; r.CpuHi[i] = c.LoadHi;
            r.GhzLo[i] = c.GhzLo; r.GhzHi[i] = c.GhzHi;
        }
        for (int i = 0; i < nd; i++)
        {
            var d = P.Disks.Count > 0 ? P.Disks[Math.Min(i, P.Disks.Count - 1)] : new DiskSpec();
            r.DiskLdLo[i] = d.LoadLo; r.DiskLdHi[i] = d.LoadHi;
            r.RespLo[i] = d.RespLo; r.RespHi[i] = d.RespHi;
            r.ReadLo[i] = d.ReadLo; r.ReadHi[i] = d.ReadHi;
            r.WriteLo[i] = d.WriteLo; r.WriteHi[i] = d.WriteHi;
        }
        for (int i = 0; i < ng; i++)
        {
            var g = P.Gpus.Count > 0 ? P.Gpus[Math.Min(i, P.Gpus.Count - 1)] : new GpuSpec();
            r.GpuLdLo[i] = g.LoadLo; r.GpuLdHi[i] = g.LoadHi;
            r.TempLo[i] = g.TempLo; r.TempHi[i] = g.TempHi;
            r.DedLo[i] = g.DedLo; r.DedHi[i] = g.DedHi;
            r.SharedLo[i] = g.SharedLo; r.SharedHi[i] = g.SharedHi;
        }
        for (int i = 0; i < nn; i++)
        {
            var n = P.Nets.Count > 0 ? P.Nets[Math.Min(i, P.Nets.Count - 1)] : new NetSpec();
            r.NetSLo[i] = n.SendLo; r.NetSHi[i] = n.SendHi;
            r.NetRLo[i] = n.RecvLo; r.NetRHi[i] = n.RecvHi;
        }
        for (int i = 0; i < ne; i++)
        {
            var e = P.Extras.Count > 0 ? P.Extras[Math.Min(i, P.Extras.Count - 1)] : new ExtraSpec();
            r.ExtraLo[i] = e.LoadLo; r.ExtraHi[i] = e.LoadHi;
        }
        return r;
    }

    private static double BL(double a, double b, double t) => a + (b - a) * t;
    private static double[] BA(double[] a, double[] b, double t)
    {
        int n = Math.Min(a.Length, b.Length);
        var r = new double[n];
        for (int i = 0; i < n; i++) r[i] = a[i] + (b[i] - a[i]) * t;
        return r;
    }

    private static LoadRanges BlendRanges(LoadRanges a, LoadRanges b, double t) => new()
    {
        CpuLo = BA(a.CpuLo, b.CpuLo, t), CpuHi = BA(a.CpuHi, b.CpuHi, t), GhzLo = BA(a.GhzLo, b.GhzLo, t), GhzHi = BA(a.GhzHi, b.GhzHi, t),
        MemLo = BL(a.MemLo, b.MemLo, t), MemHi = BL(a.MemHi, b.MemHi, t),
        PagedLo = BL(a.PagedLo, b.PagedLo, t), PagedHi = BL(a.PagedHi, b.PagedHi, t),
        NonPagedLo = BL(a.NonPagedLo, b.NonPagedLo, t), NonPagedHi = BL(a.NonPagedHi, b.NonPagedHi, t),
        MemBaseUsed = BL(a.MemBaseUsed, b.MemBaseUsed, t), MemCached = BL(a.MemCached, b.MemCached, t),
        MemCompressed = BL(a.MemCompressed, b.MemCompressed, t), MemCommitted = BL(a.MemCommitted, b.MemCommitted, t),
        MemCommitLimit = BL(a.MemCommitLimit, b.MemCommitLimit, t),
        DiskLdLo = BA(a.DiskLdLo, b.DiskLdLo, t), DiskLdHi = BA(a.DiskLdHi, b.DiskLdHi, t),
        RespLo = BA(a.RespLo, b.RespLo, t), RespHi = BA(a.RespHi, b.RespHi, t),
        ReadLo = BA(a.ReadLo, b.ReadLo, t), ReadHi = BA(a.ReadHi, b.ReadHi, t),
        WriteLo = BA(a.WriteLo, b.WriteLo, t), WriteHi = BA(a.WriteHi, b.WriteHi, t),
        GpuLdLo = BA(a.GpuLdLo, b.GpuLdLo, t), GpuLdHi = BA(a.GpuLdHi, b.GpuLdHi, t),
        TempLo = BA(a.TempLo, b.TempLo, t), TempHi = BA(a.TempHi, b.TempHi, t),
        DedLo = BA(a.DedLo, b.DedLo, t), DedHi = BA(a.DedHi, b.DedHi, t),
        SharedLo = BA(a.SharedLo, b.SharedLo, t), SharedHi = BA(a.SharedHi, b.SharedHi, t),
        NetSLo = BA(a.NetSLo, b.NetSLo, t), NetSHi = BA(a.NetSHi, b.NetSHi, t),
        NetRLo = BA(a.NetRLo, b.NetRLo, t), NetRHi = BA(a.NetRHi, b.NetRHi, t),
        ExtraLo = BA(a.ExtraLo, b.ExtraLo, t), ExtraHi = BA(a.ExtraHi, b.ExtraHi, t),
        ProcLo = BL(a.ProcLo, b.ProcLo, t), ProcHi = BL(a.ProcHi, b.ProcHi, t),
        ThreadsLo = BL(a.ThreadsLo, b.ThreadsLo, t), ThreadsHi = BL(a.ThreadsHi, b.ThreadsHi, t),
        HandlesLo = BL(a.HandlesLo, b.HandlesLo, t), HandlesHi = BL(a.HandlesHi, b.HandlesHi, t)
    };

    private bool RangeSizesMatch(LoadRanges r)
    {
        int nc = Math.Max(1, P.Cpus.Count), nd = Math.Max(1, P.Disks.Count), ng = Math.Max(1, P.Gpus.Count);
        int nn = Math.Max(1, P.Nets.Count), ne = Math.Max(1, P.Extras.Count);
        return r.CpuLo.Length == nc && r.DiskLdLo.Length == nd && r.GpuLdLo.Length == ng &&
               r.NetSLo.Length == nn && r.ExtraLo.Length == ne;
    }

    private LoadRanges CurrentRanges()
    {
        var tr = _rangeTransition;
        if (tr == null) return CaptureProfileRanges();
        if (!RangeSizesMatch(tr.From) || !RangeSizesMatch(tr.To))
        {
            _rangeTransition = null;
            return CaptureProfileRanges();
        }
        double raw = Math.Min(1.0, Math.Max(0.0, tr.Step / (double)ScenarioTicks));
        double s = raw * raw * (3.0 - 2.0 * raw);
        return BlendRanges(tr.From, tr.To, s);
    }

    // 窗口缩放 / 尺寸变化后重新计算滚动位置
    public void Relayout()
    {
        _detailScroll = SnapDetailScroll(ClampDetailScroll(_detailScroll));
        if (Devices.Count > 0) EnsureVisible(Selected);
        Invalidate();
    }

    private float MaxDetailScrollDip()
    {
        // 以物理像素取整，保证滚到底时内容落在整像素上，避免文字被半像素平移导致发糊
        int maxPx = Math.Max(0, T.P(_detailContentHDip) - Height);
        return maxPx / Math.Max(0.01f, T.Scale);
    }

    private float ClampDetailScroll(float v) => Math.Max(0f, Math.Min(v, MaxDetailScrollDip()));

    private float SnapDetailScroll(float dip)
    {
        float s = Math.Max(0.01f, T.Scale);
        return (float)Math.Round(dip * s) / s;
    }

    private int DetailScrollPx() => (int)Math.Round(T.Q(_detailScroll));

    private bool DetailScrollBar(out int trackTop, out int trackH, out int thumbH, out float maxScroll)
    {
        trackTop = T.P(4);
        trackH = Height - T.P(8);
        thumbH = 0;
        maxScroll = MaxDetailScrollDip();
        if (maxScroll <= 0.01f || trackH <= 0) return false;
        float viewDip = Height / Math.Max(0.01f, T.Scale);
        thumbH = Math.Max(T.P(30), (int)Math.Round(trackH * (double)viewDip / Math.Max(1f, _detailContentHDip)));
        thumbH = Math.Min(trackH, thumbH);
        return true;
    }

    private void DrawDetailScrollBar(Graphics g)
    {
        if (!DetailScrollBar(out int trackTop, out int trackH, out int thumbH, out float maxScroll)) return;
        int x = Width - T.P(9);
        int ty = trackTop + (int)Math.Round((trackH - thumbH) * (_detailScroll / maxScroll));
        using var br = new SolidBrush(T.ScrollThumb);
        g.FillRectangle(br, new Rectangle(x, ty, T.P(4), thumbH));
    }

    private void ScrollDetailBy(float deltaDip)
    {
        float next = SnapDetailScroll(ClampDetailScroll(_detailScroll + deltaDip));
        if (Math.Abs(next - _detailScroll) < 0.01f) return;
        _detailScroll = next;
        Invalidate();
    }

    private static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
    private static double Lo(double a, double b) => Math.Min(a, b);
    private static double Hi(double a, double b) => Math.Max(a, b);
    private static double Mid(double a, double b, double lo, double hi)
    {
        a = Clamp(Lo(a, b), lo, hi); b = Clamp(Hi(a, b), lo, hi);
        return (a + b) / 2;
    }

    private static void SetLast(List<float> series, float value)
    {
        if (series.Count > 0) series[^1] = (float)Clamp(value, 0, 1);
    }

    private float[] MakeHistory(double a, double b, double lo, double hi, double agility)
    {
        var h = new Drift();
        var arr = new float[60];
        h.V = Mid(a, b, lo, hi);
        for (int i = 0; i < 60; i++) arr[i] = (float)Clamp(h.Next(rnd, a, b, lo, hi, agility), 0, 1);
        return arr;
    }

    private List<float> HistoryFor(Device d)
    {
        float[] arr;
        switch (d.Kind)
        {
            case "cpu":
                {
                    var cpu = CpuAt(d.Ref);
                    arr = MakeHistory(cpu.LoadLo / 100.0, cpu.LoadHi / 100.0, 0, 1, 1.0);
                    break;
                }
            case "mem":
                {
                    double tot = Math.Max(0.1, P.Mem.TotalGb);
                    arr = MakeHistory(P.MemUsedMin / tot, P.MemUsedMax / tot, 0, 1, 0.55);
                    break;
                }
            case "disk":
                {
                    var dk = DiskAt(d);
                    arr = MakeHistory(dk.LoadLo / 100.0, dk.LoadHi / 100.0, 0, 1, 1.3);
                    break;
                }
            case "gpu":
                {
                    var g = GpuAt(d);
                    arr = MakeHistory(g.LoadLo / 100.0, g.LoadHi / 100.0, 0, 1, 1.1);
                    break;
                }
            case "extra":
                {
                    var e = ExtraAt(d);
                    arr = MakeHistory(e.LoadLo / 100.0, e.LoadHi / 100.0, 0, 1, 1.1);
                    break;
                }
            default:
                arr = MakeHistory(0.55, 0.98, 0, 1, 1.2);
                break;
        }
        return new List<float>(arr);
    }

    // 网络历史：基线很低，偶发尖峰，并固定一个主峰（与真机截图形态一致）
    private (List<float> recv, List<float> send) NetHistory(NetSpec n)
    {
        var recv = new List<float>(60); var send = new List<float>(60);
        if (!n.Active)
        {
            for (int i = 0; i < 60; i++) { recv.Add(0); send.Add(0); }
            return (recv, send);
        }
        double scale = Math.Max(0.1, n.MaxMbps);
        float peak = (float)Math.Clamp(n.PeakMbps / scale, 0.05, 0.95);
        for (int i = 0; i < 60; i++) recv.Add(0); for (int i = 0; i < 60; i++) send.Add(0);
        for (int i = 0; i < 60; i++)
        {
            double a = rnd.NextDouble();
            double v = 0.012 + 0.035 * a * a;
            if (rnd.NextDouble() < 0.13) v += 0.03 + 0.15 * rnd.NextDouble();          // 小尖峰
            if (rnd.NextDouble() < 0.05) v += 0.10 + 0.20 * rnd.NextDouble();          // 中尖峰
            recv[i] = (float)Math.Min(0.9, v);
            send[i] = (float)Math.Min(0.92, v * (1.08 + 0.25 * rnd.NextDouble()) + 0.004);
        }
        int main = 37; // 主峰位置（约 62% 处）
        recv[main] = peak * 0.90f; send[main] = peak;
        recv[main - 1] = Math.Min(recv[main - 1], 0.02f + 0.02f * (float)rnd.NextDouble());
        recv[main + 1] = Math.Min(recv[main + 1], 0.02f + 0.02f * (float)rnd.NextDouble());
        send[main - 1] = Math.Min(send[main - 1], 0.025f); send[main + 1] = Math.Min(send[main + 1], 0.025f);
        return (recv, send);
    }

    private NetSpec NetAt(Device d) => P.Nets.Count == 0 ? new NetSpec() : P.Nets[Math.Clamp(d.Ref, 0, P.Nets.Count - 1)];
    private DiskSpec DiskAt(Device d) => P.Disks.Count == 0 ? new DiskSpec() : P.Disks[Math.Clamp(d.Ref, 0, P.Disks.Count - 1)];
    private GpuSpec GpuAt(Device d) => P.Gpus.Count == 0 ? new GpuSpec() : P.Gpus[Math.Clamp(d.Ref, 0, P.Gpus.Count - 1)];
    private ExtraSpec ExtraAt(Device d) => P.Extras.Count == 0 ? new ExtraSpec() : P.Extras[Math.Clamp(d.Ref, 0, P.Extras.Count - 1)];

    private void Build()
    {
        P.NormalizeRanges();
        _rangeTransition = null;
        EnsureArrays();
        Devices.Clear();
        for (int i = 0; i < P.Cpus.Count; i++)
        {
            var cpu = P.Cpus[i];
            Devices.Add(new Device { Kind = "cpu", Ref = i, Title = i == 0 ? "CPU" : $"CPU {i}", Model = cpu.Name, Line = T.LineCol });
        }
        Devices.Add(new Device { Kind = "mem", Title = "内存", Model = $"{P.Mem.InstalledGb:0.0} GB {P.Mem.Type}", Line = Color.FromArgb(9, 91, 222), Fill = Color.FromArgb(201, 225, 255) });
        foreach (var d in P.Disks)
            Devices.Add(new Device
            {
                Kind = "disk", Ref = d.Index,
                Title = string.IsNullOrWhiteSpace(d.Letters) ? $"磁盘 {d.Index}" : $"磁盘 {d.Index} ({d.Letters})",
                Model = string.IsNullOrWhiteSpace(d.Model) ? d.Type : d.Model,
                Line = Color.FromArgb(77, 110, 31),
                Fill = Color.FromArgb(215, 244, 180)
            });
        for (int i = 0; i < P.Nets.Count; i++)
        {
            var n = P.Nets[i];
            Devices.Add(new Device { Kind = "net", Ref = i, Title = n.Title, Model = n.Desc, Line = Color.FromArgb(191, 23, 79), Fill = Color.FromArgb(251, 211, 222) });
        }
        foreach (var g in P.Gpus)
            Devices.Add(new Device { Kind = "gpu", Ref = g.Index, Title = $"GPU {g.Index}", Model = g.Name, Line = Color.FromArgb(126, 19, 240), Fill = Color.FromArgb(228, 208, 255) });
        foreach (var e in P.Extras)
            Devices.Add(new Device { Kind = "extra", Ref = e.Index, Title = $"{e.Kind} {e.Index}", Model = e.Name, Line = Color.FromArgb(230, 140, 40) });

        // 初始值取各自波动范围中点，并写入各自的平滑游走器
        for (int i = 0; i < CpuLoad.Length; i++)
        {
            var cpu = CpuAt(i);
            CpuLoad[i] = Mid(cpu.LoadLo, cpu.LoadHi, 0, 100);
            CpuGhz[i] = Math.Round(Mid(cpu.GhzLo, cpu.GhzHi, 0, 100), 2);
            _dCpu[i].V = CpuLoad[i]; _dGhz[i].V = CpuGhz[i];
        }
        MemUsed = Math.Round(Mid(P.MemUsedMin, P.MemUsedMax, 0, Math.Max(0.1, P.Mem.TotalGb)), 1);
        for (int i = 0; i < DiskLoad.Length; i++)
        {
            var dk = P.Disks[Math.Min(i, P.Disks.Count - 1)];
            DiskLoad[i] = Math.Round(Mid(dk.LoadLo, dk.LoadHi, 0, 100), 1);
            DiskResp[i] = Math.Round(Mid(dk.RespLo, dk.RespHi, 0, 10000), 1);
            DiskRead[i] = Mid(dk.ReadLo, dk.ReadHi, 0, 1e9);
            DiskWrite[i] = Mid(dk.WriteLo, dk.WriteHi, 0, 1e9);
        }
        for (int i = 0; i < GpuLoad.Length; i++)
        {
            var g = P.Gpus[Math.Min(i, P.Gpus.Count - 1)];
            GpuLoad[i] = Math.Round(Mid(g.LoadLo, g.LoadHi, 0, 100), 1);
            GpuTemp[i] = (int)Math.Round(Mid(g.TempLo, g.TempHi, 0, 120));
            GpuDed[i] = Math.Round(Mid(g.DedLo, g.DedHi, 0, 1e6), 2);
            GpuShared[i] = Math.Round(Mid(g.SharedLo, g.SharedHi, 0, 1e6), 2);
        }
        for (int i = 0; i < ExtraLoad.Length; i++)
        {
            var e = i < P.Extras.Count ? P.Extras[i] : new ExtraSpec();
            ExtraLoad[i] = Math.Round(Mid(e.LoadLo, e.LoadHi, 0, 100), 1);
        }
        for (int i = 0; i < NetSend.Length; i++)
        {
            var n = i < P.Nets.Count ? P.Nets[i] : new NetSpec();
            NetSend[i] = n.Active ? Math.Round(Mid(n.SendLo, n.SendHi, 0, 1e9), 1) : 0;
            NetRecv[i] = n.Active ? Math.Round(Mid(n.RecvLo, n.RecvHi, 0, 1e9), 1) : 0;
            _dNetS[i].V = NetSend[i]; _dNetR[i].V = NetRecv[i];
        }
        Proc = Math.Round(Mid(P.ProcMin ?? P.Processes, P.ProcMax ?? P.Processes, 0, 1e9));
        Threads = Math.Round(Mid(P.ThreadsMin ?? P.Threads, P.ThreadsMax ?? P.Threads, 0, 1e9));
        Handles = Math.Round(Mid(P.HandlesMin ?? P.Handles, P.HandlesMax ?? P.Handles, 0, 1e9));
        PagedPool = Math.Round(Mid(P.PagedPoolMin, P.PagedPoolMax, 0, 1e6), 2);
        NonPagedPool = Math.Round(Mid(P.NonPagedPoolMin, P.NonPagedPoolMax, 0, 1e6), 2);

        _dMem.V = MemUsed;
        _dProc.V = Proc; _dThreads.V = Threads; _dHandles.V = Handles; _dPaged.V = PagedPool; _dNonPaged.V = NonPagedPool;
        for (int i = 0; i < DiskLoad.Length; i++) { _dDisk[i].V = DiskLoad[i]; _dDiskResp[i].V = DiskResp[i]; _dDiskRead[i].V = DiskRead[i]; _dDiskWrite[i].V = DiskWrite[i]; }
        for (int i = 0; i < GpuLoad.Length; i++) { _dGpu[i].V = GpuLoad[i]; _dGpuTemp[i].V = GpuTemp[i]; _dGpuDed[i].V = GpuDed[i]; _dGpuShared[i].V = GpuShared[i]; }
        for (int i = 0; i < ExtraLoad.Length; i++) _dExtra[i].V = ExtraLoad[i];

        foreach (var d in Devices)
        {
            if (d.Kind == "net")
            {
                var nn = NetAt(d);
                var (rv, sv) = NetHistory(nn);
                d.Series = rv; d.Series2 = sv;
                int ni = Math.Clamp(d.Ref, 0, NetSend.Length - 1);
                if (nn.Active && nn.MaxMbps > 0)
                {
                    double scale = Math.Max(0.1, nn.MaxMbps);
                    SetLast(d.Series, (float)Clamp(NetRecv[ni] / 1000.0 / scale, 0, 1));
                    SetLast(d.Series2, (float)Clamp(NetSend[ni] / 1000.0 / scale, 0, 1));
                }
                else { SetLast(d.Series, 0); SetLast(d.Series2, 0); }
            }
            else if (d.Kind == "disk")
            {
                // 活动时间 + 读取/写入速度（同一量程归一化，按该磁盘自己的范围），末点对齐当前显示值
                var dk = DiskAt(d);
                double scale = DiskScaleKbps(dk);
                int di = Math.Clamp(d.Ref, 0, DiskLoad.Length - 1);
                d.Series = new List<float>(MakeHistory(dk.LoadLo / 100.0, dk.LoadHi / 100.0, 0, 1, 1.3));
                d.Series2 = new List<float>(MakeHistory(dk.ReadLo / scale, dk.ReadHi / scale, 0, 1, 1.25));
                d.Series3 = new List<float>(MakeHistory(dk.WriteLo / scale, dk.WriteHi / scale, 0, 1, 1.25));
                SetLast(d.Series, (float)(DiskLoad[di] / 100.0));
                SetLast(d.Series2, (float)Clamp(DiskRead[di] / scale, 0, 1));
                SetLast(d.Series3, (float)Clamp(DiskWrite[di] / scale, 0, 1));
            }
            else if (d.Kind == "gpu")
            {
                var gpu = GpuAt(d);
                int gi = Math.Clamp(d.Ref, 0, GpuDed.Length - 1);
                double memTot = Math.Max(0.1, gpu.MemGb), shTot = Math.Max(0.1, gpu.SharedGb);
                d.Series = HistoryFor(d);
                d.Series4 = new List<float>(MakeHistory(gpu.DedLo / memTot, gpu.DedHi / memTot, 0, 1, 0.35));
                d.Series5 = new List<float>(MakeHistory(gpu.SharedLo / shTot, gpu.SharedHi / shTot, 0, 1, 0.30));
                SetLast(d.Series, (float)(GpuLoad[gi] / 100.0));
                SetLast(d.Series4, (float)Clamp(GpuDed[gi] / memTot, 0, 1));
                SetLast(d.Series5, (float)Clamp(GpuShared[gi] / shTot, 0, 1));
            }
            else
            {
                d.Series = HistoryFor(d);
                if (d.Kind == "cpu")
                {
                    int ci = Math.Clamp(d.Ref, 0, CpuLoad.Length - 1);
                    SetLast(d.Series, (float)(CpuLoad[ci] / 100.0));
                }
                else if (d.Kind == "mem")
                    SetLast(d.Series, (float)Clamp(P.Mem.TotalGb > 0 ? MemUsed / P.Mem.TotalGb : 0, 0, 1));
                else if (d.Kind == "extra")
                {
                    int ei = Math.Clamp(d.Ref, 0, ExtraLoad.Length - 1);
                    SetLast(d.Series, (float)(ExtraLoad[ei] / 100.0));
                }
            }
            d.Sub1 = SubLine(d);
            d.Sub2 = SubLine2(d);
        }

        // 每颗 CPU：内核时间历史 & 逻辑处理器历史（与各自总体曲线同一时刻对齐）
        for (int k = 0; k < _cpuStates.Length; k++)
        {
            var st = _cpuStates[k];
            st.KernelSeries.Clear();
            var ratioHist = MakeHistory(0.26, 0.52, 0.02, 0.98, 0.6);
            var cpuHist = k < Devices.Count && Devices[k].Kind == "cpu" ? Devices[k].Series : new List<float>();
            for (int t = 0; t < 60; t++) st.KernelSeries.Add((float)Clamp((t < cpuHist.Count ? cpuHist[t] : 0) * ratioHist[t], 0, 1));
            st.KernelRatio = 0.4; st.KernelLoad = CpuLoad[k] * st.KernelRatio;
            EnsureCores(k);
            for (int i = 0; i < st.CoreCount; i++) { st.CoreDev[i] = (rnd.NextDouble() - 0.5) * 0.8; st.CoreVel[i] = 0; }
            for (int t = 0; t < 60; t++) UpdateCores(k, t < cpuHist.Count ? cpuHist[t] : 0, t);
            for (int i = 0; i < st.CoreCount; i++) { st.CoreDev[i] = (rnd.NextDouble() - 0.5) * 0.8; st.CoreVel[i] = 0; }
        }

        Selected = Math.Min(Selected, Devices.Count - 1);
        EnsureVisible(Selected);
    }

    private double BaseValue(Device d) => d.Kind switch
    {
        "cpu" => CpuLoad[Math.Clamp(d.Ref, 0, CpuLoad.Length - 1)] / 100,
        "mem" => P.Mem.TotalGb > 0 ? MemUsed / P.Mem.TotalGb : 0,
        "disk" => DiskLoad[Math.Min(d.Ref, DiskLoad.Length - 1)] / 100,
        "gpu" => GpuLoad[Math.Min(d.Ref, GpuLoad.Length - 1)] / 100,
        "extra" => ExtraLoad[Math.Min(d.Ref, ExtraLoad.Length - 1)] / 100,
        "net" => 0,
        _ => 0
    };

    // 每个逻辑处理器：对数偏差各自做带惯性的随机游走（偶发单核活动脉冲），
    // 再整体归一化使各核平均值严格等于总体 CPU 利用率。
    private void UpdateCores(int cpuIdx, double avg, int seedIndex)
    {
        if (cpuIdx < 0 || cpuIdx >= _cpuStates.Length) return;
        var st = _cpuStates[cpuIdx];
        int n = st.CoreCount;
        if (n <= 0 || st.CoreSeries.Length != n) return;
        avg = Clamp(avg, 0, 1);
        double[] w = new double[n]; double sw = 0;
        for (int i = 0; i < n; i++)
        {
            double noise = rnd.NextDouble() * 2 - 1;
            st.CoreVel[i] = st.CoreVel[i] * 0.58 + noise * 0.13;
            st.CoreDev[i] = st.CoreDev[i] * 0.94 + st.CoreVel[i];
            if (rnd.NextDouble() < 0.03) st.CoreDev[i] += 0.45 + rnd.NextDouble() * 0.8;
            if (st.CoreDev[i] > 2.3) st.CoreDev[i] = 2.3;
            if (st.CoreDev[i] < -2.4) st.CoreDev[i] = -2.4;
            w[i] = Math.Exp(st.CoreDev[i]); sw += w[i];
        }
        double target = avg * n;
        double[] cur = new double[n];
        for (int i = 0; i < n; i++) cur[i] = sw > 1e-12 ? target * w[i] / sw : avg;
        for (int pass = 0; pass < 3; pass++)
        {
            double tot = 0;
            for (int i = 0; i < n; i++) { if (cur[i] > 1) cur[i] = 1; tot += cur[i]; }
            if (tot < 1e-12) break;
            double k = target / tot;
            for (int i = 0; i < n; i++) cur[i] *= k;
        }
        for (int i = 0; i < n; i++)
        {
            float v = (float)Clamp(cur[i], 0, 1);
            var a = st.CoreSeries[i];
            if (seedIndex >= 0) a[seedIndex] = v;
            else { Array.Copy(a, 1, a, 0, a.Length - 1); a[a.Length - 1] = v; }
        }
    }

    public void Tick()
    {
        // 编辑窗口打开期间定时器仍在运行，增删设备后需要先把数值数组和游走器同步到最新设备数量，
        // 避免用旧长度访问新生成的波动范围数组（IndexOutOfRangeException）。
        EnsureArrays();
        if (_rangeTransition != null) _rangeTransition.Step++;
        var R = CurrentRanges();
        if (_rangeTransition != null && _rangeTransition.Step >= ScenarioTicks) _rangeTransition = null;

        for (int k = 0; k < CpuLoad.Length; k++)
        {
            CpuLoad[k] = _dCpu[k].Next(rnd, R.CpuLo[k], R.CpuHi[k], 0, 100, 1.0);
            CpuGhz[k] = Math.Round(_dGhz[k].Next(rnd, R.GhzLo[k], R.GhzHi[k], 0, 100, 0.8), 2);
        }
        MemUsed = Math.Round(_dMem.Next(rnd, R.MemLo, R.MemHi, 0, Math.Max(0.1, P.Mem.TotalGb), 0.55), 1);
        for (int i = 0; i < DiskLoad.Length; i++)
        {
            int ri = Math.Min(i, R.DiskLdLo.Length - 1);
            DiskLoad[i] = Math.Round(_dDisk[i].Next(rnd, R.DiskLdLo[ri], R.DiskLdHi[ri], 0, 100, 1.3, 0.04, 0.12), 1);
            DiskResp[i] = Math.Round(_dDiskResp[i].Next(rnd, R.RespLo[ri], R.RespHi[ri], 0, 10000, 1.4, 0.05, 0.15), 1);
            DiskRead[i] = _dDiskRead[i].Next(rnd, R.ReadLo[ri], R.ReadHi[ri], 0, 1e9, 1.25, 0.035, 0.12);
            DiskWrite[i] = _dDiskWrite[i].Next(rnd, R.WriteLo[ri], R.WriteHi[ri], 0, 1e9, 1.25, 0.035, 0.12);
        }
        for (int i = 0; i < GpuLoad.Length; i++)
        {
            int ri = Math.Min(i, R.GpuLdLo.Length - 1);
            GpuLoad[i] = Math.Round(_dGpu[i].Next(rnd, R.GpuLdLo[ri], R.GpuLdHi[ri], 0, 100, 1.1), 1);
            GpuTemp[i] = (int)Math.Round(_dGpuTemp[i].Next(rnd, R.TempLo[ri], R.TempHi[ri], 0, 120, 0.5));
            GpuDed[i] = Math.Round(_dGpuDed[i].Next(rnd, R.DedLo[ri], R.DedHi[ri], 0, 1e6, 0.6), 2);
            GpuShared[i] = Math.Round(_dGpuShared[i].Next(rnd, R.SharedLo[ri], R.SharedHi[ri], 0, 1e6, 0.6), 2);
        }
        for (int i = 0; i < ExtraLoad.Length; i++)
        {
            int ri = Math.Min(i, R.ExtraLo.Length - 1);
            ExtraLoad[i] = Math.Round(_dExtra[i].Next(rnd, R.ExtraLo[ri], R.ExtraHi[ri], 0, 100, 1.1), 1);
        }
        for (int i = 0; i < NetSend.Length; i++)
        {
            var n = i < P.Nets.Count ? P.Nets[i] : new NetSpec();
            int ri = Math.Min(i, R.NetSLo.Length - 1);
            if (n.Active)
            {
                NetSend[i] = Math.Round(_dNetS[i].Next(rnd, R.NetSLo[ri], R.NetSHi[ri], 0, 1e9, 1.4, 0.03, 0.10), 1);
                NetRecv[i] = Math.Round(_dNetR[i].Next(rnd, R.NetRLo[ri], R.NetRHi[ri], 0, 1e9, 1.4, 0.03, 0.10), 1);
            }
            else { NetSend[i] = 0; NetRecv[i] = 0; _dNetS[i].V = 0; _dNetR[i].V = 0; }
        }
        Proc = Math.Round(_dProc.Next(rnd, R.ProcLo, R.ProcHi, 0, 1e9, 0.9));
        Threads = Math.Round(_dThreads.Next(rnd, R.ThreadsLo, R.ThreadsHi, 0, 1e9, 0.9));
        Handles = Math.Round(_dHandles.Next(rnd, R.HandlesLo, R.HandlesHi, 0, 1e9, 0.8));
        PagedPool = Math.Round(_dPaged.Next(rnd, R.PagedLo, R.PagedHi, 0, 1e6, 0.55), 2);
        NonPagedPool = Math.Round(_dNonPaged.Next(rnd, R.NonPagedLo, R.NonPagedHi, 0, 1e6, 0.55), 2);
        for (int k = 0; k < _cpuStates.Length; k++)
        {
            var st = _cpuStates[k];
            st.KernelRatio = st.DKernel.Next(rnd, 0.26, 0.52, 0.02, 0.98, 0.6);
            st.KernelLoad = CpuLoad[k] * st.KernelRatio;
            st.KernelSeries.Add((float)Clamp(st.KernelLoad / 100.0, 0, 1));
            if (st.KernelSeries.Count > 60) st.KernelSeries.RemoveAt(0);
            UpdateCores(k, Clamp(CpuLoad[k], 0, 100) / 100.0, -1);
        }

        foreach (var d in Devices)
        {
            if (d.Kind == "net")
            {
                var n = NetAt(d);
                int ni = Math.Clamp(d.Ref, 0, NetSend.Length - 1);
                float rv = 0, sv = 0;
                if (n.Active)
                {
                    double scale = Math.Max(0.1, n.MaxMbps);
                    rv = (float)Clamp(NetRecv[ni] / 1000.0 / scale, 0, 1);
                    sv = (float)Clamp(NetSend[ni] / 1000.0 / scale, 0, 1);
                    if (rnd.NextDouble() < 0.03) rv = Math.Min(1f, (float)(0.10 + rnd.NextDouble() * 0.35));
                    if (rnd.NextDouble() < 0.03) sv = Math.Min(1f, (float)(0.12 + rnd.NextDouble() * 0.40));
                    rv = Math.Max(rv, 0.004f); sv = Math.Max(sv, 0.004f);
                }
                d.Series.Add(rv); if (d.Series.Count > 60) d.Series.RemoveAt(0);
                d.Series2.Add(sv); if (d.Series2.Count > 60) d.Series2.RemoveAt(0);
                d.Sub1 = SubLine(d);
                d.Sub2 = SubLine2(d);
                continue;
            }
            if (d.Kind == "disk")
            {
                var dk = DiskAt(d);
                double scale = DiskScaleKbps(dk);
                int ri = Math.Min(d.Ref, DiskRead.Length - 1), wi = Math.Min(d.Ref, DiskWrite.Length - 1);
                d.Series.Add((float)Clamp(DiskLoad[Math.Min(d.Ref, DiskLoad.Length - 1)] / 100.0, 0, 1));
                if (d.Series.Count > 60) d.Series.RemoveAt(0);
                d.Series2.Add((float)Clamp(DiskRead[ri] / scale, 0, 1));
                if (d.Series2.Count > 60) d.Series2.RemoveAt(0);
                d.Series3.Add((float)Clamp(DiskWrite[wi] / scale, 0, 1));
                if (d.Series3.Count > 60) d.Series3.RemoveAt(0);
                d.Sub1 = SubLine(d);
                d.Sub2 = SubLine2(d);
                continue;
            }
            float v = (float)Clamp(BaseValue(d), 0, 1);
            d.Series.Add(v);
            if (d.Series.Count > 60) d.Series.RemoveAt(0);
            if (d.Kind == "gpu")
            {
                var gpu = GpuAt(d);
                int gi = Math.Clamp(d.Ref, 0, GpuDed.Length - 1);
                double memTot = Math.Max(0.1, gpu.MemGb), shTot = Math.Max(0.1, gpu.SharedGb);
                d.Series4.Add((float)Clamp(GpuDed[gi] / memTot, 0, 1));
                if (d.Series4.Count > 60) d.Series4.RemoveAt(0);
                d.Series5.Add((float)Clamp(GpuShared[gi] / shTot, 0, 1));
                if (d.Series5.Count > 60) d.Series5.RemoveAt(0);
            }
            d.Sub1 = SubLine(d);
            d.Sub2 = SubLine2(d);
        }
        Invalidate();
    }

    private string SubLine(Device d) => d.Kind switch
    {
        "cpu" => $"{CpuLoad[Math.Clamp(d.Ref, 0, CpuLoad.Length - 1)]:0}% {CpuGhz[Math.Clamp(d.Ref, 0, CpuGhz.Length - 1)]:0.00} GHz",
        "mem" => $"{MemUsed:0.0}/{P.Mem.TotalGb:0.0} GB ({(P.Mem.TotalGb > 0 ? (int)(MemUsed / P.Mem.TotalGb * 100) : 0)}%)",
        "disk" => DiskAt(d).Type,
        "net" => NetAt(d).ShortName,
        "gpu" => GpuAt(d).Name,
        "extra" => ExtraAt(d).Model,
        _ => ""
    };

    private static string NetFmt(double v) => v >= 99.95 ? $"{v:0}" : $"{v:0.0}";

    private string SubLine2(Device d) => d.Kind switch
    {
        "disk" => $"{DiskLoad[Math.Min(d.Ref, DiskLoad.Length - 1)]:0}%",
        "net" => NetAt(d).Active
            ? $"发送: {NetFmt(NetSend[Math.Clamp(d.Ref, 0, NetSend.Length - 1)])} 接收: {NetFmt(NetRecv[Math.Clamp(d.Ref, 0, NetRecv.Length - 1)])} Kbps"
            : "发送: 0 接收: 0 Kbps",
        "gpu" => $"{GpuLoad[Math.Min(d.Ref, GpuLoad.Length - 1)]:0}% ({GpuTemp[Math.Min(d.Ref, GpuTemp.Length - 1)]} °C)",
        "extra" => $"{ExtraLoad[Math.Min(d.Ref, ExtraLoad.Length - 1)]:0}%",
        _ => ""
    };

    // ---- 磁贴几何（两行文字磁贴较矮，三行文字磁贴较高，磁贴间无间隙）----
    private float TileHDip(int i) => string.IsNullOrEmpty(Devices[i].Sub2) ? TileH2 : TileH3;

    private float TileOffsetDip(int idx)
    {
        float s = 0;
        for (int i = 0; i < idx && i < Devices.Count; i++) s += TileHDip(i);
        return s;
    }

    private float ContentHDip()
    {
        float s = 0;
        for (int i = 0; i < Devices.Count; i++) s += TileHDip(i);
        return s;
    }

    private float ViewHDip => Height / T.Q(1f);

    private void EnsureVisible(int i)
    {
        if (i < 0 || i >= Devices.Count) return;
        float top = TileTop + TileOffsetDip(i) - _scroll;
        float h = TileHDip(i);
        float viewH = ViewHDip;
        if (top < TileTop) _scroll = TileOffsetDip(i);
        else if (top + h > viewH - 2) _scroll = TileOffsetDip(i) + h - (viewH - 2) + TileTop;
        float maxScroll = Math.Max(0, TileTop * 2 + ContentHDip() - viewH);
        _scroll = Math.Max(0, Math.Min(_scroll, maxScroll));
    }

    internal void PaintTo(Graphics g)
    {
        EnsureFonts();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(T.Bg);
        DrawTiles(g);
        if (Devices.Count > 0)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int scrollPx = DetailScrollPx();
                var state = g.Save();
                if (scrollPx != 0) g.TranslateTransform(0, -scrollPx);
                DrawDetail(g, Devices[Selected]);
                g.Restore(state);
                float clamped = ClampDetailScroll(_detailScroll);
                if (Math.Abs(clamped - _detailScroll) < 0.01f) break;
                // 窗口变宽/变高后内容不再需要滚动：夹紧滚动值并重绘详情区，避免正文整体上移留白
                _detailScroll = SnapDetailScroll(clamped);
                if (pass == 0)
                {
                    using var bg = new SolidBrush(T.Bg);
                    g.FillRectangle(bg, T.P(DetailX), 0, Width - T.P(DetailX), Height);
                }
            }
            DrawDetailScrollBar(g);
        }
    }

    protected override void OnPaint(PaintEventArgs e) => PaintTo(e.Graphics);

    private void DrawTiles(Graphics g)
    {
        int x = T.P(ListX), w = T.P(TileW);
        float yDip = TileTop - _scroll;

        for (int i = 0; i < Devices.Count; i++)
        {
            float hDip = TileHDip(i);
            int y = T.P(yDip), h = T.P(hDip);
            yDip += hDip;
            if (y + h < 0) continue;
            if (y > Height) break;
            var d = Devices[i];
            bool sel = i == Selected;
            bool three = string.IsNullOrEmpty(d.Sub2) == false;

            // 只有选中项有浅灰底 + 1px 深色边框；未选中项白底无边框
            if (sel)
            {
                using (var br = new SolidBrush(T.TileSel)) g.FillRectangle(br, new Rectangle(x, y, w, h));
                using (var pen = new Pen(T.TileBorder, 1)) g.DrawRectangle(pen, new Rectangle(x, y, w - 1, h - 1));
            }
            else
            {
                using (var br = new SolidBrush(T.Bg)) g.FillRectangle(br, new Rectangle(x, y, w, h));
            }

            // 缩略图
            int tx = x + T.P(11), ty = y + T.P(three ? 11f : 9.4f), tw = T.P(59.5f), th = T.P(three ? 48f : 40.5f);
            using (var tb = new SolidBrush(T.Card)) g.FillRectangle(tb, new Rectangle(tx, ty, tw, th));
            DrawMiniChart(g, d, new Rectangle(tx + 1, ty + 1, tw - 2, th - 2));
            using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(tx, ty, tw - 1, th - 1));

            // 文字（标题 16 DIP regular / 副行 12 DIP 灰）
            int cx = x + T.P(78);
            var clip = g.Clip;
            g.SetClip(new Rectangle(x, y, w, h));
            bool tj = T.HasCjk(d.Title);
            DrawText(g, d.Title, _fTileL, _fTileC, T.Text, cx, y + T.P(tj ? 7f : 3f));
            float textMax = T.Q(TileW - 78 - 2);
            if (!string.IsNullOrEmpty(d.Sub1))
            {
                string s1 = FitEllipsis(g, d.Sub1, textMax);
                DrawText(g, s1, _fSubL, _fSubC, T.Sub, cx + T.P(2), y + T.P(T.HasCjk(d.Sub1) ? 28f : 26.5f));
            }
            if (!string.IsNullOrEmpty(d.Sub2)) DrawText(g, FitEllipsis(g, d.Sub2, textMax), _fSubL, _fSubC, T.Sub, cx + T.P(2), y + T.P(T.HasCjk(d.Sub2) ? 45f : 43.5f));
            g.Clip = clip;
        }

        // 滚动条
        float contentH = TileTop * 2 + ContentHDip();
        if (T.P(contentH) > Height + 1)
        {
            int contentPx = T.P(contentH);
            int track = Height - T.P(8);
            int thumb = Math.Max(T.P(30), (int)(track * (double)Height / contentPx));
            float maxScroll = Math.Max(0.01f, contentH - ViewHDip);
            int tyy = T.P(4) + (int)((track - thumb) * (_scroll / maxScroll));
            using var brSb = new SolidBrush(T.ScrollThumb);
            g.FillRectangle(brSb, new Rectangle(x + w + T.P(2), tyy, T.P(2), thumb));
        }
    }

    private string FitEllipsis(Graphics g, string text, float maxW)
    {
        // DrawRuns 绘制时带 1/6 em 左内边距，这里预留相同宽度，避免最后一个省略号被磁贴边界裁掉
        float pad = T.P(4);
        if (MeasureRuns(g, text, _fSubL, _fSubC) + pad <= maxW) return text;
        for (int n = text.Length - 1; n >= 1; n--)
        {
            string t = text.Substring(0, n).TrimEnd() + "...";
            if (MeasureRuns(g, t, _fSubL, _fSubC) + pad <= maxW) return t;
        }
        return "...";
    }

    private void DrawMiniChart(Graphics g, Device d, Rectangle r)
    {
        if (d.Series.Count < 2) return;
        var pts = new PointF[d.Series.Count];
        float step = r.Width / (float)(d.Series.Count - 1);
        for (int i = 0; i < d.Series.Count; i++)
            pts[i] = new PointF(r.X + i * step, r.Bottom - 1 - d.Series[i] * (r.Height - 2));
        using (var br = new SolidBrush(Color.FromArgb(200, T.ChartFill(d.Fill))))
        {
            var poly = new PointF[pts.Length + 2];
            Array.Copy(pts, poly, pts.Length);
            poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
            poly[^1] = new PointF(r.X, r.Bottom - 1);
            g.FillPolygon(br, poly);
        }
        using var pen = new Pen(T.ChartLine(d.Line), 1.2f);
        g.DrawLines(pen, pts);
        if (d.Kind == "net" && d.Series2.Count >= 2)
        {
            var p2 = new PointF[d.Series2.Count];
            float st2 = r.Width / (float)(d.Series2.Count - 1);
            for (int i = 0; i < d.Series2.Count; i++)
                p2[i] = new PointF(r.X + i * st2, r.Bottom - 1 - d.Series2[i] * (r.Height - 2));
            using var pen2 = new Pen(T.ChartLine(d.Line), 1.0f) { DashStyle = DashStyle.Dash };
            g.DrawLines(pen2, p2);
        }
    }

    private void DrawDetail(Graphics g, Device d)
    {
        _detailContentHDip = DetailContentHDip;
        int dx = T.P(DetailX);
        int right = Width - T.P(24);

        // 真机 1700×994 截图实测：中文大标题（内存/以太网）比 GDI+ 的 YaHei Bold 基线低 4px、左 3px；
        // 拉丁大标题（CPU/GPU）用 11 DIP 基线正好对齐。右上型号真机比当前低 2px、右边界左移 3px。
        string title = d.Kind == "gpu" ? "GPU" : d.Title;
        bool cjkTitle = false;
        foreach (char ch in title) if (ch >= 0x2E80) { cjkTitle = true; break; }
        DrawText(g, title, _fBigTitleL, _fBigTitleC, T.Text, T.P(cjkTitle ? 232f : BigTitleX), T.P(cjkTitle ? 14.2f : 11f));
        DrawRightText(g, d.Model, _fModelL, _fModelC, T.Text, right - T.P(0.9f), T.P(24.6f));

        if (d.Kind == "gpu") { DrawGpuDetail(g, d, dx, right); return; }
        if (d.Kind == "disk") { DrawDiskDetail(g, d, dx, right); return; }

        float chartBottomDip = d.Kind switch { "mem" => 408.8f, "net" => 551.2f, _ => ChartBottom };
        string sub = d.Kind switch { "mem" => "内存使用量", "net" => "吞吐量", _ => "% 利用率" };
        string topRight = d.Kind switch
        {
            "mem" => $"{P.Mem.TotalGb:0.0} GB",
            "net" => NetScaleText(NetAt(d)),
            _ => "100%"
        };
        DrawText(g, sub, _fCapL, _fCapC, T.Sub, dx - T.P(2), T.P(55));
        DrawRightText(g, topRight, _fLabelL, _fLabelC, T.Sub, right, T.P(55));

        var chart = new Rectangle(dx, T.P(ChartTop), right - dx, T.P(chartBottomDip) - T.P(ChartTop));
        var cpuState = d.Kind == "cpu" ? CpuStateAt(d.Ref) : null;
        if (d.Kind == "cpu" && cpuState!.Mode == CpuGraph.Logical) DrawLogical(g, chart, cpuState);
        else if (d.Kind == "net") DrawNetChart(g, d, chart, NetAt(d));
        else
        {
            DrawChart(g, d, chart);
            if (d.Kind == "cpu" && cpuState!.ShowKernel) DrawKernelOverlay(g, chart, cpuState.KernelSeries);
        }

        float axisY = chartBottomDip + 10.5f;
        DrawText(g, "60 秒", _fAxisL, _fAxisC, T.Sub, dx, T.P(axisY));
        DrawRightText(g, "0", _fAxisL, _fAxisC, T.Sub, right, T.P(axisY));

        switch (d.Kind)
        {
            case "cpu": DrawCpuInfo(g, d); break;
            case "mem": DrawMemComposition(g, dx, right); DrawMemInfo(g, d, right); break;
            case "net": DrawNetInfo(g, d); break;
            case "gpu": break;
            case "extra": DrawExtraInfo(g, d); break;
        }
    }

    private void DrawChart(Graphics g, Device d, Rectangle r)
    {
        using (var bg = new SolidBrush(T.Card)) g.FillRectangle(bg, r);
        using (var pen = new Pen(T.Grid, 1))
        {
            for (int i = 1; i < 19; i++)
            {
                int x = r.X + (int)(r.Width * i / 19.0);
                g.DrawLine(pen, x, r.Y + 1, x, r.Bottom - 1);
            }
            for (int i = 1; i < 10; i++)
            {
                int y = r.Y + (int)(r.Height * i / 10.0);
                g.DrawLine(pen, r.X + 1, y, r.Right - 1, y);
            }
        }

        var pts = new PointF[d.Series.Count];
        float step = (r.Width - 2) / (float)(d.Series.Count - 1);
        for (int i = 0; i < d.Series.Count; i++)
            pts[i] = new PointF(r.X + 1 + i * step, r.Bottom - 1 - d.Series[i] * (r.Height - 2));

        using (var br = new SolidBrush(T.ChartFill(d.Fill)))
        {
            var poly = new PointF[pts.Length + 2];
            Array.Copy(pts, poly, pts.Length);
            poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
            poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
            g.FillPolygon(br, poly);
        }
        using (var pen = new Pen(T.ChartLine(d.Line), 1.6f)) g.DrawLines(pen, pts);
        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    // ---- 内核时间（深灰叠加曲线）----
    private static PointF[] SeriesPoints(IList<float> series, Rectangle r)
    {
        int n = series.Count;
        var pts = new PointF[n];
        float step = (r.Width - 2) / (float)(n - 1);
        for (int i = 0; i < n; i++)
            pts[i] = new PointF(r.X + 1 + i * step, r.Bottom - 1 - Math.Clamp(series[i], 0f, 1f) * (r.Height - 2));
        return pts;
    }

    private static void DrawKernelPoints(Graphics g, Rectangle r, PointF[] pts)
    {
        if (pts.Length < 2) return;
        var poly = new PointF[pts.Length + 2];
        Array.Copy(pts, poly, pts.Length);
        poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
        poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
        using (var br = new SolidBrush(T.Dark ? Color.FromArgb(90, 220, 220, 220) : Color.FromArgb(120, 70, 70, 70))) g.FillPolygon(br, poly);
        using (var pen = new Pen(T.Dark ? Color.FromArgb(210, 210, 210) : Color.FromArgb(70, 70, 70), 1.2f)) g.DrawLines(pen, pts);
    }

    private void DrawKernelOverlay(Graphics g, Rectangle r, IList<float> series)
    {
        if (series.Count < 2) return;
        var pts = SeriesPoints(series, r);
        // 裁剪到图内
        var old = g.Clip;
        using (var clipPath = new Region(new Rectangle(r.X + 1, r.Y, r.Width - 2, r.Height - 1)))
        {
            g.Clip = clipPath;
            DrawKernelPoints(g, r, pts);
            g.Clip = old;
        }
    }

    // ---- 逻辑处理器视图（右键 → 将图形更改为 → 逻辑处理器）----
    private int CoreCols(int n)
    {
        if (n <= 3) return Math.Max(1, n);
        if (n <= 16) return 4;
        return (int)Math.Ceiling(Math.Sqrt(n));
    }

    private void DrawCellFrame(Graphics g, Rectangle r, bool grid = true)
    {
        using (var bg = new SolidBrush(T.Card)) g.FillRectangle(bg, r);
        if (!grid) return;
        using (var pen = new Pen(T.Grid, 1))
        {
            for (int i = 1; i < 19; i++)
            {
                int x = r.X + (int)(r.Width * i / 19.0);
                g.DrawLine(pen, x, r.Y + 1, x, r.Bottom - 1);
            }
            for (int i = 1; i < 10; i++)
            {
                int y = r.Y + (int)(r.Height * i / 10.0);
                g.DrawLine(pen, r.X + 1, y, r.Right - 1, y);
            }
        }
    }

    private void DrawLogical(Graphics g, Rectangle r, CpuState st)
    {
        int n = st.CoreCount;
        if (n <= 0 || st.CoreSeries.Length != n) return;
        if (st.SummaryView) { DrawSummary(g, r, st); return; }

        int cols = CoreCols(n), rows = (n + cols - 1) / cols;
        int gap = Math.Max(2, T.P(1.6f));
        double cw = (r.Width - gap * (cols - 1)) / (double)cols;
        double ch = (r.Height - gap * (rows - 1)) / (double)rows;
        for (int i = 0; i < n; i++)
        {
            int cx = r.X + (int)Math.Round((i % cols) * (cw + gap));
            int cy = r.Y + (int)Math.Round((i / cols) * (ch + gap));
            var cell = new Rectangle(cx, cy, Math.Max(4, (int)Math.Round(cw)), Math.Max(4, (int)Math.Round(ch)));
            DrawProcessorCell(g, cell, st.CoreSeries[i], st);
        }
    }

    private void DrawProcessorCell(Graphics g, Rectangle r, float[] series, CpuState st)
    {
        // 格子太小时省略内部网格，避免线条糊成一片
        DrawCellFrame(g, r, r.Width >= T.P(120) && r.Height >= T.P(52));
        var pts = SeriesPoints(series, r);
        using (var br = new SolidBrush(T.Fill))
        {
            var poly = new PointF[pts.Length + 2];
            Array.Copy(pts, poly, pts.Length);
            poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
            poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
            g.FillPolygon(br, poly);
        }
        using (var pen = new Pen(T.LineCol, 1.25f)) g.DrawLines(pen, pts);
        if (st.ShowKernel && st.KernelRatio > 0)
        {
            // 单核内核时间 = 该核利用率 × 内核占比
            var kp = new PointF[series.Length];
            for (int i = 0; i < series.Length; i++) kp[i] = pts[i];
            if (st.KernelRatio < 0.999)
            {
                for (int i = 0; i < kp.Length; i++)
                {
                    float baseY = r.Bottom - 1, top = pts[i].Y;
                    kp[i] = new PointF(pts[i].X, baseY - (baseY - top) * (float)st.KernelRatio);
                }
            }
            var old = g.Clip;
            using (var reg = new Region(new Rectangle(r.X + 1, r.Y, r.Width - 2, r.Height - 1)))
            {
                g.Clip = reg;
                DrawKernelPoints(g, r, kp);
                g.Clip = old;
            }
        }
        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    // 图形摘要视图：把全部逻辑处理器曲线叠加到同一张图上
    private void DrawSummary(Graphics g, Rectangle r, CpuState st)
    {
        DrawCellFrame(g, r);
        var old = g.Clip;
        using (var reg = new Region(new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2)))
        {
            g.Clip = reg;
            using (var pen = new Pen(Color.FromArgb(150, T.LineCol), 1.0f))
            {
                for (int i = 0; i < st.CoreSeries.Length; i++)
                {
                    var pts = SeriesPoints(st.CoreSeries[i], r);
                    if (pts.Length >= 2) g.DrawLines(pen, pts);
                }
            }
            if (st.ShowKernel && st.KernelSeries.Count >= 2)
            {
                var kp = SeriesPoints(st.KernelSeries, r);
                var poly = new PointF[kp.Length + 2];
                Array.Copy(kp, poly, kp.Length);
                poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
                poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
                using var br = new SolidBrush(T.Dark ? Color.FromArgb(75, 190, 190, 190) : Color.FromArgb(55, 70, 70, 70));
                g.FillPolygon(br, poly);
            }
            g.Clip = old;
        }
        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    private void RightRow(Graphics g, int y, string label, string value, float lxDipped = 439.5f, float vxDipped = 513.8f)
    {
        int lx = T.P(lxDipped);
        DrawText(g, label, _fLabelL, _fLabelC, T.Sub, lx, T.P(y) + T.P(1));
        int vx = Math.Max(T.P(vxDipped), lx + (int)Math.Ceiling(MeasureRuns(g, label, _fLabelL, _fLabelC)) + T.P(8));
        int vy = T.HasCjk(value) ? T.P(y) : T.P(y) - T.P(1);
        DrawText(g, value, _fValueL, _fValueC, T.Text, vx, vy);
    }

    private void DrawStackedInfoRows(Graphics g, int x, float startYDip, IReadOnlyList<(string Label, string Value)> rows)
    {
        float labelW = 0;
        foreach (var r in rows) labelW = Math.Max(labelW, MeasureRuns(g, r.Label, _fLabelL, _fLabelC));
        int vx = x + (int)Math.Ceiling(labelW) + T.P(10);
        for (int i = 0; i < rows.Count; i++)
        {
            float y = startYDip + i * 19f;
            DrawText(g, rows[i].Label, _fLabelL, _fLabelC, T.Sub, x, T.P(y) + T.P(1));
            DrawText(g, rows[i].Value, _fValueL, _fValueC, T.Text, vx,
                T.P(y) - (T.HasCjk(rows[i].Value) ? 0 : T.P(1)));
        }
        _detailContentHDip = Math.Max(_detailContentHDip, startYDip + rows.Count * 19f + 24f);
    }

    private void DrawCpuInfo(Graphics g, Device d)
    {
        var cpu = CpuAt(d.Ref);
        int ci = Math.Clamp(d.Ref, 0, CpuLoad.Length - 1);
        double load = CpuLoad[ci], ghz = CpuGhz[Math.Clamp(d.Ref, 0, CpuGhz.Length - 1)];
        int c1 = T.P(235), c2 = T.P(291), c3 = T.P(358);
        DrawText(g, "利用率", _fLabelL, _fLabelC, T.Sub, c1, T.P(516));
        DrawText(g, "速度", _fLabelL, _fLabelC, T.Sub, c2, T.P(516));
        DrawText(g, $"{load:0}%", _fBigL, _fBigC, T.Text, c1, T.P(527));
        DrawText(g, $"{ghz:0.00} GHz", _fBigL, _fBigC, T.Text, c2, T.P(527));

        DrawText(g, "进程", _fLabelL, _fLabelC, T.Sub, c1, T.P(565));
        DrawText(g, "线程", _fLabelL, _fLabelC, T.Sub, c2, T.P(565));
        DrawText(g, "句柄", _fLabelL, _fLabelC, T.Sub, c3, T.P(565));
        DrawText(g, $"{Proc:0}", _fBigL, _fBigC, T.Text, c1, T.P(577));
        DrawText(g, $"{Threads:0}", _fBigL, _fBigC, T.Text, c2, T.P(577));
        DrawText(g, $"{Handles:0}", _fBigL, _fBigC, T.Text, c3, T.P(577));

        DrawText(g, "正常运行时间", _fLabelL, _fLabelC, T.Sub, c1, T.P(613));
        DrawText(g, P.UptimeText(), _fBigL, _fBigC, T.Text, c1, T.P(625));

        var rows = new (string Label, string Value)[]
        {
            ("基准速度:", $"{cpu.BaseGhz:0.00} GHz"),
            ("插槽:", $"{cpu.Socket}"),
            ("内核:", $"{cpu.Cores}"),
            ("逻辑处理器:", $"{cpu.Threads}"),
            ("虚拟化:", cpu.Virtualization),
            ("L1 缓存:", cpu.L1),
            ("L2 缓存:", cpu.L2),
            ("L3 缓存:", cpu.L3)
        };

        // 左侧大数值变宽时，右侧信息列整体右移避开；窗口太窄放不下时改为下方排布
        float leftEnd = Math.Max(
            Math.Max(c1 + MeasureRuns(g, $"{Proc:0}", _fBigL, _fBigC), c2 + MeasureRuns(g, $"{Threads:0}", _fBigL, _fBigC)),
            c3 + MeasureRuns(g, $"{Handles:0}", _fBigL, _fBigC));
        leftEnd = Math.Max(leftEnd, Math.Max(c1 + MeasureRuns(g, $"{load:0}%", _fBigL, _fBigC),
            Math.Max(c2 + MeasureRuns(g, $"{ghz:0.00} GHz", _fBigL, _fBigC), c1 + MeasureRuns(g, P.UptimeText(), _fBigL, _fBigC))));
        float maxLabelW = 0, maxValueW = 0;
        foreach (var (label, value) in rows)
        {
            maxLabelW = Math.Max(maxLabelW, MeasureRuns(g, label, _fLabelL, _fLabelC));
            maxValueW = Math.Max(maxValueW, MeasureRuns(g, value, _fValueL, _fValueC));
        }
        int rightLimit = Width - T.P(24);
        bool stack = IsNarrowDetail ||
            leftEnd + T.P(16) + maxLabelW + T.P(8) + maxValueW > rightLimit - T.P(4);
        if (stack)
        {
            DrawStackedInfoRows(g, c1, 674f, rows);
        }
        else
        {
            int lx = Math.Max(T.P(439.5f), (int)Math.Ceiling(leftEnd) + T.P(16));
            int vx = Math.Max(T.P(513.8f), lx + (int)Math.Ceiling(maxLabelW) + T.P(8));
            float lxDipped = lx / T.Scale, vxDipped = vx / T.Scale;
            for (int i = 0; i < rows.Length; i++)
                RightRow(g, 515 + i * 19, rows[i].Label, rows[i].Value, lxDipped, vxDipped);
        }
    }

    private static string NetScaleText(NetSpec n) => $"{n.MaxMbps:0.#} Mbps";

    private static string PoolText(double gb) => gb < 0.9995 ? $"{gb * 1024:0} MB" : $"{gb:0.0} GB";

    // 内存组合条（取自真机截图：1px 蓝色边框 + 已用浅蓝填充 + 压缩细条 + 右侧双线）
    private void DrawMemComposition(Graphics g, int dx, int right)
    {
        DrawText(g, "内存组合", _fCapL, _fCapC, T.Sub, dx - T.P(2), T.P(436));
        int y = T.P(453.6f), h = T.P(51.2f), x = dx, w = right - dx;
        var blue = T.ChartLine(Color.FromArgb(9, 91, 222));
        var fill = T.ChartFill(Color.FromArgb(201, 225, 255));
        double tot = Math.Max(0.1, P.Mem.TotalGb);
        double usedFrac = Clamp(MemUsed / tot, 0, 1);
        int innerL = x + 1, innerR = x + w - 6;          // 右侧 5px 双线留白
        int innerW = Math.Max(1, innerR - innerL);
        int usedW = Math.Max(0, (int)Math.Round(innerW * usedFrac));
        using (var br = new SolidBrush(fill))
        {
            g.FillRectangle(br, new Rectangle(innerL, y + 1, usedW, h - 2));
            int compW = Math.Max(T.P(4), (int)Math.Round(innerW * 0.008));
            g.FillRectangle(br, new Rectangle(innerL + usedW + 1, y + 1, Math.Min(compW, innerW - usedW - 2), h - 2));
        }
        using var pen = new Pen(blue, 1);
        g.DrawRectangle(pen, x, y, w - 1, h - 1);
        g.DrawLine(pen, innerL + usedW, y + 1, innerL + usedW, y + h - 2);
        int compX = innerL + usedW + 1 + Math.Max(T.P(4), (int)Math.Round(innerW * 0.008)) + 1;
        if (compX < innerR) g.DrawLine(pen, compX, y + 1, compX, y + h - 2);
        g.DrawLine(pen, innerR + 1, y + 1, innerR + 1, y + h - 2);
    }

    // 内存详情栏使用过渡中的基准/缓存/压缩/提交值，避免切换场景瞬间出现缓存大于总容量之类的跳变
    private void GetMemView(out double baseUsed, out double cached, out double compressed, out double committed, out double commitLimit)
    {
        var tr = _rangeTransition;
        if (tr != null)
        {
            double raw = Math.Min(1.0, Math.Max(0.0, tr.Step / (double)ScenarioTicks));
            double s = raw * raw * (3.0 - 2.0 * raw);
            baseUsed = BL(tr.From.MemBaseUsed, tr.To.MemBaseUsed, s);
            cached = BL(tr.From.MemCached, tr.To.MemCached, s);
            compressed = BL(tr.From.MemCompressed, tr.To.MemCompressed, s);
            committed = BL(tr.From.MemCommitted, tr.To.MemCommitted, s);
            commitLimit = BL(tr.From.MemCommitLimit, tr.To.MemCommitLimit, s);
            return;
        }
        baseUsed = P.Mem.UsedGb; cached = P.Mem.CachedGb; compressed = P.Mem.CompressedGb;
        committed = P.Mem.CommittedGb; commitLimit = P.Mem.CommitLimitGb;
    }

    private void DrawMemInfo(Graphics g, Device d, int rightLimit)
    {
        int c1 = T.P(235);
        int gap = T.P(18), pad = T.P(4);
        int l1 = 534, v1 = 552, l2 = 583, v2 = 601, l3 = 632, v3 = 650;
        GetMemView(out double baseUsed, out double cachedBase, out double compressedBase, out double committedBase, out double commitLimitBase);
        baseUsed = Math.Max(0.1, baseUsed);
        double factor = MemUsed / baseUsed;
        double compressed = Math.Min(MemUsed, Math.Max(0, compressedBase * factor));
        double avail = Math.Max(0, P.Mem.TotalGb - MemUsed - 0.1);
        double cached = Math.Max(0, cachedBase * factor);
        double commit = committedBase * factor;

        string usedText = $"{MemUsed:0.0} GB ({compressed:0.0} GB)";
        string availText = $"{avail:0.0} GB";
        string commitText = $"{commit:0.0}/{commitLimitBase:0.0} GB";
        string cachedText = $"{cached:0.0} GB";
        string pagedText = PoolText(PagedPool);
        string nonPagedText = PoolText(NonPagedPool);

        const string usedLabel = "使用中(已压缩)", availLabel = "可用";
        const string commitLabel = "已提交", cachedLabel = "已缓存";
        const string pagedLabel = "分页缓冲池", nonPagedLabel = "非分页缓冲池";
        var rightRows = new[]
        {
            ("速度:", $"{P.Mem.SpeedMhz} MT/秒"),
            ("已使用的插槽:", $"{P.Mem.SlotsUsed}/{P.Mem.Slots}"),
            ("外形规格:", P.Mem.FormFactor),
            ("为硬件保留的内存:", P.Mem.HardwareReserved)
        };

        bool narrow = IsNarrowDetail;
        Font bigL = _fBigL, bigC = _fBigC;
        Font? tmpL = null, tmpC = null;
        int c2 = 0, c2b = 0, c2c = 0, xRight = 0;
        float maxRightLabel = 0, rightBlockW = 0;

        void MeasureLayout()
        {
            float W(string s, Font l, Font c) => MeasureRuns(g, s, l, c);
            float row1Left = Math.Max(W(usedLabel, _fLabelL, _fLabelC), W(usedText, bigL, bigC)) + pad;
            float row2Left = Math.Max(W(commitLabel, _fLabelL, _fLabelC), W(commitText, bigL, bigC)) + pad;
            float row3Left = Math.Max(W(pagedLabel, _fLabelL, _fLabelC), W(pagedText, bigL, bigC)) + pad;
            float row1Right = Math.Max(W(availLabel, _fLabelL, _fLabelC), W(availText, bigL, bigC)) + pad;
            float row2Right = Math.Max(W(cachedLabel, _fLabelL, _fLabelC), W(cachedText, bigL, bigC)) + pad;
            float row3Right = Math.Max(W(nonPagedLabel, _fLabelL, _fLabelC), W(nonPagedText, bigL, bigC)) + pad;

            c2 = Math.Max(T.P(414f), c1 + (int)Math.Ceiling(row1Left) + gap);
            c2b = Math.Max(T.P(382f), c1 + (int)Math.Ceiling(row2Left) + gap);
            c2c = Math.Max(T.P(332f), c1 + (int)Math.Ceiling(row3Left) + gap);
            xRight = Math.Max(T.P(501f), Math.Max(
                c2 + (int)Math.Ceiling(row1Right) + gap,
                Math.Max(c2b + (int)Math.Ceiling(row2Right) + gap,
                         c2c + (int)Math.Ceiling(row3Right) + gap)));

            maxRightLabel = 0; rightBlockW = 0;
            foreach (var (label, value) in rightRows)
            {
                float lw = W(label, _fLabelL, _fLabelC);
                float vw = W(value, _fValueL, _fValueC);
                if (lw > maxRightLabel) maxRightLabel = lw;
                float rowW = lw + T.P(8) + vw;
                if (rowW > rightBlockW) rightBlockW = rowW;
            }
            if (narrow) rightBlockW = 0;
        }

        MeasureLayout();
        // 极端数值仍超出右边界时，仅缩小大数值字号（标签和右栏保持真机字号）
        if (xRight + rightBlockW > rightLimit - T.P(4f))
        {
            tmpL = T.Make(T.FamLatinSemi, 18f); tmpC = T.Make(T.FamCjk, 18f, FontStyle.Bold);
            bigL = tmpL; bigC = tmpC;
            MeasureLayout();
        }
        if (xRight + rightBlockW > rightLimit - T.P(4f))
        {
            tmpL?.Dispose(); tmpC?.Dispose();
            tmpL = T.Make(T.FamLatinSemi, 15f); tmpC = T.Make(T.FamCjk, 15f, FontStyle.Bold);
            bigL = tmpL; bigC = tmpC;
            MeasureLayout();
        }

        try
        {
            DrawText(g, usedLabel, _fLabelL, _fLabelC, T.Sub, c1, T.P(l1));
            DrawText(g, availLabel, _fLabelL, _fLabelC, T.Sub, c2, T.P(l1));
            DrawText(g, usedText, bigL, bigC, T.Text, c1, T.P(v1));
            DrawText(g, availText, bigL, bigC, T.Text, c2, T.P(v1));

            DrawText(g, commitLabel, _fLabelL, _fLabelC, T.Sub, c1, T.P(l2));
            DrawText(g, cachedLabel, _fLabelL, _fLabelC, T.Sub, c2b, T.P(l2));
            DrawText(g, commitText, bigL, bigC, T.Text, c1, T.P(v2));
            DrawText(g, cachedText, bigL, bigC, T.Text, c2b, T.P(v2));

            DrawText(g, pagedLabel, _fLabelL, _fLabelC, T.Sub, c1, T.P(l3));
            DrawText(g, nonPagedLabel, _fLabelL, _fLabelC, T.Sub, c2c, T.P(l3));
            DrawText(g, pagedText, bigL, bigC, T.Text, c1, T.P(v3));
            DrawText(g, nonPagedText, bigL, bigC, T.Text, c2c, T.P(v3));

            if (narrow)
            {
                DrawStackedInfoRows(g, c1, 692f, rightRows);
            }
            else
            {
                int vy = 534;
                int rightValX = xRight + (int)Math.Ceiling(maxRightLabel) + T.P(8);
                foreach (var (label, value) in rightRows)
                {
                    DrawText(g, label, _fLabelL, _fLabelC, T.Sub, xRight, T.P(vy) + T.P(1));
                    DrawText(g, value, _fValueL, _fValueC, T.Text, rightValX, T.P(vy) - (T.HasCjk(value) ? 0 : T.P(1)));
                    vy += 19;
                }
            }
        }
        finally
        {
            tmpL?.Dispose(); tmpC?.Dispose();
        }
    }

    // ---- 磁盘传输速率量程：与真机一致的阶梯（KB：10…800；MB/GB/TB：1/1.5/2/2.5/3/4/5/6/8） ----
    private static readonly double[] NiceKb = { 10, 15, 20, 25, 30, 40, 50, 60, 80, 100, 150, 200, 250, 300, 400, 500, 600, 800 };
    private static readonly double[] NiceBig = { 1, 1.5, 2, 2.5, 3, 4, 5, 6, 8 };
    private static double NiceScaleKbps(double kbps)
    {
        if (kbps <= 10) return 10;
        if (kbps <= 800)
        {
            foreach (var v in NiceKb) if (v >= kbps) return v;
        }
        double unit = 1024; // MB/秒
        for (int n = 0; n < 4; n++)
        {
            double x = kbps / unit;
            if (x <= 1000)
            {
                foreach (var m in NiceBig) { double v = m * unit; if (v >= kbps) return v; }
                return 10 * unit;
            }
            unit *= 1024;
        }
        return kbps;
    }

    private double DiskScaleKbps(DiskSpec d)
    {
        // 量程留 1.5 倍余量，峰值横线落在图高约 52%~70% 处（真机 7/10、200/500 的比例）
        double peak = Math.Max(d.ReadHi, d.WriteHi);
        return NiceScaleKbps(Math.Max(10, peak * 1.5));
    }

    // 真机磁盘容量显示：>=100 取整（698 GB / 465 GB），<100 保留一位小数（64.0 GB / 4.5 TB）
    public static string SizeText(double gb)
    {
        if (gb <= 0) return "0 GB";
        if (gb >= 1024)
        {
            double tb = gb / 1024.0;
            return (tb >= 100 ? Math.Floor(tb).ToString("0") : tb.ToString("0.0")) + " TB";
        }
        return (gb >= 100 ? Math.Floor(gb).ToString("0") : gb.ToString("0.0")) + " GB";
    }

    // 真机速度显示：519 MB/秒、8.4 MB/秒、197 MB/秒、0 KB/秒；量程标签：500 MB/秒、1 GB/秒
    public static string SpeedText(double kbps)
    {
        if (kbps < 0.05) return "0 KB/秒";
        if (kbps >= 1048576) return NumShort(kbps / 1048576) + " GB/秒";
        if (kbps >= 1024) return NumShort(kbps / 1024) + " MB/秒";
        return NumShort(kbps) + " KB/秒";
    }

    private static string NumShort(double v)
    {
        if (v >= 100) return Math.Floor(v).ToString("0");
        if (Math.Abs(v - Math.Round(v)) < 0.04) return Math.Round(v).ToString("0");
        return v.ToString("0.0");
    }

    private static string ScaleText(double kbps)
    {
        if (kbps >= 1048576) return NumShort(kbps / 1048576) + " GB/秒";
        if (kbps >= 1024) return NumShort(kbps / 1024) + " MB/秒";
        return NumShort(kbps) + " KB/秒";
    }

    private static string RespText(double ms) => ms < 0.05 ? "0 毫秒" : $"{ms:0.0} 毫秒";

    private void DrawDiskRateChart(Graphics g, Device d, Rectangle r, double peakFrac, double peakKbps)
    {
        using (var bg = new SolidBrush(T.Card)) g.FillRectangle(bg, r);
        using (var pen = new Pen(T.Grid, 1))
        {
            for (int i = 1; i < 19; i++)
            {
                int x = r.X + (int)(r.Width * i / 19.0);
                g.DrawLine(pen, x, r.Y + 1, x, r.Bottom - 1);
            }
            for (int i = 1; i < 10; i++)
            {
                int y = r.Y + (int)(r.Height * i / 10.0);
                g.DrawLine(pen, r.X + 1, y, r.Right - 1, y);
            }
        }

        DrawDiskSeries(g, d.Series2, r, T.ChartLine(d.Line), 1.3f, DashStyle.Solid);
        DrawDiskSeries(g, d.Series3, r, T.ChartLine(d.Line), 1.1f, DashStyle.Dash);

        if (peakKbps > 0)
        {
            float frac = (float)Clamp(peakFrac, 0.05, 0.95);
            int py = r.Bottom - 1 - (int)Math.Round(frac * (r.Height - 2));
            using (var pen = new Pen(T.ChartLine(d.Line), 1.1f)) g.DrawLine(pen, r.X + 1, py, r.Right - 1, py);
            string txt = SpeedText(peakKbps);
            int ty = py - T.P(15);
            if (ty < r.Y + T.P(2)) ty = py + T.P(2);
            DrawRightText(g, txt, _fCapL, _fCapC, T.Sub, r.Right - T.P(8), ty);
        }

        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    private static void DrawDiskSeries(Graphics g, List<float> series, Rectangle r, Color c, float width, DashStyle dash)
    {
        if (series.Count < 2) return;
        var pts = SeriesPoints(series, r);
        var old = g.Clip;
        using (var reg = new Region(new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2)))
        {
            g.Clip = reg;
            using var pen = new Pen(c, width) { DashStyle = dash, DashCap = DashCap.Round };
            g.DrawLines(pen, pts);
            g.Clip = old;
        }
    }

    // 磁盘详情页（按真机 24H2 布局）：活动时间大图 + 磁盘传输速率小图 + 2×2 统计 + 右侧 5 行信息
    private void DrawDiskDetail(Graphics g, Device d, int dx, int right)
    {
        var disk = DiskAt(d);
        double load = DiskLoad[Math.Min(d.Ref, DiskLoad.Length - 1)];
        double resp = DiskResp[Math.Min(d.Ref, DiskResp.Length - 1)];
        double read = DiskRead[Math.Min(d.Ref, DiskRead.Length - 1)];
        double write = DiskWrite[Math.Min(d.Ref, DiskWrite.Length - 1)];
        double scale = DiskScaleKbps(disk);
        double peak = Math.Max(disk.ReadHi, disk.WriteHi);

        // 图 1：活动时间
        DrawText(g, "活动时间", _fCapL, _fCapC, T.Sub, dx - T.P(2), T.P(55));
        DrawRightText(g, "100%", _fCapL, _fCapC, T.Sub, right, T.P(55));
        var chart1 = new Rectangle(dx, T.P(73), right - dx, T.P(445) - T.P(73));
        DrawChart(g, d, chart1);
        float axis1 = 445 + 10.5f;
        DrawText(g, "60 秒", _fAxisL, _fAxisC, T.Sub, dx, T.P(axis1));
        DrawRightText(g, "0", _fAxisL, _fAxisC, T.Sub, right, T.P(axis1));

        // 图 2：磁盘传输速率（实线=读取，虚线=写入，水平线=峰值）
        DrawText(g, "磁盘传输速率", _fCapL, _fCapC, T.Sub, dx - T.P(2), T.P(472));
        DrawRightText(g, ScaleText(scale), _fCapL, _fCapC, T.Sub, right, T.P(472));
        var chart2 = new Rectangle(dx, T.P(490), right - dx, T.P(550) - T.P(490));
        DrawDiskRateChart(g, d, chart2, peak / scale, peak);
        float axis2 = 550 + 10.5f;
        DrawText(g, "60 秒", _fAxisL, _fAxisC, T.Sub, dx, T.P(axis2));
        DrawRightText(g, "0", _fAxisL, _fAxisC, T.Sub, right, T.P(axis2));

        // 左侧统计：第一行 活动时间 / 平均响应时间，第二行 读取速度 / 写入速度
        // 横向位置按真机 1122 参考图比例换算（图表宽 W）：第二列 12.8%W，写入条 14.5%W，右栏标签 34.3%W，值 46.4%W
        double W = right - dx;
        string loadText = $"{load:0}%", respText = RespText(resp);
        string readText = SpeedText(read), writeText = SpeedText(write);
        if (IsNarrowDetail)
        {
            // 窄窗口：统计按内容宽度排两列，右栏信息整体移到下方，避免列间文字互相压住
            int c1n = dx;
            float col1W = Math.Max(MeasureRuns(g, "活动时间", _fLabelL, _fLabelC), MeasureRuns(g, loadText, _fBigL, _fBigC));
            int c2n = c1n + (int)Math.Ceiling(col1W) + T.P(24);
            DrawText(g, "活动时间", _fLabelL, _fLabelC, T.Sub, c1n, T.P(583));
            DrawText(g, "平均响应时间", _fLabelL, _fLabelC, T.Sub, c2n, T.P(583));
            DrawText(g, loadText, _fBigL, _fBigC, T.Text, c1n, T.P(601));
            DrawText(g, respText, _fBigL, _fBigC, T.Text, c2n, T.P(601));

            int rTextX = c1n + T.P(9);
            float readW = Math.Max(MeasureRuns(g, "读取速度", _fLabelL, _fLabelC), MeasureRuns(g, readText, _fBigL, _fBigC));
            int barWrite2 = c1n + (int)Math.Ceiling(T.P(9) + readW + T.P(22));
            int wTextX = barWrite2 + T.P(9);
            using (var br = new SolidBrush(T.ChartLine(d.Line)))
                g.FillRectangle(br, new Rectangle(c1n, T.P(629), Math.Max(2, T.P(1.6f)), T.P(52)));
            using (var pen = new Pen(T.ChartLine(d.Line), T.Q(1.6f)) { DashStyle = DashStyle.Dash, DashCap = DashCap.Round })
                g.DrawLine(pen, barWrite2 + T.P(0.8f), T.P(630), barWrite2 + T.P(0.8f), T.P(680));
            DrawText(g, "读取速度", _fLabelL, _fLabelC, T.Sub, rTextX, T.P(632));
            DrawText(g, "写入速度", _fLabelL, _fLabelC, T.Sub, wTextX, T.P(632));
            DrawText(g, readText, _fBigL, _fBigC, T.Text, rTextX, T.P(650));
            DrawText(g, writeText, _fBigL, _fBigC, T.Text, wTextX, T.P(650));

            DrawStackedInfoRows(g, dx, 692f, new[]
            {
                ("容量:", SizeText(disk.CapacityGb)),
                ("已格式化:", SizeText(disk.FormattedEffective)),
                ("系统磁盘:", disk.IsSystem ? "是" : "否"),
                ("页面文件:", disk.HasPageFile ? "是" : "否"),
                ("类型:", disk.Type)
            });
        }
        else
        {
            int c1 = dx, c2 = dx + (int)Math.Round(0.128 * W);
            int barRead = dx, r2c1 = dx + T.P(9);
            int barWrite = dx + (int)Math.Round(0.145 * W), r2c2 = barWrite + T.P(9);
            DrawText(g, "活动时间", _fLabelL, _fLabelC, T.Sub, c1, T.P(583));
            DrawText(g, "平均响应时间", _fLabelL, _fLabelC, T.Sub, c2, T.P(583));
            DrawText(g, loadText, _fBigL, _fBigC, T.Text, c1, T.P(601));
            DrawText(g, respText, _fBigL, _fBigC, T.Text, c2, T.P(601));

            using (var br = new SolidBrush(T.ChartLine(d.Line)))
                g.FillRectangle(br, new Rectangle(barRead, T.P(629), Math.Max(2, T.P(1.6f)), T.P(52)));
            using (var pen = new Pen(T.ChartLine(d.Line), T.Q(1.6f)) { DashStyle = DashStyle.Dash, DashCap = DashCap.Round })
                g.DrawLine(pen, barWrite + T.P(0.8f), T.P(630), barWrite + T.P(0.8f), T.P(680));
            DrawText(g, "读取速度", _fLabelL, _fLabelC, T.Sub, r2c1, T.P(632));
            DrawText(g, "写入速度", _fLabelL, _fLabelC, T.Sub, r2c2, T.P(632));
            DrawText(g, readText, _fBigL, _fBigC, T.Text, r2c1, T.P(650));
            DrawText(g, writeText, _fBigL, _fBigC, T.Text, r2c2, T.P(650));

            // 右侧 5 行信息
            // RightRow 接收 DIP；dx/right/W 是像素，需除以缩放系数换算回 DIP
            // 真机 24H2 磁盘页右栏位于图表右半区（旧版全窗参考 61%/69% 窗口宽，24H2 实拍 71%/79%）
            float lxDipped = (dx + (float)(0.48 * W)) / T.Scale;
            float vxDipped = (dx + (float)(0.61 * W)) / T.Scale;
            RightRow(g, 583, "容量:", SizeText(disk.CapacityGb), lxDipped, vxDipped);
            RightRow(g, 602, "已格式化:", SizeText(disk.FormattedEffective), lxDipped, vxDipped);
            RightRow(g, 621, "系统磁盘:", disk.IsSystem ? "是" : "否", lxDipped, vxDipped);
            RightRow(g, 640, "页面文件:", disk.HasPageFile ? "是" : "否", lxDipped, vxDipped);
            RightRow(g, 659, "类型:", disk.Type, lxDipped, vxDipped);
        }
    }

    // 网络吞吐量图：接收实线+粉色填充，发送虚线；右侧为窗口峰值线标注
    private void DrawNetChart(Graphics g, Device d, Rectangle r, NetSpec n)
    {
        using (var bg = new SolidBrush(T.Card)) g.FillRectangle(bg, r);
        using (var pen = new Pen(T.Grid, 1))
        {
            for (int i = 1; i < 19; i++)
            {
                int x = r.X + (int)(r.Width * i / 19.0);
                g.DrawLine(pen, x, r.Y + 1, x, r.Bottom - 1);
            }
            for (int i = 1; i < 10; i++)
            {
                int y = r.Y + (int)(r.Height * i / 10.0);
                g.DrawLine(pen, r.X + 1, y, r.Right - 1, y);
            }
        }

        if (d.Series.Count >= 2)
        {
            var pts = new PointF[d.Series.Count];
            float step = (r.Width - 2) / (float)(d.Series.Count - 1);
            for (int i = 0; i < d.Series.Count; i++)
                pts[i] = new PointF(r.X + 1 + i * step, r.Bottom - 1 - d.Series[i] * (r.Height - 2));
            using (var br = new SolidBrush(T.ChartFill(d.Fill)))
            {
                var poly = new PointF[pts.Length + 2];
                Array.Copy(pts, poly, pts.Length);
                poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
                poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
                g.FillPolygon(br, poly);
            }
            using (var pen = new Pen(T.ChartLine(d.Line), 1.5f)) g.DrawLines(pen, pts);
            if (d.Series2.Count >= 2)
            {
                var p2 = new PointF[d.Series2.Count];
                for (int i = 0; i < d.Series2.Count; i++)
                    p2[i] = new PointF(r.X + 1 + i * step, r.Bottom - 1 - d.Series2[i] * (r.Height - 2));
                using var pen2 = new Pen(T.ChartLine(d.Line), 1.2f) { DashStyle = DashStyle.Dash };
                g.DrawLines(pen2, p2);
            }
        }

        // 峰值参考线与读数
        if (n.Active && n.PeakMbps > 0 && n.MaxMbps > 0)
        {
            float frac = (float)Clamp(n.PeakMbps / n.MaxMbps, 0.02, 0.98);
            int py = r.Bottom - 1 - (int)Math.Round(frac * (r.Height - 2));
            using (var pen = new Pen(T.ChartLine(d.Line), 1.1f)) g.DrawLine(pen, r.X + 1, py, r.Right - 1, py);
            string txt = $"{n.PeakMbps:0.0} Mbps";
            using var sf = new StringFormat(StringFormat.GenericTypographic);
            var f = _fCapL;
            var size = g.MeasureString(txt, f, int.MaxValue, sf);
            using var br = new SolidBrush(T.Sub);
            g.DrawString(txt, f, br, r.Right - 4 - size.Width, py - T.P(2) - size.Height, sf);
        }

        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    // GPU 详情页：2x2 引擎图 + 专用/共享显存图 + 三列信息
    private void DrawGpuDetail(Graphics g, Device d, int left, int right)
    {
        var gpu = GpuAt(d);
        int gap = T.P(10.4f);
        int colW = Math.Max(10, (right - left - gap) / 2);
        int c1 = left, c2 = left + colW + gap;

        var zeros = new List<float>();
        for (int i = 0; i < 60; i++) zeros.Add(0f);
        double load = GpuLoad[Math.Min(d.Ref, GpuLoad.Length - 1)];

        DrawEngineChart(g, new Rectangle(c1, T.P(79.2f), colW, T.P(108.8f)), d.Series, "3D", $"{load:0}%", d, T.P(59.2f));
        DrawEngineChart(g, new Rectangle(c2, T.P(79.2f), colW, T.P(108.8f)), zeros, "Copy", "0%", d, T.P(59.2f));
        DrawEngineChart(g, new Rectangle(c1, T.P(220f), colW, T.P(108.8f)), zeros, "Video Encode", "0%", d, T.P(199.2f));
        DrawEngineChart(g, new Rectangle(c2, T.P(220f), colW, T.P(108.8f)), zeros, "Video Decode", "0%", d, T.P(199.2f));

        // 专用 / 共享 GPU 内存图
        double memTot = Math.Max(0.1, gpu.MemGb), sharedTot = Math.Max(0.1, gpu.SharedGb);
        double dedUsed = GpuDed[Math.Min(d.Ref, GpuDed.Length - 1)];
        double sharedUsed = GpuShared[Math.Min(d.Ref, GpuShared.Length - 1)];
        DrawText(g, "专用 GPU 内存", _fCapL, _fCapC, T.Sub, left, T.P(345));
        DrawRightText(g, $"{gpu.MemGb:0.0} GB", _fCapL, _fCapC, T.Sub, right, T.P(345));
        var dedRect = new Rectangle(left, T.P(360f), right - left, T.P(66.4f));
        var dedSeries = d.Series4;
        if (dedSeries.Count < 2)
        {
            dedSeries = new List<float>(60);
            float r = (float)Clamp(dedUsed / memTot, 0, 1);
            for (int i = 0; i < 60; i++) dedSeries.Add(r);
        }
        DrawMemGpuChart(g, dedRect, dedSeries, d);

        DrawText(g, "共享 GPU 内存", _fCapL, _fCapC, T.Sub, left, T.P(434.5f));
        DrawRightText(g, $"{gpu.SharedGb:0.0} GB", _fCapL, _fCapC, T.Sub, right, T.P(434.5f));
        var shRect = new Rectangle(left, T.P(450.4f), right - left, T.P(66.4f));
        var shSeries = d.Series5;
        if (shSeries.Count < 2)
        {
            shSeries = new List<float>(60);
            float r = (float)Clamp(sharedUsed / sharedTot, 0, 1);
            for (int i = 0; i < 60; i++) shSeries.Add(r);
        }
        DrawMemGpuChart(g, shRect, shSeries, d);

        // 信息三列：按当前数值实际宽度动态排布，保持大号字体不缩小；后面的列和右侧信息整体右移避开
        int temp = GpuTemp[Math.Min(d.Ref, GpuTemp.Length - 1)];
        string loadText = $"{load:0}%";
        string totalMemText = $"{dedUsed + sharedUsed:0.0}/{memTot + sharedTot:0.0} GB";
        string dedMemText = $"{dedUsed:0.0}/{memTot:0.0} GB";
        string sharedMemText = $"{sharedUsed:0.0}/{sharedTot:0.0} GB";
        string tempText = $"{temp} °C";
        int x1 = T.P(235);
        int colGap = T.P(20);
        float col1W = Math.Max(
            Math.Max(MeasureRuns(g, "利用率", _fLabelL, _fLabelC), MeasureRuns(g, "GPU 内存", _fLabelL, _fLabelC)),
            Math.Max(MeasureRuns(g, loadText, _fBigL, _fBigC), MeasureRuns(g, totalMemText, _fBigL, _fBigC)));
        int x2 = x1 + (int)Math.Ceiling(col1W) + colGap;
        float col2W = Math.Max(
            Math.Max(MeasureRuns(g, "专用 GPU 内存", _fLabelL, _fLabelC), MeasureRuns(g, "共享 GPU 内存", _fLabelL, _fLabelC)),
            Math.Max(MeasureRuns(g, "温度", _fLabelL, _fLabelC),
                Math.Max(MeasureRuns(g, dedMemText, _fBigL, _fBigC),
                    Math.Max(MeasureRuns(g, sharedMemText, _fBigL, _fBigC), MeasureRuns(g, tempText, _fBigL, _fBigC)))));
        int rx = x2 + (int)Math.Ceiling(col2W) + colGap;

        DrawText(g, "利用率", _fLabelL, _fLabelC, T.Sub, x1, T.P(534));
        DrawText(g, loadText, _fBigL, _fBigC, T.Text, x1, T.P(552));
        DrawText(g, "专用 GPU 内存", _fLabelL, _fLabelC, T.Sub, x2, T.P(534));
        DrawText(g, dedMemText, _fBigL, _fBigC, T.Text, x2, T.P(552));

        DrawText(g, "GPU 内存", _fLabelL, _fLabelC, T.Sub, x1, T.P(583));
        DrawText(g, totalMemText, _fBigL, _fBigC, T.Text, x1, T.P(601));
        DrawText(g, "共享 GPU 内存", _fLabelL, _fLabelC, T.Sub, x2, T.P(583));
        DrawText(g, sharedMemText, _fBigL, _fBigC, T.Text, x2, T.P(601));

        DrawText(g, "温度", _fLabelL, _fLabelC, T.Sub, x2, T.P(632));
        DrawText(g, tempText, _fBigL, _fBigC, T.Text, x2, T.P(650));

        var rows = new (int Y, string Label, string Value)[]
        {
            (534, "驱动程序版本:", gpu.Driver),
            (553, "驱动程序日期:", gpu.DriverDate),
            (572, "DirectX 版本:", gpu.DxVersion),
            (591, "物理位置:", gpu.Location),
            (610, "为硬件保留的内存:", gpu.HardwareReserved)
        };
        float labelW = 0, maxValueW = 0;
        foreach (var r in rows)
        {
            labelW = Math.Max(labelW, MeasureRuns(g, r.Label, _fLabelL, _fLabelC));
            maxValueW = Math.Max(maxValueW, MeasureRuns(g, r.Value, _fValueL, _fValueC));
        }
        int vx = rx + (int)Math.Ceiling(labelW) + T.P(10);
        bool stackRight = vx + (int)Math.Ceiling(maxValueW) > right - T.P(2);
        if (stackRight)
        {
            // 窄窗口下右侧硬件信息改为在下方单独排布，避免列被裁切
            float sy = 690f;
            _detailContentHDip = Math.Max(DetailContentHDip, sy + rows.Length * 19f + 24f);
            int svx = x1 + (int)Math.Ceiling(labelW) + T.P(10);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = sy + i * 19f;
                DrawText(g, rows[i].Label, _fLabelL, _fLabelC, T.Sub, x1, T.P(y) + T.P(1));
                DrawText(g, rows[i].Value, _fValueL, _fValueC, T.Text, svx, T.P(y) - (T.HasCjk(rows[i].Value) ? 0 : T.P(1)));
            }
        }
        else
        {
            foreach (var r in rows)
            {
                DrawText(g, r.Label, _fLabelL, _fLabelC, T.Sub, rx, T.P(r.Y) + T.P(1));
                DrawText(g, r.Value, _fValueL, _fValueC, T.Text, vx, T.P(r.Y) - (T.HasCjk(r.Value) ? 0 : T.P(1)));
            }
        }
    }

    
    private void DrawEngineChart(Graphics g, Rectangle r, List<float> series, string title, string pct, Device d, int headerY)
    {
        // 标题行：下拉箭头 + 名称 + 右侧百分比
        int cx = r.X, cy = headerY + T.P(4);
        using (var pen = new Pen(T.Dark ? Color.FromArgb(150, 210, 210, 210) : Color.FromArgb(110, 110, 110), T.Q(1.1f)))
        {
            float s = T.Q(4.2f);
            g.DrawLines(pen, new[] { new PointF(cx, cy), new PointF(cx + s, cy + s), new PointF(cx + 2 * s, cy) });
        }
        DrawText(g, title, _fLabelL, _fLabelC, T.Sub, cx + T.P(11), headerY - T.P(1));
        DrawRightText(g, pct, _fLabelL, _fLabelC, T.Sub, r.Right + T.P(1), headerY - T.P(1));

        DrawCellFrame(g, r);
        bool any = false;
        foreach (var v in series) if (v > 0.0005f) { any = true; break; }
        if (any && series.Count >= 2)
        {
            var pts = SeriesPoints(series, r);
            using (var br = new SolidBrush(T.ChartFill(d.Fill)))
            {
                var poly = new PointF[pts.Length + 2];
                Array.Copy(pts, poly, pts.Length);
                poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
                poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
                g.FillPolygon(br, poly);
            }
            using (var pen = new Pen(T.ChartLine(d.Line), 1.3f)) g.DrawLines(pen, pts);
        }
        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    private void DrawMemGpuChart(Graphics g, Rectangle r, List<float> series, Device d)
    {
        DrawCellFrame(g, r);
        if (series.Count >= 2)
        {
            var pts = SeriesPoints(series, r);
            using (var br = new SolidBrush(T.ChartFill(d.Fill)))
            {
                var poly = new PointF[pts.Length + 2];
                Array.Copy(pts, poly, pts.Length);
                poly[^2] = new PointF(r.Right - 1, r.Bottom - 1);
                poly[^1] = new PointF(r.X + 1, r.Bottom - 1);
                g.FillPolygon(br, poly);
            }
            using (var pen = new Pen(T.ChartLine(d.Line), 1.3f)) g.DrawLines(pen, pts);
        }
        using (var pen = new Pen(T.ThumbBorder, 1)) g.DrawRectangle(pen, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1));
    }

    private void DrawExtraInfo(Graphics g, Device d)
    {
        var e = ExtraAt(d);
        double load = ExtraLoad[Math.Min(d.Ref, ExtraLoad.Length - 1)];
        int c1 = T.P(235), c2 = T.P(291);
        DrawText(g, "利用率", _fLabelL, _fLabelC, T.Sub, c1, T.P(516));
        DrawText(g, "算力", _fLabelL, _fLabelC, T.Sub, c2, T.P(516));
        DrawText(g, $"{load:0}%", _fBigL, _fBigC, T.Text, c1, T.P(527));
        DrawText(g, e.Tops, _fBigL, _fBigC, T.Text, c2, T.P(527));

        if (IsNarrowDetail)
            DrawStackedInfoRows(g, c1, 574f, new[] { ("驱动版本:", e.Driver), ("内存:", e.Memory) });
        else
        {
            RightRow(g, 515, "驱动版本:", e.Driver);
            RightRow(g, 534, "内存:", e.Memory);
        }
    }

    private void DrawNetInfo(Graphics g, Device d)
    {
        var n = NetAt(d);
        int c1 = T.P(235);
        int tx = c1 + T.P(18);
        bool live = n.Active;
        int ni = Math.Clamp(d.Ref, 0, NetSend.Length - 1);
        double send = live ? NetSend[ni] : 0, recv = live ? NetRecv[ni] : 0;
        var line = T.ChartLine(Color.FromArgb(191, 23, 79));

        // 发送：虚线竖条
        using (var pen = new Pen(line, T.Q(1.7f)) { DashStyle = DashStyle.Dot, DashCap = DashCap.Round })
            g.DrawLine(pen, c1 + T.P(1f), T.P(583), c1 + T.P(1f), T.P(623));
        DrawText(g, "发送", _fLabelL, _fLabelC, T.Sub, tx, T.P(583));
        DrawText(g, $"{NetFmt(send)} Kbps", _fNetBigL, _fNetBigC, T.Text, tx, T.P(595));

        // 接收：实线竖条
        using (var br = new SolidBrush(line))
            g.FillRectangle(br, new Rectangle(c1, T.P(636), Math.Max(2, T.P(1.7f)), T.P(41)));
        DrawText(g, "接收", _fLabelL, _fLabelC, T.Sub, tx, T.P(636));
        DrawText(g, $"{NetFmt(recv)} Kbps", _fNetBigL, _fNetBigC, T.Text, tx, T.P(648));

        if (IsNarrowDetail)
        {
            DrawStackedInfoRows(g, c1, 690f, new[]
            {
                ("适配器名称:", n.AdapterName),
                ("连接类型:", n.ConnType),
                ("IPv4 地址:", n.IPv4),
                ("IPv6 地址:", n.IPv6)
            });
        }
        else
        {
            RightRow(g, 583, "适配器名称:", n.AdapterName, 354, 430);
            RightRow(g, 602, "连接类型:", n.ConnType, 354, 430);
            RightRow(g, 622, "IPv4 地址:", n.IPv4, 354, 430);
            RightRow(g, 641, "IPv6 地址:", n.IPv6, 354, 430);
        }
    }

    // WinUI 的字体回退：拉丁/数字用 Segoe UI Variable Text，中文及全角标点回退到 Microsoft YaHei UI。
    // 真机每个字符独立回退（如 “发送: 56.0 接收: 88.0 Kbps” 数字是 Segoe、汉字是雅黑），这里按连续段拆分绘制，
    // 段间用基线对齐（StringFormat.GenericTypographic 不带 GDI+ 的 1/6 em 内边距）。
    private static float Ascent(Font f, Graphics g)
    {
        var fam = f.FontFamily;
        int em = fam.GetEmHeight(f.Style);
        if (em <= 0) return f.GetHeight(g) * 0.8f;
        return f.SizeInPoints * g.DpiY / 72f * fam.GetCellAscent(f.Style) / em;
    }

    private static bool IsCjkChar(char ch) => ch >= 0x2E80;

    private static float MeasureRuns(Graphics g, string text, Font latin, Font cjk)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        using var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces };
        float w = 0; int i = 0;
        while (i < text.Length)
        {
            bool c = IsCjkChar(text[i]); int j = i + 1;
            while (j < text.Length && IsCjkChar(text[j]) == c) j++;
            w += g.MeasureString(text.Substring(i, j - i), c ? cjk : latin, int.MaxValue, sf).Width;
            i = j;
        }
        return w;
    }

    private static void DrawRuns(Graphics g, string text, Font latin, Font cjk, Color color, float x, float y, bool alignRight = false, float right = 0)
    {
        if (string.IsNullOrEmpty(text)) return;
        using var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces };
        using var br = new SolidBrush(color);
        float total = MeasureRuns(g, text, latin, cjk);
        float cx = alignRight ? right - total : x;
        if (!alignRight)
        {
            // 旧坐标按 GDI+ 默认 DrawString 校准（左侧带 1/6 em 内边距），保持墨迹起点不变
            cx += latin.SizeInPoints * g.DpiY / 72f / 6f;
        }
        float baseline = y + Ascent(latin, g);
        int i = 0;
        while (i < text.Length)
        {
            bool c = IsCjkChar(text[i]); int j = i + 1;
            while (j < text.Length && IsCjkChar(text[j]) == c) j++;
            string run = text.Substring(i, j - i);
            var f = c ? cjk : latin;
            g.DrawString(run, f, br, cx, baseline - Ascent(f, g), sf);
            cx += g.MeasureString(run, f, int.MaxValue, sf).Width;
            i = j;
        }
    }

    private static void DrawText(Graphics g, string text, Font latin, Font cjk, Color c, int x, int y)
        => DrawRuns(g, text, latin, cjk, c, x, y);

    private void DrawRightText(Graphics g, string text, Font latin, Font cjk, Color c, int right, int y)
        => DrawRuns(g, text, latin, cjk, c, 0, y, true, right);

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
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
        if (_dragDetailScroll)
        {
            if (!DetailScrollBar(out int trackTop, out int trackH, out int thumbH, out float maxScroll) || trackH <= thumbH)
            {
                _dragDetailScroll = false;
                return;
            }
            float frac = Math.Clamp((e.Y - _dragDetailOffset - trackTop) / (float)(trackH - thumbH), 0f, 1f);
            _detailScroll = SnapDetailScroll(ClampDetailScroll(frac * maxScroll));
            Cursor = Cursors.Default;
            Invalidate();
            return;
        }
        int edge = EdgeAt(e);
        Cursor = edge == 0 || Host == null ? Cursors.Default : Host.CursorForEdge(edge);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!Capture) Cursor = Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            int edge = EdgeAt(e);
            if (edge != 0) { Host!.BeginManualResize(edge); return; }
            if (DetailScrollBar(out int trackTop, out int trackH, out int thumbH, out float maxScroll) &&
                e.X >= Width - T.P(18))
            {
                int ty = trackTop + (int)Math.Round((trackH - thumbH) * (_detailScroll / maxScroll));
                if (e.Y >= ty && e.Y <= ty + thumbH)
                {
                    _dragDetailScroll = true;
                    _dragDetailOffset = e.Y - ty;
                    Capture = true;
                }
                else if (trackH > thumbH)
                {
                    float frac = Math.Clamp((e.Y - trackTop - thumbH / 2f) / (float)(trackH - thumbH), 0f, 1f);
                    _detailScroll = SnapDetailScroll(ClampDetailScroll(frac * maxScroll));
                    Invalidate();
                }
                return;
            }
        }
        int listRight = T.P(ListX + TileW);
        if (e.X >= T.P(2) && e.X < listRight && e.Y >= T.P(TileTop) && e.Y < Height)
        {
            float yDip = TileTop - _scroll;
            for (int i = 0; i < Devices.Count; i++)
            {
                float h = TileHDip(i);
                if (e.Y >= T.P(yDip) && e.Y < T.P(yDip + h))
                {
                    if (Selected != i) Select(i);
                    break;
                }
                yDip += h;
            }
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int listRight = T.P(ListX + TileW + 8);
        float contentH = TileTop * 2 + ContentHDip();
        bool canList = T.P(contentH) > Height;
        bool canDetail = MaxDetailScrollDip() > 0.01f;
        if (e.X <= listRight && canList)
        {
            float maxScroll = Math.Max(0, contentH - ViewHDip);
            _scroll = Math.Max(0, Math.Min(_scroll - Math.Sign(e.Delta) * 24, maxScroll));
            Invalidate();
        }
        else if (canDetail)
        {
            ScrollDetailBy(-Math.Sign(e.Delta) * 48f);
        }
    }

    // ---------------- 图表右键菜单 / 复制 ----------------
    private Rectangle ChartRect
    {
        get
        {
            float bottom = ChartBottom;
            if (Selected >= 0 && Selected < Devices.Count)
            {
                var d = Devices[Selected];
                bottom = d.Kind switch
                {
                    "disk" => 550f,   // 活动时间 + 传输速率两个图表都可右键
                    "gpu" => 518f,    // GPU 引擎图 + 显存图
                    "net" => 551.2f,
                    "mem" => 408.8f,
                    _ => ChartBottom
                };
            }
            return new(T.P(DetailX), T.P(ChartTop) - DetailScrollPx(),
                ChartRight - T.P(DetailX), T.P(bottom) - T.P(ChartTop));
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragDetailScroll && e.Button == MouseButtons.Left)
        {
            _dragDetailScroll = false;
            Capture = false;
            return;
        }
        if (e.Button == MouseButtons.Right && ChartRect.Contains(e.Location))
            ShowChartMenu(PointToScreen(e.Location));
    }

    private void ShowChartMenu(Point screen)
    {
        if (Devices.Count == 0) return;
        var dev = Devices[Selected];
        bool isCpu = dev.Kind == "cpu";
        var cpuSt = isCpu ? CpuStateAt(dev.Ref) : null;
        _lastCpuView = isCpu ? Math.Max(0, dev.Ref) : _lastCpuView;
        var items = new List<ChartMenuItem>();

        // 将图形更改为(H) ▸ 总体利用率(O) / 逻辑处理器(L) / NUMA 节点(N)
        var change = new ChartMenuItem { Text = "将图形更改为(H)", HotKey = 'H', Enabled = isCpu, Sub = new List<ChartMenuItem>() };
        change.Sub.Add(new ChartMenuItem
        {
            Text = "总体利用率(O)", HotKey = 'O', Radio = true, Checked = cpuSt?.Mode == CpuGraph.Overall,
            OnClick = () => { if (cpuSt != null) { cpuSt.Mode = CpuGraph.Overall; Invalidate(); ViewStateChanged?.Invoke(); } }
        });
        change.Sub.Add(new ChartMenuItem
        {
            Text = "逻辑处理器(L)", HotKey = 'L', Radio = true, Checked = cpuSt?.Mode == CpuGraph.Logical,
            OnClick = () => { if (cpuSt != null) { cpuSt.Mode = CpuGraph.Logical; Invalidate(); ViewStateChanged?.Invoke(); } }
        });
        change.Sub.Add(new ChartMenuItem { Text = "NUMA 节点(N)", HotKey = 'N', Radio = true, Enabled = false });
        items.Add(change);
        items.Add(ChartMenuItem.Sep());

        // 显示内核时间(K)
        items.Add(new ChartMenuItem
        {
            Text = "显示内核时间(K)", HotKey = 'K', Enabled = isCpu, Checked = isCpu && cpuSt!.ShowKernel,
            OnClick = () => { if (cpuSt != null) { cpuSt.ShowKernel = !cpuSt.ShowKernel; Invalidate(); ViewStateChanged?.Invoke(); } }
        });
        // 图形摘要视图(W)
        items.Add(new ChartMenuItem
        {
            Text = "图形摘要视图(W)", HotKey = 'W', Enabled = isCpu, Checked = isCpu && cpuSt!.Mode == CpuGraph.Logical && cpuSt.SummaryView,
            OnClick = () =>
            {
                if (cpuSt == null) return;
                if (cpuSt.Mode != CpuGraph.Logical) { cpuSt.Mode = CpuGraph.Logical; cpuSt.SummaryView = true; }
                else cpuSt.SummaryView = !cpuSt.SummaryView;
                Invalidate();
                ViewStateChanged?.Invoke();
            }
        });
        items.Add(ChartMenuItem.Sep());

        // 查看(V) ▸ CPU / 内存 / 磁盘 / 网络 / GPU / NPU
        var view = new ChartMenuItem { Text = "查看(V)", HotKey = 'V', Sub = new List<ChartMenuItem>() };
        void addKind(string kind, string label, char key)
        {
            int idx = Devices.FindIndex(x => x.Kind == kind);
            if (idx < 0) return;
            view.Sub!.Add(new ChartMenuItem
            {
                Text = label, HotKey = key, Radio = true, Checked = dev.Kind == kind && (kind != "disk" && kind != "gpu" && kind != "extra" || Selected == idx),
                OnClick = () => Select(SelectedKindFirst(kind))
            });
        }
        addKind("cpu", "CPU(P)", 'P');
        addKind("mem", "内存(M)", 'M');
        addKind("disk", "磁盘(D)", 'D');
        addKind("net", "网络(N)", 'N');
        addKind("gpu", "GPU(G)", 'G');
        if (Devices.Exists(x => x.Kind == "extra"))
        {
            string k = P.Extras.Count > 0 && !string.IsNullOrWhiteSpace(P.Extras[0].Kind) ? P.Extras[0].Kind.Trim() : "NPU";
            view.Sub!.Add(new ChartMenuItem
            {
                Text = $"{k}(U)", HotKey = 'U', Radio = true, Checked = dev.Kind == "extra",
                OnClick = () => Select(SelectedKindFirst("extra"))
            });
        }
        items.Add(view);
        items.Add(ChartMenuItem.Sep());

        // 复制(C)  Ctrl+C
        items.Add(new ChartMenuItem { Text = "复制(C)", HotKey = 'C', Shortcut = "Ctrl+C", OnClick = CopyInfo });

        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }

    private int SelectedKindFirst(string kind)
    {
        int i = Devices.FindIndex(x => x.Kind == kind);
        return i < 0 ? Selected : i;
    }

    public void CopyInfo()
    {
        if (Devices.Count == 0) return;
        var d = Devices[Selected];
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(d.Title);
        switch (d.Kind)
        {
            case "cpu":
                {
                    var cpu = CpuAt(d.Ref);
                    int ci = Math.Clamp(d.Ref, 0, CpuLoad.Length - 1);
                    sb.AppendLine(cpu.Name);
                    sb.AppendLine($"利用率: {CpuLoad[ci]:0}%");
                    sb.AppendLine($"速度: {CpuGhz[Math.Clamp(d.Ref, 0, CpuGhz.Length - 1)]:0.00} GHz");
                    sb.AppendLine($"进程: {Proc:0}");
                    sb.AppendLine($"线程: {Threads:0}");
                    sb.AppendLine($"句柄: {Handles:0}");
                    sb.AppendLine($"正常运行时间: {P.UptimeText()}");
                    sb.AppendLine($"基准速度: {cpu.BaseGhz:0.00} GHz");
                    sb.AppendLine($"插槽: {cpu.Socket}");
                    sb.AppendLine($"内核: {cpu.Cores}");
                    sb.AppendLine($"逻辑处理器: {cpu.Threads}");
                    sb.AppendLine($"虚拟化: {cpu.Virtualization}");
                    sb.AppendLine($"L1 缓存: {cpu.L1}");
                    sb.AppendLine($"L2 缓存: {cpu.L2}");
                    sb.AppendLine($"L3 缓存: {cpu.L3}");
                    break;
                }
            case "mem":
                {
                    GetMemView(out double baseUsed, out double cachedBase, out double compressedBase, out double committedBase, out double commitLimitBase);
                    baseUsed = Math.Max(0.1, baseUsed);
                    double factor = MemUsed / baseUsed;
                    double avail = Math.Max(0, P.Mem.TotalGb - MemUsed - 0.1);
                    double cached = Math.Max(0, cachedBase * factor);
                    double compressed = Math.Min(MemUsed, Math.Max(0, compressedBase * factor));
                    double commit = committedBase * factor;
                    sb.AppendLine($"{P.Mem.TotalGb:0.0} GB {P.Mem.Type} {P.Mem.SpeedMhz} MT/秒");
                    sb.AppendLine($"使用中: {MemUsed:0.0} GB ({compressed:0.0} GB)");
                    sb.AppendLine($"可用: {avail:0.0} GB");
                    sb.AppendLine($"已提交: {commit:0.0}/{commitLimitBase:0.0} GB");
                    sb.AppendLine($"已缓存: {cached:0.0} GB");
                    sb.AppendLine($"分页缓冲池: {PoolText(PagedPool)}");
                    sb.AppendLine($"非分页缓冲池: {PoolText(NonPagedPool)}");
                    sb.AppendLine($"速度: {P.Mem.SpeedMhz} MT/秒");
                    sb.AppendLine($"已使用的插槽: {P.Mem.SlotsUsed}/{P.Mem.Slots}");
                    sb.AppendLine($"外形规格: {P.Mem.FormFactor}");
                    sb.AppendLine($"为硬件保留的内存: {P.Mem.HardwareReserved}");
                    break;
                }
            case "disk":
                sb.AppendLine(d.Model);
                var dsk = DiskAt(d);
                sb.AppendLine($"活动时间: {DiskLoad[Math.Min(d.Ref, DiskLoad.Length - 1)]:0}%");
                sb.AppendLine($"平均响应时间: {RespText(DiskResp[Math.Min(d.Ref, DiskResp.Length - 1)])}");
                sb.AppendLine($"读取速度: {SpeedText(DiskRead[Math.Min(d.Ref, DiskRead.Length - 1)])}");
                sb.AppendLine($"写入速度: {SpeedText(DiskWrite[Math.Min(d.Ref, DiskWrite.Length - 1)])}");
                sb.AppendLine($"容量: {SizeText(dsk.CapacityGb)}");
                sb.AppendLine($"已格式化: {SizeText(dsk.FormattedEffective)}");
                sb.AppendLine($"系统磁盘: {(dsk.IsSystem ? "是" : "否")}");
                sb.AppendLine($"页面文件: {(dsk.HasPageFile ? "是" : "否")}");
                sb.AppendLine($"类型: {dsk.Type}");
                break;
            case "gpu":
                {
                    var g = GpuAt(d);
                    int gi = Math.Clamp(d.Ref, 0, GpuLoad.Length - 1);
                    sb.AppendLine(g.Name);
                    sb.AppendLine($"利用率: {GpuLoad[gi]:0}%");
                    sb.AppendLine($"GPU 内存: {GpuDed[Math.Clamp(d.Ref, 0, GpuDed.Length - 1)] + GpuShared[Math.Clamp(d.Ref, 0, GpuShared.Length - 1)]:0.0}/{g.MemGb + g.SharedGb:0.0} GB");
                    sb.AppendLine($"专用 GPU 内存: {GpuDed[Math.Clamp(d.Ref, 0, GpuDed.Length - 1)]:0.0} GB");
                    sb.AppendLine($"共享 GPU 内存: {GpuShared[Math.Clamp(d.Ref, 0, GpuShared.Length - 1)]:0.0} GB");
                    sb.AppendLine($"GPU 温度: {GpuTemp[Math.Clamp(d.Ref, 0, GpuTemp.Length - 1)]} °C");
                    sb.AppendLine($"驱动程序版本: {g.Driver}");
                    sb.AppendLine($"驱动程序日期: {g.DriverDate}");
                    sb.AppendLine($"DirectX 版本: {g.DxVersion}");
                    sb.AppendLine($"物理位置: {g.Location}");
                    sb.AppendLine($"硬件保留的内存: {g.HardwareReserved}");
                }
                break;
            case "extra":
                {
                    var ex = ExtraAt(d);
                    sb.AppendLine($"{d.Title}  {ex.Name}");
                    sb.AppendLine($"利用率: {ExtraLoad[Math.Clamp(d.Ref, 0, ExtraLoad.Length - 1)]:0}%");
                    sb.AppendLine($"算力: {ex.Tops}");
                    sb.AppendLine($"驱动程序版本: {ex.Driver}");
                    sb.AppendLine($"显存: {ex.Memory}");
                }
                break;
            case "net":
                {
                    var nn = NetAt(d); int ni = Math.Clamp(d.Ref, 0, NetSend.Length - 1);
                    sb.AppendLine($"适配器名称: {nn.ShortName}");
                    sb.AppendLine($"连接类型: {nn.ConnType}");
                    sb.AppendLine($"发送: {(nn.Active ? NetSend[ni] : 0):0.0} K");
                    sb.AppendLine($"接收: {(nn.Active ? NetRecv[ni] : 0):0.0} K");
                    sb.AppendLine($"IPv4 地址: {(nn.Active ? nn.IPv4 : "")}");
                    sb.AppendLine($"IPv6 地址: {(nn.Active ? nn.IPv6 : "")}");
                }
                break;
            default:
                sb.AppendLine($"发送: 0 K");
                sb.AppendLine($"接收: 0 K");
                break;
        }
        try { Clipboard.SetText(sb.ToString()); } catch { }
    }
}
