// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TaskMgr;

public class MainForm : Form
{
    private readonly Profile _p;
    private readonly PerfPage _page;
    private readonly ProcessPage _procPage;
    private readonly AppHistoryPage _histPage;
    private readonly StartupAppsPage _startupPage;
    private readonly UsersPage _usersPage;
    private readonly DetailsPage _detailsPage;
    private readonly ServicesPage _servicesPage;
    private readonly SettingsPage _settingsPage;
    private readonly ChromeLayer _chrome;
    private readonly TextBox _searchBox;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private int _activeNav = 2;
    private readonly List<(int id, Rectangle rect)> _pageCmdRects = new();
    private Rectangle _overflowRect = Rectangle.Empty;
    internal bool BsodOpen;
    internal int ActiveNav => _activeNav;

    private Image? _icoApp;
    private Font _fTitle = null!, _fRun = null!, _fHeader = null!;
    private string? _glyphFamily;
    private int _hover = -1;
    private int _hot = -1;
    private bool _max;
    private int _edge;
    private readonly bool _restoreUi;
    private NotifyIcon? _tray;
    private ContextMenuStrip? _trayMenu;
    private bool _resizing;
    private int _resizeEdge;
    private Point _resizeStart;
    private Rectangle _resizeStartBounds;
    private bool _dragging, _dragMoved, _dragFromMax;
    private Point _dragStartCursor, _dragOffset;
    private Rectangle _dragStartBounds;
    private Size _dragSize;
    private int _lastTitleDownTicks;
    private Point _lastTitleDownScreen;
    private bool _lastDark;
    private bool _editorOpen;
    private long _uptimeBase;
    private DateTime _uptimeSince;

    private const int MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, WM_HOTKEY = 0x0312;
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_SETTINGCHANGE = 0x001A, WM_THEMECHANGED = 0x031A;
    private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO
    {
        public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize;
    }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO
    {
        public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags;
    }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    // 真机 24H2 导航栏 / 工具栏图标直接取自反编译的 XAML（Segoe Fluent Icons，矢量字形，任意 DPI 清晰）：
    // NavigationControl.xaml: Processes=ECAA Performance=E9D9 AppHistory=E81C StartupApps=EC4A Users=E716 Details=E8FD Services=EA86；
    // ProcessesPage.xaml: RunNewTask=EFDA；WinUI 模板默认：菜单 E700、设置 E713。
    private const string GMenu = "\uE700", GProc = "\uECAA", GPerf = "\uE9D9", GHist = "\uE81C", GStart = "\uEC4A",
        GUsers = "\uE716", GDetails = "\uE8FD", GServices = "\uEA86", GSettings = "\uE713", GRun = "\uEFDA";
    private const string GEnd = "\uE733", GEff = "\uF1E8";

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    public static Image? Res(string name)
    {
        try
        {
            var asm = typeof(MainForm).Assembly;
            using var s = asm.GetManifestResourceStream("TaskMgr.Resources." + name + ".png");
            if (s == null) return null;
            return Image.FromStream(s);
        }
        catch { return null; }
    }

    public MainForm() : this(ProfileStore.Load(), true) { }

    internal MainForm(Profile p) : this(p, false) { }

