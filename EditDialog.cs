// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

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
    private readonly Dictionary<string, Action> _rebuilders = new();
    private readonly Dictionary<string, FlatBtn> _addCatButtons = new();
    private Panel? _addList;
    private FlatBtn? _addHardwareBtn;
    private FlatBtn? _extrasNavBtn;
    private ComboBox? _addCompanyBox;
    private ComboBox? _addSeriesBox;
    private TextBox? _addSearchBox;
    private FlatBtn? _addSearchClear;
    private Label? _addCountLabel;
    private bool _addFiltersLoading;
    private string _addCategory = "品牌机";
    private string _addCompany = "全部公司";
    private string _addSeries = "全部系列";
    private string _addSearch = "";
    private List<ConfigScheme> _schemes = new();
    private TextBox? _schemeNameBox;
    private Panel? _schemeList;
    private Label? _schemeStatus;
    private readonly Font _fTitle = T.Make(T.FamCjk, 12);
    private readonly Image? _icoApp = MainForm.Res("app-icon");
    private string _section = "系统";
    private bool _suppressStateSave;
    private bool _themeLoading;
    private bool _lastDark;
    private readonly List<(TextBox Box, Func<string> Auto)> _autoBoxes = new();
    private readonly List<Action> _autoPairs = new();

    private const int SideW = 190, TitleH = 48, BottomH = 64;
    private const int PageW = 690;
    private const int WM_SETTINGCHANGE = 0x001A, WM_THEMECHANGED = 0x031A;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    public EditDialog(Profile p)
    {
        _p = p;
        Text = "任务管理器 — 系统规格";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        DoubleBuffered = true;
        T.Init(DeviceDpi / 96f);
        T.ApplyTheme(AppSettings.ThemeMode);
        _lastDark = T.Dark;
        var wa = (Screen.PrimaryScreen ?? Screen.AllScreens[0]).WorkingArea;
        ClientSize = new Size(Math.Min(T.P(1200), wa.Width - T.P(24)),
                              Math.Min(T.P(660), wa.Height - T.P(24)));
        BackColor = T.Bg;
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
    // 页面可用宽度（DIP）：高 DPI 下避免内容超出宿主区域产生横向滚动条
    private int FitPageWidthDip()
    {
        int px = _host.ClientSize.Width > 0 ? _host.ClientSize.Width : _host.Width;
        int avail = px - S(26);
        return Math.Min(PageW, Math.Max(420, (int)Math.Floor(avail / T.Scale)));
    }

    private void BuildChrome()
    {
        var left = new Panel { Location = new Point(S(14), S(TitleH + 14)), Size = new Size(S(SideW), SH - S(TitleH + 14 + BottomH + 10)), BackColor = T.Card };
        Controls.Add(left);

        // 顺序按用户标注：运行计数移到最上面；处理器→cpu、内存→运行内存、显示→显卡、扩展设备移除
        var titles = new[] { "运行计数", "系统", "CPU", "运行内存", "存储", "显卡", "网络", "配置方案" };
        int y = 0;
        foreach (var t in titles)
        {
            var b = new FlatBtn
            {
                Text = t,
                LeftAlign = true,
                Borderless = true,
                BackColor = T.Card,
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

        // 扩展设备页平时不显示；添加过 NPU / TPU 等扩展设备后才出现
        var extraNav = new FlatBtn
        {
            Text = "扩展设备",
            LeftAlign = true,
            Borderless = true,
            BackColor = T.Card,
            ForeColor = T.Text,
            Font = T.F(14),
            Location = new Point(S(6), S(y)),
            Size = new Size(S(SideW - 20), S(40)),
            Visible = _p.Extras.Count > 0
        };
        extraNav.Click += (_, _) => ShowSection("扩展设备");
        left.Controls.Add(extraNav);
        _navButtons["扩展设备"] = extraNav;
        _extrasNavBtn = extraNav;

        // 所有添加硬件的入口统一收拢到左下角
        int leftH = SH - S(TitleH + 14 + BottomH + 10);
        _addHardwareBtn = new FlatBtn
        {
            Text = "添加硬件",
            LeftAlign = true,
            Borderless = true,
            BackColor = T.Card,
            ForeColor = T.Text,
            Font = T.F(14),
            Location = new Point(S(6), leftH - S(42)),
            Size = new Size(S(SideW - 20), S(40))
        };
        _addHardwareBtn.Click += (_, _) => ShowSection("添加硬件");
        left.Controls.Add(_addHardwareBtn);

        _host.Location = new Point(S(SideW + 28), S(TitleH + 14));
        _host.Size = new Size(SW - S(SideW + 28 + 28), SH - S(TitleH + 14 + BottomH + 10));
        _host.AutoScroll = true;
        _host.BackColor = T.Card;
        Controls.Add(_host);

        var bottom = new Panel { Location = new Point(0, SH - S(BottomH)), Size = new Size(SW, S(BottomH)), BackColor = T.Card };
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
        save.Click += (_, _) => { ResolveAutoFields(); ApplyFields(); Saved = true; Close(); };
        bottom.Controls.Add(save);

        // 版权信息（程序内可见；同时写入 exe 文件属性与关于/源码许可证）
        var copyright = new Label
        {
            Text = "© 2026 yumiqiye · MIT License",
            ForeColor = T.Sub,
            BackColor = T.Card,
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
            BackColor = primary ? T.Save : T.Card,
            ForeColor = primary ? Color.White : T.Text,
            Font = T.F(14),
            Size = new Size(S(primary ? 116 : 100), S(34))
        };
        return b;
    }

    private void ReloadAll(string section)
    {
        SuspendLayout();
        Controls.Clear();
        _navButtons.Clear();
        _extrasNavBtn = null;
        _addHardwareBtn = null;
        BackColor = T.Bg;
        BuildChrome();
        _host.SuspendLayout();
        _host.Controls.Clear();
        _pages.Clear();
        _fields.Clear();
        _rebuilders.Clear();
        _autoBoxes.Clear();
        _autoPairs.Clear();
        _addCatButtons.Clear();
        _autoBoxes.Clear();
        _autoPairs.Clear();
        _addList = null;
        _addCompanyBox = null;
        _addSeriesBox = null;
        _addSearchBox = null;
        _addSearchClear = null;
        _addCountLabel = null;
        _schemeNameBox = null;
        _schemeList = null;
        _schemeStatus = null;
        BuildBody();
        _host.ResumeLayout();
        ResumeLayout();
        ShowSection(_pages.ContainsKey(section) ? section : "系统");
        Invalidate(true);
    }

    private void BuildBody()
    {
        _rebuilders.Clear();
        _addCatButtons.Clear();
        BuildCounts();
        BuildSystem();
        BuildCpu();
        BuildMem();
        BuildDisks();
        BuildGpus();
        BuildNets();
        if (_p.Extras.Count > 0) BuildExtras();
        BuildSchemes();
        BuildAddHardware();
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

    // 动态（实时写入 Profile）的输入框；auto 非空时留空自动填入推荐值
    private TextBox DynBox(Panel parent, string caption, string value, int xDip, int yDip, int wDip, Action<string> changed, Func<string>? auto = null)
    {
        if (caption.Length > 0) Caption(parent, caption, xDip, yDip);
        var box = new TextBox
        {
            Text = value,
            Font = T.F(14),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg,
            ForeColor = T.Text,
            Location = new Point(S(xDip), S(yDip + 20)),
            Size = new Size(S(wDip), S(26))
        };
        if (auto != null)
        {
            box.PlaceholderText = "自动";
            _autoBoxes.Add((box, auto));
            box.Leave += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(box.Text))
                {
                    box.Text = auto();
                    changed(box.Text);
                }
            };
        }
        box.TextChanged += (_, _) => changed(box.Text);
        parent.Controls.Add(box);
        return box;
    }

    private CheckBox DynChk(Panel parent, string text, bool value, int xDip, int yDip, Action<bool> changed)
    {
        var c = new CheckBox { Text = text, Checked = value, Font = T.F(13), ForeColor = T.Text, BackColor = T.Card, AutoSize = true, Location = new Point(S(xDip), S(yDip)) };
        c.CheckedChanged += (_, _) => changed(c.Checked);
        parent.Controls.Add(c);
        return c;
    }

    // 范围输入（min ~ max）；live=true 用于动态设备页，live=false 用于系统/内存/计数页（保存时统一应用）
    private void RangePair(Panel parent, int xDip, int yDip, string caption, double min, double max,
        Action<double> setMin, Action<double> setMax, bool live, bool intFmt = false,
        Func<(double lo, double hi)>? auto = null)
    {
        string fmt = intFmt ? "0" : "0.##";
        Caption(parent, caption, xDip, yDip);
        var b1 = new TextBox
        {
            Text = min.ToString(fmt), Font = T.F(14), BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg, ForeColor = T.Text, Location = new Point(S(xDip), S(yDip + 20)), Size = new Size(S(104), S(26))
        };
        parent.Controls.Add(new Label { Text = "~", ForeColor = T.Sub, Font = T.F(14), AutoSize = true, Location = new Point(S(xDip + 108), S(yDip + 25)) });
        var b2 = new TextBox
        {
            Text = max.ToString(fmt), Font = T.F(14), BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg, ForeColor = T.Text, Location = new Point(S(xDip + 126), S(yDip + 20)), Size = new Size(S(104), S(26))
        };
        parent.Controls.Add(b1); parent.Controls.Add(b2);
        bool filling = false;
        void MarkCustom()
        {
            if (_p.Scenario != LoadScenarios.Custom) _p.Scenario = LoadScenarios.Custom;
        }
        void DoAuto()
        {
            if (auto == null || filling) return;
            MarkCustom();
            var a = auto();
            filling = true;
            try
            {
                if (string.IsNullOrWhiteSpace(b1.Text)) b1.Text = a.lo.ToString(fmt);
                if (string.IsNullOrWhiteSpace(b2.Text)) b2.Text = a.hi.ToString(fmt);
            }
            finally { filling = false; }
            setMin(intFmt ? Math.Round(ParseD(b1.Text, a.lo)) : ParseD(b1.Text, a.lo));
            setMax(intFmt ? Math.Round(ParseD(b2.Text, a.hi)) : ParseD(b2.Text, a.hi));
        }
        if (auto != null)
        {
            b1.PlaceholderText = "自动"; b2.PlaceholderText = "自动";
            b1.Leave += (_, _) => DoAuto();
            b2.Leave += (_, _) => DoAuto();
            _autoPairs.Add(() =>
            {
                DoAuto();
                if (auto != null)
                {
                    // 即使不空也按当前输入回写，避免未触发 Leave 的修改丢失
                    setMin(intFmt ? Math.Round(ParseD(b1.Text, min)) : ParseD(b1.Text, min));
                    setMax(intFmt ? Math.Round(ParseD(b2.Text, max)) : ParseD(b2.Text, max));
                }
            });
        }
        if (live)
        {
            b1.TextChanged += (_, _) => { if (!filling && double.TryParse(b1.Text.Trim(), out var v)) { MarkCustom(); setMin(intFmt ? Math.Round(v) : v); } };
            b2.TextChanged += (_, _) => { if (!filling && double.TryParse(b2.Text.Trim(), out var v)) { MarkCustom(); setMax(intFmt ? Math.Round(v) : v); } };
        }
        else
        {
            b1.TextChanged += (_, _) => { if (!filling) MarkCustom(); };
            b2.TextChanged += (_, _) => { if (!filling) MarkCustom(); };
            _fields.Add((b1, v => setMin(Math.Round(string.IsNullOrWhiteSpace(v) && auto != null ? auto().lo : ParseD(v, min)))));
            _fields.Add((b2, v => setMax(Math.Round(string.IsNullOrWhiteSpace(v) && auto != null ? auto().hi : ParseD(v, max)))));
        }
    }

    private void ResolveAutoFields()
    {
        foreach (var (box, auto) in _autoBoxes)
            if (string.IsNullOrWhiteSpace(box.Text)) box.Text = auto();
        foreach (var fix in _autoPairs) fix();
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
            BackColor = T.InputBg,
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
        row++;

        // 外观模式（浅色 / 深色 / 跟随系统）
        int ty = 54 + 4 * 58 + 14;
        Caption(p, "外观模式", 0, ty);
        var modeBox = new ThemedComboBox
        {
            Dark = T.Dark,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = T.Dark ? FlatStyle.Flat : FlatStyle.Standard,
            Font = T.F(13),
            BackColor = T.InputBg,
            ForeColor = T.Text,
            Location = new Point(S(0), S(ty + 22)),
            Size = new Size(S(200), S(28))
        };
        ThemeCombo(modeBox);
        _themeLoading = true;
        modeBox.Items.AddRange(new object[] { "跟随系统", "浅色", "深色" });
        modeBox.SelectedItem = T.LabelFromMode(AppSettings.ThemeMode);
        _themeLoading = false;
        modeBox.SelectedIndexChanged += (_, _) =>
        {
            if (_themeLoading) return;
            string mode = T.ModeFromLabel(modeBox.SelectedItem as string ?? "跟随系统");
            if (mode == AppSettings.ThemeMode) return;
            ResolveAutoFields();
            ApplyFields();
            AppSettings.ThemeMode = mode;
            AppSettings.Save();
            T.ApplyTheme(mode);
            _lastDark = T.Dark;
            ApplyDwm();
            ReloadAll("系统");
            (Owner as MainForm)?.RefreshThemeFromSettings();
        };
        p.Controls.Add(modeBox);
        p.Controls.Add(new Label
        {
            Text = "浅色 / 深色 / 跟随系统，切换后立即生效并自动保存。",
            ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(S(214), S(ty + 28))
        });
        FinishPage(p, ty + 80);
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
                BlockHeader(p, i == 0 ? "CPU" : $"CPU {i}", y, _p.Cpus.Count > 1 ? () =>
                {
                    _p.Cpus.RemoveAt(idx);
                    _p.Cpu = _p.Cpus[0];
                    _p.Processor = _p.Cpus[0].Name;
                    rebuild();
                } : null);
                y += 40;
                DynBox(p, "型号", cpu.Name, 0, y, 660, v => cpu.Name = v);
                y += 58;
                DynBox(p, "核心数", cpu.Cores.ToString(), 0, y, 150, v => cpu.Cores = Math.Max(1, ParseInt(v, cpu.Cores)), () => "8");
                DynBox(p, "逻辑处理器", cpu.Threads.ToString(), 172, y, 150, v => cpu.Threads = Math.Clamp(ParseInt(v, cpu.Threads), 1, 1024), () => "16");
                DynBox(p, "基准速度 (GHz)", cpu.BaseGhz.ToString("0.00"), 344, y, 150, v => cpu.BaseGhz = ParseD(v, cpu.BaseGhz), () => "3.50");
                DynBox(p, "插槽", cpu.Socket.ToString(), 516, y, 144, v => cpu.Socket = ParseInt(v, cpu.Socket));
                y += 58;
                DynBox(p, "虚拟化", cpu.Virtualization, 0, y, 150, v => cpu.Virtualization = v);
                DynBox(p, "L1 缓存", cpu.L1, 172, y, 150, v => cpu.L1 = v);
                DynBox(p, "L2 缓存", cpu.L2, 344, y, 150, v => cpu.L2 = v);
                DyBoxL3(p, cpu, y);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", cpu.LoadLo, cpu.LoadHi, v => cpu.LoadLo = v, v => cpu.LoadHi = v, true, false,
                    () => (3, 9));
                RangePair(p, 352, y, "速度范围 (GHz)", cpu.GhzLo, cpu.GhzHi, v => cpu.GhzLo = v, v => cpu.GhzHi = v, true, false,
                    () => (AutoCalc.CpuGhzLo(cpu), AutoCalc.CpuGhzHi(cpu)));
                y += 66;
                Line(p, y);
                y += 18;
            }
            FinishPage(p, y);
        }
        _rebuilders["CPU"] = rebuild;
        rebuild();
    }

    private void DyBoxL3(Panel p, CpuSpec cpu, int y)
    {
        DynBox(p, "L3 缓存", cpu.L3, 516, y, 144, v => cpu.L3 = v);
    }

    // ---------------- 内存 ----------------
    private void BuildMem()
    {
        var p = NewPage("运行内存");
        void rebuild()
        {
            p.Controls.Clear();
            p.Controls.Add(new Label { Text = "运行内存", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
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

            void syncUsedMid()
            {
                if (_p.MemUsedMax >= _p.MemUsedMin)
                    _p.Mem.UsedGb = Math.Round((_p.MemUsedMin + _p.MemUsedMax) / 2, 1);
            }
            double CurTotal() => _p.Mem.TotalGb > 0 && !double.IsNaN(_p.Mem.TotalGb) ? _p.Mem.TotalGb : AutoCalc.MemTotal(_p.Mem);
            string CurUsed() => AutoCalc.R1(CurTotal() * 0.52).ToString("0.0");
            DynBox(p, "安装容量 (GB，标题显示)", _p.Mem.InstalledGb.ToString("0.0"), 0, y, 310, v => _p.Mem.InstalledGb = ParseD(v, _p.Mem.InstalledGb), () => "32.0");
            DynBox(p, "可用总量 (GB)", _p.Mem.TotalGb.ToString("0.0"), 352, y, 310, v => _p.Mem.TotalGb = ParseD(v, _p.Mem.TotalGb), () => AutoCalc.MemTotal(_p.Mem).ToString("0.0"));
            y += 58;
            DynBox(p, "使用中 (GB)", MemMid(_p).ToString("0.0"), 0, y, 310, setUsed, CurUsed);
            DynBox(p, "已压缩 (GB)", _p.Mem.CompressedGb.ToString("0.0#"), 352, y, 310, v => _p.Mem.CompressedGb = ParseD(v, _p.Mem.CompressedGb), () => AutoCalc.R1(CurTotal() * 0.05).ToString("0.0#"));
            y += 58;
            DynBox(p, "已提交 (GB)", _p.Mem.CommittedGb.ToString("0.0#"), 0, y, 310, v => _p.Mem.CommittedGb = ParseD(v, _p.Mem.CommittedGb), () => AutoCalc.R1(CurTotal() * 0.52 * 1.8).ToString("0.0#"));
            DynBox(p, "提交上限 (GB)", _p.Mem.CommitLimitGb.ToString("0.0#"), 352, y, 310, v => _p.Mem.CommitLimitGb = ParseD(v, _p.Mem.CommitLimitGb), () => AutoCalc.R1(CurTotal() * 1.12).ToString("0.0#"));
            y += 58;
            DynBox(p, "已缓存 (GB)", _p.Mem.CachedGb.ToString("0.0#"), 0, y, 310, v => _p.Mem.CachedGb = ParseD(v, _p.Mem.CachedGb), () => AutoCalc.R1(CurTotal() * 0.46).ToString("0.0#"));
            DynBox(p, "内存类型", _p.Mem.Type, 352, y, 310, v => _p.Mem.Type = v);
            y += 58;
            DynBox(p, "速度 (MT/秒)", _p.Mem.SpeedMhz.ToString(), 0, y, 310, v => _p.Mem.SpeedMhz = ParseInt(v, _p.Mem.SpeedMhz), () => "6000");
            DynBox(p, "外形规格", _p.Mem.FormFactor, 352, y, 310, v => _p.Mem.FormFactor = v);
            y += 58;
            DynBox(p, "插槽数", _p.Mem.Slots.ToString(), 0, y, 310, v => _p.Mem.Slots = ParseInt(v, _p.Mem.Slots), () => "4");
            DynBox(p, "已用插槽", _p.Mem.SlotsUsed.ToString(), 352, y, 310, v => _p.Mem.SlotsUsed = ParseInt(v, _p.Mem.SlotsUsed), () => "2");
            y += 58;
            DynBox(p, "为硬件保留", _p.Mem.HardwareReserved, 0, y, 310, v => _p.Mem.HardwareReserved = v);
            DynBox(p, "分页缓冲池 (983 MB / 0.96 GB)", PoolEditText((_p.PagedPoolMin + _p.PagedPoolMax) / 2), 352, y, 310, v => setPool(v, true), () =>
            {
                var pr = AutoCalc.PoolRange(_p, true);
                return PoolEditText((pr.lo + pr.hi) / 2);
            });
            y += 58;
            DynBox(p, "非分页缓冲池 (983 MB / 0.96 GB)", PoolEditText((_p.NonPagedPoolMin + _p.NonPagedPoolMax) / 2), 0, y, 310, v => setPool(v, false), () =>
            {
                var pr = AutoCalc.PoolRange(_p, false);
                return PoolEditText((pr.lo + pr.hi) / 2);
            });
            y += 66;
            Line(p, y); y += 16;
            p.Controls.Add(new Label { Text = "波动范围（留空自动计算）", ForeColor = T.Text, Font = T.F(14, FontStyle.Bold), AutoSize = true, Location = new Point(0, S(y)) });
            y += 34;
            RangePair(p, 0, y, "使用中 (GB)", _p.MemUsedMin, _p.MemUsedMax, v => { _p.MemUsedMin = v; syncUsedMid(); }, v => { _p.MemUsedMax = v; syncUsedMid(); }, true, false,
                () => AutoCalc.MemUsedRange(_p));
            RangePair(p, 352, y, "分页缓冲池 (GB)", _p.PagedPoolMin, _p.PagedPoolMax, v => _p.PagedPoolMin = v, v => _p.PagedPoolMax = v, true, false,
                () => AutoCalc.PoolRange(_p, true));
            y += 62;
            RangePair(p, 0, y, "非分页缓冲池 (GB)", _p.NonPagedPoolMin, _p.NonPagedPoolMax, v => _p.NonPagedPoolMin = v, v => _p.NonPagedPoolMax = v, true, false,
                () => AutoCalc.PoolRange(_p, false));
            FinishPage(p, y);
        }
        _rebuilders["运行内存"] = rebuild;
        rebuild();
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
        RangePair(p, 0, y, "进程范围 (个)", _p.ProcMin!.Value, _p.ProcMax!.Value, v => _p.ProcMin = Math.Round(v), v => _p.ProcMax = Math.Round(v), false, true,
            () => (Math.Max(0, Math.Floor(_p.Processes - Math.Max(3, Math.Round(_p.Processes * 0.02)))), _p.Processes + Math.Max(4, Math.Round(_p.Processes * 0.025))));
        RangePair(p, 352, y, "线程范围 (个)", _p.ThreadsMin!.Value, _p.ThreadsMax!.Value, v => _p.ThreadsMin = Math.Round(v), v => _p.ThreadsMax = Math.Round(v), false, true,
            () => { double d1 = Math.Max(30, Math.Round(_p.Threads * 0.006)); return (Math.Max(0, _p.Threads - d1), _p.Threads + Math.Round(d1 * 1.25)); });
        y += 62;
        RangePair(p, 0, y, "句柄范围 (个)", _p.HandlesMin!.Value, _p.HandlesMax!.Value, v => _p.HandlesMin = Math.Round(v), v => _p.HandlesMax = Math.Round(v), false, true,
            () => { double d1 = Math.Max(400, Math.Round(_p.Handles * 0.004)); return (Math.Max(0, _p.Handles - d1), _p.Handles + Math.Round(d1 * 1.3)); });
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
                BlockHeader(p, $"磁盘 {i}", y, _p.Disks.Count > 1 ? () =>
                {
                    _p.Disks.RemoveAt(idx);
                    for (int k = 0; k < _p.Disks.Count; k++) _p.Disks[k].Index = k;
                    rebuild();
                } : null);
                y += 40;
                DynBox(p, "型号", d.Model, 0, y, 200, v => d.Model = v);
                DynBox(p, "盘符", d.Letters, 210, y, 55, v => d.Letters = v);
                DynBox(p, "类型", d.Type, 275, y, 120, v => d.Type = v);
                DynBox(p, "容量 GB", d.CapacityGb.ToString("0.0"), 405, y, 70, v => d.CapacityGb = ParseD(v, d.CapacityGb), () => "512.0");
                DynBox(p, "已格式化 GB", d.FormattedGb.ToString("0.0"), 485, y, 85, v => d.FormattedGb = ParseD(v, d.FormattedGb), () => (d.CapacityGb > 0 ? d.CapacityGb : 512).ToString("0.0"));
                y += 58;
                DynChk(p, "系统磁盘", d.IsSystem, 0, y + 20, v => d.IsSystem = v);
                DynChk(p, "页面文件", d.HasPageFile, 140, y + 20, v => d.HasPageFile = v);
                y += 52;
                RangePair(p, 0, y, "活动时间范围 (%)", d.LoadLo, d.LoadHi, v => d.LoadLo = v, v => d.LoadHi = v, true, false,
                    () => AutoCalc.DiskRange(d));
                RangePair(p, 352, y, "平均响应范围 (毫秒)", d.RespLo, d.RespHi, v => d.RespLo = v, v => d.RespHi = v, true, false,
                    () => AutoCalc.DiskRespRange(d));
                y += 62;
                RangePair(p, 0, y, "读取速度范围 (KB/秒)", d.ReadLo, d.ReadHi, v => d.ReadLo = v, v => d.ReadHi = v, true, false,
                    () => AutoCalc.DiskReadRange(d));
                RangePair(p, 352, y, "写入速度范围 (KB/秒)", d.WriteLo, d.WriteHi, v => d.WriteLo = v, v => d.WriteHi = v, true, false,
                    () => AutoCalc.DiskWriteRange(d));
                y += 66;
                Line(p, y);
                y += 18;
            }
            FinishPage(p, y);
        }
        _rebuilders["存储"] = rebuild;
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
                BlockHeader(p, $"GPU {i}", y, _p.Gpus.Count > 1 ? () =>
                {
                    _p.Gpus.RemoveAt(idx);
                    for (int k = 0; k < _p.Gpus.Count; k++) _p.Gpus[k].Index = k;
                    rebuild();
                } : null);
                y += 40;
                DynBox(p, "型号", gpu.Name, 0, y, 210, v => gpu.Name = v);
                DynBox(p, "专用显存 (GB)", gpu.MemGb.ToString("0.0"), 220, y, 78, v => gpu.MemGb = ParseD(v, gpu.MemGb), () => "8.0");
                DynBox(p, "共享显存 (GB)", gpu.SharedGb.ToString("0.0"), 308, y, 78, v => gpu.SharedGb = ParseD(v, gpu.SharedGb),
                    () => Math.Round((_p.Mem.TotalGb > 0 ? _p.Mem.TotalGb : AutoCalc.MemTotal(_p.Mem)) / 2, 1).ToString("0.0"));
                DynBox(p, "驱动版本", gpu.Driver, 396, y, 125, v => gpu.Driver = v);
                DynBox(p, "驱动日期", gpu.DriverDate, 531, y, 120, v => gpu.DriverDate = v);
                y += 58;
                DynBox(p, "DirectX 版本", gpu.DxVersion, 0, y, 100, v => gpu.DxVersion = v);
                DynBox(p, "物理位置", gpu.Location, 110, y, 230, v => gpu.Location = v);
                DynBox(p, "保留内存", gpu.HardwareReserved, 350, y, 100, v => gpu.HardwareReserved = v);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", gpu.LoadLo, gpu.LoadHi, v => gpu.LoadLo = v, v => gpu.LoadHi = v, true, false,
                    () => (1, 5));
                RangePair(p, 352, y, "温度范围 (°C)", gpu.TempLo, gpu.TempHi, v => gpu.TempLo = v, v => gpu.TempHi = v, true, true,
                    () => (40, 48));
                y += 62;
                RangePair(p, 0, y, "专用显存已用范围 (GB)", gpu.DedLo, gpu.DedHi, v => gpu.DedLo = v, v => gpu.DedHi = v, true, false,
                    () => (AutoCalc.GpuDedLo(gpu.MemGb > 0 ? gpu.MemGb : 8), AutoCalc.GpuDedHi(gpu.MemGb > 0 ? gpu.MemGb : 8)));
                RangePair(p, 352, y, "共享显存已用范围 (GB)", gpu.SharedLo, gpu.SharedHi, v => gpu.SharedLo = v, v => gpu.SharedHi = v, true, false,
                    () =>
                    {
                        double sh = gpu.SharedGb > 0 ? gpu.SharedGb : (_p.Mem.TotalGb > 0 ? _p.Mem.TotalGb : 32) / 2;
                        return (AutoCalc.GpuSharedLo(sh), AutoCalc.GpuSharedHi(sh));
                    });
                y += 66;
                Line(p, y);
                y += 18;
            }
            FinishPage(p, y);
        }
        _rebuilders["显卡"] = rebuild;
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
                DynBox(p, "峰值 Mbps", n.PeakMbps.ToString("0.0"), 400, y, 75, v => n.PeakMbps = ParseD(v, n.PeakMbps),
                    () => (n.MaxMbps > 0 ? n.MaxMbps * 0.6 : 3.0).ToString("0.0"));
                DynBox(p, "上限 Mbps", n.MaxMbps.ToString("0.0"), 485, y, 75, v => n.MaxMbps = ParseD(v, n.MaxMbps), () => "5.0");
                y += 58;
                RangePair(p, 0, y, "发送范围 (Kbps)", n.SendLo, n.SendHi, v => n.SendLo = v, v => n.SendHi = v, true, false,
                    () => n.MaxMbps > 0 && n.MaxMbps < 100 ? (n.MaxMbps * 17, n.MaxMbps * 26) : (42, 70));
                RangePair(p, 352, y, "接收范围 (Kbps)", n.RecvLo, n.RecvHi, v => n.RecvLo = v, v => n.RecvHi = v, true, false,
                    () => n.MaxMbps > 0 && n.MaxMbps < 100 ? (n.MaxMbps * 25, n.MaxMbps * 40) : (66, 110));
                y += 66;
                Line(p, y);
                y += 18;
            }
            FinishPage(p, y);
        }
        _rebuilders["网络"] = rebuild;
        rebuild();
    }

    // ---------------- 扩展设备（NPU 等，可多台 + 波动） ----------------
    private void BuildExtras()
    {
        if (_pages.ContainsKey("扩展设备"))
        {
            _rebuilders["扩展设备"]?.Invoke();
            return;
        }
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
                BlockHeader(p, $"{e.Kind} {i}", y, () =>
                {
                    _p.Extras.RemoveAt(idx);
                    for (int k = 0; k < _p.Extras.Count; k++) _p.Extras[k].Index = k;
                    UpdateExtrasNav();
                    if (_p.Extras.Count == 0) ShowSection("添加硬件");
                    else _rebuilders["扩展设备"]?.Invoke();
                });
                y += 40;
                DynBox(p, "类型", e.Kind, 0, y, 60, v => { e.Kind = v; });
                DynBox(p, "名称/型号", e.Name, 70, y, 190, v => { e.Name = v; e.Model = v; });
                DynBox(p, "算力", e.Tops, 270, y, 80, v => e.Tops = v);
                DynBox(p, "驱动版本", e.Driver, 360, y, 130, v => e.Driver = v);
                DynBox(p, "内存", e.Memory, 500, y, 95, v => e.Memory = v);
                y += 58;
                RangePair(p, 0, y, "利用率范围 (%)", e.LoadLo, e.LoadHi, v => e.LoadLo = v, v => e.LoadHi = v, true, false, () => (0, 6));
                y += 66;
                Line(p, y);
                y += 18;
            }
            FinishPage(p, y);
        }
        _rebuilders["扩展设备"] = rebuild;
        rebuild();
    }

    private void UpdateExtrasNav()
    {
        if (_extrasNavBtn != null)
        {
            _extrasNavBtn.Visible = _p.Extras.Count > 0;
            _extrasNavBtn.Invalidate();
        }
    }

    // ---------------- 配置方案（保存 / 切换 / 重命名 / 排序 / 启动默认 / 导入导出） ----------------
    private void BuildSchemes()
    {
        _schemeNameBox = null;
        _schemeList = null;
        _schemeStatus = null;
        _schemes = SchemeStore.Load();
        var p = NewPage("配置方案");
        int pw = FitPageWidthDip();
        p.Width = S(pw);
        p.Controls.Add(new Label { Text = "配置方案", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
        p.Controls.Add(new Label
        {
            Text = "保存多套整机配置随时切换；可导入导出 JSON，启动默认方案会在程序启动时自动载入。",
            ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(36))
        });
        p.Controls.Add(new Label { Text = "方案名称", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(68)) });
        _schemeNameBox = new TextBox
        {
            Font = T.F(14),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg,
            ForeColor = T.Text,
            PlaceholderText = "例如：家里主机 / 宿舍电脑 / RTX PRO 工作站",
            Location = new Point(S(0), S(86)),
            Size = new Size(S(226), S(26))
        };
        p.Controls.Add(_schemeNameBox);

        var save = MakeButton("保存当前为方案", false);
        save.Size = new Size(S(132), S(30));
        save.Location = new Point(S(236), S(83));
        save.Click += (_, _) => SaveCurrentScheme();
        p.Controls.Add(save);

        void AddToolButton(string text, int order, Action act)
        {
            var b = MakeButton(text, false);
            b.Size = new Size(S(92), S(28));
            b.Location = new Point(S(order * 98), S(124));
            b.Click += (_, _) => act();
            p.Controls.Add(b);
        }
        AddToolButton("导入配置", 0, ImportConfigDialog);
        AddToolButton("导出配置", 1, ExportConfigDialog);
        AddToolButton("复制 JSON", 2, CopyConfigJson);
        AddToolButton("粘贴导入", 3, PasteConfigJson);

        _schemeStatus = new Label { Text = "", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(162)) };
        p.Controls.Add(_schemeStatus);

        p.Controls.Add(new Label { BorderStyle = BorderStyle.Fixed3D, Location = new Point(0, S(190)), Size = new Size(S(pw - 20), S(2)) });
        _schemeList = new Panel { Location = new Point(0, S(200)), Size = new Size(S(pw), S(380)), BackColor = T.Card };
        p.Controls.Add(_schemeList);
        RefreshSchemeList();
    }

    private void SetSchemeStatus(string text)
    {
        if (_schemeStatus != null) _schemeStatus.Text = text;
    }

    private void RefreshSchemeList()
    {
        if (_schemeList == null) return;
        _schemeList.SuspendLayout();
        _schemeList.Controls.Clear();
        int y = 0;
        int pw = _pages.TryGetValue("配置方案", out var pg) ? Math.Max(300, (int)Math.Round(pg.Width / T.Scale)) : PageW;
        string startup = AppSettings.StartupScheme;
        if (_schemes.Count == 0)
        {
            _schemeList.Controls.Add(new Label
            {
                Text = "还没有保存的方案。在上方输入名称，点击“保存当前为方案”。",
                ForeColor = T.Sub, Font = T.F(13), AutoSize = true, Location = new Point(S(4), S(8))
            });
            y = 40;
        }
        const int btnZone = 320;
        int leftW = Math.Max(120, pw - 16 - btnZone);
        int bx = Math.Max(160, pw - 8 - btnZone);
        foreach (var sc in _schemes)
        {
            var scheme = sc;
            bool isStartup = string.Equals(startup, scheme.Name, StringComparison.OrdinalIgnoreCase);
            var row = new Panel { Location = new Point(S(0), S(y)), Size = new Size(S(pw - 8), S(64)), BackColor = T.Card };
            row.Paint += (_, e) =>
            {
                using var pen = new Pen(T.HeaderLine, 1);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };
            var prof = sc.Profile;
            string summary = $"{prof.Manufacturer} {prof.Model} · {prof.Processor} · {prof.Mem.InstalledGb:0.#} GB {prof.Mem.Type} · {prof.Disks.Count} 磁盘 · {prof.Gpus.Count} 显卡";
            if (!string.IsNullOrWhiteSpace(sc.SavedAt)) summary += $" · {sc.SavedAt}";
            if (isStartup) summary = "启动默认 · " + summary;
            row.Controls.Add(new Label
            {
                Text = sc.Name, ForeColor = T.Text, Font = T.F(14, FontStyle.Bold),
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
                Size = new Size(S(leftW), S(22)), Location = new Point(S(4), S(8)),
                TextAlign = ContentAlignment.MiddleLeft
            });
            row.Controls.Add(new Label
            {
                Text = summary, ForeColor = T.Sub, Font = T.F(12),
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
                Size = new Size(S(leftW), S(20)), Location = new Point(S(4), S(33)),
                TextAlign = ContentAlignment.MiddleLeft
            });
            FlatBtn RowBtn(string text, int x, int w, Action act)
            {
                var b = MakeButton(text, false);
                b.Font = T.F(13);
                b.Size = new Size(S(w), S(28));
                b.Location = new Point(S(x), S(18));
                b.Click += (_, _) => act();
                row.Controls.Add(b);
                return b;
            }
            RowBtn("↑", bx, 26, () => MoveScheme(scheme.Name, -1));
            RowBtn("↓", bx + 30, 26, () => MoveScheme(scheme.Name, 1));
            RowBtn("重命名", bx + 60, 60, () => RenameSchemePrompt(scheme.Name));
            RowBtn(isStartup ? "取消启动" : "设为启动", bx + 124, 74, () => ToggleStartupScheme(scheme.Name));
            RowBtn("切换", bx + 202, 54, () => SwitchScheme(scheme.Name));
            RowBtn("删除", bx + 260, 52, () => DeleteScheme(scheme.Name, true));
            _schemeList.Controls.Add(row);
            y += 66;
        }
        _schemeList.Height = S(y);
        _schemeList.ResumeLayout();
        if (_pages.TryGetValue("配置方案", out var page))
        {
            page.Height = S(200 + y + 24);
            if (page.Visible) _host.AutoScrollMinSize = new Size(0, page.Height);
        }
    }

    private void SaveCurrentScheme()
    {
        string name = (_schemeNameBox?.Text ?? "").Trim();
        if (name.Length == 0)
        {
            SetSchemeStatus("请先输入方案名称。");
            return;
        }
        if (name.Length > 32) name = name[..32];
        ResolveAutoFields();
        ApplyFields();
        bool replaced = SchemeStore.Save(name, _p);
        _schemes = SchemeStore.Load();
        if (_schemeNameBox != null) _schemeNameBox.Text = "";
        SetSchemeStatus((replaced ? "已覆盖保存方案：" : "已保存方案：") + name);
        RefreshSchemeList();
    }

    private void SwitchScheme(string name)
    {
        var sc = SchemeStore.Load().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (sc == null) return;
        try
        {
            var clone = SchemeStore.Clone(sc.Profile);
            SchemeStore.CopyInto(_p, clone);
        }
        catch { return; }
        RebuildBody();
        UpdateExtrasNav();
        ShowSection("配置方案");
        SetSchemeStatus($"已切换到：{sc.Name}（点击右下角“保存并应用”生效）");
    }

    private void DeleteScheme(string name, bool confirm = true)
    {
        if (confirm)
        {
            var r = MessageBox.Show(this, $"确定删除配置方案“{name}”吗？此操作不可恢复。", "删除配置方案",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
        }
        SchemeStore.Delete(name);
        _schemes = SchemeStore.Load();
        SetSchemeStatus($"已删除方案：{name}");
        RefreshSchemeList();
    }

    private void MoveScheme(string name, int delta)
    {
        if (SchemeStore.Move(name, delta))
        {
            _schemes = SchemeStore.Load();
            SetSchemeStatus(delta < 0 ? $"已上移：{name}" : $"已下移：{name}");
            RefreshSchemeList();
        }
    }

    private void ToggleStartupScheme(string name)
    {
        bool isStartup = string.Equals(AppSettings.StartupScheme, name, StringComparison.OrdinalIgnoreCase);
        AppSettings.StartupScheme = isStartup ? "" : name;
        AppSettings.Save();
        SetSchemeStatus(isStartup ? $"已取消启动默认方案：{name}" : $"已设为启动默认方案：{name}");
        RefreshSchemeList();
    }

    private string? PromptText(string title, string initial, string hint = "")
    {
        using var dlg = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = T.Card,
            ForeColor = T.Text,
            ClientSize = new Size(S(360), S(hint.Length > 0 ? 132 : 108)),
            KeyPreview = true
        };
        var lbl = new Label { Text = title, ForeColor = T.Text, Font = T.F(13), AutoSize = true, Location = new Point(S(16), S(12)) };
        var box = new TextBox
        {
            Text = initial, Font = T.F(13), BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg, ForeColor = T.Text,
            Location = new Point(S(16), S(40)), Size = new Size(S(328), S(26))
        };
        var ok = MakeButton("确定", true);
        ok.Size = new Size(S(82), S(30)); ok.Location = new Point(S(262), S(hint.Length > 0 ? 92 : 68));
        var cancel = MakeButton("取消", false);
        cancel.Size = new Size(S(78), S(30)); cancel.Location = new Point(S(176), S(hint.Length > 0 ? 92 : 68));
        ok.Click += (_, _) => { if (box.Text.Trim().Length > 0) dlg.DialogResult = DialogResult.OK; };
        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        dlg.Controls.Add(lbl); dlg.Controls.Add(box); dlg.Controls.Add(ok); dlg.Controls.Add(cancel);
        if (hint.Length > 0)
            dlg.Controls.Add(new Label { Text = hint, ForeColor = T.Sub, Font = T.F(11), AutoSize = true, Location = new Point(S(16), S(70)) });
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        dlg.Shown += (_, _) => { box.Focus(); box.SelectAll(); };
        return dlg.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
    }

    private void RenameSchemePrompt(string oldName)
    {
        string? nn = PromptText("重命名配置方案", oldName);
        if (string.IsNullOrWhiteSpace(nn) || nn == oldName) return;
        if (nn.Length > 32) nn = nn[..32];
        if (!SchemeStore.Rename(oldName, nn))
        {
            SetSchemeStatus($"重命名失败：已存在同名方案“{nn}”。");
            return;
        }
        _schemes = SchemeStore.Load();
        SetSchemeStatus($"已重命名为：{nn}");
        RefreshSchemeList();
    }

    private static string SafeFileName(string? name)
    {
        string s = string.IsNullOrWhiteSpace(name) ? "TaskMgr" : name!.Trim();
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s;
    }

    private void ExportConfigDialog()
    {
        ResolveAutoFields();
        ApplyFields();
        using var sfd = new SaveFileDialog
        {
            Title = "导出 TaskMgr 配置",
            Filter = "TaskMgr 配置 (*.json)|*.json|所有文件 (*.*)|*.*",
            FileName = $"{SafeFileName(_p.DeviceName)}_TaskMgr.json",
            AddExtension = true,
            DefaultExt = "json"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        bool ok = ProfileStore.SaveFile(sfd.FileName, _p);
        SetSchemeStatus(ok ? $"已导出当前配置：{sfd.FileName}" : "导出失败，请检查目标路径是否可写。");
    }

    private void ImportConfigDialog()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "导入 TaskMgr 配置",
            Filter = "TaskMgr 配置 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var imp = ProfileStore.LoadFile(ofd.FileName);
            if (imp == null)
            {
                SetSchemeStatus("导入失败：文件不是有效的 TaskMgr 配置 JSON。");
                return;
            }
            ApplyImportedProfile(imp, $"已导入配置：{Path.GetFileName(ofd.FileName)}");
        }
        catch (Exception ex)
        {
            SetSchemeStatus("导入失败：" + ex.Message);
        }
    }

    private void CopyConfigJson()
    {
        ResolveAutoFields();
        ApplyFields();
        try
        {
            Clipboard.SetText(ProfileStore.ToJson(_p));
            SetSchemeStatus("已复制当前配置 JSON 到剪贴板。");
        }
        catch (Exception ex)
        {
            SetSchemeStatus("复制失败：" + ex.Message);
        }
    }

    private void PasteConfigJson()
    {
        try
        {
            string text = Clipboard.GetText();
            var imp = ProfileStore.FromJson(text);
            if (imp == null)
            {
                SetSchemeStatus("粘贴导入失败：剪贴板内容不是有效的配置 JSON。");
                return;
            }
            ApplyImportedProfile(imp, "已从剪贴板导入当前配置。");
        }
        catch (Exception ex)
        {
            SetSchemeStatus("粘贴导入失败：" + ex.Message);
        }
    }

    private void ApplyImportedProfile(Profile imp, string status)
    {
        try { SchemeStore.CopyInto(_p, SchemeStore.Clone(imp)); }
        catch { SetSchemeStatus("导入失败：配置内容无效。"); return; }
        RebuildBody();
        UpdateExtrasNav();
        ShowSection("配置方案");
        SetSchemeStatus(status);
    }

    // ---------------- 添加硬件（统一入口：左下角按钮 + 预设选择页） ----------------
    private void BuildAddHardware()
    {
        _addCatButtons.Clear();
        _addCompany = "全部公司";
        _addSeries = "全部系列";
        _addSearch = "";
        _addSearchBox = null;
        _addSearchClear = null;
        var p = NewPage("添加硬件");
        int pw = FitPageWidthDip();
        p.Width = S(pw);
        p.Controls.Add(new Label { Text = "添加硬件", ForeColor = T.Text, Font = T.F(16, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0) });
        p.Controls.Add(new Label
        {
            Text = "服务器可选内存容量与显卡数量；品牌机/全家桶整套套用，其余替换同类；搜索为跨类别全局搜索。",
            ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(36))
        });

        var cats = HardwarePresets.Categories;
        var tabWidths = cats.Select(cat => cat.Length <= 2 || cat == "品牌机" ? 82 : (cat == "扩展设备" ? 100 : 96)).ToArray();
        int tabsTotal = tabWidths.Sum() + 6 * (cats.Length - 1);
        if (tabsTotal > pw)
        {
            int each = Math.Max(56, (pw - 6 * (cats.Length - 1)) / cats.Length);
            for (int i = 0; i < tabWidths.Length; i++) tabWidths[i] = each;
        }
        int x = 0, y = 68;
        for (int ci = 0; ci < cats.Length; ci++)
        {
            string cat = cats[ci];
            int w = tabWidths[ci];
            var b = new FlatBtn
            {
                Text = cat,
                Borderless = true,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(13),
                Location = new Point(S(x), S(y)),
                Size = new Size(S(w), S(32))
            };
            string c = cat;
            b.Click += (_, _) => { _addCategory = c; RefreshAddCategory(); };
            p.Controls.Add(b);
            _addCatButtons[cat] = b;
            x += w + 6;
        }

        // 公司 / 系列筛选
        p.Controls.Add(new Label { Text = "公司", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(112)) });
        _addCompanyBox = new ThemedComboBox
        {
            Dark = T.Dark,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = T.Dark ? FlatStyle.Flat : FlatStyle.Standard,
            Font = T.F(12),
            BackColor = T.InputBg,
            ForeColor = T.Text,
            Location = new Point(S(40), S(104)),
            Size = new Size(S(150), S(28))
        };
        _addCompanyBox.SelectedIndexChanged += (_, _) =>
        {
            if (_addFiltersLoading) return;
            _addCompany = _addCompanyBox.SelectedItem as string ?? "全部公司";
            RefreshSeriesOptions();
            FillAddList();
        };
        ThemeCombo(_addCompanyBox);
        p.Controls.Add(_addCompanyBox);

        p.Controls.Add(new Label { Text = "系列", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(S(206), S(112)) });
        _addSeriesBox = new ThemedComboBox
        {
            Dark = T.Dark,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = T.Dark ? FlatStyle.Flat : FlatStyle.Standard,
            Font = T.F(12),
            BackColor = T.InputBg,
            ForeColor = T.Text,
            Location = new Point(S(246), S(104)),
            Size = new Size(S(184), S(28))
        };
        _addSeriesBox.SelectedIndexChanged += (_, _) =>
        {
            if (_addFiltersLoading) return;
            _addSeries = _addSeriesBox.SelectedItem as string ?? "全部系列";
            FillAddList();
        };
        ThemeCombo(_addSeriesBox);
        p.Controls.Add(_addSeriesBox);

        _addCountLabel = new Label { Text = "共 0 项", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(S(Math.Min(446, pw - 86)), S(112)) };
        p.Controls.Add(_addCountLabel);

        // 搜索框：跨类别全局搜索型号 / 公司 / 系列（空格分隔多关键词，忽略大小写与空格）
        p.Controls.Add(new Label { Text = "搜索", ForeColor = T.Sub, Font = T.F(12), AutoSize = true, Location = new Point(0, S(148)) });
        int searchW = Math.Max(160, pw - 118);
        _addSearchBox = new TextBox
        {
            Font = T.F(13),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = T.InputBg,
            ForeColor = T.Text,
            PlaceholderText = "跨类别搜索型号、公司或系列（空格分隔多关键词）",
            Location = new Point(S(40), S(140)),
            Size = new Size(S(searchW), S(26))
        };
        _addSearchBox.TextChanged += (_, _) =>
        {
            _addSearch = _addSearchBox.Text ?? "";
            if (_addSearchClear != null) _addSearchClear.Visible = _addSearch.Length > 0;
            FillAddList();
        };
        p.Controls.Add(_addSearchBox);

        _addSearchClear = MakeButton("清空", false);
        _addSearchClear.Font = T.F(12);
        _addSearchClear.Size = new Size(S(64), S(26));
        _addSearchClear.Location = new Point(S(40 + searchW + 10), S(140));
        _addSearchClear.Visible = false;
        _addSearchClear.Click += (_, _) =>
        {
            if (_addSearchBox != null) _addSearchBox.Text = "";
            if (_addSearchBox != null) _addSearchBox.Focus();
        };
        p.Controls.Add(_addSearchClear);

        _addList = new Panel { Location = new Point(0, S(176)), Size = new Size(S(pw), S(400)), BackColor = T.Card };
        p.Controls.Add(_addList);
        RefreshAddCategory();
    }

    private void RefreshAddCategory()
    {
        foreach (var kv in _addCatButtons)
        {
            kv.Value.Selected = kv.Key == _addCategory;
            kv.Value.Invalidate();
        }
        RefreshFilterOptions();
    }

    private void RefreshFilterOptions()
    {
        if (_addCompanyBox == null || _addSeriesBox == null)
        {
            FillAddList();
            return;
        }
        var presets = HardwarePresets.For(_addCategory);
        var companies = presets.Select(pr => pr.Company).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        if (_addCompany != "全部公司" && !companies.Contains(_addCompany)) _addCompany = "全部公司";
        _addFiltersLoading = true;
        _addCompanyBox.Items.Clear();
        _addCompanyBox.Items.Add("全部公司");
        foreach (var c in companies) _addCompanyBox.Items.Add(c);
        _addCompanyBox.SelectedItem = _addCompany;
        _addFiltersLoading = false;
        RefreshSeriesOptions(presets);
        FillAddList();
    }

    private void RefreshSeriesOptions(List<HardwarePreset>? presets = null)
    {
        if (_addSeriesBox == null) return;
        presets ??= HardwarePresets.For(_addCategory);
        var series = presets
            .Where(pr => _addCompany == "全部公司" || pr.Company == _addCompany)
            .Select(pr => pr.Series).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        if (_addSeries != "全部系列" && !series.Contains(_addSeries)) _addSeries = "全部系列";
        bool prev = _addFiltersLoading;
        _addFiltersLoading = true;
        _addSeriesBox.Items.Clear();
        _addSeriesBox.Items.Add("全部系列");
        foreach (var s in series) _addSeriesBox.Items.Add(s);
        _addSeriesBox.SelectedItem = _addSeries;
        _addFiltersLoading = prev;
    }

    private static bool MatchesPresetSearch(HardwarePreset pr, string query, string category = "")
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        string hay = $"{pr.Title} {pr.Detail} {pr.Company} {pr.Series} {category}";
        string compact = string.Concat(hay.Where(c => !char.IsWhiteSpace(c)));
        foreach (var part in query.Split(new[] { ' ', '\t', '　' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!hay.Contains(part, StringComparison.OrdinalIgnoreCase) &&
                !compact.Contains(part, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    private void FillAddList()
    {
        if (_addList == null) return;
        bool globalSearch = !string.IsNullOrWhiteSpace(_addSearch);
        var items = new List<(HardwarePreset Preset, string Category)>();
        if (globalSearch)
        {
            foreach (var cat in HardwarePresets.Categories)
            {
                foreach (var pr in HardwarePresets.For(cat))
                {
                    if (MatchesPresetSearch(pr, _addSearch, cat))
                        items.Add((pr, cat));
                }
            }
        }
        else
        {
            items = HardwarePresets.For(_addCategory)
                .Where(pr => (_addCompany == "全部公司" || pr.Company == _addCompany) &&
                             (_addSeries == "全部系列" || pr.Series == _addSeries))
                .Select(pr => (pr, _addCategory))
                .ToList();
        }
        if (_addCountLabel != null) _addCountLabel.Text = globalSearch ? $"全局共 {items.Count} 项" : $"共 {items.Count} 项";
        if (_addSearchClear != null) _addSearchClear.Visible = globalSearch;
        _addList.SuspendLayout();
        _addList.Controls.Clear();
        int y = 0;
        int pw = _pages.TryGetValue("添加硬件", out var addPage) ? Math.Max(300, (int)Math.Round(addPage.Width / T.Scale)) : PageW;
        foreach (var item in items)
        {
            var pr = item.Preset;
            string detailText = globalSearch ? $"【{item.Category}】{pr.Detail}" : pr.Detail;
            var row = new Panel { Location = new Point(S(0), S(y)), Size = new Size(S(pw - 8), S(60)), BackColor = T.Card };
            row.Paint += (_, e) =>
            {
                using var pen = new Pen(T.HeaderLine, 1);
                e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
            };
            row.Controls.Add(new Label
            {
                Text = pr.Title, ForeColor = T.Text, Font = T.F(14, FontStyle.Bold),
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
                Size = new Size(S(pw - 112), S(22)), Location = new Point(S(4), S(5)),
                TextAlign = ContentAlignment.MiddleLeft
            });
            row.Controls.Add(new Label
            {
                Text = detailText, ForeColor = T.Sub, Font = T.F(12),
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
                Size = new Size(S(pw - 112), S(20)), Location = new Point(S(4), S(29)),
                TextAlign = ContentAlignment.MiddleLeft
            });
            var b = MakeButton(pr.ActionText, false);
            b.Size = new Size(S(76), S(28));
            b.Location = new Point(S(pw - 92), S(16));
            var preset = pr;
            b.Click += (_, _) => ApplyPreset(preset, (Control.ModifierKeys & Keys.Shift) == Keys.Shift);
            row.Controls.Add(b);
            _addList.Controls.Add(row);
            y += 63;
        }
        if (items.Count == 0)
        {
            _addList.Controls.Add(new Label
            {
                Text = "没有符合条件的预设，请调整公司、系列筛选或搜索关键词。", ForeColor = T.Sub, Font = T.F(13),
                AutoSize = true, Location = new Point(S(4), S(8))
            });
            y = 40;
        }
        _addList.Height = S(y);
        _addList.ResumeLayout();
        if (_pages.TryGetValue("添加硬件", out var page))
        {
            page.Height = S(176 + y + 24);
            if (page.Visible) _host.AutoScrollMinSize = new Size(0, page.Height);
        }
    }

    private void ApplyPreset(HardwarePreset pr, bool append = false)
    {
        // 服务器整机：先弹二级窗口选择内存容量与显卡数量，确认后再整套套用
        if (pr.ApplyServer != null)
        {
            using var dlg = new ServerConfigDialog(pr);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            double memGb = dlg.SelectedMemoryGb;
            int gpuCount = dlg.SelectedGpuCount;
            pr.ApplyServer(_p, memGb, gpuCount);
            _p.Scenario = LoadScenarios.Custom;
            _p.NormalizeRanges();
            string target = pr.NavigateTo;
            RebuildBody();
            UpdateExtrasNav();
            ShowSection(_pages.ContainsKey(target) ? target : "系统");
            return;
        }
        // 默认添加覆盖同类已有配件；按住 Shift 点击“添加/套用”则追加新设备
        if (!pr.ReplacesAll && !append)
        {
            switch (pr.NavigateTo)
            {
                case "CPU": _p.Cpus.Clear(); break;
                case "存储": _p.Disks.Clear(); break;
                case "显卡": _p.Gpus.Clear(); break;
                case "网络": _p.Nets.Clear(); break;
                case "扩展设备": _p.Extras.Clear(); break;
            }
        }
        pr.Apply(_p);
        _p.Scenario = LoadScenarios.Custom;
        _p.NormalizeRanges();
        string nav = pr.NavigateTo;
        if (pr.ReplacesAll)
        {
            // 品牌机整套替换：重建全部页面，避免旧的系统页输入框/闭包覆盖新规格
            RebuildBody();
            UpdateExtrasNav();
            ShowSection(_pages.ContainsKey(nav) ? nav : "系统");
            return;
        }
        if (nav == "扩展设备")
        {
            if (!_pages.ContainsKey("扩展设备")) BuildExtras();
            else _rebuilders["扩展设备"]?.Invoke();
            UpdateExtrasNav();
            ShowSection("扩展设备");
            ScrollPageToBottom("扩展设备");
            return;
        }
        if (_rebuilders.TryGetValue(nav, out var rb)) rb();
        ShowSection(nav);
        ScrollPageToBottom(nav);
    }

    private void RebuildBody()
    {
        _host.SuspendLayout();
        _host.Controls.Clear();
        _pages.Clear();
        _fields.Clear();
        _rebuilders.Clear();
        _autoBoxes.Clear();
        _autoPairs.Clear();
        _addCatButtons.Clear();
        _addList = null;
        _addCompanyBox = null;
        _addSeriesBox = null;
        _addSearchBox = null;
        _addSearchClear = null;
        _addCountLabel = null;
        _schemeNameBox = null;
        _schemeList = null;
        _schemeStatus = null;
        BuildBody();
        _host.ResumeLayout();
    }

    private void ScrollPageToBottom(string name)
    {
        if (!_pages.TryGetValue(name, out var page)) return;
        _host.AutoScrollMinSize = new Size(0, page.Height);
        _host.PerformLayout();
        int max = Math.Max(0, page.Height - _host.ClientSize.Height);
        _host.AutoScrollPosition = new Point(0, max);
    }

    // ---------------- 页面容器 ----------------
    private Panel NewPage(string name)
    {
        var p = new Panel { Location = new Point(0, 0), Size = new Size(S(PageW), S(680)), BackColor = T.Card, Visible = false };
        _host.Controls.Add(p);
        _pages[name] = p;
        return p;
    }

    private void ShowSection(string name)
    {
        if (!_pages.ContainsKey(name))
        {
            if (name == "扩展设备" && _p.Extras.Count > 0)
            {
                BuildExtras();
                UpdateExtrasNav();
            }
            else name = "系统";
        }
        _section = name;
        if (name == "添加硬件") RefreshAddCategory();
        if (name == "配置方案") RefreshSchemeList();
        foreach (var kv in _pages) kv.Value.Visible = kv.Key == name;
        foreach (var kv in _navButtons)
        {
            kv.Value.Selected = kv.Key == name;
            kv.Value.Invalidate();
        }
        if (_addHardwareBtn != null)
        {
            _addHardwareBtn.Selected = name == "添加硬件";
            _addHardwareBtn.Invalidate();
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

    internal void DebugSaveAddCategory(string category, string path)
    {
        _addCategory = category;
        _addCompany = "全部公司";
        _addSeries = "全部系列";
        _addSearch = "";
        if (_addSearchBox != null) _addSearchBox.Text = "";
        DebugSave("添加硬件", path);
    }

    internal void DebugSaveAddFilter(string category, string company, string series, string path)
    {
        _addCategory = category;
        _addCompany = company;
        _addSeries = series;
        _addSearch = "";
        if (_addSearchBox != null) _addSearchBox.Text = "";
        DebugSave("添加硬件", path);
    }

    internal void DebugSaveAddSearch(string category, string query, string path)
    {
        _addCategory = category;
        _addCompany = "全部公司";
        _addSeries = "全部系列";
        _addSearch = query;
        if (_addSearchBox != null) _addSearchBox.Text = query;
        DebugSave("添加硬件", path);
    }

    internal bool DebugApplyPreset(string category, string titleContains, bool append = false)
    {
        var pr = HardwarePresets.For(category)
            .FirstOrDefault(x => x.Title.Contains(titleContains, StringComparison.OrdinalIgnoreCase));
        if (pr == null) return false;
        _suppressStateSave = true;
        ApplyPreset(pr, append);
        return true;
    }

    internal bool DebugApplyPresetGlobal(string titleContains, bool append = false)
    {
        foreach (var cat in HardwarePresets.Categories)
        {
            var pr = HardwarePresets.For(cat)
                .FirstOrDefault(x => x.Title.Contains(titleContains, StringComparison.OrdinalIgnoreCase));
            if (pr == null) continue;
            _suppressStateSave = true;
            ApplyPreset(pr, append);
            return true;
        }
        return false;
    }

    internal void DebugSaveScheme(string name)
    {
        if (_schemeNameBox != null) _schemeNameBox.Text = name;
        SaveCurrentScheme();
    }

    internal void DebugSwitchScheme(string name)
    {
        _suppressStateSave = true;
        SwitchScheme(name);
    }

    internal void DebugDeleteScheme(string name) => DeleteScheme(name, false);
    internal bool DebugRenameScheme(string oldName, string newName)
    {
        bool ok = SchemeStore.Rename(oldName, newName);
        if (ok) { _schemes = SchemeStore.Load(); RefreshSchemeList(); SetSchemeStatus("已重命名为：" + newName); }
        return ok;
    }
    internal bool DebugMoveScheme(string name, int delta)
    {
        bool ok = SchemeStore.Move(name, delta);
        if (ok) { _schemes = SchemeStore.Load(); RefreshSchemeList(); }
        return ok;
    }
    internal bool DebugToggleStartupScheme(string name)
    {
        bool isStartup = string.Equals(AppSettings.StartupScheme, name, StringComparison.OrdinalIgnoreCase);
        AppSettings.StartupScheme = isStartup ? "" : name;
        AppSettings.Save();
        RefreshSchemeList();
        return !isStartup;
    }
    internal string DebugExportJson()
    {
        ResolveAutoFields();
        ApplyFields();
        return ProfileStore.ToJson(_p);
    }
    internal bool DebugImportJson(string json)
    {
        var imp = ProfileStore.FromJson(json);
        if (imp == null) return false;
        ApplyImportedProfile(imp, "已导入配置。");
        return true;
    }
    internal string DebugSchemeState() =>
        $"startup={AppSettings.StartupScheme}; schemes=[{string.Join(", ", SchemeStore.Load().Select(s => s.Name))}]";
    internal string DebugAutoState(Profile p) =>
        $"Mem total={p.Mem.TotalGb:0.0} used={p.Mem.UsedGb:0.0} usedRange={p.MemUsedMin:0.0}~{p.MemUsedMax:0.0} cached={p.Mem.CachedGb:0.0} committed={p.Mem.CommittedGb:0.0}; " +
        $"CPU0 load={p.Cpu.LoadLo:0.##}~{p.Cpu.LoadHi:0.##} ghz={p.Cpu.GhzLo:0.##}~{p.Cpu.GhzHi:0.##}; " +
        $"GPU0 ded={p.Gpus[0].DedLo:0.##}~{p.Gpus[0].DedHi:0.##} shared={p.Gpus[0].SharedLo:0.##}~{p.Gpus[0].SharedHi:0.##}";

    internal string DebugDescribe() =>
        $"CPU={_p.Cpus.Count} [{string.Join(", ", _p.Cpus.Select(c => c.Name))}]; GPU={_p.Gpus.Count} [{string.Join(", ", _p.Gpus.Select(g => g.Name))}]; Disk={_p.Disks.Count} [{string.Join(", ", _p.Disks.Select(d => d.Letters + " " + d.Model))}]; Net={_p.Nets.Count}; Extra={_p.Extras.Count}";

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

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDwm();
    }

    // 与 Win11/UWP 对话框一致的 DWM 圆角与深色模式属性
    private void ApplyDwm()
    {
        if (!IsHandleCreated) return;
        try
        {
            int dark = T.Dark ? 1 : 0, round = 2;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WM_SETTINGCHANGE && m.Msg != WM_THEMECHANGED) return;
        if (!IsHandleCreated) return;
        if (T.ThemeMode != "system") { _lastDark = T.Dark; return; }
        try
        {
            T.ApplyTheme("system");
            if (T.Dark == _lastDark) return; // 本窗口已经应用过该明暗状态
            _lastDark = T.Dark;
            ApplyDwm();
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed) return;
                try { ResolveAutoFields(); ApplyFields(); } catch { }
                ReloadAll(_section);
                (Owner as MainForm)?.RefreshThemeFromSettings();
            }));
        }
        catch { }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(T.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // 标题栏：与主窗口同一套字体/位置/图标（Microsoft YaHei UI 12 DIP Regular）
        using (var br = new SolidBrush(T.Rail)) g.FillRectangle(br, new Rectangle(0, 0, Width, S(TitleH)));
        if (_icoApp != null)
            g.DrawImage(_icoApp, new Rectangle(T.P(17.4f), T.P(15.3f), T.P(16.4f), T.P(16.4f)));
        using (var b = new SolidBrush(T.Text)) g.DrawString("任务管理器 — 系统规格", _fTitle, b, S(54), S(17));

        var closeRect = new Rectangle(Width - S(46), 0, S(46), S(TitleH));
        using (var cf = new Font("Segoe Fluent Icons", 10f * 0.75f, FontStyle.Regular, GraphicsUnit.Point))
            TextRenderer.DrawText(g, "\uE8BB", cf, closeRect, T.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        using (var pen = new Pen(T.HeaderLine, 1)) g.DrawLine(pen, 0, S(TitleH), Width, S(TitleH));
        // Win11/UWP 圆角边框（与 DWM 圆角一致）
        int rr = Math.Max(1, S(8));
        using var bp = new GraphicsPath();
        float bw = Width - 1f, bh = Height - 1f, d = rr * 2f;
        bp.AddArc(0.5f, 0.5f, d, d, 180, 90);
        bp.AddArc(bw - 0.5f - d, 0.5f, d, d, 270, 90);
        bp.AddArc(bw - 0.5f - d, bh - 0.5f - d, d, d, 0, 90);
        bp.AddArc(0.5f, bh - 0.5f - d, d, d, 90, 90);
        bp.CloseFigure();
        using (var pen = new Pen(T.WindowBorder, 1)) g.DrawPath(pen, bp);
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
        _p.NormalizeRanges();
    }

    private void ApplyDefault()
    {
        // 恢复默认 = 重新读取本机真实硬件（CPU / 内存 / 显卡 / 网卡）
        var d = HardwareDetect.Detect();
        d.NormalizeRanges();
        _p.Scenario = LoadScenarios.Custom;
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
        UpdateExtrasNav();
        ShowSection(_pages.ContainsKey(_section) ? _section : "系统");
    }

    private void ThemeCombo(ComboBox cb)
    {
        if (!T.Dark) return;
        cb.FlatStyle = FlatStyle.Flat;
        cb.DrawMode = DrawMode.OwnerDrawFixed;
        cb.ItemHeight = Math.Max(18, S(22));
        cb.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using var bg = new SolidBrush(sel ? T.MenuHover : T.InputBg);
            e.Graphics.FillRectangle(bg, e.Bounds);
            string txt = cb.Items[e.Index]?.ToString() ?? "";
            TextRenderer.DrawText(e.Graphics, txt, cb.Font, e.Bounds, T.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
    }

    private static int ParseInt(string s, int fallback) => int.TryParse(s.Trim(), out var v) ? v : fallback;
    private static double ParseD(string s, double fallback) =>
        double.TryParse(s.Trim(), out var v) ? v : fallback;
}

// 深色模式下原生 ComboBox 的箭头按钮仍是浅色，这里在绘制后补上深色箭头区域
internal sealed class ThemedComboBox : ComboBox
{
    public bool Dark;
    private const int WM_PAINT = 0x000F, WM_PRINT = 0x0317;

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (!Dark) return;
        try
        {
            if (m.Msg == WM_PAINT)
            {
                using var g = Graphics.FromHwnd(Handle);
                PaintArrow(g);
            }
            else if (m.Msg == WM_PRINT && m.WParam != IntPtr.Zero)
            {
                using var g = Graphics.FromHdc(m.WParam);
                PaintArrow(g);
            }
        }
        catch { }
    }

    private void PaintArrow(Graphics g)
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w <= 4 || h <= 4) return;
        int aw = Math.Max(18, T.P(20));
        aw = Math.Min(aw, w - 2);
        var r = new Rectangle(w - aw, 1, aw - 1, h - 2);
        using (var bg = new SolidBrush(T.InputBg)) g.FillRectangle(bg, r);
        using (var border = new Pen(T.FieldLine, 1))
        {
            g.DrawLine(border, w - aw, 0, w - aw, h);
            g.DrawRectangle(border, 0, 0, w - 1, h - 1);
        }
        using var pen = new Pen(T.Text, Math.Max(1.2f, T.Q(1.2f)));
        float cx = w - aw / 2f - T.Q(0.5f), cy = h / 2f;
        float dx = T.Q(4f), dy = T.Q(2f);
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawLines(pen, new[]
        {
            new PointF(cx - dx, cy - dy), new PointF(cx, cy + dy), new PointF(cx + dx, cy - dy)
        });
        g.SmoothingMode = old;
    }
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
            using var sb = new SolidBrush(T.HoverRow);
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