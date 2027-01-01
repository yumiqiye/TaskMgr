// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TaskMgr;

internal sealed class ChartMenuItem
{
    public string Text = "";
    public string Glyph = "";
    public char HotKey;
    public string Shortcut = "";
    public bool Enabled = true;
    public bool Checked;
    public bool Radio;
    public bool Separator;
    public List<ChartMenuItem>? Sub;
    public Action? OnClick;
    public static ChartMenuItem Sep() => new() { Separator = true };
}

// Win11(WinUI) 风格浮动菜单：白色圆角、1px 细边框、柔和投影、悬停浅灰圆角高亮、右侧子菜单箭头
internal sealed class ChartPopupMenu : Form
{
    private readonly List<ChartMenuItem> _items;
    private ChartPopupMenu? _child;
    private int _childOwner = -1;
    private int _hover = -1;
    private int _pressed = -1;
    private readonly List<Rectangle> _rects = new();
    private Font _fontLat = null!, _fontCjk = null!, _fontShort = null!, _fontIcon = null!;
    private int _itemH, _pad, _iconW, _arrowW, _minW, _txtPadLeft;
    private bool _hasLeading;
    private const float MenuRadiusDip = 8f;
    private bool _closing;
    private bool _fontsDisposed;
    private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

    internal static readonly List<ChartPopupMenu> Open = new();
    private static MenuClickFilter? _filter;