    internal MainForm(Profile p, bool restoreUi)
    {
        _p = p;
        _restoreUi = restoreUi;
        _uptimeBase = _p.UptimeSeconds;
        _uptimeSince = DateTime.UtcNow;
        Text = "任务管理器";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        try
        {
            var s = typeof(MainForm).Assembly.GetManifestResourceStream("TaskMgr.app.ico");
            if (s != null) { using var ms = s; Icon = new Icon(ms); }
        }
        catch { }

        T.Init(DeviceDpi / 96f);
        T.ApplyTheme(AppSettings.ThemeMode);
        _lastDark = T.Dark;
        BackColor = T.Bg;
        DoubleBuffered = true;
        ClientSize = new Size(T.P(1360f), T.P(795f));
        // 标题栏/运行按钮/导航栏全部改用 Segoe Fluent Icons 矢量字形；只保留 256px 的 app-icon 用于标题栏
        _icoApp = Res("app-icon");

        InitFonts();

        string startCode = _restoreUi ? AppSettings.LastPage : "perf";
        if (_restoreUi && AppSettings.LastExitUtcTicks == 0) startCode = AppSettings.DefaultStartPage;
        _activeNav = NavFromPageCode(startCode);
        _page = new PerfPage(_p) { Location = new Point(T.P(48), T.P(102)), Size = new Size(Width - T.P(48), Height - T.P(102)), Host = this };
        _page.ViewStateChanged += OnPageViewStateChanged;
        _procPage = new ProcessPage(_p) { Location = new Point(T.P(48), T.P(102)), Size = new Size(Width - T.P(48), Height - T.P(102)), Host = this };
        _histPage = new AppHistoryPage(_p) { Host = this };
        _histPage.Init();
        _startupPage = new StartupAppsPage(_p) { Host = this };
        _startupPage.Init();
        _usersPage = new UsersPage(_p) { Host = this };
        _usersPage.Init();
        _detailsPage = new DetailsPage(_p) { Host = this };
        _detailsPage.Init();
        _servicesPage = new ServicesPage(_p) { Host = this };
        _servicesPage.Init();
        _settingsPage = new SettingsPage(_p) { Host = this };
        foreach (var pg in AllPages())
        {
            if (pg == null) continue;
            pg.Visible = false;
            Controls.Add(pg);
        }
        _chrome = new ChromeLayer(this) { Dock = DockStyle.Fill };
        Controls.Add(_chrome);

        // 标题栏搜索框（进程页真实控件；其他页隐藏）。无边框 TextBox + EM_SETCUEBANNER 占位符。
        _searchBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(249, 251, 252),
            ForeColor = ProcTextColor,
            Font = T.Make(T.FamCjk, 12f),
            TabStop = true,
            Visible = false
        };
        _searchBox.HandleCreated += (_, _) =>
            SendMessage(_searchBox.Handle, 0x1501, (IntPtr)1, "键入要搜索的名称、发布者或 PID");
        _searchBox.TextChanged += (_, _) => _procPage.SetFilter(_searchBox.Text);
        _searchBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (_searchBox.TextLength > 0) _searchBox.Clear();
                else _procPage.Focus();
                e.SuppressKeyPress = true;
            }
        };
        _chrome.Controls.Add(_searchBox);
        LayoutPage();
        var active = PageForNav(_activeNav) ?? _page;
        active.Visible = true;
        active.BringToFront();

        _timer.Tick += Timer_Tick;
        ApplyRuntimeSettings();
        _timer.Start();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UpdateDwmAttributes();
        T.Init(DeviceDpi / 96f);
        var want = new Size(T.P(1360f), T.P(795f));
        ClientSize = want;
        for (int k = 0; k < 3 && ClientSize != want; k++)
            ClientSize = new Size(want.Width - (ClientSize.Width - want.Width), want.Height - (ClientSize.Height - want.Height));
        MinimumSize = new Size(T.P(760), T.P(480));
        LayoutPage();
        _chrome.Invalidate();
        RegisterHotKey(Handle, 1, MOD_CONTROL | MOD_ALT, 'M');
    }

    // DWM 深色标题栏属性 + 圆角策略：普通窗口圆角，最大化/全屏改为直角
    private void UpdateDwmAttributes()
    {
        if (!IsHandleCreated) return;
        try
        {
            int dark = T.Dark ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            int corner = WindowState == FormWindowState.Maximized ? 1 : 2; // 1=DONOTROUND, 2=ROUND
            DwmSetWindowAttribute(Handle, 33, ref corner, 4);
        }
        catch { }
    }

    // 开机时长按真实墙钟推进：计时器延迟/系统睡眠后不会落后
    private void SyncUptime()
    {
        long elapsed = (long)Math.Max(0, (DateTime.UtcNow - _uptimeSince).TotalSeconds);
        _p.UptimeSeconds = _uptimeBase + elapsed;
    }

    private void RebaseUptime()
    {
        _uptimeBase = _p.UptimeSeconds;
        _uptimeSince = DateTime.UtcNow;
    }

    // 保存配置时同步记录时钟，保证异常退出后下次启动仍能和配置里的 uptime 对齐
    private void PersistProfile()
    {
        SyncUptime();
        ProfileStore.Save(_p);
        if (_restoreUi)
        {
            AppSettings.LastExitUtcTicks = DateTime.UtcNow.Ticks;
            AppSettings.Save();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_restoreUi)
        {
            try
            {
                SyncUptime();
                var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                string state = WindowState == FormWindowState.Maximized ? "max" : "normal";
                AppSettings.WindowBounds = $"{state}|{b.X},{b.Y},{b.Width},{b.Height}";
                AppSettings.WindowScale = T.Scale;
                AppSettings.LastDevice = _page.CurrentDeviceKey;
                AppSettings.LastCpuView = _page.CurrentCpuViewFlags;
                AppSettings.LastPage = PageCodeForNav(_activeNav);
                AppSettings.LastExitUtcTicks = DateTime.UtcNow.Ticks;
                ProfileStore.Save(_p);
                AppSettings.Save();
            }
            catch { }
        }
        try { _tray?.Dispose(); _trayMenu?.Dispose(); } catch { }
        UnregisterHotKey(Handle, 1);
        base.OnFormClosed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) { ShowEditor(); return; }
        if (m.Msg == WM_GETMINMAXINFO && m.LParam != IntPtr.Zero)
        {
            base.WndProc(ref m);
            try
            {
                var mmi = Marshal.PtrToStructure<MINMAXINFO>(m.LParam);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                IntPtr mon = MonitorFromWindow(Handle, 2); // MONITOR_DEFAULTTONEAREST
                if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi))
                {
                    mmi.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
                    mmi.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
                    mmi.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
                    mmi.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
                    mmi.ptMinTrackSize.X = MinimumSize.Width;
                    mmi.ptMinTrackSize.Y = MinimumSize.Height;
                    Marshal.StructureToPtr(mmi, m.LParam, false);
                }
            }
            catch { }
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == WM_SETTINGCHANGE || m.Msg == WM_THEMECHANGED)
            CheckSystemThemeLive();
    }

    // 跟随系统：系统切换浅色/深色时实时刷新（UWP 同款行为）
    private void CheckSystemThemeLive()
    {
        if (!IsHandleCreated) return;
        if (T.ThemeMode != "system") { _lastDark = T.Dark; return; }
        try
        {
            T.ApplyTheme("system");
            if (T.Dark == _lastDark) return;
            _lastDark = T.Dark;
            BackColor = T.Bg;
            UpdateDwmAttributes();
            _page?.Reload();
            _page?.Invalidate();
            _procPage?.Invalidate();
            _settingsPage?.RefreshTheme();
            LayoutPage();
            InvalidateAllPages();
            _chrome?.Invalidate();
            Invalidate(true);
        }
        catch { }
    }

    // 供编辑窗口切换外观模式时实时同步主窗口
    internal void RefreshThemeFromSettings()
    {
        try
        {
            T.ApplyTheme(AppSettings.ThemeMode);
            _lastDark = T.Dark;
            BackColor = T.Bg;
            UpdateDwmAttributes();
            _page?.Reload();
            _page?.Invalidate();
            _procPage?.Invalidate();
            _settingsPage?.RefreshTheme();
            LayoutPage();
            InvalidateAllPages();
            _chrome?.Invalidate();
            Invalidate(true);
        }
        catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FitClient();
        if (_restoreUi)
        {
            RestoreWindowFromSettings();
            SetupTray();
            _page.RestoreView(AppSettings.LastDevice, AppSettings.LastCpuView);
        }
        if (_activeNav == 1) _procPage.Focus();
        else if (_activeNav == 8) _settingsPage.Focus();
    }

    private void OnPageViewStateChanged()
    {
        if (!_restoreUi) return;
        SaveViewState();
    }

    private void SaveViewState()
    {
        try
        {
            AppSettings.LastDevice = _page.CurrentDeviceKey;
            AppSettings.LastCpuView = _page.CurrentCpuViewFlags;
            AppSettings.Save();
        }
        catch { }
    }

    private void RestoreWindowFromSettings()
    {
        try
        {
            string s = AppSettings.WindowBounds;
            if (string.IsNullOrWhiteSpace(s)) return;
            var parts = s.Split('|');
            if (parts.Length < 2) return;
            var nums = parts[1].Split(',');
            if (nums.Length != 4 || !int.TryParse(nums[0], out int x) || !int.TryParse(nums[1], out int y) ||
                !int.TryParse(nums[2], out int w) || !int.TryParse(nums[3], out int h)) return;
            // 跨 DPI 重启时按 DIP 保持相同的窗口逻辑尺寸（旧版配置没有 WindowScale 时原样恢复）
            double savedScale = AppSettings.WindowScale;
            if (savedScale > 0.01 && Math.Abs(savedScale - T.Scale) > 0.001)
            {
                double f = T.Scale / savedScale;
                int cx = x + w / 2, cy = y + h / 2;
                w = Math.Max(MinimumSize.Width, (int)Math.Round(w * f));
                h = Math.Max(MinimumSize.Height, (int)Math.Round(h * f));
                x = cx - w / 2;
                y = cy - h / 2;
            }
            var wa = Screen.FromPoint(new Point(x + w / 2, y + h / 2)).WorkingArea;
            if (w < MinimumSize.Width || h < MinimumSize.Height) return;
            // 保证标题栏至少有一部分在屏幕工作区内
            if (x > wa.Right - T.P(120) || x + w < wa.Left + T.P(120) || y > wa.Bottom - T.P(48) || y + h < wa.Top + T.P(48)) return;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(x, y, w, h);
            if (parts[0] == "max") ToggleMaximize(true);
            LayoutPage();
            _page?.Relayout();
            _chrome.Invalidate();
        }
        catch { }
    }

    private void SetupTray()
    {
        try
        {
            _trayMenu = new ContextMenuStrip();
            var show = new ToolStripMenuItem("显示主窗口");
            show.Click += (_, _) => { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Show(); Activate(); };
            var exit = new ToolStripMenuItem("退出 TaskMgr");
            exit.Click += (_, _) => Close();
            _trayMenu.Items.Add(show);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exit);
            _tray = new NotifyIcon { Icon = Icon, Text = "任务管理器", Visible = true, ContextMenuStrip = _trayMenu };
            _tray.DoubleClick += (_, _) => { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Show(); Activate(); };
        }
        catch { }
    }

    internal void ApplyThemeMode(string mode)
    {
        AppSettings.ThemeMode = T.NormalizeMode(mode);
        AppSettings.Save();
        T.ApplyTheme(AppSettings.ThemeMode);
        _lastDark = T.Dark;
        BackColor = T.Bg;
        UpdateDwmAttributes();
        if (_page != null) { _page.Reload(); _page.Invalidate(); }
        _procPage?.Invalidate();
        _settingsPage?.RefreshTheme();
        LayoutPage();
        InvalidateAllPages();
        _chrome?.Invalidate();
        Invalidate(true);
    }

    private bool IsAutoStartEnabled()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            return k?.GetValue("TaskMgr") != null;
        }
        catch { return false; }
    }

    private void ToggleAutoStart()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k == null) return;
            if (IsAutoStartEnabled()) k.DeleteValue("TaskMgr", false);
            else
            {
                string exe = Environment.ProcessPath ?? Application.ExecutablePath;
                k.SetValue("TaskMgr", $"\"{exe}\"");
            }
        }
        catch { }
    }

    internal void OpenSettingsMenu(Point screenPt)
    {
        var scenarioItems = new List<ChartMenuItem>();
        string currentScenario = LoadScenarios.Normalize(_p.Scenario);
        foreach (var (key, name) in LoadScenarios.All)
        {
            string k = key;
            scenarioItems.Add(new ChartMenuItem
            {
                Text = name, Radio = true, Checked = currentScenario == k,
                OnClick = () => ApplyLoadScenario(k)
            });
        }
        var items = new List<ChartMenuItem>
        {
            new() { Text = "场景负载", Sub = scenarioItems },
            ChartMenuItem.Sep(),
            new() { Text = "跟随系统", Radio = true, Checked = AppSettings.ThemeMode == "system", OnClick = () => ApplyThemeMode("system") },
            new() { Text = "浅色", Radio = true, Checked = AppSettings.ThemeMode == "light", OnClick = () => ApplyThemeMode("light") },
            new() { Text = "深色", Radio = true, Checked = AppSettings.ThemeMode == "dark", OnClick = () => ApplyThemeMode("dark") },
            ChartMenuItem.Sep(),
            new() { Text = "开机自动启动", Checked = IsAutoStartEnabled(), OnClick = ToggleAutoStart },
            new() { Text = "系统规格编辑器…", Shortcut = "F2", OnClick = ShowEditor },
            ChartMenuItem.Sep(),
            new() { Text = "还原默认窗口大小", OnClick = () => { WindowState = FormWindowState.Normal; FitClient(); CenterToScreen(); LayoutPage(); _page?.Relayout(); _chrome.Invalidate(); } },
        };
        ChartPopupMenu.ShowMenu(items, screenPt, this);
    }

    internal void ApplyLoadScenario(string key)
    {
        key = LoadScenarios.Normalize(key);
        _page.ApplyScenario(key);
        _procPage?.ReloadProfile();
        _histPage?.ReloadProfile();
        _startupPage?.ReloadProfile();
        _usersPage?.ReloadProfile();
        _detailsPage?.ReloadProfile();
        _servicesPage?.ReloadProfile();
        PersistProfile();
    }

    // 把客户区精确锁定为 1360×795 DIP（125% = 1700×994 px）。
    // 句柄创建完成后 WinForms 会再按缓存的非客户边框修正一次窗口尺寸（高度多出 47px），
    // 所以显示时和离屏自检都要在句柄就绪后再锁一次。
    internal void FitClient(float? scaleOverride = null, SizeF? logicalClient = null)
    {
        T.Init(scaleOverride ?? DeviceDpi / 96f);
        MinimumSize = new Size(T.P(760), T.P(480));
        var wa = Screen.FromControl(this).WorkingArea;
        Size want;
        if (logicalClient.HasValue)
        {
            // 跨 DPI 监视器移动时保持逻辑尺寸不变，只按新缩放换算像素
            int maxW = Math.Max(MinimumSize.Width, wa.Width - T.P(24));
            int maxH = Math.Max(MinimumSize.Height, wa.Height - T.P(24));
            want = new Size(
                Math.Min(maxW, Math.Max(MinimumSize.Width, (int)Math.Round(logicalClient.Value.Width * T.Scale))),
                Math.Min(maxH, Math.Max(MinimumSize.Height, (int)Math.Round(logicalClient.Value.Height * T.Scale))));
        }
        else
        {
            want = new Size(Math.Min(T.P(1360f), Math.Max(T.P(600), wa.Width - T.P(24))),
                            Math.Min(T.P(795f), Math.Max(T.P(420), wa.Height - T.P(24))));
        }
        ClientSize = want;
        for (int k = 0; k < 3 && ClientSize != want; k++)
            ClientSize = new Size(want.Width - (ClientSize.Width - want.Width), want.Height - (ClientSize.Height - want.Height));
        LayoutPage();
        if (_page != null) _page.Relayout();
        _procPage?.Relayout();
        _chrome?.Invalidate();
        Invalidate(true);
    }

    private void ToggleMaximize(bool? forceMax = null, Rectangle? area = null)
    {
        bool toMax = forceMax ?? WindowState != FormWindowState.Maximized;
        MaximizedBounds = area ?? Screen.FromControl(this).WorkingArea;
        if (toMax)
        {
            if (WindowState != FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
        }
        else
        {
            if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
            LayoutPage();
            _page?.Relayout();
            _procPage?.Relayout();
            RelayoutOtherPages();
        }
        _max = WindowState == FormWindowState.Maximized;
        UpdateDwmAttributes();
        _chrome?.Invalidate();
    }

    // 页面区域始终跟随客户区：左边距 48 DIP、顶部 102 DIP（标题栏 52 + 页头 50），右侧/底部随窗口伸缩
    private void LayoutPage()
    {
        int l = RailW, t = ContentTop;
        var sz = new Size(Math.Max(0, Width - l), Math.Max(0, Height - t));
        foreach (var pg in AllPages())
        {
            if (pg == null) continue;
            if (pg == _settingsPage)
            {
                pg.Location = new Point(l, TitleH);
                pg.Size = new Size(Math.Max(0, Width - l), Math.Max(0, Height - TitleH));
            }
            else
            {
                pg.Location = new Point(l, t);
                pg.Size = sz;
            }
        }
        _histPage?.Relayout();
        _startupPage?.Relayout();
        _usersPage?.Relayout();
        _detailsPage?.Relayout();
        _servicesPage?.Relayout();
        _settingsPage?.Relayout();
        LayoutSearchBox();
    }

    // 标题栏文字 / “性能”页头 / “运行新任务” 按真机 24H2 截图核对：
    // 标题 12 DIP 常规、页头 14 DIP 常规、按钮 12 DIP 常规
    private void InitFonts()
    {
        _fTitle?.Dispose();
        _fRun?.Dispose();
        _fHeader?.Dispose();
        _fTitle = T.Make(T.FamCjk, 12);
        _fRun = T.Make(T.FamCjk, 12);
        _fHeader = T.Make(T.FamCjk, 14, FontStyle.Bold);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        float oldScale = T.Scale > 0.01f ? T.Scale : (e.DeviceDpiOld > 0 ? e.DeviceDpiOld / 96f : 1f);
        Size oldClient = ClientSize;
        SizeF logical = new SizeF(oldClient.Width / oldScale, oldClient.Height / oldScale);
        float scale = e.DeviceDpiNew / 96f;
        T.Init(scale);
        base.OnDpiChanged(e);
        T.Init(scale);
        InitFonts();
        if (WindowState == FormWindowState.Normal)
        {
            FitClient(scale, logical);
        }
        else
        {
            MinimumSize = new Size(T.P(760), T.P(480));
            LayoutPage();
            _page?.Relayout();
            _procPage?.Relayout();
            RelayoutOtherPages();
        }
        UpdateDwmAttributes();
        _chrome?.Invalidate();
        Invalidate(true);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F2 || (e.Control && e.Shift && e.KeyCode == Keys.M))
        {
            ShowEditor(); e.Handled = true;
        }
        else if (_activeNav == 2 && e.Control && e.KeyCode == Keys.C && !(e.Shift || e.Alt))
        {
            _page.CopyInfo(); e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_activeNav == 1 && !_searchBox.Focused && _procPage != null && _procPage.HandleKey(keyData)) return true;
        if (_activeNav >= 3 && _activeNav <= 7)
        {
            if (PageForNav(_activeNav) is TaskTablePage tp && tp.HandleKey(keyData)) return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void ShowEditor()
    {
        // 全局热键（Ctrl+Alt+M）在模态编辑窗/假蓝屏期间仍会送到主窗口，防止叠开
        if (_editorOpen || BsodOpen) return;
        _editorOpen = true;
        float prevScale = T.Scale;
        SyncUptime();
        long upAtOpen = _p.UptimeSeconds;
        var openAt = DateTime.UtcNow;
        try
        {
            using var dlg = new EditDialog(_p);
            dlg.ShowDialog(this);
            long openElapsed = (long)Math.Max(0, (DateTime.UtcNow - openAt).TotalSeconds);
            if (_p.UptimeSeconds == upAtOpen) _p.UptimeSeconds = upAtOpen + openElapsed;
            RebaseUptime();
            if (dlg.Saved)
            {
                _p.NormalizeRanges();
                PersistProfile();
            }
            // 取消/关闭时 _p 已在 OnFormClosed 里还原；编辑期间可能因切主题触发了 Reload（主页面曾按临时数据重建），
            // 这里统一按最终 _p 重新 Reload，保证主页面设备列表与配置一致。
            _page.Reload();
            _procPage?.ReloadProfile();
            _histPage?.ReloadProfile();
            _startupPage?.ReloadProfile();
            _usersPage?.ReloadProfile();
            _detailsPage?.ReloadProfile();
            _servicesPage?.ReloadProfile();
            _settingsPage?.RefreshTheme();
            RelayoutOtherPages();
        }
        finally
        {
            _editorOpen = false;
            T.Init(prevScale);
            if (_restoreUi)
            {
                UpdateDwmAttributes();
                _chrome?.Invalidate();
                _page?.Invalidate();
                _procPage?.Invalidate();
                InvalidateAllPages();
            }
        }
    }

    
    // ---------------- 绘制 ----------------
    // 真机 125% 截图像素实测：标题栏 65px=52 DIP，页头 63px≈50 DIP，内容区起点 102 DIP
    private int TitleH => T.P(52);
    private int RailW => T.P(48);
    private int HeaderH => T.P(50);
    private int ContentTop => T.P(102);
    private int BtnW => T.P(46);
    private static Color ProcTextColor => T.Dark ? T.Text : Color.Black;

    private Rectangle BtnRect(int i) => new(Width - BtnW * (3 - i), 0, BtnW, TitleH);
    private int[] NavCenters => new[]
    {
        77, 116, 155, 197, 236, 276, 316, 357
    };

    // ---------------- 标题栏搜索框（真机 24H2 进程页顶部 AutoSuggestBox） ----------------
    private bool SearchBoxVisible => _activeNav == 1 && Width / Math.Max(0.01f, T.Scale) >= 900f;

    private Rectangle SearchBoxRectPx()
    {
        int w = T.P(455f), h = T.P(32f);
        // 真机窗口 1356 DIP 时框左 427 DIP，近似水平居中略偏左；随窗口宽度伸缩，窄窗隐藏
        int left = Math.Max(T.P(64f), (Width - w) / 2 - T.P(23.5f));
        int top = (TitleH - h) / 2;
        return new Rectangle(left, top, w, h);
    }

    private bool _searchDark;
    private float _searchScale = -1f;

    private void SyncSearchBoxTheme()
    {
        if (_searchBox == null) return;
        bool dark = T.Dark;
        float sc = T.Scale;
        if (dark == _searchDark && Math.Abs(sc - _searchScale) < 0.001f) return;
        _searchDark = dark;
        _searchScale = sc;
        // 注意：Control.Font 的 setter 会按值比较字体；若新旧字体属性相同会跳过赋值，
        // 此时不能直接 Dispose 旧字体，否则搜索框会继续持有已释放的 Font，创建句柄时抛 Font.ToHfont 异常
        var want = T.Make(T.FamCjk, 12f);
        if (!_searchBox.Font.Equals(want))
        {
            var old = _searchBox.Font;
            _searchBox.Font = want;
            old?.Dispose();
        }
        else want.Dispose();
        _searchBox.BackColor = dark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(249, 251, 252);
        _searchBox.ForeColor = ProcTextColor;
    }

    private void LayoutSearchBox()
    {
        if (_searchBox == null) return;
        SyncSearchBoxTheme();
        bool show = SearchBoxVisible;
        _searchBox.Visible = show;
        if (!show) return;
        var r = SearchBoxRectPx();
        int x = r.Left + T.P(46f);
        int w = Math.Max(40, r.Right - T.P(10f) - x);
        int preferred = Math.Max(T.P(20f), _searchBox.PreferredHeight);
        int h = Math.Min(r.Height - T.P(4f), preferred);
        int y = r.Top + (r.Height - h) / 2;
        _searchBox.SetBounds(x, y, w, h);
    }

    private void DrawSearchBox(Graphics g)
    {
        if (!SearchBoxVisible) return;
        var r = SearchBoxRectPx();
        bool dark = T.Dark;
        Color fill = dark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(249, 251, 252);
        FillRound(g, r, fill, T.P(4));
        if (dark)
        {
            using var border = new Pen(Color.FromArgb(60, 60, 60), 1);
            g.DrawRectangle(border, r.X, r.Y, r.Width - 1, r.Height - 1);
        }
        // 搜索图标在框左内，占位符由 TextBox cue banner 绘制
        DrawGlyph(g, "\uE721", (r.Left / T.Scale) + 22.4f, r.Top / T.Scale + 16f, 14f, T.Sub);
    }

    internal void DrawChrome(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // 导航栏 + 标题栏底色
        using (var br = new SolidBrush(T.Rail))
        {
            g.FillRectangle(br, new Rectangle(0, 0, Width, TitleH));
            g.FillRectangle(br, new Rectangle(0, TitleH, RailW, Height - TitleH));
        }
        int hy = TitleH;
        int cr = T.P(8); // 取自反编译 XAML：PageFrameOverlayStyle CornerRadius="8,0,0,0"
        using (var path = new GraphicsPath())
        {
            path.AddArc(RailW, hy, cr * 2, cr * 2, 180, 90);
            path.AddLine(RailW + cr, hy, Width, hy);
            path.AddLine(Width, hy, Width, hy + HeaderH);
            path.AddLine(Width, hy + HeaderH, RailW, hy + HeaderH);
            path.AddLine(RailW, hy + HeaderH, RailW, hy + cr);
            path.CloseFigure();
            using var wb = new SolidBrush(T.Card);
            g.FillPath(wb, path);
        }
        using (var pen = new Pen(T.RailLine, 1))
        {
            g.DrawLine(pen, RailW - 1, hy + cr, RailW - 1, Height);
            using var border = new GraphicsPath();
            border.AddArc(RailW - 1, hy, cr * 2, cr * 2, 180, 90);
            border.AddLine(RailW - 1 + cr, hy, Width, hy);
            g.DrawPath(pen, border);
        }

        // 标题栏图标按真机可见包围盒 20×16px @1700 宽、可见区左上 (22,22) 绘制（256px 高清源，不再模糊）
        DrawIcon(g, _icoApp, 17.4f, 17.2f, 16.4f);
        DrawText(g, "任务管理器", _fTitle, ProcTextColor, T.P(54), T.P(18));

        // 标题栏搜索框
        DrawSearchBox(g);

        // 窗口按钮
        DrawCaption(g, 0, "\uE921");
        DrawCaption(g, 1, _max ? "\uE923" : "\uE922");
        DrawCaption(g, 2, "\uE8BB");

        // 导航图标（Segoe Fluent Icons 16 DIP，与真机 XAML 同字形、同字号）
        var icons = new[] { GMenu, GProc, GPerf, GHist, GStart, GUsers, GDetails, GServices };
        for (int i = 0; i < icons.Length; i++)
        {
            int cy = NavCenters[i];
            if (i == _activeNav)
            {
                int py = T.P(cy - 18);
                FillRound(g, new Rectangle(T.P(4), py, T.P(40), T.P(36)), T.Pill, T.P(4));
                using var br2 = new SolidBrush(T.Accent);
                g.FillRectangle(br2, new Rectangle(T.P(4), py + T.P(4), T.P(2), T.P(28)));
            }
            else if (_hot == 10 + i)
            {
                FillRound(g, new Rectangle(T.P(4), T.P(cy - 18), T.P(40), T.P(36)), T.HoverRow, T.P(4));
            }
            DrawGlyph(g, icons[i], 24f, cy, 16f, T.Text);
        }
        float gy = (float)(Height / T.Scale) - 28f;
        if (_activeNav == 8)
        {
            int py = Height - T.P(48) + T.P(2);
            FillRound(g, new Rectangle(T.P(4), py, T.P(40), T.P(36)), T.Pill, T.P(4));
            using var br2 = new SolidBrush(T.Accent);
            g.FillRectangle(br2, new Rectangle(T.P(4), py + T.P(4), T.P(2), T.P(28)));
        }
        else if (_hot == 100) FillRound(g, new Rectangle(T.P(4), T.P(gy - 18f), T.P(40), T.P(36)), T.HoverRow, T.P(4));
        DrawGlyph(g, GSettings, 24f, gy, 16f, T.Text);

        // 内容区头：白色卡片已按圆角路径填充（见上），这里只画页头文字与按钮
        if (_activeNav == 1) DrawProcHeader(g, hy);
        else if (_activeNav == 2) DrawPerfHeader(g, hy);
        else if (_activeNav >= 3 && _activeNav <= 7) DrawPageHeader(g, hy);

        if (_activeNav != 8)
        {
            using var pen = new Pen(T.HeaderLine, 1);
            g.DrawLine(pen, RailW, TitleH + HeaderH - 1, Width, TitleH + HeaderH - 1);
        }

        // 外框
        using (var pen = new Pen(T.WindowBorder, 1))
            g.DrawRectangle(pen, new Rectangle(0, 0, Width - 1, Height - 1));
    }

    // 真机页头标题“进程/性能”为雅黑 Bold 14 DIP，DirectWrite 字形比 GDI+ 宽约 12%：横向微拉伸对齐实测 36×17px
    private void DrawHeaderTitle(Graphics g, string text, int x, int y)
    {
        var st = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(1.09f, 1f);
        DrawText(g, text, _fHeader, T.Text, 0, 0);
        g.Restore(st);
    }

    private void DrawPerfHeader(Graphics g, int hy)
    {
        DrawHeaderTitle(g, "性能", T.P(60.4f), hy + T.P(16));

        // 运行新任务（右对齐：图标 + 文字 + 竖线 + 三点）
        string run = "运行新任务";
        var sz = g.MeasureString(run, _fRun);
        int rx = Width - T.P(59.5f) - (int)sz.Width;
        int ry = hy + T.P(16);
        DrawGlyph(g, GRun, Width / T.Scale - 138.4f, 76f, 16f, T.Text);
        DrawText(g, run, _fRun, T.Text, rx, ry);

        // 页头右侧竖向分隔线
        using (var pen = new Pen(T.HeaderSep, 1))
            g.DrawLine(pen, Width - T.P(49.6f), hy + T.P(8), Width - T.P(49.6f), hy + T.P(30.4f));

        // “…” 三点
        using (var br = new SolidBrush(T.Text))
        {
            float cyDots = hy + T.P(23.2f);
            float rDot = T.Q(1.5f);
            for (int i = 0; i < 3; i++)
            {
                float cx = Width - T.Q(31.6f - i * 6.4f);
                g.FillEllipse(br, cx - rDot, cyDots - rDot, rDot * 2f, rDot * 2f);
            }
        }
    }

    private void DrawProcHeader(Graphics g, int hy)
    {
        DrawHeaderTitle(g, "进程", T.P(60.4f), hy + T.P(16));
        // “运行新任务”右侧竖向分隔线（真机窗口右偏移 242.4 DIP，高约 30.4 DIP）
        using (var pen = new Pen(T.HeaderLine, 1))
            g.DrawLine(pen, Width - T.P(242.4f), hy + T.P(8f), Width - T.P(242.4f), hy + T.P(38.4f));
        bool sel = _procPage.HasSelection;
        DrawCmdButton(g, ProcRunRect, GRun, "运行新任务", true, _hot == 200);
        DrawCmdButton(g, ProcEndRect, GEnd, "结束任务", sel, _hot == 201);
        DrawCmdButton(g, ProcEffRect, GEff, "效率模式", sel, _hot == 202);
        var dr = ProcDotsRect;
        if (_hot == 203) FillRound(g, dr, T.HoverRow, T.P(4));
        using (var br = new SolidBrush(ProcTextColor))
        {
            float cyDots = dr.Top + dr.Height / 2f;
            float rDot = T.Q(1.5f);
            float cx0 = dr.Left + dr.Width / 2f;
            for (int i = -1; i <= 1; i++)
            {
                float cx = cx0 + i * T.Q(6.4f);
                g.FillEllipse(br, cx - rDot, cyDots - rDot, rDot * 2f, rDot * 2f);
            }
        }
    }

    private readonly record struct PageCmd(int Id, string Glyph, string Text, bool Sep, bool Overflow);

    private static string PageTitle(int nav) => nav switch
    {
        3 => "应用历史记录",
        4 => "启动应用",
        5 => "用户",
        6 => "详细信息",
        7 => "服务",
        _ => ""
    };

    private static List<PageCmd> PageCommands(int nav)
    {
        var l = new List<PageCmd>();
        switch (nav)
        {
            case 3:
                l.Add(new(300, GRun, "运行新任务", false, false));
                l.Add(new(301, "\uE8A7", "打开应用", false, true));
                break;
            case 4:
                l.Add(new(400, GRun, "运行新任务", false, false));
                l.Add(new(401, "\uF78C", "启用", true, false));
                l.Add(new(402, GEnd, "禁用", false, false));
                l.Add(new(403, "\uE679", "属性", false, false));
                l.Add(new(404, "\uED25", "打开文件位置", false, true));
                l.Add(new(405, "\uF78B", "在线搜索", false, true));
                break;
            case 5:
                l.Add(new(500, GRun, "运行新任务", false, false));
                l.Add(new(501, "\uF69B", "断开连接", true, false));
                l.Add(new(502, GUsers, "管理用户账户", false, false));
                l.Add(new(503, "\uED25", "打开文件位置", false, true));
                l.Add(new(504, "\uF78B", "在线搜索", false, true));
                break;
            case 6:
                l.Add(new(600, GRun, "运行新任务", false, false));
                l.Add(new(601, "\uF140", "结束任务", true, false));
                l.Add(new(602, "\uE777", "重启任务", false, false));
                l.Add(new(603, "\uE679", "属性", false, true));
                break;
            case 7:
                l.Add(new(700, GRun, "运行新任务", false, false));
                l.Add(new(701, "\uE768", "启动", true, false));
                l.Add(new(702, "\uE71A", "停止", false, false));
                l.Add(new(703, "\uE777", "重启", false, false));
                l.Add(new(704, "\uE7C5", "打开服务", true, false));
                l.Add(new(705, GDetails, "转到详细信息", false, true));
                l.Add(new(706, "\uF78B", "在线搜索", false, true));
                break;
        }
        return l;
    }

    private bool CmdEnabled(int id) => id switch
    {
        201 or 202 => _procPage.HasSelection,
        301 => _histPage.HasSelection,
        401 => _startupPage.CanEnableSelected,
        402 => _startupPage.CanDisableSelected,
        403 or 404 or 405 => _startupPage.HasSelection,
        501 => _usersPage.CanDisconnect,
        502 => true,
        503 or 504 => _usersPage.HasSelection,
        601 or 602 or 603 => _detailsPage.HasSelection,
        701 => _servicesPage.CanStart,
        702 => _servicesPage.CanStop,
        703 => _servicesPage.CanRestart,
        704 => true,
        705 => _servicesPage.CanSeeDetails,
        706 => _servicesPage.HasSelection,
        _ => true
    };

    private int CmdButtonWidth(Graphics g, string text)
    {
        float tw = g.MeasureString(text, _fRun).Width / Math.Max(0.01f, T.Scale);
        return T.P(32f + tw + 10f);
    }

    private void DrawPageHeader(Graphics g, int hy)
    {
        _pageCmdRects.Clear();
        _overflowRect = Rectangle.Empty;
        DrawHeaderTitle(g, PageTitle(_activeNav), T.P(60.4f), hy + T.P(16));

        var defs = PageCommands(_activeNav);
        var primary = defs.FindAll(d => !d.Overflow);
        var secondary = defs.FindAll(d => d.Overflow);

        int dotsW = T.P(38), h = T.P(42), top = hy + T.P(4);
        var dotsRect = new Rectangle(Width - T.P(7) - dotsW, top, dotsW, h);
        if (secondary.Count > 0) _overflowRect = dotsRect;

        int sepW = T.P(15);
        int total = 0;
        foreach (var d in primary)
        {
            if (d.Sep) total += sepW;
            total += CmdButtonWidth(g, d.Text);
        }
        int rightLimit = secondary.Count > 0 ? dotsRect.Left - T.P(5) : Width - T.P(14);
        int x = rightLimit - total;
        foreach (var d in primary)
        {
            if (d.Sep)
            {
                using var pen = new Pen(T.HeaderSep, Math.Max(1, T.P(1f)));
                int lx = x + sepW / 2;
                g.DrawLine(pen, lx, top + T.P(10), lx, top + h - T.P(10));
                x += sepW;
            }
            int w = CmdButtonWidth(g, d.Text);
            var r = new Rectangle(x, top, w, h);
            bool en = CmdEnabled(d.Id);
            DrawCmdButton(g, r, d.Glyph, d.Text, en, en && _hot == d.Id);
            _pageCmdRects.Add((d.Id, r));
            x += w;
        }

        if (secondary.Count > 0)
        {
            if (_hot == 900) FillRound(g, dotsRect, T.HoverRow, T.P(4));
            using var br = new SolidBrush(ProcTextColor);
            float cyDots = dotsRect.Top + dotsRect.Height / 2f;
            float rDot = T.Q(1.5f);
            float cx0 = dotsRect.Left + dotsRect.Width / 2f;
            for (int i = -1; i <= 1; i++)
            {
                float cx = cx0 + i * T.Q(6.4f);
                g.FillEllipse(br, cx - rDot, cyDots - rDot, rDot * 2f, rDot * 2f);
            }
        }
    }

    private int HeaderCommandAt(Point p)
    {
        if (_activeNav == 1) return ProcCommandAt(p);
        if (_activeNav >= 3 && _activeNav <= 7)
        {
            if (!_overflowRect.IsEmpty && _overflowRect.Contains(p)) return 900;
            foreach (var (id, r) in _pageCmdRects)
                if (r.Contains(p)) return id;
        }
        return 0;
    }

    private void OpenOverflowMenu(int nav, Point screenPt)
    {
        var items = new List<ChartMenuItem>();
        foreach (var d in PageCommands(nav).FindAll(d => d.Overflow))
        {
            int id = d.Id;
            items.Add(new ChartMenuItem
            {
                Text = d.Text,
                Enabled = CmdEnabled(id),
                OnClick = () => RunHeaderCommand(id)
            });
        }
        if (items.Count > 0) ChartPopupMenu.ShowMenu(items, screenPt, this);
    }

    private void RunHeaderCommand(int id)
    {
        switch (id)
        {
            case 200:
            case 300:
            case 400:
            case 500:
            case 600:
            case 700:
                _procPage.ShowNewTaskDialog(this);
                break;
            case 201:
                if (_procPage.HasSelection) _procPage.EndSelectedTask();
                break;
            case 202:
                if (_procPage.HasSelection) _procPage.ToggleEfficiencySelected();
                break;
            case 203:
                _procPage.ShowViewMenu(PointToScreen(new Point(ProcDotsRect.Left, ProcDotsRect.Bottom + T.P(2))));
                break;
            case 301:
                _histPage.OpenSelected();
                break;
            case 401:
                _startupPage.EnableSelected();
                break;
            case 402:
                _startupPage.DisableSelected();
                break;
            case 403:
                _startupPage.ShowPropertiesSelected();
                break;
            case 501:
                _usersPage.DisconnectSelected();
                break;
            case 502:
                _usersPage.ManageAccounts();
                break;
            case 601:
                _detailsPage.EndSelected();
                break;
            case 602:
                _detailsPage.RestartSelected();
                break;
            case 603:
                _detailsPage.ShowPropertiesSelected();
                break;
            case 701:
                _servicesPage.StartSelected();
                break;
            case 702:
                _servicesPage.StopSelected();
                break;
            case 703:
                _servicesPage.RestartSelected();
                break;
            case 704:
                _servicesPage.OpenServicesConsole();
                break;
            case 705:
                _servicesPage.GotoDetails();
                break;
            case 900:
                if (!_overflowRect.IsEmpty)
                    OpenOverflowMenu(_activeNav, PointToScreen(new Point(_overflowRect.Left, _overflowRect.Bottom + T.P(2))));
                break;
        }
        _chrome?.Invalidate();
    }

    private void DrawCmdButton(Graphics g, Rectangle r, string glyph, string text, bool enabled, bool hot)
    {
        if (enabled && hot) FillRound(g, r, T.HoverRow, T.P(4));
        Color fg = enabled ? ProcTextColor : T.MenuDisabled;
        DrawGlyph(g, glyph, (r.Left + T.P(18)) / T.Scale, (r.Top + r.Height / 2f) / T.Scale, 15f, fg);
        DrawText(g, text, _fRun, fg, r.Left + T.P(32), r.Top + T.P(13));
    }

    // 进程页页头命令按钮矩形（像素坐标，按真机截图像素测量以窗口右缘为基准）
    internal Rectangle ProcDotsRect
    {
        get
        {
            int w = T.P(38), h = T.P(42);
            return new Rectangle(Width - T.P(7) - w, TitleH + T.P(4), w, h);
        }
    }
    internal Rectangle ProcEffRect
    {
        get { var d = ProcDotsRect; int w = T.P(92); return new Rectangle(d.Left - T.P(5) - w, d.Top, w, d.Height); }
    }
    internal Rectangle ProcEndRect
    {
        get { var e = ProcEffRect; int w = T.P(96); return new Rectangle(e.Left - w, e.Top, w, e.Height); }
    }
    internal Rectangle ProcRunRect
    {
        get { var e = ProcEndRect; int w = T.P(100.4f); return new Rectangle(Width - T.P(250.4f) - w, e.Top, w, e.Height); }
    }

    internal void SetHover(int v) { if (_hover != v) { _hover = v; _chrome.Invalidate(); } }

    internal void RefreshChrome() => _chrome?.Invalidate();

    private Control?[] AllPages() => new Control?[]
    {
        _page, _procPage, _histPage, _startupPage, _usersPage, _detailsPage, _servicesPage, _settingsPage
    };

    private Control? PageForNav(int nav) => nav switch
    {
        1 => _procPage,
        2 => _page,
        3 => _histPage,
        4 => _startupPage,
        5 => _usersPage,
        6 => _detailsPage,
        7 => _servicesPage,
        8 => _settingsPage,
        _ => null
    };

    private static string PageCodeForNav(int nav) => nav switch
    {
        1 => "proc",
        2 => "perf",
        3 => "hist",
        4 => "startup",
        5 => "users",
        6 => "details",
        7 => "services",
        8 => "settings",
        _ => "perf"
    };

    private static int NavFromPageCode(string? code) => (code ?? "").Trim().ToLowerInvariant() switch
    {
        "proc" => 1,
        "perf" => 2,
        "hist" => 3,
        "startup" => 4,
        "users" => 5,
        "details" => 6,
        "services" => 7,
        "settings" => 8,
        _ => 2
    };

    private void RelayoutOtherPages()
    {
        _histPage?.Relayout();
        _startupPage?.Relayout();
        _usersPage?.Relayout();
        _detailsPage?.Relayout();
        _servicesPage?.Relayout();
        _settingsPage?.Relayout();
    }

    private void InvalidateAllPages()
    {
        foreach (var pg in AllPages()) pg?.Invalidate();
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        SyncUptime();
        if (AppSettings.UpdateSpeed == "paused") return;
        _page.Tick();
        _procPage.Tick();
        _histPage.Tick();
        _startupPage.Tick();
        _usersPage.Tick();
        _detailsPage.Tick();
        _servicesPage.Tick();
    }

    internal void ApplyRuntimeSettings()
    {
        TopMost = AppSettings.AlwaysOnTop;
        string speed = AppSettings.UpdateSpeed;
        int want = speed == "high" ? 500 : speed == "low" ? 2000 : 1000;
        if (_timer != null && _timer.Interval != want) _timer.Interval = want;
    }

    internal void GotoDetailsForService(int pid, string name)
    {
        SwitchPage(6);
        if (pid > 0 && !_detailsPage.SelectByPid(pid))
        {
            // 找不到同 PID 的进程时保留在详细信息页，供用户手动查找
        }
        _detailsPage.Focus();
    }

    internal void ReloadUserOptions()
    {
        _usersPage?.ReloadProfile();
    }

    internal void SwitchPage(int navIndex)
    {
        if (navIndex < 1 || navIndex > 8 || BsodOpen) return;
        if (_activeNav == navIndex) return;
        var next = PageForNav(navIndex);
        if (next == null) return;
        if (navIndex != 8) _settingsPage?.CancelDialog();
        _activeNav = navIndex;
        foreach (var pg in AllPages()) if (pg != null) pg.Visible = pg == next;
        next.BringToFront();
        LayoutPage();
        if (next is TaskTablePage tp)
        {
            tp.Relayout();
            tp.Focus();
        }
        else if (next == _procPage)
        {
            _procPage.Relayout();
            _procPage.Tick();
            _procPage.Focus();
        }
        else if (next == _settingsPage)
        {
            _settingsPage.Relayout();
            _settingsPage.Focus();
        }
        else
        {
            _page.Relayout();
            this.Focus();
        }
        LayoutSearchBox();
        _hot = -1;
        if (_hover >= 200) { _hover = -1; }
        _pageCmdRects.Clear();
        _overflowRect = Rectangle.Empty;
        if (_restoreUi)
        {
            AppSettings.LastPage = PageCodeForNav(navIndex);
            AppSettings.Save();
        }
        _chrome?.Invalidate();
        Invalidate(true);
    }

    private int NavIndexAt(Point p)
    {
        if (p.X < 0 || p.X >= RailW || p.Y < TitleH || p.Y >= Height - T.P(48)) return -1;
        var centers = NavCenters;
        for (int i = 0; i < centers.Length; i++)
        {
            int cy = centers[i];
            if (new Rectangle(T.P(4), T.P(cy - 18), T.P(40), T.P(36)).Contains(p)) return i;
        }
        return -1;
    }

    private int ProcCommandAt(Point p)
    {
        if (_activeNav != 1) return 0;
        if (ProcRunRect.Contains(p)) return 200;
        if (ProcEndRect.Contains(p)) return 201;
        if (ProcEffRect.Contains(p)) return 202;
        if (ProcDotsRect.Contains(p)) return 203;
        return 0;
    }

    private void RunProcCommand(int cmd)
    {
        switch (cmd)
        {
            case 200: _procPage.ShowNewTaskDialog(this); break;
            case 201: if (_procPage.HasSelection) _procPage.EndSelectedTask(); break;
            case 202: if (_procPage.HasSelection) _procPage.ToggleEfficiencySelected(); break;
            case 203: _procPage.ShowViewMenu(PointToScreen(new Point(ProcDotsRect.Left, ProcDotsRect.Bottom + T.P(2)))); break;
        }
    }

    private void DrawCaption(Graphics g, int i, string glyph)
    {
        var r = BtnRect(i);
        bool hov = _hover == i;
        if (hov)
        {
            using var br = new SolidBrush(i == 2 ? Color.FromArgb(196, 43, 28) : T.HoverRow);
            g.FillRectangle(br, r);
        }
        using var font = Glyph();
        var size = g.MeasureString(glyph, font);
        using var brt = new SolidBrush(hov && i == 2 ? Color.White : ProcTextColor);
        g.DrawString(glyph, font, brt, r.X + (r.Width - size.Width) / 2f, r.Y + (r.Height - size.Height) / 2f);
    }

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

    private Font Glyph() => new(GlyphFamily(), 10 * 0.75f, FontStyle.Regular, GraphicsUnit.Point);

    // 图标字体字形绘制：按字形 box 居中，保证不同 DPI 下都是矢量清晰
    private void DrawGlyph(Graphics g, string glyph, float cxDip, float cyDip, float sizeDip, Color color)
    {
        using var ff = new FontFamily(GlyphFamily());
        using var sf = new StringFormat(StringFormat.GenericTypographic);
        // 矢量轮廓填充（等价 WinUI 的 Path 图标渲染）：灰度抗锯齿、无 ClearType 彩边、无 GridFit 阶梯
        using var path = new GraphicsPath();
        path.AddString(glyph, ff, (int)FontStyle.Regular, T.Q(sizeDip), new PointF(0, 0), sf);
        var bounds = path.GetBounds();
        float tx = T.Q(cxDip) - (bounds.Left + bounds.Width / 2f);
        float ty = T.Q(cyDip) - (bounds.Top + bounds.Height / 2f);
        using var m = new Matrix();
        m.Translate(tx, ty);
        path.Transform(m);
        var oldMode = g.SmoothingMode;
        var oldPix = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var br = new SolidBrush(color)) g.FillPath(br, path);
        g.SmoothingMode = oldMode;
        g.PixelOffsetMode = oldPix;
    }

    private static void FillRound(Graphics g, Rectangle r, Color c, int radius)
    {
        using var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var br = new SolidBrush(c);
        g.FillPath(br, path);
    }

    private static void DrawIcon(Graphics g, Image? img, float dipX, float dipY, float dipSize)
    {
        if (img == null) return;
        var r = new Rectangle(T.P(dipX), T.P(dipY), T.P(dipSize), T.P(dipSize));
        g.DrawImage(img, r);
    }

    private static void DrawText(Graphics g, string text, Font f, Color c, int x, int y)
    {
        using var br = new SolidBrush(c);
        g.DrawString(text, f, br, x, y);
    }

    // ---------------- 交互（由 ChromeLayer 转发） ----------------
    private Rectangle GearRect => new(T.P(4), Height - T.P(48), T.P(40), T.P(40));

    internal int HitTestEdge(Point p)
    {
        if (WindowState == FormWindowState.Maximized) return 0;
        int bw = T.P(6);
        bool l = p.X <= bw, r = p.X >= ClientSize.Width - bw - 1, t = p.Y <= bw, b = p.Y >= ClientSize.Height - bw - 1;
        if (l && t) return HTTOPLEFT;
        if (r && t) return HTTOPRIGHT;
        if (l && b) return HTBOTTOMLEFT;
        if (r && b) return HTBOTTOMRIGHT;
        if (l) return HTLEFT;
        if (r) return HTRIGHT;
        if (t) return HTTOP;
        if (b) return HTBOTTOM;
        return 0;
    }

    internal Cursor CursorForEdge(int edge) => edge switch
    {
        HTLEFT or HTRIGHT => Cursors.SizeWE,
        HTTOP or HTBOTTOM => Cursors.SizeNS,
        HTTOPLEFT or HTBOTTOMRIGHT => Cursors.SizeNWSE,
        _ => Cursors.SizeNESW
    };

    // 手动缩放：不依赖系统非客户区命中（无边框窗口的子控件覆盖了全部客户区），
    // 由 ChromeLayer / PerfPage 在鼠标按下时把边缘命中转发到这里，捕获鼠标后实时修改 Bounds。
    internal void BeginManualResize(int edge)
    {
        if (edge == 0 || WindowState == FormWindowState.Maximized) return;
        _resizing = true;
        _resizeEdge = edge;
        _resizeStart = Cursor.Position;
        _resizeStartBounds = Bounds;
        if (!Capture) Capture = true;
    }

    private void UpdateManualResize()
    {
        if (!_resizing) return;
        var cur = Cursor.Position;
        int dx = cur.X - _resizeStart.X, dy = cur.Y - _resizeStart.Y;
        int minW = MinimumSize.Width, minH = MinimumSize.Height;
        var r = _resizeStartBounds;
        int l = r.Left, t = r.Top, rt = r.Right, b = r.Bottom;
        bool left = _resizeEdge is HTLEFT or HTTOPLEFT or HTBOTTOMLEFT;
        bool right = _resizeEdge is HTRIGHT or HTTOPRIGHT or HTBOTTOMRIGHT;
        bool top = _resizeEdge is HTTOP or HTTOPLEFT or HTTOPRIGHT;
        bool bottom = _resizeEdge is HTBOTTOM or HTBOTTOMLEFT or HTBOTTOMRIGHT;
        if (left) l = Math.Min(r.Right - minW, r.Left + dx);
        if (right) rt = Math.Max(r.Left + minW, r.Right + dx);
        if (top) t = Math.Min(r.Bottom - minH, r.Top + dy);
        if (bottom) b = Math.Max(r.Top + minH, r.Bottom + dy);
        var nb = new Rectangle(l, t, rt - l, b - t);
        if (nb != Bounds) Bounds = nb;
    }

    private void EndManualResize()
    {
        _resizing = false;
        _resizeEdge = 0;
        if (Capture) Capture = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_resizing) { UpdateManualResize(); return; }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_resizing && e.Button == MouseButtons.Left) { EndManualResize(); return; }
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (_resizing && !Capture) { _resizing = false; _resizeEdge = 0; }
    }

    private void EndDrag(bool allowSnap)
    {
        if (!_dragging) return;
        var cur = Cursor.Position;
        bool moved = _dragMoved;
        _dragging = false;
        _dragMoved = false;
        if (_chrome.Capture) _chrome.Capture = false;
        if (!moved) return;
        _lastTitleDownTicks = 0;
        if (!allowSnap || WindowState == FormWindowState.Maximized) return;
        var wa = Screen.FromPoint(cur).WorkingArea;
        if (cur.Y <= wa.Top + T.P(8))
            ToggleMaximize(true, wa);
    }

    private void UpdateDrag()
    {
        var cur = Cursor.Position;
        int dx = cur.X - _dragStartCursor.X, dy = cur.Y - _dragStartCursor.Y;
        if (!_dragMoved)
        {
            if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5) return;
            _dragMoved = true;
            if (_dragFromMax)
            {
                // 从最大化状态拖下时先还原，并让鼠标保持在标题栏上原来的相对位置
                var maxRect = Bounds;
                var rb = _dragStartBounds;
                var wa = Screen.FromPoint(cur).WorkingArea;
                int w = Math.Min(wa.Width, Math.Max(MinimumSize.Width, rb.Width));
                int h = Math.Min(wa.Height, Math.Max(MinimumSize.Height, rb.Height));
                double ratio = (double)(_dragStartCursor.X - maxRect.Left) / Math.Max(1, maxRect.Width);
                ratio = Math.Clamp(ratio, 0.02, 0.98);
                int topOff = Math.Clamp(_dragStartCursor.Y - maxRect.Top, T.P(10), Math.Max(T.P(10), TitleH - T.P(10)));
                int nx = cur.X - (int)Math.Round(w * ratio);
                int ny = cur.Y - topOff;
                WindowState = FormWindowState.Normal;
                Bounds = new Rectangle(nx, ny, w, h);
                _dragOffset = new Point(cur.X - nx, cur.Y - ny);
                _dragSize = new Size(w, h);
                _dragFromMax = false;
                return;
            }
        }
        Bounds = new Rectangle(cur.X - _dragOffset.X, cur.Y - _dragOffset.Y, _dragSize.Width, _dragSize.Height);
    }

    internal void ChromeMouseMove(MouseEventArgs e)
    {
        if (_dragging) { UpdateDrag(); return; }
        // 标题栏窗口按钮优先于边缘缩放命中（与原生窗口一致：点到按钮最上沿也是按钮）
        int h = -1;
        for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location)) h = i;
        if (h >= 0)
        {
            _edge = 0;
            _chrome.Cursor = Cursors.Default;
            if (_hot != 0) { _hot = 0; _chrome.Invalidate(); }
            SetHover(h);
            return;
        }
        int edge = HitTestEdge(e.Location);
        _edge = edge;
        if (edge != 0)
        {
            _chrome.Cursor = CursorForEdge(edge);
            SetHover(-1);
            if (_hot != 0) { _hot = 0; _chrome.Invalidate(); }
            return;
        }
        _chrome.Cursor = Cursors.Default;
        SetHover(-1);

        int cmd = HeaderCommandAt(e.Location);
        if (cmd != 0 && !CmdEnabled(cmd)) cmd = 0;
        if (cmd != 0) { if (_hot != cmd) { _hot = cmd; _chrome.Invalidate(); } return; }

        int nav = NavIndexAt(e.Location);
        if (nav >= 1 && nav <= 7)
        {
            int nh = 10 + nav;
            if (_hot != nh) { _hot = nh; _chrome.Invalidate(); }
            return;
        }

        int nh0 = GearRect.Contains(e.Location) ? 100 : 0;
        if (nh0 != _hot) { _hot = nh0; _chrome.Invalidate(); }
    }

    internal void ChromeLeave()
    {
        _edge = 0;
        _chrome.Cursor = Cursors.Default;
        if (_hot != 0) { _hot = 0; _chrome.Invalidate(); }
        SetHover(-1);
    }

    internal void ChromeMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            if (e.Y < TitleH || GearRect.Contains(e.Location) || e.Y < ContentTop)
                OpenSettingsMenu(PointToScreen(e.Location));
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (SearchBoxVisible && SearchBoxRectPx().Contains(e.Location))
        {
            _searchBox.Focus();
            _searchBox.SelectAll();
            return;
        }
        int h = -1;
        for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location)) h = i;
        if (h >= 0)
        {
            if (h == 0) WindowState = FormWindowState.Minimized;
            else if (h == 1) ToggleMaximize();
            else if (h == 2) Close();
            return;
        }
        int edge = HitTestEdge(e.Location);
        if (edge != 0)
        {
            _edge = edge;
            BeginManualResize(edge);
            return;
        }
        if (GearRect.Contains(e.Location))
        {
            SwitchPage(8);
            return;
        }
        int cmd = HeaderCommandAt(e.Location);
        if (cmd != 0)
        {
            if (!CmdEnabled(cmd)) return;
            RunHeaderCommand(cmd);
            return;
        }
        int nav = NavIndexAt(e.Location);
        if (nav >= 1 && nav <= 7) { SwitchPage(nav); return; }
        if (nav >= 0) return;
        if (e.Y < TitleH)
        {
            var scr = PointToScreen(e.Location);
            int now = Environment.TickCount;
            bool dbl = _lastTitleDownTicks != 0 &&
                unchecked((uint)(now - _lastTitleDownTicks)) <= (uint)SystemInformation.DoubleClickTime &&
                new Rectangle(_lastTitleDownScreen.X - SystemInformation.DoubleClickSize.Width,
                              _lastTitleDownScreen.Y - SystemInformation.DoubleClickSize.Height,
                              SystemInformation.DoubleClickSize.Width * 2,
                              SystemInformation.DoubleClickSize.Height * 2).Contains(scr);
            if (dbl)
            {
                _lastTitleDownTicks = 0;
                EndDrag(false);
                ToggleMaximize();
                return;
            }
            _lastTitleDownTicks = now;
            _lastTitleDownScreen = scr;
            Activate();
            _dragFromMax = WindowState == FormWindowState.Maximized;
            var rb = _dragFromMax ? RestoreBounds : Bounds;
            if (rb.Width < MinimumSize.Width || rb.Height < MinimumSize.Height)
                rb = new Rectangle(Left, Top, Math.Max(MinimumSize.Width, T.P(1360)), Math.Max(MinimumSize.Height, T.P(795)));
            _dragStartBounds = rb;
            _dragSize = rb.Size;
            _dragStartCursor = Cursor.Position;
            _dragOffset = new Point(_dragStartCursor.X - Bounds.Left, _dragStartCursor.Y - Bounds.Top);
            _dragging = true;
            _dragMoved = false;
            _chrome.Capture = true;
        }
    }

    internal void ChromeMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) EndDrag(true);
    }

    internal void ChromeMouseCaptureChanged()
    {
        if (_dragging && !_chrome.Capture) { _dragging = false; _dragMoved = false; _dragFromMax = false; }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _max = WindowState == FormWindowState.Maximized;
        LayoutPage();
        if (WindowState == FormWindowState.Minimized && Visible && AppSettings.HideWhenMinimized && !BsodOpen)
        {
            BeginInvoke(new Action(() =>
            {
                if (WindowState == FormWindowState.Minimized && AppSettings.HideWhenMinimized && !BsodOpen) Hide();
            }));
        }
        if (!IsHandleCreated) return;
        UpdateDwmAttributes();
        _chrome?.Invalidate();
    }
}

internal class ChromeLayer : Control
{
    private readonly MainForm _f;

    public ChromeLayer(MainForm f)
    {
        _f = f;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(T.Bg);
        try { _f.DrawChrome(e.Graphics); }
        catch { }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); _f.ChromeMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _f.ChromeLeave(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _f.ChromeMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _f.ChromeMouseUp(e); }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); _f.ChromeMouseCaptureChanged(); }
}











