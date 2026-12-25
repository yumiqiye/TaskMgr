// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;

namespace TaskMgr;

// 手动填写规格（不再读取任何硬件），浅色，与任务管理器同风格
public class EditDialog : Form
{
    public bool Saved { get; private set; }
    private readonly Profile _p;
    private readonly Panel _host = new();
    private readonly List<(TextBox box, Action<string> apply)> _fields = new();
    private readonly Dictionary<string, Panel> _pages = new();
    private readonly Dictionary<string, FlatBtn> _navButtons = new();
    private readonly Font _fTitle = T.Make(T.FamCjk, 12, FontStyle.Bold);
    private readonly Image? _icoApp = MainForm.Res("app-icon");
    private string _section = "系统";
    private bool _suppressStateSave;

    private const int SideW = 190, TitleH = 48, BottomH = 64;
    private const int PageW = 690;

    public EditDialog(Profile p)
    {
        _p = p;
        Text = "任务管理器 — 系统规格";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1200, 660);
        BackColor = Color.White;
        KeyPreview = true;
        DoubleBuffered = true;
        T.Init(DeviceDpi / 96f);
        _p.NormalizeRanges();

        BuildChrome();
        BuildBody();
        // 下次打开时回到上次关闭时所在的菜单页
        string last = EditorState.Load();
        if (last == "cpu") last = "CPU";
        ShowSection(_pages.ContainsKey(last) ? last : "系统");
    }

    private int S(int dip) => T.P(dip);
    private int SW => ClientSize.Width;
    private int SH => ClientSize.Height;

    private void BuildChrome()
    {
        var left = new Panel { Location = new Point(S(14), S(TitleH + 14)), Size = new Size(S(SideW), SH - S(TitleH + 14 + BottomH + 10)), BackColor = Color.White };
        Controls.Add(left);

        // 顺序按用户标注：运行计数移到最上面；处理器→cpu、内存→运行内存、显示→显卡、扩展设备移除
        var titles = new[] { "运行计数", "系统", "CPU", "运行内存", "存储", "显卡", "网络" };
        int y = 0;
        foreach (var t in titles)
        {
            var b = new FlatBtn
            {
                Text = t,
                LeftAlign = true,
                Borderless = true,
                BackColor = Color.White,
                ForeColor = T.Text,
                Font = T.F(14),
                Location = new Point(S(6), S(y)),
                Size = new Size(S(SideW - 20), S(40))
            };
            b.Click += (_, _) => ShowSection(t);
            left.Controls.Add(b);
            _navButtons[t] = b;
            y += 42;
        }

        _host.Location = new Point(S(SideW + 28), S(TitleH + 14));
        _host.Size = new Size(SW - S(SideW + 28 + 28), SH - S(TitleH + 14 + BottomH + 10));
        _host.AutoScroll = true;
        _host.BackColor = Color.White;
        Controls.Add(_host);

        var bottom = new Panel { Location = new Point(0, SH - S(BottomH)), Size = new Size(SW, S(BottomH)), BackColor = Color.White };
        bottom.Paint += (_, e) => { using var pen = new Pen(T.HeaderLine, 1); e.Graphics.DrawLine(pen, 0, 0, bottom.Width, 0); };
        Controls.Add(bottom);

        var reset = MakeButton("恢复默认", false);
        reset.Location = new Point(S(20), S(16));
        reset.Click += (_, _) => { ApplyDefault(); };
        bottom.Controls.Add(reset);

        var cancel = MakeButton("取消", false);
        cancel.Location = new Point(bottom.Width - S(240), S(16));
        cancel.Click += (_, _) => Close();
        bottom.Controls.Add(cancel);

        var save = MakeButton("保存并应用", true);
        save.Location = new Point(bottom.Width - S(130), S(16));
        save.Click += (_, _) => { ApplyFields(); Saved = true; Close(); };
        bottom.Controls.Add(save);

        // 版权信息（程序内可见；同时写入 exe 文件属性与关于/源码许可证）
        var copyright = new Label
        {
            Text = "© 2026 yumiqiye · MIT License",
            ForeColor = T.Sub,
            BackColor = Color.White,
            Font = T.F(11),
            AutoSize = true,
            Location = new Point(S(142), S(25))
        };
        bottom.Controls.Add(copyright);
    }

    private FlatBtn MakeButton(string text, bool primary)
    {
        var b = new FlatBtn
        {
            Text = text,
            Primary = primary,
            BackColor = primary ? T.Save : Color.White,
            ForeColor = primary ? Color.White : T.Text,
            Font = T.F(14),
            Size = new Size(S(primary ? 116 : 100), S(34))
        };
        return b;
    }

    private void BuildBody()
    {
        BuildCounts();
        BuildSystem();
        BuildCpu();
        BuildMem();
        BuildDisks();
        BuildGpus();
        BuildNets();
    }

    // ---------------- 通用控件 ----------------
    private Label Caption(Panel parent, string text, int xDip, int yDip)
    {
        var l = new Label { Text = text, ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(S(xDip), S(yDip)) };
        parent.Controls.Add(l);
        return l;
    }

    private void Line(Panel parent, int yDip)
    {
        parent.Controls.Add(new Label { BorderStyle = BorderStyle.Fixed3D, Location = new Point(S(0), S(yDip)), Size = new Size(S(PageW - 20), S(2)) });
    }

    private void BlockHeader(Panel parent, string title, int yDip, Action? onDelete)
    {
        parent.Controls.Add(new Label { Text = title, ForeColor = T.Text, Font = T.F(14, FontStyle.Bold), AutoSize = true, Location = new Point(S(0), S(yDip)) });
        if (onDelete != null)
        {
            var del = MakeButton("删除", false);
            del.Size = new Size(S(64), S(28));
            del.Location = new Point(S(PageW - 70), S(yDip - 3));
            del.Click += (_, _) => onDelete();
            parent.Controls.Add(del);
        }
        Line(parent, yDip + 30);
    }

    // 动态（实时写入 Profile）的输入框
    private TextBox DynBox(Panel parent, string caption, string value, int xDip, int yDip, int wDip, Action<string> changed)
    {
        if (caption.Length > 0) Caption(parent, caption, xDip, yDip);
        var box = new TextBox
        {
            Text = value,
            Font = T.F(14),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White,
            ForeColor = T.Text,
            Location = new Point(S(xDip), S(yDip + 20)),
            Size = new Size(S(wDip), S(26))
        };
        box.TextChanged += (_, _) => changed(box.Text);
        parent.Controls.Add(box);
        return box;
    }

    private CheckBox DynChk(Panel parent, string text, bool value, int xDip, int yDip, Action<bool> changed)
    {
        var c = new CheckBox { Text = text, Checked = value, Font = T.F(13), ForeColor = T.Text, BackColor = Color.White, AutoSize = true, Location = new Point(S(xDip), S(yDip)) };
        c.CheckedChanged += (_, _) => changed(c.Checked);
        parent.Controls.Add(c);
        return c;
    }

    // 范围输入（min ~ max）；live=true 用于动态设备页，live=false 用于系统/内存/计数页（保存时统一应用）
    private void RangePair(Panel parent, int xDip, int yDip, string caption, double min, double max,
        Action<double> setMin, Action<double> setMax, bool live, bool intFmt = false)
    {
        string fmt = intFmt ? "0" : "0.##";
        Caption(parent, caption, xDip, yDip);
        var b1 = new TextBox
        {
            Text = min.ToString(fmt), Font = T.F(14), BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White, ForeColor = T.Text, Location = new Point(S(xDip), S(yDip + 20)), Size = new Size(S(104), S(26))
        };
        parent.Controls.Add(new Label { Text = "~", ForeColor = T.Sub, Font = T.F(14), AutoSize = true, Location = new Point(S(xDip + 108), S(yDip + 25)) });
        var b2 = new TextBox
        {
            Text = max.ToString(fmt), Font = T.F(14), BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White, ForeColor = T.Text, Location = new Point(S(xDip + 126), S(yDip + 20)), Size = new Size(S(104), S(26))
        };
        parent.Controls.Add(b1); parent.Controls.Add(b2);
        if (live)
        {
            b1.TextChanged += (_, _) => { if (double.TryParse(b1.Text.Trim(), out var v)) setMin(intFmt ? Math.Round(v) : v); };
            b2.TextChanged += (_, _) => { if (double.TryParse(b2.Text.Trim(), out var v)) setMax(intFmt ? Math.Round(v) : v); };
        }
        else
        {
            _fields.Add((b1, v => setMin(Math.Round(ParseD(v, min)))));
            _fields.Add((b2, v => setMax(Math.Round(ParseD(v, max)))));
        }
    }

    private TextBox Field(Panel parent, string caption, string value, Action<string> apply, int col, ref int row)
    {
        int x = S(col * 350), y = S(54 + row * 58);
        var lbl = new Label { Text = caption, ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(x, y) };
        var box = new TextBox
        {
            Text = value,
            Font = T.F(14),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White,
            ForeColor = T.Text,
            Location = new Point(x, y + S(20)),
            Size = new Size(S(330), S(26))
        };
        parent.Controls.Add(lbl);
        parent.Controls.Add(box);
        _fields.Add((box, apply));
        return box;
    }

    private Label SectionTitle(Panel parent, string text, ref int row)
    {
        var l = new Label { Text = text, ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, S(row * 58)) };
        parent.Controls.Add(l);
        row++;
        return l;
    }

    // ---------------- 系统 ----------------
    private void BuildSystem()
    {
        var p = NewPage("系统"); int r = 0;
        SectionTitle(p, "系统", ref r);
        int row = 0, col = 0;
        Field(p, "设备名称", _p.DeviceName, v => _p.DeviceName = v, col, ref row); col++;
        Field(p, "制造商", _p.Manufacturer, v => _p.Manufacturer = v, col, ref row);
        row++;
        col = 0; Field(p, "型号", _p.Model, v => _p.Model = v, col, ref row); col++;
        Field(p, "系统类型", _p.SystemType, v => _p.SystemType = v, col, ref row);
        row++; col = 0;
        Field(p, "操作系统", _p.OsName, v => _p.OsName = v, col, ref row); col++;
        Field(p, "版本", _p.OsVersion, v => _p.OsVersion = v, col, ref row);
        row++; col = 0;
        Field(p, "内部版本", _p.OsBuild, v => _p.OsBuild = v, col, ref row); col++;
        Field(p, "处理器", _p.Processor, v => _p.Processor = v, col, ref row);
    }

    // ---------------- 处理器（支持添加多颗 CPU） ----------------
    private void BuildCpu()
    {
        var p = NewPage("CPU");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "CPU", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
            int y = 42;
            for (int i = 0; i < _p.Cpus.Count; i++)
            {
                var cpu = _p.Cpus[i];
                int idx = i;
                BlockHeader(p, i == 0 ? "CPU" : $"CPU {i}", y, _p.Cpus.Count > 1 ? () => { _p.Cpus.RemoveAt(idx); _p.Cpu = _p.Cpus[0]; rebuild(); } : null);
                y += 40;
                DynBox(p, "型号", cpu.Name, 0, y, 660, v => cpu.Name = v);
                y += 58;
                DynBox(p, "核心数", cpu.Cores.ToString(), 0, y, 150, v => cpu.Cores = Math.Max(1, ParseInt(v, cpu.Cores)));
                DynBox(p, "逻辑处理器", cpu.Threads.ToString(), 172, y, 150, v => cpu.Threads = Math.Clamp(ParseInt(v, cpu.Threads), 1, 256));
                DynBox(p, "基准速度 (GHz)", cpu.BaseGhz.ToString("0.00"), 344, y, 150, v => cpu.BaseGhz = ParseD(v, cpu.BaseGhz));
                DynBox(p, "插槽", cpu.Socket.ToString(), 516, y, 144, v => cpu.Socket = ParseInt(v, cpu.Socket));
                y += 58;
                DynBox(p, "虚拟化", cpu.Virtualization, 0, y, 150, v => cpu.Virtualization = v);
                DynBox(p, "L1 缓存", cpu.L1, 172, y, 150, v => cpu.L1 = v);
                DynBox(p, "L2 缓存", cpu.L2, 344, y, 150, v => cpu.L2 = v);
                DyBoxL3(p, cpu, y);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", cpu.LoadLo, cpu.LoadHi, v => cpu.LoadLo = v, v => cpu.LoadHi = v, true);
                RangePair(p, 352, y, "速度范围 (GHz)", cpu.GhzLo, cpu.GhzHi, v => cpu.GhzLo = v, v => cpu.GhzHi = v, true);
                y += 66;
                Line(p, y);
                y += 18;
            }
            var add = MakeButton("添加设备", false);
            add.Location = new Point(0, S(y));
            add.Click += (_, _) =>
            {
                _p.Cpus.Add(new CpuSpec
                {
                    Name = _p.Cpus.Count > 0 ? _p.Cpus[0].Name : "Intel(R) Core(TM) i5-14600K",
                    Cores = 14, Threads = 20, BaseGhz = 3.5, CurGhz = 4.95, Socket = 2,
                    LoadMin = 3, LoadMax = 9, GhzMin = 4.8, GhzMax = 5.1
                });
                _p.Cpu = _p.Cpus[0];
                rebuild();
            };
            p.Controls.Add(add);
            FinishPage(p, y);
        }
        rebuild();
    }

    private void DyBoxL3(Panel p, CpuSpec cpu, int y)
    {
        DynBox(p, "L3 缓存", cpu.L3, 516, y, 144, v => cpu.L3 = v);
    }

    // ---------------- 内存 ----------------
    private void BuildMem()
    {
        var p = NewPage("运行内存"); int r = 0;
        SectionTitle(p, "运行内存", ref r);
        int y = 46;

        void setUsed(string v)
        {
            double nv = Math.Max(0.1, ParseD(v, _p.Mem.UsedGb));
            double half = Math.Max(0, _p.MemUsedMax - _p.MemUsedMin) / 2;
            _p.Mem.UsedGb = nv;
            _p.MemUsedMin = Math.Max(0, nv - half);
            _p.MemUsedMax = Math.Max(_p.MemUsedMin, nv + half);
        }
        void setPool(string v, bool paged)
        {
            double mn = paged ? _p.PagedPoolMin : _p.NonPagedPoolMin;
            double mx = paged ? _p.PagedPoolMax : _p.NonPagedPoolMax;
            double nv = ParseSizeGb(v, (mn + mx) / 2);
            double half = Math.Max(0, mx - mn) / 2;
            double lo = Math.Max(0, nv - half), hi = Math.Max(lo, nv + half);
            if (paged) { _p.PagedPoolMin = lo; _p.PagedPoolMax = hi; }
            else { _p.NonPagedPoolMin = lo; _p.NonPagedPoolMax = hi; }
        }

        DynBox(p, "安装容量 (GB，标题显示)", _p.Mem.InstalledGb.ToString("0.0"), 0, y, 310, v => _p.Mem.InstalledGb = ParseD(v, _p.Mem.InstalledGb));
        DynBox(p, "可用总量 (GB)", _p.Mem.TotalGb.ToString("0.0"), 352, y, 310, v => _p.Mem.TotalGb = ParseD(v, _p.Mem.TotalGb));
        y += 58;
        DynBox(p, "使用中 (GB)", MemMid(_p).ToString("0.0"), 0, y, 310, setUsed);
        DynBox(p, "已压缩 (GB)", _p.Mem.CompressedGb.ToString("0.0#"), 352, y, 310, v => _p.Mem.CompressedGb = ParseD(v, _p.Mem.CompressedGb));
        y += 58;
        DynBox(p, "已提交 (GB)", _p.Mem.CommittedGb.ToString("0.0#"), 0, y, 310, v => _p.Mem.CommittedGb = ParseD(v, _p.Mem.CommittedGb));
        DynBox(p, "提交上限 (GB)", _p.Mem.CommitLimitGb.ToString("0.0#"), 352, y, 310, v => _p.Mem.CommitLimitGb = ParseD(v, _p.Mem.CommitLimitGb));
        y += 58;
        DynBox(p, "已缓存 (GB)", _p.Mem.CachedGb.ToString("0.0#"), 0, y, 310, v => _p.Mem.CachedGb = ParseD(v, _p.Mem.CachedGb));
        DynBox(p, "内存类型", _p.Mem.Type, 352, y, 310, v => _p.Mem.Type = v);
        y += 58;
        DynBox(p, "速度 (MT/秒)", _p.Mem.SpeedMhz.ToString(), 0, y, 310, v => _p.Mem.SpeedMhz = ParseInt(v, _p.Mem.SpeedMhz));
        DynBox(p, "外形规格", _p.Mem.FormFactor, 352, y, 310, v => _p.Mem.FormFactor = v);
        y += 58;
        DynBox(p, "插槽数", _p.Mem.Slots.ToString(), 0, y, 310, v => _p.Mem.Slots = ParseInt(v, _p.Mem.Slots));
        DynBox(p, "已用插槽", _p.Mem.SlotsUsed.ToString(), 352, y, 310, v => _p.Mem.SlotsUsed = ParseInt(v, _p.Mem.SlotsUsed));
        y += 58;
        DynBox(p, "为硬件保留", _p.Mem.HardwareReserved, 0, y, 310, v => _p.Mem.HardwareReserved = v);
        DynBox(p, "分页缓冲池 (983 MB / 0.96 GB)", PoolEditText((_p.PagedPoolMin + _p.PagedPoolMax) / 2), 352, y, 310, v => setPool(v, true));
        y += 58;
        DynBox(p, "非分页缓冲池 (983 MB / 0.96 GB)", PoolEditText((_p.NonPagedPoolMin + _p.NonPagedPoolMax) / 2), 0, y, 310, v => setPool(v, false));
        y += 66;
        Line(p, y); y += 16;
        p.Controls.Add(new Label { Text = "波动范围", ForeColor = T.Text, Font = T.F(14, FontStyle.Bold), AutoSize = true, Location = new Point(0, S(y)) });
        y += 34;
        RangePair(p, 0, y, "使用中 (GB)", _p.MemUsedMin, _p.MemUsedMax, v => _p.MemUsedMin = v, v => _p.MemUsedMax = v, true);
        RangePair(p, 352, y, "分页缓冲池 (GB)", _p.PagedPoolMin, _p.PagedPoolMax, v => _p.PagedPoolMin = v, v => _p.PagedPoolMax = v, true);
        y += 62;
        RangePair(p, 0, y, "非分页缓冲池 (GB)", _p.NonPagedPoolMin, _p.NonPagedPoolMax, v => _p.NonPagedPoolMin = v, v => _p.NonPagedPoolMax = v, true);
        FinishPage(p, y);
    }

    private static double MemMid(Profile p) => p.MemUsedMax > p.MemUsedMin ? (p.MemUsedMin + p.MemUsedMax) / 2 : p.Mem.UsedGb;
    private static string PoolEditText(double gb) => gb < 0.9995 ? $"{gb * 1024:0} MB" : $"{gb:0.00} GB";
    private static double ParseSizeGb(string s, double fallback)
    {
        s = (s ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        double mul = 1;
        if (s.EndsWith("MB")) { mul = 1.0 / 1024; s = s[..^2]; }
        else if (s.EndsWith("GB")) s = s[..^2];
        return double.TryParse(s, out var v) ? Math.Max(0, v * mul) : fallback;
    }

    // ---------------- 运行计数 ----------------
    private void BuildCounts()
    {
        var p = NewPage("运行计数"); int r = 0;
        SectionTitle(p, "运行计数", ref r);
        int row = 0;
        Field(p, "进程", _p.Processes.ToString("0"), v => _p.Processes = ParseD(v, _p.Processes), 0, ref row);
        Field(p, "线程", _p.Threads.ToString("0"), v => _p.Threads = ParseD(v, _p.Threads), 1, ref row);
        row++;
        Field(p, "句柄", _p.Handles.ToString("0"), v => _p.Handles = ParseD(v, _p.Handles), 0, ref row);
        Field(p, "正常运行时间 (秒)", _p.UptimeSeconds.ToString(), v => _p.UptimeSeconds = (long)ParseD(v, _p.UptimeSeconds), 1, ref row);
        int y = 54 + 2 * 58 + 42;
        p.Controls.Add(new Label { Text = "波动范围", ForeColor = T.Text, Font = T.F(14, FontStyle.Bold), AutoSize = true, Location = new Point(0, S(y)) });
        y += 34;
        RangePair(p, 0, y, "进程范围 (个)", _p.ProcMin!.Value, _p.ProcMax!.Value, v => _p.ProcMin = Math.Round(v), v => _p.ProcMax = Math.Round(v), false, true);
        RangePair(p, 352, y, "线程范围 (个)", _p.ThreadsMin!.Value, _p.ThreadsMax!.Value, v => _p.ThreadsMin = Math.Round(v), v => _p.ThreadsMax = Math.Round(v), false, true);
        y += 62;
        RangePair(p, 0, y, "句柄范围 (个)", _p.HandlesMin!.Value, _p.HandlesMax!.Value, v => _p.HandlesMin = Math.Round(v), v => _p.HandlesMax = Math.Round(v), false, true);
        FinishPage(p, y);
    }

    // ---------------- 存储（多磁盘 + 每盘波动） ----------------
    private void BuildDisks()
    {
        var p = NewPage("存储");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "存储", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
            int y = 42;
            for (int i = 0; i < _p.Disks.Count; i++)
            {
                var d = _p.Disks[i];
                int idx = i;
                BlockHeader(p, $"磁盘 {i}", y, _p.Disks.Count > 1 ? () => { _p.Disks.RemoveAt(idx); rebuild(); } : null);
                y += 40;
                DynBox(p, "型号", d.Model, 0, y, 200, v => d.Model = v);
                DynBox(p, "盘符", d.Letters, 210, y, 55, v => d.Letters = v);
                DynBox(p, "类型", d.Type, 275, y, 120, v => d.Type = v);
                DynBox(p, "容量 GB", d.CapacityGb.ToString("0.0"), 405, y, 70, v => d.CapacityGb = ParseD(v, d.CapacityGb));
                DynBox(p, "已格式化 GB", d.FormattedGb.ToString("0.0"), 485, y, 85, v => d.FormattedGb = ParseD(v, d.FormattedGb));
                y += 58;
                DynChk(p, "系统磁盘", d.IsSystem, 0, y + 20, v => d.IsSystem = v);
                DynChk(p, "页面文件", d.HasPageFile, 140, y + 20, v => d.HasPageFile = v);
                y += 52;
                RangePair(p, 0, y, "活动时间范围 (%)", d.LoadLo, d.LoadHi, v => d.LoadLo = v, v => d.LoadHi = v, true);
                RangePair(p, 352, y, "平均响应范围 (毫秒)", d.RespLo, d.RespHi, v => d.RespLo = v, v => d.RespHi = v, true);
                y += 62;
                RangePair(p, 0, y, "读取速度范围 (KB/秒)", d.ReadLo, d.ReadHi, v => d.ReadLo = v, v => d.ReadHi = v, true);
                RangePair(p, 352, y, "写入速度范围 (KB/秒)", d.WriteLo, d.WriteHi, v => d.WriteLo = v, v => d.WriteHi = v, true);
                y += 66;
                Line(p, y);
                y += 18;
            }
            var add = MakeButton("添加设备", false);
            add.Location = new Point(0, S(y));
            add.Click += (_, _) =>
            {
                string letter = ((char)('G' + _p.Disks.Count % 10)).ToString() + ":";
                _p.Disks.Add(new DiskSpec
                {
                    Index = _p.Disks.Count, Model = "New Disk", Letters = letter, Type = "SSD (NVMe)",
                    CapacityGb = 256, FormattedGb = 256, LoadMin = 0, LoadMax = 4, RespMin = 0, RespMax = 0.6,
                    ReadMin = 20, ReadMax = 420, WriteMin = 4, WriteMax = 160
                });
                rebuild();
            };
            p.Controls.Add(add);
            FinishPage(p, y);
        }
        rebuild();
    }

    // ---------------- 显示（多 GPU + 每卡波动） ----------------
    private void BuildGpus()
    {
        var p = NewPage("显卡");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "显卡", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
            int y = 42;
            for (int i = 0; i < _p.Gpus.Count; i++)
            {
                var gpu = _p.Gpus[i];
                int idx = i;
                BlockHeader(p, $"GPU {i}", y, _p.Gpus.Count > 1 ? () => { _p.Gpus.RemoveAt(idx); rebuild(); } : null);
                y += 40;
                DynBox(p, "型号", gpu.Name, 0, y, 210, v => gpu.Name = v);
                DynBox(p, "专用显存 (GB)", gpu.MemGb.ToString("0.0"), 220, y, 78, v => gpu.MemGb = ParseD(v, gpu.MemGb));
                DynBox(p, "共享显存 (GB)", gpu.SharedGb.ToString("0.0"), 308, y, 78, v => gpu.SharedGb = ParseD(v, gpu.SharedGb));
                DynBox(p, "驱动版本", gpu.Driver, 396, y, 125, v => gpu.Driver = v);
                DynBox(p, "驱动日期", gpu.DriverDate, 531, y, 120, v => gpu.DriverDate = v);
                y += 58;
                DynBox(p, "DirectX 版本", gpu.DxVersion, 0, y, 100, v => gpu.DxVersion = v);
                DynBox(p, "物理位置", gpu.Location, 110, y, 230, v => gpu.Location = v);
                DynBox(p, "保留内存", gpu.HardwareReserved, 350, y, 100, v => gpu.HardwareReserved = v);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", gpu.LoadLo, gpu.LoadHi, v => gpu.LoadLo = v, v => gpu.LoadHi = v, true);
                RangePair(p, 352, y, "温度范围 (°C)", gpu.TempLo, gpu.TempHi, v => gpu.TempLo = v, v => gpu.TempHi = v, true, true);
                y += 62;
                RangePair(p, 0, y, "专用显存已用范围 (GB)", gpu.DedLo, gpu.DedHi, v => gpu.DedLo = v, v => gpu.DedHi = v, true);
                RangePair(p, 352, y, "共享显存已用范围 (GB)", gpu.SharedLo, gpu.SharedHi, v => gpu.SharedLo = v, v => gpu.SharedHi = v, true);
                y += 66;
                Line(p, y);
                y += 18;
            }
            var add = MakeButton("添加设备", false);
            add.Location = new Point(0, S(y));
            add.Click += (_, _) =>
            {
                _p.Gpus.Add(new GpuSpec
                {
                    Index = _p.Gpus.Count, LoadMin = 1, LoadMax = 5, TempMin = 40, TempMax = 48,
                    DedMin = 4.6, DedMax = 5.4, SharedMin = 0.08, SharedMax = 0.32
                });
                rebuild();
            };
            p.Controls.Add(add);
            FinishPage(p, y);
        }
        rebuild();
    }

    // ---------------- 网络（多网卡 + 每卡波动） ----------------
    private void BuildNets()
    {
        var p = NewPage("网络");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "网络", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
            int y = 42;
            for (int i = 0; i < _p.Nets.Count; i++)
            {
                var n = _p.Nets[i];
                int idx = i;
                BlockHeader(p, $"网卡 {i}", y, _p.Nets.Count > 1 ? () => { _p.Nets.RemoveAt(idx); rebuild(); } : null);
                y += 40;
                DynBox(p, "磁贴标题", n.Title, 0, y, 100, v => n.Title = v);
                DynBox(p, "短名", n.ShortName, 110, y, 100, v => n.ShortName = v);
                DynBox(p, "适配器名称", n.AdapterName, 220, y, 165, v => n.AdapterName = v);
                DynBox(p, "连接类型", n.ConnType, 395, y, 90, v => n.ConnType = v);
                DynBox(p, "链路速度", n.LinkSpeed, 495, y, 85, v => n.LinkSpeed = v);
                DynChk(p, "活跃", n.Active, 590, y + 20, v => n.Active = v);
                y += 58;
                DynBox(p, "IPv4 地址", n.IPv4, 0, y, 120, v => n.IPv4 = v);
                DynBox(p, "IPv6 地址", n.IPv6, 130, y, 260, v => n.IPv6 = v);
                DynBox(p, "峰值 Mbps", n.PeakMbps.ToString("0.0"), 400, y, 75, v => n.PeakMbps = ParseD(v, n.PeakMbps));
                DynBox(p, "上限 Mbps", n.MaxMbps.ToString("0.0"), 485, y, 75, v => n.MaxMbps = ParseD(v, n.MaxMbps));
                y += 58;
                RangePair(p, 0, y, "发送范围 (Kbps)", n.SendLo, n.SendHi, v => n.SendLo = v, v => n.SendHi = v, true);
                RangePair(p, 352, y, "接收范围 (Kbps)", n.RecvLo, n.RecvHi, v => n.RecvLo = v, v => n.RecvHi = v, true);
                y += 66;
                Line(p, y);
                y += 18;
            }
            var add = MakeButton("添加设备", false);
            add.Location = new Point(0, S(y));
            add.Click += (_, _) =>
            {
                int num = _p.Nets.Count;
                _p.Nets.Add(new NetSpec
                {
                    Title = $"以太网 {num}", AdapterName = "以太网", ShortName = $"以太网 {num}", ConnType = "以太网",
                    Desc = "Ethernet Adapter", IPv4 = "", IPv6 = "", LinkSpeed = "1 Gbps",
                    Active = true, MaxMbps = 5, PeakMbps = 3.6, SendMin = 42, SendMax = 70, RecvMin = 66, RecvMax = 110
                });
                rebuild();
            };
            p.Controls.Add(add);
            FinishPage(p, y);
        }
        rebuild();
    }

    // ---------------- 扩展设备（NPU 等，可多台 + 波动） ----------------
    private void BuildExtras()
    {
        var p = NewPage("扩展设备");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "扩展设备（NPU / TPU 等）", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
            int y = 42;
            for (int i = 0; i < _p.Extras.Count; i++)
            {
                var e = _p.Extras[i];
                int idx = i;
                BlockHeader(p, $"{e.Kind} {e.Index}", y, () => { _p.Extras.RemoveAt(idx); rebuild(); });
                y += 40;
                DynBox(p, "类型", e.Kind, 0, y, 60, v => { e.Kind = v; });
                DynBox(p, "名称/型号", e.Name, 70, y, 190, v => { e.Name = v; e.Model = v; });
                DynBox(p, "算力", e.Tops, 270, y, 80, v => e.Tops = v);
                DynBox(p, "驱动版本", e.Driver, 360, y, 130, v => e.Driver = v);
                DynBox(p, "内存", e.Memory, 500, y, 95, v => e.Memory = v);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", e.LoadLo, e.LoadHi, v => e.LoadLo = v, v => e.LoadHi = v, true);
                y += 66;
                Line(p, y);
                y += 18;
            }
            var add = MakeButton("添加设备", false);
            add.Location = new Point(0, S(y));
            add.Click += (_, _) =>
            {
                _p.Extras.Add(new ExtraSpec
                {
                    Kind = "NPU", Index = _p.Extras.Count, Name = "Intel(R) AI Boost", Model = "Intel(R) AI Boost",
                    Tops = "45 TOPS", Driver = "32.0.101.6078", Memory = "共享", LoadMin = 0, LoadMax = 6
                });
                rebuild();
            };
            p.Controls.Add(add);
            FinishPage(p, y);
        }
        rebuild();
    }

    // ---------------- 页面容器 ----------------
    private Panel NewPage(string name)
    {
        var p = new Panel { Location = new Point(0, 0), Size = new Size(S(PageW), S(680)), BackColor = Color.White, Visible = false };
        _host.Controls.Add(p);
        _pages[name] = p;
        return p;
    }

    private void ShowSection(string name)
    {
        _section = name;
        foreach (var kv in _pages) kv.Value.Visible = kv.Key == name;
        foreach (var kv in _navButtons)
        {
            kv.Value.Selected = kv.Key == name;
            kv.Value.Invalidate();
        }
        _host.AutoScrollMinSize = new Size(0, _pages[name].Height);
        _host.AutoScrollPosition = new Point(0, 0);
        _host.PerformLayout();
    }

    private void FinishPage(Panel p, int y)
    {
        p.Height = S(y + 70);
        if (p.Visible) _host.AutoScrollMinSize = new Size(0, p.Height);
    }

    internal void DebugShow(string name) => ShowSection(name);

    internal void DebugSave(string name, string path)
    {
        _suppressStateSave = true;
        if (!Visible)
        {
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4000, -4000);
            Opacity = 0;
            Show();
            Application.DoEvents();
        }
        DebugShow(name);
        PerformLayout();
        _host.PerformLayout();
        Application.DoEvents();
        using var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // 标题栏：与主窗口同一套字体/位置/图标（Microsoft YaHei UI 12 DIP Bold）
        using (var br = new SolidBrush(T.Rail)) g.FillRectangle(br, new Rectangle(0, 0, Width, S(TitleH)));
        if (_icoApp != null)
            g.DrawImage(_icoApp, new Rectangle(T.P(17.4f), T.P(15.3f), T.P(16.4f), T.P(16.4f)));
        using (var b = new SolidBrush(T.Text)) g.DrawString("任务管理器 — 系统规格", _fTitle, b, S(54), S(17));

        var closeRect = new Rectangle(Width - S(46), 0, S(46), S(TitleH));
        using (var cf = new Font("Segoe Fluent Icons", 10f * 0.75f, FontStyle.Regular, GraphicsUnit.Point))
            TextRenderer.DrawText(g, "\uE8BB", cf, closeRect, T.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        using (var pen = new Pen(T.HeaderLine, 1)) g.DrawLine(pen, 0, S(TitleH), Width, S(TitleH));
        using (var pen = new Pen(Color.FromArgb(180, 180, 180), 1)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Y < S(TitleH))
        {
            if (e.X >= Width - S(46)) { Close(); return; }
            try
            {
                User32.ReleaseCapture();
                User32.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
            catch { }
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        // 记住最后停留的页面（关闭窗口/Cancel 也记住；独立小文件，不污染硬件配置）
        if (!_suppressStateSave) EditorState.Save(_section);
        base.OnFormClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    private void ApplyFields()
    {
        foreach (var (box, apply) in _fields) apply(box.Text);
    }

    private void ApplyDefault()
    {
        // 恢复默认 = 重新读取本机真实硬件（CPU / 内存 / 显卡 / 网卡）
        var d = HardwareDetect.Detect();
        d.NormalizeRanges();
        _p.SchemaVersion = d.SchemaVersion;
        _p.DeviceName = d.DeviceName; _p.Manufacturer = d.Manufacturer; _p.Model = d.Model;
        _p.SystemType = d.SystemType; _p.OsName = d.OsName; _p.OsVersion = d.OsVersion;
        _p.OsBuild = d.OsBuild; _p.Processor = d.Processor;
        _p.Cpu = d.Cpu; _p.Cpus = d.Cpus; _p.Mem = d.Mem; _p.Disks = d.Disks; _p.Gpus = d.Gpus; _p.Nets = d.Nets; _p.Extras = d.Extras;
        _p.Processes = d.Processes; _p.Threads = d.Threads; _p.Handles = d.Handles; _p.UptimeSeconds = d.UptimeSeconds;
        _p.CpuLoadMin = d.CpuLoadMin; _p.CpuLoadMax = d.CpuLoadMax; _p.CpuGhzMin = d.CpuGhzMin; _p.CpuGhzMax = d.CpuGhzMax;
        _p.MemUsedMin = d.MemUsedMin; _p.MemUsedMax = d.MemUsedMax; _p.DiskLoadMin = d.DiskLoadMin; _p.DiskLoadMax = d.DiskLoadMax;
        _p.GpuLoadMin = d.GpuLoadMin; _p.GpuLoadMax = d.GpuLoadMax; _p.GpuTempMin = d.GpuTempMin; _p.GpuTempMax = d.GpuTempMax;
        _p.ExtraLoadMin = d.ExtraLoadMin; _p.ExtraLoadMax = d.ExtraLoadMax; _p.NetSendMin = d.NetSendMin; _p.NetSendMax = d.NetSendMax;
        _p.NetRecvMin = d.NetRecvMin; _p.NetRecvMax = d.NetRecvMax;
        _p.ProcMin = d.ProcMin; _p.ProcMax = d.ProcMax; _p.ThreadsMin = d.ThreadsMin; _p.ThreadsMax = d.ThreadsMax;
        _p.HandlesMin = d.HandlesMin; _p.HandlesMax = d.HandlesMax;
        _p.PagedPoolMin = d.PagedPoolMin; _p.PagedPoolMax = d.PagedPoolMax;
        _p.NonPagedPoolMin = d.NonPagedPoolMin; _p.NonPagedPoolMax = d.NonPagedPoolMax;
        _p.DiskRespMin = d.DiskRespMin; _p.DiskRespMax = d.DiskRespMax;
        _p.DiskReadMin = d.DiskReadMin; _p.DiskReadMax = d.DiskReadMax;
        _p.DiskWriteMin = d.DiskWriteMin; _p.DiskWriteMax = d.DiskWriteMax;
        _p.GpuDedMin = d.GpuDedMin; _p.GpuDedMax = d.GpuDedMax;
        _p.GpuSharedMin = d.GpuSharedMin; _p.GpuSharedMax = d.GpuSharedMax;

        // 重建页面，让输入框显示新的本机值
        _host.Controls.Clear();
        _pages.Clear();
        _fields.Clear();
        BuildBody();
        ShowSection(_pages.ContainsKey(_section) ? _section : "系统");
    }

    private static int ParseInt(string s, int fallback) => int.TryParse(s.Trim(), out var v) ? v : fallback;
    private static double ParseD(string s, double fallback) =>
        double.TryParse(s.Trim(), out var v) ? v : fallback;
}

// 编辑窗口左侧菜单/按钮统一用 GDI TextRenderer 绘制，避免 GDI+ 字体发虚/发细
internal sealed class FlatBtn : Button
{
    public bool Primary;
    public bool LeftAlign;
    public bool Selected;
    public bool Borderless;
    private bool _hover;

    public FlatBtn()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        var rect = ClientRectangle;

        if (Selected)
        {
            var pill = new Rectangle(T.P(4), T.P(4), rect.Width - T.P(8), rect.Height - T.P(8));
            using var path = RoundRect(pill, T.P(5));
            using var sb = new SolidBrush(T.Pill);
            g.FillPath(sb, path);
            using var ab = new SolidBrush(T.Accent);
            g.FillRectangle(ab, new Rectangle(T.P(4), T.P(10), T.P(2), rect.Height - T.P(20)));
        }
        else if (_hover)
        {
            var pill = new Rectangle(T.P(4), T.P(4), rect.Width - T.P(8), rect.Height - T.P(8));
            using var path = RoundRect(pill, T.P(5));
            using var sb = new SolidBrush(Color.FromArgb(245, 247, 249));
            g.FillPath(sb, path);
        }

        if (!Primary && !Borderless)
        {
            using var pen = new Pen(T.FieldLine, 1);
            g.DrawRectangle(pen, 0, 0, rect.Width - 1, rect.Height - 1);
        }

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        Rectangle tr;
        if (LeftAlign)
        {
            flags |= TextFormatFlags.Left;
            tr = new Rectangle(T.P(16), 0, rect.Width - T.P(20), rect.Height);
        }
        else
        {
            flags |= TextFormatFlags.HorizontalCenter;
            tr = new Rectangle(0, 0, rect.Width, rect.Height);
        }
        TextRenderer.DrawText(g, Text, Font, tr, ForeColor, flags);
    }

    private static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// 记住编辑窗口最后停留的菜单页（独立小文件）
internal static class EditorState
{
    public static string FilePath => Path.Combine(ProfileStore.Dir, "editor_section.txt");
    public static string Load()
    {
        try { if (File.Exists(FilePath)) return File.ReadAllText(FilePath).Trim(); } catch { }
        return "";
    }
    public static void Save(string section)
    {
        try { Directory.CreateDirectory(ProfileStore.Dir); File.WriteAllText(FilePath, section); } catch { }
    }
}

internal static class User32
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
}