    private const int CS_DROPSHADOW = 0x20000;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= CS_DROPSHADOW; return cp; }
    }

    internal ChartPopupMenu(List<ChartMenuItem> items)
    {
        _items = items;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = T.MenuBg;
        DoubleBuffered = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;

        _fontLat = T.Make(T.FamLatin, 14);
        _fontCjk = T.Make(T.FamCjk, 14);
        _fontShort = T.Make(T.FamLatin, 14);
        _fontIcon = T.Make(UiKit.GlyphFamily(), 11);

        _pad = T.P(4);
        _itemH = T.P(32);
        _hasLeading = _items.Any(it => !it.Separator && (it.Checked || !string.IsNullOrEmpty(it.Glyph)));
        _iconW = _hasLeading ? T.P(24) : 0;
        _arrowW = T.P(24);
        _minW = T.P(160);
        _txtPadLeft = T.P(8); // 菜单项内边距 8 + 菜单外框 4 = 12 DIP，贴近 WinUI MenuFlyout

        using var g = Graphics.FromHwnd(IntPtr.Zero);
        int w = _minW, y = _pad;
        foreach (var it in _items)
        {
            if (it.Separator)
            {
                _rects.Add(new Rectangle(0, y, 1, T.P(9)));
                y += T.P(9);
                continue;
            }
            var r = new Rectangle(0, y, 1, _itemH);
            _rects.Add(r);
            y += _itemH;
            int need = _pad + _txtPadLeft + _iconW + MeasureMixed(g, it.Text, _fontLat, _fontCjk);
            if (it.Sub != null) need += T.P(10) + _arrowW;
            else if (it.Shortcut.Length > 0) need += T.P(24) + TextRenderer.MeasureText(g, it.Shortcut, _fontShort, new Size(2048, 2048), TextFlags).Width;
            need += _pad + _txtPadLeft;
            w = Math.Max(w, need);
        }
        int h = y + _pad;
        ClientSize = new Size(w, h);
        for (int i = 0; i < _rects.Count; i++)
        {
            var r = _rects[i];
            _rects[i] = new Rectangle(_pad, r.Y, w - _pad * 2, r.Height);
        }
    }

    private static List<(string s, Font f)> SplitRuns(string text, Font lat, Font cjk)
    {
        var runs = new List<(string s, Font f)>();
        int i = 0;
        while (i < text.Length)
        {
            bool isCjk = text[i] >= 0x2E80;
            int j = i + 1;
            while (j < text.Length && (text[j] >= 0x2E80) == isCjk) j++;
            runs.Add((text.Substring(i, j - i), isCjk ? cjk : lat));
            i = j;
        }
        return runs;
    }

    private static int MeasureMixed(Graphics g, string text, Font lat, Font cjk)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        int w = 0;
        foreach (var run in SplitRuns(text, lat, cjk))
            w += TextRenderer.MeasureText(g, run.s, run.f, new Size(4096, 4096), TextFlags).Width;
        return w;
    }

    private static void DrawMixedGdi(Graphics g, string text, Font lat, Font cjk, Rectangle rect, Color color, TextFormatFlags align)
    {
        if (string.IsNullOrEmpty(text)) return;
        var runs = SplitRuns(text, lat, cjk);
        int total = 0;
        foreach (var run in runs)
            total += TextRenderer.MeasureText(g, run.s, run.f, new Size(4096, 4096), TextFlags).Width;
        int x = align == TextFormatFlags.Right ? rect.Right - total
              : align == TextFormatFlags.HorizontalCenter ? rect.X + (rect.Width - total) / 2
              : rect.X;
        foreach (var run in runs)
        {
            int rw = TextRenderer.MeasureText(g, run.s, run.f, new Size(4096, 4096), TextFlags).Width;
            var rr = new Rectangle(x, rect.Y, rw + 1, rect.Height);
            TextRenderer.DrawText(g, run.s, run.f, rr, color, TextFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            x += rw;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _closing = true;
        Open.Remove(this);
        _child = null;
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        _closing = true;
        base.Dispose(disposing);
        if (disposing && !_fontsDisposed)
        {
            _fontsDisposed = true;
            _fontLat.Dispose(); _fontCjk.Dispose(); _fontShort.Dispose(); _fontIcon.Dispose();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_closing || _fontsDisposed || IsDisposed) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(T.MenuBg);
        // 1px 外边框（圆角）
        using (var path = RoundPath(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), T.Q(MenuRadiusDip)))
        using (var pen = new Pen(T.MenuBorder, 1f))
            g.DrawPath(pen, path);

        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            var r = _rects[i];
            if (it.Separator)
            {
                using var sep = new Pen(T.MenuSep, 1f);
                g.DrawLine(sep, r.X + T.P(8), r.Y + r.Height / 2, r.Right - T.P(8), r.Y + r.Height / 2);
                continue;
            }
            bool hot = (i == _hover || i == _childOwner) && it.Enabled;
            if (hot)
            {
                using var bp = RoundPath(new RectangleF(r.X, r.Y + 1, r.Width, r.Height - 2), T.Q(4));
                using var br = new SolidBrush(T.MenuHover);
                g.FillPath(br, bp);
            }
            var fg = it.Enabled ? T.Text : T.MenuDisabled;
            int cy = r.Y + r.Height / 2;
            // 选中标记：单选圆点 / 复选 ✓，位置与 WinUI MenuFlyout 图标列一致
            if (_hasLeading)
            {
                float leadCx = r.X + _txtPadLeft + _iconW / 2f;
                if (it.Radio && it.Checked)
                {
                    float d = T.Q(6.4f);
                    using var br = new SolidBrush(fg);
                    g.FillEllipse(br, leadCx - d / 2f, cy - d / 2f, d, d);
                }
                else if (it.Checked)
                {
                    UiKit.DrawGlyph(g, "\uE73E", leadCx / T.Scale, cy / T.Scale, 11f, fg);
                }
                else if (!string.IsNullOrEmpty(it.Glyph))
                {
                    UiKit.DrawGlyph(g, it.Glyph, leadCx / T.Scale, cy / T.Scale, 12f, fg);
                }
            }
            // 文本：GDI 分段绘制 Segoe UI + Microsoft YaHei UI 混排
            int tLeft = r.X + _txtPadLeft + _iconW;
            int tRight = it.Sub != null ? r.Right - _arrowW - T.P(8)
                       : it.Shortcut.Length > 0 ? r.Right - T.P(24) - TextRenderer.MeasureText(g, it.Shortcut, _fontShort, new Size(2048, 2048), TextFlags).Width - T.P(8)
                       : r.Right - T.P(4);
            var tr = new Rectangle(tLeft, r.Y, Math.Max(0, tRight - tLeft), r.Height);
            DrawMixedGdi(g, it.Text, _fontLat, _fontCjk, tr, fg, TextFormatFlags.Left);
            // 子菜单箭头 / 快捷键
            if (it.Sub != null)
            {
                float acx = (r.Right - _pad - _arrowW / 2f) / T.Scale;
                UiKit.DrawGlyph(g, "\uE76C", acx, cy / T.Scale, 10f, it.Enabled ? T.Text : fg);
            }
            else if (it.Shortcut.Length > 0)
            {
                var sr = new Rectangle(r.X, r.Y, Math.Max(0, r.Width - _pad * 2), r.Height);
                TextRenderer.DrawText(g, it.Shortcut, _fontShort, sr, it.Enabled ? T.MenuShortcut : fg,
                    TextFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            }
        }
    }

    private static GraphicsPath RoundPath(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2f;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    private int HitTest(int x, int y)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Separator) continue;
            if (_rects[i].Contains(x, y)) return i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = HitTest(e.X, e.Y);
        if (idx != _hover)
        {
            _hover = idx;
            Invalidate();
        }
        if (idx >= 0 && idx != _childOwner)
        {
            var it = _items[idx];
            if (it.Enabled && it.Sub != null) OpenChild(idx);
            else CloseChild();
        }
        else if (idx < 0 && _childOwner >= 0) { /* 移向子菜单或外部：保持当前子菜单，交由过滤器/子菜单处理 */ }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        // 离开菜单进入子菜单时不要清掉父项高亮
        if (_child != null) return;
        var p = PointToClient(Cursor.Position);
        if (!ClientRectangle.Contains(p))
        {
            _hover = -1;
            if (_childOwner >= 0) { CloseChild(); }
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.X, e.Y);
        if (idx < 0) return;
        var it = _items[idx];
        if (!it.Enabled) return;
        if (it.Sub != null) { OpenChild(idx); return; }
        _pressed = idx;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.X, e.Y);
        if (_pressed >= 0 && idx == _pressed)
        {
            var it = _items[idx];
            _pressed = -1;
            if (it.Enabled && it.Sub == null) Activate(it);
        }
        _pressed = -1;
    }

    private void Activate(ChartMenuItem it)
    {
        var act = it.OnClick;
        CloseAll();
        act?.Invoke();
    }

    private void OpenChild(int idx)
    {
        var it = _items[idx];
        if (it.Sub == null || it.Sub.Count == 0) { CloseChild(); return; }
        if (_childOwner == idx && _child != null) return;
        CloseChild();
        _childOwner = idx;
        _hover = idx;
        Invalidate();
        var child = new ChartPopupMenu(it.Sub);
        _child = child;
        Open.Add(child);
        int x = Right - T.P(2);
        int y = Top + _rects[idx].Y - _pad;
        var wa = Screen.FromPoint(new Point(x, y)).WorkingArea;
        if (x + child.Width > wa.Right) x = Left - child.Width + T.P(2);
        if (y + child.Height > wa.Bottom) y = wa.Bottom - child.Height;
        if (y < wa.Top) y = wa.Top;
        child.Owner = this;
        child.Show();
        child.Location = new Point(x, y);
        child.Activate();
        // 子菜单的关闭要同步父菜单高亮
        child.FormClosed += (_, _) => { if (_child == child) { _child = null; _childOwner = -1; Invalidate(); } };
    }

    internal void CloseChild()
    {
        var c = _child;
        _child = null; _childOwner = -1;
        if (c != null && !c.IsDisposed) { try { c.Close(); } catch { } }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (e.KeyCode == Keys.Escape) { CloseAll(); return; }
        if (e.KeyCode == Keys.Left && Owner is ChartPopupMenu parent) { parent.CloseChild(); parent.Activate(); return; }
        if (e.KeyCode == Keys.Right)
        {
            if (_hover >= 0 && _items[_hover].Sub != null && _items[_hover].Enabled) OpenChild(_hover);
            return;
        }
        if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
        {
            int step = e.KeyCode == Keys.Down ? 1 : -1, n = _items.Count, i = _hover;
            for (int k = 0; k < n; k++)
            {
                i = ((i + step) % n + n) % n;
                if (!_items[i].Separator && _items[i].Enabled) break;
            }
            _hover = i; Invalidate(); return;
        }
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            if (_hover >= 0 && _items[_hover].Enabled)
            {
                var it = _items[_hover];
                if (it.Sub != null) OpenChild(_hover); else Activate(it);
            }
            return;
        }
        char ch = char.ToUpperInvariant((char)e.KeyValue);
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (it.Separator || !it.Enabled) continue;
            if (it.HotKey == ch)
            {
                _hover = i; Invalidate();
                if (it.Sub != null) OpenChild(i); else Activate(it);
                return;
            }
        }
    }

    // ---------------- 静态管理 ----------------
    private sealed class MenuClickFilter : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            int msg = m.Msg;
            // 只在鼠标按下/滚轮时按“菜单外点击”关闭；鼠标松开不能关，否则触发菜单的那次松开会把刚弹出的菜单立刻关掉
            if (msg == 0x0201 || msg == 0x0204 || msg == 0x0207 || msg == 0x020A || msg == 0x020B)
            {
                if (Open.Count == 0) return false;
                foreach (var pm in Open)
                {
                    if (pm.IsDisposed) continue;
                    if (pm.Handle == m.HWnd) return false;
                }
                CloseAll();
            }
            return false;
        }
    }

    internal static void CloseAll()
    {
        var list = Open.ToList();
        Open.Clear();
        for (int i = list.Count - 1; i >= 0; i--)
        {
            try { if (!list[i].IsDisposed) list[i].Close(); } catch { }
        }
        if (_filter != null) { Application.RemoveMessageFilter(_filter); _filter = null; }
    }

    internal static ChartPopupMenu ShowMenu(List<ChartMenuItem> items, Point screenPt, Form? owner)
    {
        CloseAll();
        var m = new ChartPopupMenu(items);
        if (owner != null) m.Owner = owner;
        Open.Add(m);
        if (_filter == null) { _filter = new MenuClickFilter(); Application.AddMessageFilter(_filter); }
        m.Show();
        var wa = Screen.FromPoint(screenPt).WorkingArea;
        int x = screenPt.X, y = screenPt.Y;
        if (x + m.Width > wa.Right) x = wa.Right - m.Width;
        if (y + m.Height > wa.Bottom) y = wa.Bottom - m.Height;
        if (x < wa.Left) x = wa.Left;
        if (y < wa.Top) y = wa.Top;
        m.Location = new Point(x, y);
        m.Activate();
        return m;
    }
}