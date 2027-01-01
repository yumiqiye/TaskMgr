// TaskMgr — 仿 Windows 11 任务管理器
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Globalization;

namespace TaskMgr;

// ==================== 应用历史记录 ====================
internal sealed class AppHistoryPage : TaskTablePage
{
    protected override int DefaultSortCol => 1;
    protected override bool DefaultSortAsc => false;
    protected override float HeaderHDip => 40f;
    protected override float RowHDip => 32f;
    protected override float IconLeftDip => 16f;
    protected override float TextLeftDip => 40f;
    protected override bool StretchColumns => true;

    public AppHistoryPage(Profile p) : base(p) { }

    protected override void BuildColumns()
    {
        Cols.Add(new TableColumn { Title = "名称", Width = 260f });
        Cols.Add(new TableColumn { Title = "CPU 时间", Width = 110f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "网络", Width = 110f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "计量的网络", Width = 120f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "磁贴更新", Width = 100f, Right = true, Numeric = true });
    }

    protected override void BuildRows()
    {
        Rows.Clear();
        Add("Microsoft Edge", "edge", "", Color.Empty, "12:48:31", "1.24 GB", "842 MB", "0 MB");
        Add("Steam", "steam", "", Color.Empty, "1:06:52", "2.86 GB", "2.12 GB", "0 MB");
        Add("微信", "wechat", "", Color.Empty, "0:24:18", "286 MB", "196 MB", "0 MB");
        Add("Xbox", "xbox", "", Color.Empty, "0:42:10", "912 MB", "620 MB", "42 MB");
        Add("Microsoft Store", "store", "", Color.Empty, "0:03:12", "48.6 MB", "12.4 MB", "6.2 MB");
        Add("文件资源管理器", "explorer", "", Color.Empty, "0:18:44", "0 KB", "0 KB", "0 MB");
        Add("任务管理器", "taskmgr", "", Color.Empty, "0:05:11", "0 KB", "0 KB", "0 MB");
        Add("照片", "photos", "", Color.Empty, "0:02:05", "0 KB", "0 KB", "18.4 MB");
        Add("设置", "settings", "", Color.Empty, "0:00:47", "0 KB", "0 KB", "0 MB");
        Add("记事本", "notepad", "", Color.Empty, "0:01:36", "0 KB", "0 KB", "0 MB");
        Add("Windows Terminal", "terminal", "", Color.Empty, "0:00:22", "0 KB", "0 KB", "0 MB");
        Add("计算器", "calc", "", Color.Empty, "0:00:08", "0 KB", "0 KB", "0 MB");
        Add("时钟", "clock", "", Color.Empty, "0:00:03", "0 KB", "0 KB", "0 MB");
        Add("画图", "paint", "", Color.Empty, "0:00:00", "0 KB", "0 KB", "0 MB");
    }

    private void Add(string name, string iconKey, string glyph, Color color, string cpu, string net, string metered, string tile)
    {
        Rows.Add(new TableRow { Cells = new[] { name, cpu, net, metered, tile }, IconKey = iconKey, Glyph = glyph, IconColor = color });
    }

    public void OpenSelected() { }

    protected override void RowActivated(TableRow row) => OpenSelected();

    protected override void ShowContextMenu(TableRow row, Point screen)
    {
        var items = new List<ChartMenuItem>
        {
            new() { Text = "打开应用", OnClick = OpenSelected },
            new() { Text = "切换至", OnClick = OpenSelected },
            ChartMenuItem.Sep(),
            new() { Text = "属性", Enabled = false }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }
}

// ==================== 启动应用 ====================
internal sealed class StartupAppsPage : TaskTablePage
{
    private sealed class StartupInfo
    {
        public string Name = "", Publisher = "", Executable = "";
        public bool Enabled;
        public string OriginalImpact = "无";
        public TableRow Row = null!;
    }

    protected override float HeaderHDip => 40f;
    protected override float RowHDip => 36f;
    protected override float IconLeftDip => 16f;
    protected override float TextLeftDip => 40f;
    protected override bool StretchColumns => true;
    protected override int DefaultSortCol => 0;
    protected override bool DefaultSortAsc => true;

    public StartupAppsPage(Profile p) : base(p) { }

    public bool CanEnableSelected => Selected?.Tag is StartupInfo si && !si.Enabled;
    public bool CanDisableSelected => Selected?.Tag is StartupInfo si && si.Enabled;

    protected override void BuildColumns()
    {
        Cols.Add(new TableColumn { Title = "名称", Width = 250f });
        Cols.Add(new TableColumn { Title = "发布者", Width = 250f });
        Cols.Add(new TableColumn { Title = "状态", Width = 90f });
        Cols.Add(new TableColumn { Title = "启动影响", Width = 90f });
    }

