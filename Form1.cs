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
    private readonly ChromeLayer _chrome;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };

    private Image? _icoApp, _icoMenu, _icoProc, _icoPerf, _icoHist, _icoStart, _icoUsers, _icoDetails, _icoServices, _icoSettings, _icoRun;
    private Font _fTitle, _fRun, _fRail, _fHeader, _fGlyph, _fDots;
    private string? _glyphFamily;
    private int _hover = -1;
    private int _hot = -1;
    private bool _max;

    private const int MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, WM_HOTKEY = 0x0312;

    // 真机 24H2 导航栏 / 工具栏图标直接取自反编译的 XAML（Segoe Fluent Icons，矢量字形，任意 DPI 清晰）：
    // NavigationControl.xaml: Processes=ECAA Performance=E9D9 AppHistory=E81C StartupApps=EC4A Users=E716 Details=E8FD Services=EA86；
    // ProcessesPage.xaml: RunNewTask=EFDA；WinUI 模板默认：菜单 E700、设置 E713。
    private const string GMenu = "\uE700", GProc = "\uECAA", GPerf = "\uE9D9", GHist = "\uE81C", GStart = "\uEC4A",
        GUsers = "\uE716", GDetails = "\uE8FD", GServices = "\uEA86", GSettings = "\uE713", GRun = "\uEFDA";

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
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

    public MainForm() : this(ProfileStore.Load()) { }

    internal MainForm(Profile p)
    {
        _p = p;
        Text = "任务管理器";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = T.Bg;
        DoubleBuffered = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(1360, 795);
        try
        {
            var s = typeof(MainForm).Assembly.GetManifestResourceStream("TaskMgr.app.ico");
            if (s != null) { using var ms = s; Icon = new Icon(ms); }
        }
        catch { }

        T.Init(DeviceDpi / 96f);
        // 标题栏/运行按钮/导航栏全部改用 Segoe Fluent Icons 矢量字形；只保留 256px 的 app-icon 用于标题栏
        _icoApp = Res("app-icon");

        InitFonts();

        _page = new PerfPage(_p) { Location = new Point(T.P(48), T.P(99)), Size = new Size(Width - T.P(48), Height - T.P(99)) };
        Controls.Add(_page);
        _chrome = new ChromeLayer(this) { Dock = DockStyle.Fill };
        Controls.Add(_chrome);
        _page.BringToFront();

        _timer.Tick += (_, _) => { _p.UptimeSeconds++; _page.Tick(); };
        _timer.Start();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int on = 1, round = 2;
            DwmSetWindowAttribute(Handle, 20, ref on, 4);
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
        }
        catch { }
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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, 1);
        base.OnFormClosed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) { ShowEditor(); return; }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FitClient();
    }

    // 把客户区精确锁定为 1360×795 DIP（125% = 1700×994 px）。
    // 句柄创建完成后 WinForms 会再按缓存的非客户边框修正一次窗口尺寸（高度多出 47px），
    // 所以显示时和离屏自检都要在句柄就绪后再锁一次。
    internal void FitClient()
    {
        T.Init(DeviceDpi / 96f);
        var want = new Size(T.P(1360f), T.P(795f));
        ClientSize = want;
        for (int k = 0; k < 3 && ClientSize != want; k++)
            ClientSize = new Size(want.Width - (ClientSize.Width - want.Width), want.Height - (ClientSize.Height - want.Height));
        LayoutPage();
        if (_page != null) _page.Relayout();
        _chrome.Invalidate();
    }

    // 离屏渲染整窗客户区（自检截图用：不显示窗口、不置顶、不抢焦点，分辨率 = 客户区像素 1700x994 @125%）
    internal Bitmap RenderClient()
    {
        var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        bmp.SetResolution(DeviceDpi, DeviceDpi);
        using (var g = Graphics.FromImage(bmp))
        {
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (var bg = new SolidBrush(T.Bg)) g.FillRectangle(bg, 0, 0, bmp.Width, bmp.Height);
            // 先画页面（PaintTo 会清空整张位图），再画外壳（导航栏 / 标题栏 / 页头）
            var st = g.Save();
            g.TranslateTransform(_page.Left, _page.Top);
            _page.PaintTo(g);
            g.Restore(st);
            DrawChrome(g);
        }
        return bmp;
    }

    // 页面区域始终跟随客户区：左边距 48 DIP、顶部 99 DIP，右侧/底部随窗口伸缩
    private void LayoutPage()
    {
        if (_page == null) return;
        int l = T.P(48), t = T.P(99);
        _page.Location = new Point(l, t);
        _page.Size = new Size(Math.Max(0, Width - l), Math.Max(0, Height - t));
    }

    // 标题栏文字 / “性能”页头 / “运行新任务” 全部为中文，按真机使用 Microsoft YaHei UI：
    // 标题 12 DIP 常规、页头 14 DIP 粗体、按钮 12 DIP 常规
    private void InitFonts()
    {
        _fTitle = T.Make(T.FamCjk, 12, FontStyle.Bold);
        _fRun = T.Make(T.FamCjk, 12);
        _fRail = T.Make(T.FamCjk, 12);
        _fHeader = T.Make(T.FamCjk, 14, FontStyle.Bold);
        _fGlyph = T.F(10, FontStyle.Bold);
        _fDots = T.F(14, FontStyle.Bold);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        T.Init(e.DeviceDpiNew / 96f);
        InitFonts();
        FitClient();
        base.OnDpiChanged(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F2 || (e.Control && e.Shift && e.KeyCode == Keys.M)) { ShowEditor(); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.C && !(e.Shift || e.Alt)) { _page.CopyInfo(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    private void ShowEditor()
    {
        using var dlg = new EditDialog(_p);
        dlg.ShowDialog(this);
        if (dlg.Saved)
        {
            _p.NormalizeRanges();
            ProfileStore.Save(_p);
            _page.Reload();
        }
    }

    public void TickNow() { _p.UptimeSeconds++; _page.Tick(); }
    public void Select(int i) => _page.Select(i);
    public void SetCpuView(bool logical, bool summary, bool kernel) => _page.SetCpuView(logical, summary, kernel);
    public void OpenChartMenuAt(Point clientPt) => _page.OpenChartMenuAt(clientPt);

    // ---------------- 绘制 ----------------
    private int TitleH => T.P(48);
    private int RailW => T.P(48);
    private int HeaderH => T.P(51);
    private int BtnW => T.P(46);

    private Rectangle BtnRect(int i) => new(Width - BtnW * (3 - i), 0, BtnW, TitleH);
    private int[] NavCenters => new[]
    {
        77, 116, 155, 197, 236, 276, 316, 357
    };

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
            using var wb = new SolidBrush(Color.White);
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
        DrawIcon(g, _icoApp, 17.4f, 15.3f, 16.4f);
        DrawText(g, "任务管理器", _fTitle, T.Text, T.P(54), T.P(17));

        // 窗口按钮
        DrawCaption(g, 0, "\uE921");
        DrawCaption(g, 1, _max ? "\uE923" : "\uE922");
        DrawCaption(g, 2, "\uE8BB");

        // 导航图标
        // 导航图标（Segoe Fluent Icons 16 DIP，与真机 XAML 同字形、同字号）
        var icons = new[] { GMenu, GProc, GPerf, GHist, GStart, GUsers, GDetails, GServices };
        for (int i = 0; i < icons.Length; i++)
        {
            int cy = NavCenters[i];
            if (i == 2)
            {
                int py = T.P(cy - 18);
                FillRound(g, new Rectangle(T.P(4), py, T.P(40), T.P(36)), T.Pill, T.P(4));
                using var br2 = new SolidBrush(T.Accent);
                g.FillRectangle(br2, new Rectangle(T.P(4), py + T.P(4), T.P(2), T.P(28)));
            }
            DrawGlyph(g, icons[i], 24f, cy, 16f, T.Text);
        }
        DrawGlyph(g, GSettings, 24f, 767f, 16f, T.Text);

        // 内容区头：白色卡片已按圆角路径填充（见上），这里只画页头文字与按钮
        DrawText(g, "性能", _fHeader, T.Text, T.P(62), hy + T.P(20));

        // 运行新任务（右对齐：图标 + 文字 + 竖线 + 三点）
        string run = "运行新任务";
        var sz = g.MeasureString(run, _fRun);
        int rx = Width - T.P(59.5f) - (int)sz.Width;
        int ry = hy + T.P(20);
        DrawGlyph(g, GRun, Width / T.Scale - 138.4f, 76f, 16f, T.Text);
        DrawText(g, run, _fRun, T.Text, rx, ry);

        // 页头右侧竖向分隔线
        using (var pen = new Pen(T.HeaderSep, 1))
            g.DrawLine(pen, Width - T.P(49.6f), hy + T.P(11), Width - T.P(49.6f), hy + T.P(34));

        // “…” 三点
        using (var br = new SolidBrush(T.Text))
        {
            float cyDots = hy + T.P(27.2f);
            float rDot = T.Q(1.5f);
            for (int i = 0; i < 3; i++)
            {
                float cx = Width - T.Q(31.6f - i * 6.4f);
                g.FillEllipse(br, cx - rDot, cyDots - rDot, rDot * 2f, rDot * 2f);
            }
        }

        using (var pen = new Pen(T.HeaderLine, 1))
            g.DrawLine(pen, RailW, TitleH + HeaderH - 1, Width, TitleH + HeaderH - 1);

        // 外框
        using (var pen = new Pen(Color.FromArgb(210, 210, 210), 1))
            g.DrawRectangle(pen, new Rectangle(0, 0, Width - 1, Height - 1));
    }

    internal void SetHover(int v) { if (_hover != v) { _hover = v; _chrome.Invalidate(); } }

    private void DrawCaption(Graphics g, int i, string glyph)
    {
        var r = BtnRect(i);
        bool hov = _hover == i;
        if (hov)
        {
            using var br = new SolidBrush(i == 2 ? Color.FromArgb(196, 43, 28) : Color.FromArgb(228, 233, 238));
            g.FillRectangle(br, r);
        }
        using var font = Glyph();
        var size = g.MeasureString(glyph, font);
        using var brt = new SolidBrush(hov && i == 2 ? Color.White : T.Text);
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

    private void DrawIconAbs(Graphics g, Image? img, int x, int y, float sizeDip)
    {
        if (img == null) return;
        int s = T.P(sizeDip);
        g.DrawImage(img, new Rectangle(x, y, s, s));
    }

    private static void DrawText(Graphics g, string text, Font f, Color c, int x, int y)
    {
        using var br = new SolidBrush(c);
        g.DrawString(text, f, br, x, y);
    }

    // ---------------- 交互（由 ChromeLayer 转发） ----------------
    internal void ChromeMouseMove(MouseEventArgs e)
    {
        int h = -1;
        for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location)) h = i;
        SetHover(h);
    }

    internal void ChromeLeave() => SetHover(-1);

    internal void ChromeMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int h = -1;
        for (int i = 0; i < 3; i++) if (BtnRect(i).Contains(e.Location)) h = i;
        if (h == 0) WindowState = FormWindowState.Minimized;
        else if (h == 1) { _max = !_max; WindowState = _max ? FormWindowState.Maximized : FormWindowState.Normal; }
        else if (h == 2) Close();
        else if (e.Y < TitleH)
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        }
    }

    internal void ChromeDoubleClick(MouseEventArgs e)
    {
        if (e.Y < TitleH && e.Button == MouseButtons.Left)
        {
            _max = !_max;
            WindowState = _max ? FormWindowState.Maximized : FormWindowState.Normal;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutPage();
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
        catch (Exception ex) { File.WriteAllText(@"E:\新建文件夹\TaskMgr\shots2\paint.log", ex.ToString()); }
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); _f.ChromeMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _f.ChromeLeave(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _f.ChromeMouseDown(e); }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); _f.ChromeDoubleClick(e); }
}