    protected override void BuildRows()
    {
        Rows.Clear();
        Add("Microsoft Edge", "Microsoft Corporation", true, "中", "edge", "", Color.Empty, @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe");
        Add("Steam", "Valve Corporation", true, "中", "steam", "", Color.Empty, @"C:\Program Files (x86)\Steam\steam.exe");
        Add("微信", "Tencent Technology(Shenzhen) Company Limited", true, "高", "wechat", "", Color.Empty, @"C:\Program Files\Tencent\WeChat\WeChat.exe");
        Add("安全中心通知图标", "Microsoft Corporation", true, "低", "shield", "", Color.Empty, "");
        Add("OneDrive", "Microsoft Corporation", false, "中", "onedrive", "", Color.Empty, @"C:\Program Files\Microsoft OneDrive\OneDrive.exe");
        Add("Wallpaper Engine", "Wallpaper Engine Team", true, "中", "wallpaper", "WE", Color.FromArgb(68, 133, 197), "");
        Add("Everything", "voidtools", false, "低", "everything", "1.5", Color.FromArgb(238, 120, 42), "");
        Add("Armoury Crate", "ASUSTeK COMPUTER INC.", true, "高", "armoury", "AC", Color.FromArgb(56, 60, 66), "");
        Add("NVIDIA App", "NVIDIA Corporation", false, "中", "nvidia", "", Color.Empty, "");
        Add("搜狗输入法", "北京搜狗科技发展有限公司", true, "低", "", "SG", Color.FromArgb(255, 122, 0), "");
        Add("ToDesk", "海南有趣科技有限公司", true, "中", "", "TD", Color.FromArgb(31, 118, 255), "");
        Add("PowerToys", "Microsoft Corporation", false, "低", "", "PT", Color.FromArgb(0, 120, 212), "");
    }

    private void Add(string name, string publisher, bool enabled, string impact, string iconKey, string glyph, Color color, string exe)
    {
        var info = new StartupInfo { Name = name, Publisher = publisher, Enabled = enabled, OriginalImpact = impact, Executable = exe };
        var row = new TableRow
        {
            Cells = new[] { name, publisher, enabled ? "已启用" : "已禁用", enabled ? impact : "无" },
            IconKey = iconKey, Glyph = glyph, IconColor = color, Tag = info
        };
        info.Row = row;
        Rows.Add(row);
    }

    private void UpdateRow(StartupInfo si)
    {
        si.Row.Cells[2] = si.Enabled ? "已启用" : "已禁用";
        si.Row.Cells[3] = si.Enabled ? si.OriginalImpact : "无";
    }

    public void EnableSelected()
    {
        if (Selected?.Tag is not StartupInfo si || si.Enabled) return;
        si.Enabled = true;
        UpdateRow(si);
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void DisableSelected()
    {
        if (Selected?.Tag is not StartupInfo si || !si.Enabled) return;
        si.Enabled = false;
        UpdateRow(si);
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void ShowPropertiesSelected() { }

    protected override int CompareRows(TableRow a, TableRow b, int col)
    {
        if (col == 3)
        {
            int Rank(string s) => s switch { "高" => 3, "中" => 2, "低" => 1, "无" => 0, _ => -1 };
            string av = a.Cells.Length > 3 ? a.Cells[3] : "";
            string bv = b.Cells.Length > 3 ? b.Cells[3] : "";
            int c = Rank(av).CompareTo(Rank(bv));
            if (c != 0) return _sortAsc ? c : -c;
        }
        return base.CompareRows(a, b, col);
    }

    protected override void RowActivated(TableRow row)
    {
        if (row.Tag is StartupInfo si)
        {
            si.Enabled = !si.Enabled;
            UpdateRow(si);
            RefreshSortedView();
            Host?.RefreshChrome();
            Invalidate();
        }
    }

    protected override void ShowContextMenu(TableRow row, Point screen)
    {
        bool enabled = row.Tag is StartupInfo si && si.Enabled;
        var items = new List<ChartMenuItem>
        {
            new() { Text = "启用", Enabled = !enabled, OnClick = EnableSelected },
            new() { Text = "禁用", Enabled = enabled, OnClick = DisableSelected },
            ChartMenuItem.Sep(),
            new() { Text = "属性", OnClick = ShowPropertiesSelected },
            new() { Text = "打开文件位置", Enabled = false },
            new() { Text = "在线搜索", Enabled = false }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }
}

// ==================== 用户 ====================
internal sealed class UsersPage : TaskTablePage
{
    private sealed class UserInfo
    {
        public string Name = "";
        public bool Connected = true;
        public TableRow Row = null!;
        public List<TableRow> Children = new();
    }

    protected override bool Expandable => true;
    protected override float HeaderHDip => 40f;
    protected override float RowHDip => 32f;
    protected override float IconLeftDip => 37f;
    protected override float TextLeftDip => 61f;
    protected override bool StretchColumns => true;
    protected override int DefaultSortCol => 0;
    protected override bool DefaultSortAsc => true;

    public UsersPage(Profile p) : base(p) { }

    public bool CanDisconnect => Selected?.Tag is UserInfo u && u.Connected;

    protected override void BuildColumns()
    {
        Cols.Add(new TableColumn { Title = "用户", Width = 230f });
        Cols.Add(new TableColumn { Title = "状态", Width = 100f });
        Cols.Add(new TableColumn { Title = "CPU", Width = 88f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "内存", Width = 110f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "磁盘", Width = 100f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "网络", Width = 100f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "GPU", Width = 80f, Right = true, Numeric = true });
    }

    protected override void BuildRows()
    {
        Rows.Clear();
        string user = Environment.UserName;
        if (string.IsNullOrWhiteSpace(user)) user = "zhaoyuxing";
        if (AppSettings.ShowFullAccountName)
        {
            string domain = Environment.UserDomainName;
            if (!string.IsNullOrWhiteSpace(domain)) user = domain + "\\" + user;
        }
        var active = new UserInfo { Name = user, Connected = true };
        var row = new TableRow
        {
            Cells = new[] { user, "正在运行", "6%", "6.4 GB", "0.2 MB/秒", "1.2 Mbps", "12%" },
            IconKey = "user", IconColor = Color.FromArgb(0, 120, 212), Tag = active
        };
        active.Row = row;
        row.Children = active.Children;
        active.Children.Add(new TableRow { Cells = new[] { "Microsoft Edge (17)", "", "3.1%", "1.8 GB", "0 MB/秒", "0.8 Mbps", "5%" }, IconKey = "edge", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "Doubao", "", "1.4%", "620 MB", "0.1 MB/秒", "0.2 Mbps", "1%" }, IconKey = "doubao", Glyph = "", IconColor = Color.FromArgb(0, 120, 212), Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "Steam", "", "0.3%", "482 MB", "0.4 MB/秒", "0.1 Mbps", "0%" }, IconKey = "steam", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "微信", "", "0.4%", "356 MB", "0 MB/秒", "0 Mbps", "0%" }, IconKey = "wechat", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "文件资源管理器", "", "0.2%", "214 MB", "0 MB/秒", "0 Mbps", "0.1%" }, IconKey = "explorer", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "任务管理器", "", "1.2%", "86 MB", "0 MB/秒", "0 Mbps", "0.2%" }, IconKey = "taskmgr", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "Windows Terminal", "", "0%", "42 MB", "0 MB/秒", "0 Mbps", "0%" }, IconKey = "terminal", Indent = 1 });
        active.Children.Add(new TableRow { Cells = new[] { "桌面窗口管理器", "", "0.6%", "210 MB", "0 MB/秒", "0 Mbps", "3%" }, IconKey = "generic", Glyph = "", IconColor = Color.FromArgb(0, 120, 212), Indent = 1 });
        row.Expanded = false;
        Rows.Add(row);

        var adm = new UserInfo { Name = "Administrator", Connected = false };
        var r2 = new TableRow
        {
            Cells = new[] { "Administrator", "已断开连接", "0%", "0 MB", "0 MB/秒", "0 Mbps", "0%" },
            IconKey = "user", IconColor = Color.FromArgb(140, 140, 140), Tag = adm
        };
        adm.Row = r2;
        Rows.Add(r2);
    }

    public void DisconnectSelected()
    {
        if (Selected?.Tag is not UserInfo u || !u.Connected) return;
        u.Connected = false;
        u.Row.Cells[1] = "已断开连接";
        u.Row.Cells[2] = "0%"; u.Row.Cells[3] = "0 MB"; u.Row.Cells[4] = "0 MB/秒"; u.Row.Cells[5] = "0 Mbps"; u.Row.Cells[6] = "0%";
        if (u.Children.Count > 0)
        {
            u.Row.Expanded = false;
            foreach (var c in u.Children)
            {
                if (c.Cells.Length > 2) c.Cells[2] = "0%";
                if (c.Cells.Length > 3) c.Cells[3] = "0 MB";
                if (c.Cells.Length > 4) c.Cells[4] = "0 MB/秒";
                if (c.Cells.Length > 5) c.Cells[5] = "0 Mbps";
                if (c.Cells.Length > 6) c.Cells[6] = "0%";
            }
        }
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void ManageAccounts() { }

    protected override void ShowContextMenu(TableRow row, Point screen)
    {
        bool connected = row.Tag is UserInfo u && u.Connected;
        var items = new List<ChartMenuItem>
        {
            new() { Text = "断开连接", Enabled = connected, OnClick = DisconnectSelected },
            ChartMenuItem.Sep(),
            new() { Text = "管理用户帐户", OnClick = ManageAccounts }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }
}

// ==================== 详细信息 ====================
internal sealed class DetailsPage : TaskTablePage
{
    internal sealed class ProcDetail
    {
        public string Name = "";
        public int Pid;
        public string User = "SYSTEM";
        public double Cpu;
        public double WorkingK;
        public double CommitK;
        public string Priority = "普通";
        public int Handles, Threads, Modules = 32;
        public string Platform = "64 位";
        public int Session = 1;
        public double Gpu;
        public string GpuEngine = "";
        public double GpuOps;
        public double DedicatedK;
        public double SharedK;
        public double Npu;
        public string NpuEngine = "";
        public bool Critical;
        public bool Service;
        public double CpuSeed;
    }

    private readonly Random _rnd = new(20260101);
    private int _tickCount;

    protected override bool ShowIcons => false;
    protected override float HeaderHDip => 38f;
    protected override float RowHDip => 26f;
    protected override bool AllowHorizontalScroll => true;
    protected override float TextLeftDip => 14f;
    protected override int DefaultSortCol => 0;
    protected override bool DefaultSortAsc => true;

    public DetailsPage(Profile p) : base(p) { }

    protected override void BuildColumns()
    {
        Cols.Add(new TableColumn { Title = "名称", Width = 235f });
        Cols.Add(new TableColumn { Title = "PID", Width = 68f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "状态", Width = 80f });
        Cols.Add(new TableColumn { Title = "用户名", Width = 140f });
        Cols.Add(new TableColumn { Title = "CPU", Width = 68f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "内存 (活动工作集)", Width = 140f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "内存 (提交大小)", Width = 140f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "基本优先级", Width = 96f });
        Cols.Add(new TableColumn { Title = "句柄", Width = 66f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "线程", Width = 62f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "模块", Width = 62f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "平台", Width = 64f });
        Cols.Add(new TableColumn { Title = "会话 ID", Width = 68f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "GPU", Width = 60f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "GPU 引擎", Width = 110f });
        Cols.Add(new TableColumn { Title = "图形操作", Width = 84f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "专用 GPU 内存", Width = 120f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "共享 GPU 内存", Width = 120f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "NPU", Width = 62f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "NPU 引擎", Width = 100f });
    }

    protected override void BuildRows()
    {
        Rows.Clear();
        int sys = 4;
        void A(string name, int pid, string user, double cpu, double workMB, double commitMB, string pri, int h, int t, int m,
            double gpu = 0, string engine = "", double gops = 0, double dedMB = 0, double sharedMB = 0, double npu = 0,
            bool critical = false, bool service = false, string platform = "64 位", int session = -1, string npuEngine = "")
        {
            if (session < 0) session = user.StartsWith("SYSTEM", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            var pd = new ProcDetail
            {
                Name = name, Pid = pid, User = user, Cpu = cpu, CpuSeed = cpu, WorkingK = workMB * 1024,
                CommitK = commitMB * 1024, Priority = pri, Handles = h, Threads = t, Modules = m, Platform = platform,
                Session = session, Gpu = gpu, GpuEngine = engine, GpuOps = gops, DedicatedK = dedMB * 1024,
                SharedK = sharedMB * 1024, Npu = npu, NpuEngine = npuEngine, Critical = critical, Service = service
            };
            var row = new TableRow { Cells = BuildCells(pd), Tag = pd };
            Rows.Add(row);
        }

        A("系统空闲进程", 0, "SYSTEM", 79.3, 0.06, 0.08, "低", 0, 8, 0, 0, "", 0, 0, 0, 0, true, false, "64 位", 0);
        A("System", sys, "SYSTEM", 0.7, 0.12, 0.2, "普通", 428, 176, 0, 0, "", 0, 0, 0, 0, true, false, "64 位", 0);
        A("Registry", 172, "SYSTEM", 0.1, 48, 72, "普通", 0, 4, 0, 0, "", 0, 0, 0, 0, true, false, "64 位", 0);
        A("内存压缩", 2872, "SYSTEM", 0.2, 286, 286, "普通", 0, 1, 0, 0, "", 0, 0, 0, 0, true, false, "64 位", 0);
        A("安全系统", 196, "SYSTEM", 0.0, 3.1, 4.2, "普通", 0, 2, 0, 0, "", 0, 0, 0, 0, true, false, "64 位", 0);
        A("smss.exe", 384, "SYSTEM", 0.0, 1.4, 2.0, "普通", 56, 4, 12, 0, "", 0, 0, 0, 0, true);
        A("csrss.exe", 620, "SYSTEM", 0.1, 8.6, 12.4, "普通", 186, 18, 14, 0, "", 0, 0, 0, 0, true);
        A("wininit.exe", 732, "SYSTEM", 0.0, 4.8, 8.2, "高", 112, 8, 18, 0, "", 0, 0, 0, 0, true);
        A("services.exe", 804, "SYSTEM", 0.2, 12.4, 18.2, "普通", 642, 24, 22, 0, "", 0, 0, 0, 0, true, true);
        A("lsass.exe", 844, "SYSTEM", 0.3, 18.6, 26.4, "高", 1420, 42, 86, 0, "", 0, 0, 0, 0, true, true);
        A("winlogon.exe", 956, "SYSTEM", 0.0, 12.8, 18.6, "高", 320, 18, 24, 0, "", 0, 0, 0, 0, true);
        A("fontdrvhost.exe", 1064, "UMFD-0", 0.0, 4.2, 5.8, "普通", 112, 6, 12, 0, "", 0, 0, 0, 0, false, false, "64 位", 0);
        A("fontdrvhost.exe", 1088, "UMFD-1", 0.0, 7.8, 10.6, "普通", 128, 7, 12, 0, "", 0, 0, 0, 0);
        A("dwm.exe", 1224, "WMS", 1.8, 168, 224, "高", 842, 32, 68, 2.4, "GPU 0 - 3D", 42, 260, 68, 0);
        A("svchost.exe", 1412, "SYSTEM", 0.1, 14.2, 22.0, "普通", 386, 16, 42, 0, "", 0, 0, 8, 0, false, true);
        A("svchost.exe", 1546, "LOCAL SERVICE", 0.2, 9.8, 16.4, "普通", 284, 14, 38, 0, "", 0, 0, 4, 0, false, true);
        A("svchost.exe", 1712, "SYSTEM", 0.5, 22.6, 34.2, "普通", 512, 22, 52, 0, "", 0, 0, 12, 0, false, true);
        A("svchost.exe", 1868, "NETWORK SERVICE", 0.1, 12.4, 20.8, "普通", 342, 18, 44, 0, "", 0, 0, 4, 0, false, true);
        A("svchost.exe", 2016, "SYSTEM", 0.4, 16.2, 28.6, "普通", 468, 24, 56, 0, "", 0, 0, 16, 0, false, true);
        A("svchost.exe", 2284, "SYSTEM", 0.0, 6.2, 12.4, "普通", 196, 10, 30, 0, "", 0, 0, 0, 0, false, true);
        A("svchost.exe", 2684, "LOCAL SERVICE", 0.3, 18.4, 30.2, "普通", 412, 22, 50, 0.4, "GPU 0 - Video Decode", 0, 0, 28, 0, false, true);
        A("svchost.exe", 3132, "SYSTEM", 0.2, 10.4, 18.2, "普通", 268, 16, 40, 0, "", 0, 0, 4, 0, false, true);
        A("svchost.exe", 4320, "SYSTEM", 0.1, 8.2, 14.6, "普通", 236, 12, 36, 0, "", 0, 0, 0, 0, false, true);
        A("svchost.exe", 8420, "SYSTEM", 0.3, 20.8, 36.4, "普通", 498, 26, 62, 0, "", 0, 0, 20, 0, false, true);
        A("taskhostw.exe", 2076, "zhaoyuxing", 0.0, 8.4, 14.2, "普通", 182, 10, 24, 0, "", 0, 0, 4, 0);
        A("explorer.exe", 2728, "zhaoyuxing", 0.8, 214, 286, "普通", 2140, 86, 168, 0.6, "GPU 0 - 3D", 12, 28, 72, 0);
        A("taskhostw.exe", 2862, "zhaoyuxing", 0.0, 6.8, 11.4, "普通", 164, 9, 24, 0, "", 0, 0, 0, 0);
        A("StartMenuExperienceHost.exe", 3214, "zhaoyuxing", 0.2, 76, 124, "普通", 612, 34, 78, 0.2, "GPU 0 - 3D", 0, 14, 36, 0);
        A("SearchHost.exe", 3320, "zhaoyuxing", 0.4, 96, 148, "普通", 728, 42, 86, 0.1, "GPU 0 - 3D", 0, 12, 42, 0);
        A("TextInputHost.exe", 3430, "zhaoyuxing", 0.1, 36, 58, "普通", 384, 18, 52, 0, "", 0, 0, 8, 0);
        A("ShellHost.exe", 2312, "zhaoyuxing", 0.0, 24, 42, "普通", 268, 12, 38, 0, "", 0, 0, 4, 0);
        A("RuntimeBroker.exe", 1824, "zhaoyuxing", 0.1, 18.6, 32.4, "普通", 342, 14, 42, 0, "", 0, 0, 4, 0);
        A("RuntimeBroker.exe", 4428, "zhaoyuxing", 0.1, 22.4, 38.6, "普通", 386, 16, 44, 0, "", 0, 0, 8, 0);
        A("Widgets.exe", 3341, "zhaoyuxing", 0.6, 88, 142, "普通", 682, 38, 84, 0.4, "GPU 0 - 3D", 0, 16, 44, 0);
        A("WidgetService.exe", 3290, "zhaoyuxing", 0.3, 64, 108, "普通", 498, 28, 72, 0.1, "GPU 0 - 3D", 0, 8, 32, 0);
        A("ApplicationFrameHost.exe", 6240, "zhaoyuxing", 0.2, 46, 82, "普通", 412, 20, 58, 0.1, "GPU 0 - 3D", 0, 8, 24, 0);
        A("msedge.exe", 8120, "zhaoyuxing", 4.8, 312, 528, "普通", 1284, 58, 142, 1.6, "GPU 0 - 3D", 54, 148, 86, 0);
        A("msedge.exe", 8144, "zhaoyuxing", 1.2, 128, 226, "普通", 612, 28, 98, 0.5, "GPU 0 - Video Decode", 12, 42, 48, 0);
        A("msedge.exe", 8196, "zhaoyuxing", 1.4, 146, 262, "普通", 662, 30, 104, 0.6, "GPU 0 - 3D", 8, 46, 52, 0);
        A("msedge.exe", 8236, "zhaoyuxing", 0.6, 92, 164, "普通", 482, 24, 92, 0.2, "GPU 0 - 3D", 0, 28, 34, 0);
        A("msedge.exe", 8292, "zhaoyuxing", 0.4, 74, 134, "普通", 418, 20, 86, 0.1, "GPU 0 - 3D", 0, 18, 30, 0);
        A("msedge.exe", 8348, "zhaoyuxing", 0.5, 86, 152, "普通", 452, 22, 90, 0.1, "GPU 0 - 3D", 0, 22, 32, 0);
        A("msedge.exe", 9012, "zhaoyuxing", 0.3, 68, 122, "普通", 396, 18, 82, 0, "", 0, 12, 28, 0);
        A("Doubao.exe", 8912, "zhaoyuxing", 1.4, 620, 748, "普通", 1842, 92, 196, 0.8, "GPU 0 - 3D", 14, 182, 96, 0);
        A("Doubao.exe", 8968, "zhaoyuxing", 0.2, 88, 136, "普通", 486, 26, 112, 0, "", 0, 0, 22, 0);
        A("steam.exe", 7420, "zhaoyuxing", 0.3, 286, 362, "普通", 1042, 58, 152, 0.6, "GPU 0 - 3D", 0, 64, 58, 0);
        A("steamwebhelper.exe", 7604, "zhaoyuxing", 0.8, 196, 278, "普通", 1328, 72, 148, 0.7, "GPU 0 - 3D", 22, 82, 70, 0);
        A("steamwebhelper.exe", 7628, "zhaoyuxing", 0.1, 34, 62, "普通", 342, 18, 88, 0, "", 0, 0, 14, 0);
        A("steamwebhelper.exe", 7652, "zhaoyuxing", 0.1, 28, 54, "普通", 312, 16, 84, 0, "", 0, 0, 12, 0);
        A("WeChat.exe", 6540, "zhaoyuxing", 0.4, 356, 486, "普通", 1128, 62, 168, 0.4, "GPU 0 - 3D", 0, 72, 64, 0);
        A("Weixin.exe", 6688, "zhaoyuxing", 0.1, 92, 138, "普通", 486, 26, 112, 0, "", 0, 0, 22, 0);
        A("TaskMgr.exe", 9856, "zhaoyuxing", 1.2, 86, 128, "高", 682, 32, 76, 0.2, "GPU 0 - 3D", 0, 12, 42, 0);
        A("WindowsTerminal.exe", 9780, "zhaoyuxing", 0.1, 42, 68, "普通", 386, 18, 62, 0.1, "GPU 0 - 3D", 0, 8, 22, 0);
        A("conhost.exe", 9820, "zhaoyuxing", 0.0, 12, 22, "普通", 182, 10, 42, 0, "", 0, 0, 4, 0);
        A("SearchIndexer.exe", 4768, "SYSTEM", 0.6, 112, 168, "普通", 812, 48, 94, 0, "", 0, 0, 24, 0, false, true);
        A("MsMpEng.exe", 4020, "SYSTEM", 0.8, 286, 412, "普通", 1426, 86, 126, 0, "", 0, 0, 48, 0, false, true);
        A("NisSrv.exe", 4840, "SYSTEM", 0.1, 36, 58, "普通", 342, 18, 48, 0, "", 0, 0, 8, 0, false, true);
        A("SecurityHealthService.exe", 4344, "SYSTEM", 0.1, 24, 42, "普通", 284, 14, 52, 0, "", 0, 0, 4, 0, false, true);
        A("smartscreen.exe", 7172, "zhaoyuxing", 0.2, 54, 92, "普通", 442, 24, 68, 0, "", 0, 0, 16, 0);
        A("audiodg.exe", 3308, "LOCAL SERVICE", 0.1, 42, 86, "普通", 312, 16, 54, 0.2, "GPU 0 - Video Decode", 0, 0, 18, 0, false, true);
        A("spoolsv.exe", 2384, "SYSTEM", 0.0, 16, 28, "普通", 486, 14, 64, 0, "", 0, 0, 4, 0, false, true);
        A("SearchProtocolHost.exe", 9620, "SYSTEM", 0.0, 22, 38, "普通", 312, 12, 58, 0, "", 0, 0, 4, 0, false, true, "64 位", 0);
        A("WmiPrvSE.exe", 4488, "NETWORK SERVICE", 0.1, 18, 32, "普通", 286, 12, 46, 0, "", 0, 0, 4, 0, false, true);
        A("ctfmon.exe", 4568, "zhaoyuxing", 0.0, 14, 24, "普通", 246, 10, 38, 0, "", 0, 0, 4, 0);
        A("SogouCloud.exe", 4984, "zhaoyuxing", 0.1, 32, 54, "普通", 342, 16, 56, 0, "", 0, 0, 8, 0);
        A("NVDisplay.Container.exe", 3124, "SYSTEM", 0.3, 46, 82, "普通", 512, 28, 82, 0.1, "GPU 0 - 3D", 0, 12, 30, 0, false, true);
        A("nvcontainer.exe", 2476, "zhaoyuxing", 0.1, 38, 66, "普通", 396, 20, 72, 0, "", 0, 0, 10, 0);
        A("OneDrive.exe", 5820, "zhaoyuxing", 0.2, 78, 128, "普通", 586, 34, 96, 0.1, "GPU 0 - 3D", 0, 8, 26, 0);
        A("Code.exe", 10480, "zhaoyuxing", 1.8, 412, 626, "普通", 1326, 68, 142, 0.5, "GPU 0 - 3D", 4, 84, 82, 0);
    }

    private static string[] BuildCells(ProcDetail pd)
    {
        static string Pct(double v) => v < 0.05 ? "0%" : v < 10 ? v.ToString("0.0", CultureInfo.InvariantCulture) + "%" : Math.Round(v).ToString(CultureInfo.InvariantCulture) + "%";
        return new[]
        {
            pd.Name,
            pd.Pid.ToString(CultureInfo.InvariantCulture),
            "正在运行",
            pd.User,
            Pct(pd.Cpu),
            Math.Round(pd.WorkingK).ToString("N0", CultureInfo.InvariantCulture) + " K",
            Math.Round(pd.CommitK).ToString("N0", CultureInfo.InvariantCulture) + " K",
            pd.Priority,
            pd.Handles.ToString("N0", CultureInfo.InvariantCulture),
            pd.Threads.ToString(CultureInfo.InvariantCulture),
            pd.Modules.ToString(CultureInfo.InvariantCulture),
            pd.Platform,
            pd.Session.ToString(CultureInfo.InvariantCulture),
            Pct(pd.Gpu),
            pd.GpuEngine,
            pd.GpuOps <= 0 ? "0" : Math.Round(pd.GpuOps).ToString(CultureInfo.InvariantCulture),
            Math.Round(pd.DedicatedK).ToString("N0", CultureInfo.InvariantCulture) + " K",
            Math.Round(pd.SharedK).ToString("N0", CultureInfo.InvariantCulture) + " K",
            Pct(pd.Npu),
            pd.NpuEngine
        };
    }

    public override void Tick()
    {
        if (!Visible) return;
        _tickCount++;
        if (_tickCount % 2 != 0) return;
        bool changed = false;
        foreach (var row in Rows)
        {
            if (row.Tag is not ProcDetail pd) continue;
            if (pd.Name == "系统空闲进程" || pd.CpuSeed <= 0.02) continue;
            double delta = (_rnd.NextDouble() - 0.5) * Math.Max(0.2, pd.CpuSeed * 0.8);
            double nc = Math.Clamp(pd.CpuSeed + delta, 0, pd.Critical ? 2.5 : 30);
            if (Math.Abs(nc - pd.Cpu) < 0.03) continue;
            pd.Cpu = nc;
            row.Cells[4] = nc < 0.05 ? "0%" : nc < 10 ? nc.ToString("0.0", CultureInfo.InvariantCulture) + "%" : Math.Round(nc).ToString(CultureInfo.InvariantCulture) + "%";
            changed = true;
        }
        if (changed) Invalidate();
    }

    public void EndSelected()
    {
        if (Selected?.Tag is not ProcDetail pd || pd.Critical) return;
        Rows.Remove(Selected);
        Selected = null;
        _hover = null;
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void RestartSelected()
    {
        if (Selected?.Tag is not ProcDetail pd || pd.Critical) return;
        pd.Pid = _rnd.Next(3000, 40000);
        pd.Cpu = 0;
        Selected.Cells = BuildCells(pd);
        Host?.RefreshChrome();
        Invalidate();
    }

    public void ShowPropertiesSelected() { }

    public bool SelectByPid(int pid)
    {
        var row = Rows.FirstOrDefault(r => r.Tag is ProcDetail pd && pd.Pid == pid);
        if (row == null) return false;
        SelectRow(row);
        int idx = Rows.IndexOf(row);
        if (idx >= 0)
        {
            float top = idx * RowHDip;
            _scroll = Math.Clamp(top - RowHDip, 0f, MaxScroll);
            Invalidate();
        }
        return true;
    }

    protected override void OnDeleteKey() => EndSelected();

    protected override void RowActivated(TableRow row) => ShowPropertiesSelected();

    protected override void ShowContextMenu(TableRow row, Point screen)
    {
        if (row.Tag is not ProcDetail pd) return;
        var items = new List<ChartMenuItem>
        {
            new() { Text = "结束任务", Enabled = !pd.Critical, OnClick = EndSelected },
            new() { Text = "结束进程树", Enabled = !pd.Critical, OnClick = EndSelected },
            new() { Text = "重新启动", Enabled = !pd.Critical, OnClick = RestartSelected },
            ChartMenuItem.Sep(),
            new() { Text = "属性", OnClick = ShowPropertiesSelected }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }
}

// ==================== 服务 ====================
internal sealed class ServicesPage : TaskTablePage
{
    private sealed class ServiceInfo
    {
        public string Name = "", Desc = "", Group = "";
        public int Pid;
        public bool Running;
        public TableRow Row = null!;
    }

    private readonly Random _rnd = new(8801);

    protected override bool ShowIcons => false;
    protected override float HeaderHDip => 38f;
    protected override float RowHDip => 30f;
    protected override float TextLeftDip => 14f;
    protected override bool StretchColumns => true;
    protected override int DefaultSortCol => 0;
    protected override bool DefaultSortAsc => true;

    public ServicesPage(Profile p) : base(p) { }

    public bool CanStart => Selected?.Tag is ServiceInfo si && !si.Running;
    public bool CanStop => Selected?.Tag is ServiceInfo si && si.Running;
    public bool CanRestart => Selected?.Tag is ServiceInfo si && si.Running;
    public bool CanSeeDetails => Selected?.Tag is ServiceInfo si && si.Running && si.Pid > 0;

    protected override void BuildColumns()
    {
        Cols.Add(new TableColumn { Title = "名称", Width = 170f });
        Cols.Add(new TableColumn { Title = "PID", Width = 70f, Right = true, Numeric = true });
        Cols.Add(new TableColumn { Title = "描述", Width = 390f });
        Cols.Add(new TableColumn { Title = "状态", Width = 100f });
        Cols.Add(new TableColumn { Title = "组", Width = 230f });
    }

    protected override void BuildRows()
    {
        Rows.Clear();
        void S(string name, int pid, bool running, string desc, string group)
        {
            var si = new ServiceInfo { Name = name, Pid = running ? pid : 0, Running = running, Desc = desc, Group = group };
            var row = new TableRow
            {
                Cells = new[] { name, running && pid > 0 ? pid.ToString(CultureInfo.InvariantCulture) : "", desc, running ? "正在运行" : "已停止", group },
                Tag = si
            };
            si.Row = row;
            Rows.Add(row);
        }

        S("Appinfo", 8748, true, "为通用 Win32 应用提供 UI 管理、剪贴板、光标和键盘快捷键的辅助功能。", "LSM");
        S("AppXSvc", 3260, true, "为部署 Microsoft Store 应用程序提供基础结构支持。", "AppXSvc");
        S("AudioEndpointBuilder", 2684, true, "管理 Windows 音频设备的枚举和激活。", "LocalSystemNetworkRestricted");
        S("AudioSrv", 2684, true, "管理基于 Windows 的程序的音频。", "LocalSystemNetworkRestricted");
        S("BFE", 5280, true, "基本筛选引擎 (BFE) 是一项管理防火墙和 Internet 协议安全 (IPsec) 策略以及实现用户模式筛选的服务。", "BFE");
        S("BrokerInfrastructure", 1712, true, "提供即插即用、用户模式电源管理等基础结构服务。", "DcomLaunch");
        S("BthAvctpSvc", 0, false, "提供蓝牙音频视频远程控制配置文件 (AVCTP) 服务。", "LocalServiceNetworkRestricted");
        S("CDPSvc", 3132, true, "此用户服务用于连接平台 (CDP)，支持设备之间的发现、连接和远程启动。", "LocalServiceNetworkRestricted");
        S("CertPropSvc", 0, false, "在智能卡上复制用户证书和根证书，并将智能卡插入事件传播到运行的智能卡读取器。", "CertPropSvc");
        S("ClipSVC", 3260, true, "为 Microsoft Store 应用程序提供基础结构支持。", "AppXSvc");
        S("CryptSvc", 2016, true, "提供三种管理服务: 目录数据库服务、密钥服务和受保护的根目录服务。", "NetworkServiceNetworkRestricted");
        S("DcomLaunch", 1712, true, "为 COM 和 DCOM 服务器的启动和激活提供安全基础结构。", "DcomLaunch");
        S("Dhcp", 2284, true, "为此计算机注册并更新 IP 地址。", "LocalSystemNetworkRestricted");
        S("DiagTrack", 4320, true, "连接用户体验和遥测服务 (DiagTrack) 收集诊断和使用情况数据。", "DiagTrack");
        S("Dnscache", 2692, true, "DNS 客户端服务 (DNS 缓存) 缓存 DNS 记录并注册此计算机的计算机名称和 IP 地址。", "NetworkServiceNetworkRestricted");
        S("DsmSvc", 0, false, "设备安装服务负责检测设备驱动程序并安装更新。", "DsmSvc");
        S("DusmSvc", 8420, true, "管理移动宽带连接和网络数据使用情况。", "LocalServiceNetworkRestricted");
        S("EventLog", 1812, true, "此服务管理本地计算机上的事件和事件日志。", "EventLog");
        S("EventSystem", 1712, true, "跟踪 COM+ 组件对象模型事件。", "EventSystem");
        S("FontCache", 2016, true, "优化 Windows 字体缓存以提高应用程序启动性能。", "NetworkServiceNetworkRestricted");
        S("gpsvc", 2016, true, "组策略客户端服务。", "GPSCache");
        S("HvHost", 0, false, "为虚拟机提供虚拟机监控程序接口。", "HvHost");
        S("IKEEXT", 5280, true, "承载用于 Internet 密钥交换 (IKE) 和 Authenticated IP (AuthIP) 的模块。", "BFE");
        S("InstallService", 4320, true, "为 Microsoft Store 应用程序提供安装基础结构。", "InstallService");
        S("iphlpsvc", 2016, true, "使用 IPv6 转换技术 (6to4、ISATAP、端口代理和 Teredo) 和 IP-HTTPS 提供连接。", "NetworkServiceNetworkRestricted");
        S("KeyIso", 1546, true, "为本地密钥存储提供基础结构。", "LocalServiceNetworkRestricted");
        S("LanmanServer", 1868, true, "支持此计算机通过网络的文件、打印和命名管道共享。", "LanmanServer");
        S("LanmanWorkstation", 1868, true, "创建和维护到远程服务器的客户端网络连接。", "NetworkServiceNetworkRestricted");
        S("LSM", 1546, true, "本地会话管理器。", "LSM");
        S("mpssvc", 5280, true, "Windows Defender 防火墙使用此服务提供网络安全保护。", "BFE");
        S("NcbService", 8420, true, "如果网络通知了更改，表示网络的连接状态已经改变。", "NetworkServiceNetworkRestricted");
        S("Netman", 8420, true, "管理网络连接对象并在网络上显示此对象的属性。", "LocalServiceNetworkRestricted");
        S("NlaSvc", 8420, true, "发现有关网络的信息并管理网络连接性状态。", "NetworkServiceNetworkRestricted");
        S("nsi", 8420, true, "网络存储接口服务。", "NetworkServiceNetworkRestricted");
        S("PcaSvc", 2016, true, "程序兼容性助手 (PCA) 服务提供程序兼容性检测和运行时兼容性修复。", "ProfSvc");
        S("PlugPlay", 1712, true, "使计算机识别并适应硬件更改。", "PlugPlay");
        S("Power", 1712, true, "管理系统电源策略和电源通知。", "Power");
        S("ProfSvc", 2016, true, "负责用户配置文件加载和卸载。", "ProfSvc");
        S("RasMan", 8420, true, "创建拨号连接和 VPN 连接。", "NetworkServiceNetworkRestricted");
        S("RpcEptMapper", 1424, true, "解析 RPC 接口标识符的终结点映射程序。", "RPCSS");
        S("RpcSs", 1424, true, "为 COM 和 DCOM 服务器提供终结点映射程序和控件解析。", "RPCSS");
        S("SamSs", 844, true, "启用 SAM (安全帐户管理器) 中的凭据信息。", "SamSs");
        S("Schedule", 2384, true, "允许用户配置并为此计算机上的自动计划任务。", "Schedule");
        S("SENS", 2276, true, "跟踪系统事件并将它们路由到订阅者。", "SENS");
        S("SessionEnv", 0, false, "远程桌面配置服务。", "SessionEnv");
        S("ShellHWDetection", 1712, true, "提供自动播放硬件事件通知。", "ShellHWDetection");
        S("Spooler", 2384, true, "此服务将文件加载到内存中，以便稍后打印。", "Spooler");
        S("StateRepository", 1712, true, "为应用程序模型提供基础结构支持。", "DcomLaunch");
        S("SysMain", 2384, true, "维护并改进系统性能。", "SysMain");
        S("SystemEventsBroker", 1712, true, "协调 WinRT 应用程序的系统事件。", "DcomLaunch");
        S("TermService", 0, false, "允许用户以交互方式连接到远程计算机。", "NetworkServiceNetworkRestricted");
        S("Themes", 5540, true, "提供桌面主题体验。", "Themes");
        S("TimeBrokerSvc", 1712, true, "协调 WinRT 应用程序的计时器。", "LocalSystemNetworkRestricted");
        S("TokenBroker", 4320, true, "向 Windows 提供基于令牌的 Web 身份验证。", "TokenBroker");
        S("TrkWks", 2560, true, "维护本地计算机上文件之间的链接。", "LocalSystemNetworkRestricted");
        S("TrustedInstaller", 0, false, "允许系统管理员安装、卸载和更新 Windows 功能。", "TrustedInstaller");
        S("UdkUserSvc", 3364, true, "协调用户界面和设备的发现。", "UdkUserSvc");
        S("UserManager", 1336, true, "提供多用户交互所需的基础结构。", "UserManager");
        S("UsoSvc", 4320, true, "处理 Windows 更新和 Microsoft Store 更新。", "UsoSvc");
        S("Wcmsvc", 8420, true, "管理移动宽带连接。", "LocalServiceNetworkRestricted");
        S("WdNisSvc", 4840, true, "Microsoft Defender 防病毒网络检查服务。", "NetworkServiceNetworkRestricted");
        S("WinDefend", 4020, true, "Microsoft Defender 防病毒服务。", "WinDefend");
        S("WinHttpAutoProxySvc", 8420, true, "实现客户端计算机上 WinHTTP 自动代理功能。", "NetworkServiceNetworkRestricted");
        S("Winmgmt", 1712, true, "Windows Management Instrumentation 服务。", "Winmgmt");
        S("WinRM", 0, false, "Windows 远程管理 (WinRM) 服务。", "NetworkServiceNetworkRestricted");
        S("WlanSvc", 8420, true, "无线自动配置服务。", "LocalServiceNetworkRestricted");
        S("WpnService", 3132, true, "Windows 推送通知系统服务。", "LocalSystemNetworkRestricted");
        S("WSearch", 4768, true, "为文件、电子邮件和其他内容提供内容索引、属性缓存和搜索结果。", "WSearch");
        S("wuauserv", 4320, true, "Windows 更新服务。", "NetworkServiceNetworkRestricted");
    }

    private void Sync(ServiceInfo si)
    {
        si.Row.Cells[1] = si.Running && si.Pid > 0 ? si.Pid.ToString(CultureInfo.InvariantCulture) : "";
        si.Row.Cells[3] = si.Running ? "正在运行" : "已停止";
    }

    private int NewPid()
    {
        int pid;
        do { pid = _rnd.Next(600, 19000); }
        while (Rows.Any(r => r.Tag is ServiceInfo s && s.Running && s.Pid == pid));
        return pid;
    }

    public void StartSelected()
    {
        if (Selected?.Tag is not ServiceInfo si || si.Running) return;
        si.Running = true;
        si.Pid = NewPid();
        Sync(si);
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void StopSelected()
    {
        if (Selected?.Tag is not ServiceInfo si || !si.Running) return;
        si.Running = false;
        si.Pid = 0;
        Sync(si);
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void RestartSelected()
    {
        if (Selected?.Tag is not ServiceInfo si || !si.Running) return;
        si.Pid = NewPid();
        Sync(si);
        RefreshSortedView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public void OpenServicesConsole() { }

    public void GotoDetails()
    {
        if (Selected?.Tag is not ServiceInfo si || !si.Running || si.Pid <= 0) return;
        Host?.GotoDetailsForService(si.Pid, si.Name);
    }

    protected override void RowActivated(TableRow row) => ShowPropertiesSelected();

    private void ShowPropertiesSelected() { }

    protected override void ShowContextMenu(TableRow row, Point screen)
    {
        if (row.Tag is not ServiceInfo si) return;
        var items = new List<ChartMenuItem>
        {
            new() { Text = "启动", Enabled = !si.Running, OnClick = StartSelected },
            new() { Text = "停止", Enabled = si.Running, OnClick = StopSelected },
            new() { Text = "重新启动", Enabled = si.Running, OnClick = RestartSelected },
            ChartMenuItem.Sep(),
            new() { Text = "转到详细信息", Enabled = si.Running && si.Pid > 0, OnClick = GotoDetails },
            new() { Text = "打开服务", OnClick = OpenServicesConsole },
            ChartMenuItem.Sep(),
            new() { Text = "属性", Enabled = false }
        };
        ChartPopupMenu.ShowMenu(items, screen, FindForm());
    }
}
