// TaskMgr — 仿 Windows 11 任务管理器
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskMgr;

internal sealed class TableColumn
{
    public string Title = "";
    public float Width = 120f;
    public bool Right;
    public bool Numeric;
    public bool Sortable = true;
}

internal sealed class TableRow
{
    public string[] Cells = Array.Empty<string>();
    public string IconKey = "";
    public string Glyph = "";
    public Color IconColor = Color.Empty;
    public object? Tag;
    public List<TableRow>? Children;
    public TableRow? Parent;
    public bool Expanded;
    public int Indent;
}

// 应用历史记录 / 启动应用 / 用户 / 详细信息 / 服务 共用的 Win11 任务管理器列表页基类
internal abstract class TaskTablePage : Control
{
    protected readonly Profile P;
    internal MainForm? Host;

    protected readonly List<TableColumn> Cols = new();
    protected readonly List<TableRow> Rows = new();
    private readonly List<TableRow> _view = new();
    private float[]? _baseColWidths;

    protected TableRow? Selected;
    protected TableRow? _hover;
    protected float _scroll;
    protected float _hscroll;
    protected float MaxScroll;
    protected float HMax;
    protected float ContentH;
    protected float ContentW;

    protected int _sortCol;
    protected bool _sortAsc = true;

    private bool _dragV, _dragH;
    private float _dragOffset;

    protected Font FRow = null!, FCjk = null!, FRowSemi = null!, FCjkBold = null!;
    protected Font FHeadLat = null!, FHeadCjk = null!;

    protected virtual float HeaderHDip => 40f;
    protected virtual float RowHDip => 32f;
    protected virtual bool ShowIcons => true;
    protected virtual bool Expandable => false;
    protected virtual float IconLeftDip => 15f;
    protected virtual float TextLeftDip => 39f;
    protected virtual bool AllowHorizontalScroll => false;
    protected virtual bool StretchColumns => false;
    protected virtual int DefaultSortCol => 0;
    protected virtual bool DefaultSortAsc => true;

    protected float HeightDip => Height / Math.Max(0.01f, T.Scale);
    protected float WidthDip => Width / Math.Max(0.01f, T.Scale);
    protected float HBarDip => AllowHorizontalScroll && HMax > 0.01f ? 12f : 0f;
    protected float ViewHDip => Math.Max(1f, HeightDip - HeaderHDip - HBarDip);

    protected TaskTablePage(Profile p)
    {
        P = p;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = T.Card;
        ForeColor = UiKit.RowText;
        FRow = T.Make(T.FamLatin, 12.5f);
        FCjk = T.Make(T.FamCjk, 12f);
        FRowSemi = T.Make(T.FamLatinSemi, 12.5f);
        FCjkBold = T.Make(T.FamCjk, 12f, FontStyle.Bold);
        FHeadLat = T.Make(T.FamLatin, 12f);
        FHeadCjk = T.Make(T.FamCjk, 12f);
        Font = FRow;
    }

    protected abstract void BuildColumns();
    protected abstract void BuildRows();

    public void Init()
    {
        Cols.Clear();
        BuildColumns();
        _baseColWidths = Cols.Select(c => c.Width).ToArray();
        _sortCol = Math.Clamp(DefaultSortCol, 0, Math.Max(0, Cols.Count - 1));
        _sortAsc = DefaultSortAsc;
        BuildRows();
        ApplySort(Rows);
        RebuildView();
    }

    public virtual void ReloadProfile()
    {
        BuildRows();
        ApplySort(Rows);
        Selected = null;
        _hover = null;
        RebuildView();
        Host?.RefreshChrome();
        Invalidate();
    }

    public virtual void Relayout()
    {
        if (StretchColumns && _baseColWidths != null && _baseColWidths.Length == Cols.Count)
        {
            float sum = 0f;
            foreach (var w in _baseColWidths) sum += w;
            float avail = Math.Max(1f, WidthDip - 1f);
            float scale = sum > 0.01f ? Math.Max(1f, avail / sum) : 1f;
            for (int i = 0; i < Cols.Count; i++) Cols[i].Width = _baseColWidths[i] * scale;
        }
        ContentW = 0f;
        foreach (var c in Cols) ContentW += c.Width;
        HMax = AllowHorizontalScroll ? Math.Max(0f, ContentW - WidthDip + 6f) : 0f;
        _hscroll = Math.Clamp(_hscroll, 0f, HMax);
        UpdateScrollBounds();
        Invalidate();
    }

    public virtual void Tick() { }

    public bool HasSelection => Selected != null;
    public TableRow? SelectedRow => Selected;
    public int RowCount => Rows.Count;

    protected void SelectRow(TableRow? row)
    {
        if (ReferenceEquals(Selected, row)) return;
        Selected = row;
        Host?.RefreshChrome();
        Invalidate();
    }

    private void UpdateScrollBounds()
    {
        ContentH = _view.Count * RowHDip;
        MaxScroll = Math.Max(0f, ContentH - ViewHDip);
        _scroll = Math.Clamp(_scroll, 0f, MaxScroll);
    }

    private void RebuildView()
    {
        _view.Clear();
        foreach (var r in Rows) AddView(r);
        UpdateScrollBounds();
    }

    private void AddView(TableRow r)
    {
        _view.Add(r);
        if (r.Children != null && r.Expanded)
            foreach (var c in r.Children) AddView(c);
    }

    private void ApplySort(List<TableRow> list)
    {
        if (Cols.Count == 0) return;
        int col = Math.Clamp(_sortCol, 0, Cols.Count - 1);
        list.Sort((a, b) => CompareRows(a, b, col));
        foreach (var r in list) if (r.Children != null) ApplySort(r.Children);
    }

    protected void RefreshSortedView()
    {
        ApplySort(Rows);
        RebuildView();
    }

    protected virtual int CompareRows(TableRow a, TableRow b, int col)
    {
        string av = col < a.Cells.Length ? a.Cells[col] : "";
        string bv = col < b.Cells.Length ? b.Cells[col] : "";
        int cmp;
        if (col < Cols.Count && Cols[col].Numeric)
        {
            double na = ParseNumber(av), nb = ParseNumber(bv);
            cmp = na.CompareTo(nb);
            if (cmp == 0) cmp = StringComparer.CurrentCultureIgnoreCase.Compare(av, bv);
        }
        else cmp = StringComparer.CurrentCultureIgnoreCase.Compare(av, bv);
        return _sortAsc ? cmp : -cmp;
    }

    private static double ParseNumber(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return double.NegativeInfinity;
        s = s.Trim();
        // 时间 mm:ss 或 hh:mm:ss
        if (s.Contains(':') && s.All(ch => char.IsDigit(ch) || ch == ':'))
        {
            double total = 0;
            foreach (var part in s.Split(':')) total = total * 60 + (double.TryParse(part, out var v) ? v : 0);
            return total;
        }
        var m = System.Text.RegularExpressions.Regex.Match(s.Replace(",", ""), @"-?\d+(\.\d+)?");
        if (!m.Success) return double.NegativeInfinity;
        if (!double.TryParse(m.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var num))
            return double.NegativeInfinity;
        if (s.Contains("GB", StringComparison.OrdinalIgnoreCase)) num *= 1024.0 * 1024.0;
        else if (s.Contains("MB", StringComparison.OrdinalIgnoreCase)) num *= 1024.0;
        else if (s.Contains("KB", StringComparison.OrdinalIgnoreCase)) num *= 1.0;
        else if (s.EndsWith(" K", StringComparison.OrdinalIgnoreCase)) num *= 1.0;
        else if (s.EndsWith(" M", StringComparison.OrdinalIgnoreCase)) num *= 1024.0;
        return num;
    }

    private int ColAt(float xDip)
    {
        float x = xDip + _hscroll;
        for (int i = 0; i < Cols.Count; i++)
        {
            if (x >= 0 && x < Cols[i].Width) return i;
            x -= Cols[i].Width;
        }
        return -1;
    }

    private TableRow? RowAtPoint(Point p)
    {
        float yd = p.Y / Math.Max(0.01f, T.Scale);
        if (yd < HeaderHDip || yd > HeightDip - HBarDip) return null;
        int idx = (int)Math.Floor((yd - HeaderHDip + _scroll) / RowHDip);
        if (idx < 0 || idx >= _view.Count) return null;
        return _view[idx];
    }

    private float RowTopDip(TableRow row)
    {
        int idx = _view.IndexOf(row);
        return HeaderHDip + idx * RowHDip - _scroll;
    }

    protected bool IsChevronHit(TableRow? row, Point p)
    {
        if (row == null || row.Children == null || row.Children.Count == 0) return false;
        float xd = p.X / Math.Max(0.01f, T.Scale);
        float yd = p.Y / Math.Max(0.01f, T.Scale);
        float top = RowTopDip(row);
        return xd >= 8f && xd <= 34f + row.Indent * 18f && yd >= top && yd < top + RowHDip;
    }

    private void ToggleExpand(TableRow row)
    {
        row.Expanded = !row.Expanded;
        RebuildView();
        if (row.Expanded && row.Children != null)
            foreach (var c in row.Children) c.Parent = row;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(T.Card);

        int headerPx = T.P(HeaderHDip);
        int bottomBar = AllowHorizontalScroll && HMax > 0.01f ? T.P(12f) : 0;

        DrawHeader(g, headerPx);

        var st = g.Save();
        g.SetClip(new Rectangle(0, headerPx, Width, Math.Max(0, Height - headerPx - bottomBar)));
        DrawRows(g, headerPx);
        g.Restore(st);

        DrawGridLines(g, headerPx, Height - bottomBar);
        DrawVScrollbar(g, headerPx, bottomBar);
        if (bottomBar > 0) DrawHScrollbar(g, Height - bottomBar);
    }

    private void DrawHeader(Graphics g, int headerPx)
    {
        float x = -_hscroll;
        for (int i = 0; i < Cols.Count; i++)
        {
            var c = Cols[i];
            float cx = x;
            float w = c.Width;
            if (cx + w > 0 && cx < WidthDip)
            {
                bool sorted = i == _sortCol;
                float leftPad = c.Right ? (sorted ? 22f : 10f) : 14f;
                float rightPad = c.Right ? 10f : (sorted ? 24f : 12f);
                float tx = cx + leftPad;
                float tw = Math.Max(4f, w - leftPad - rightPad);
                var r = new RectangleF(T.P(tx), 0, T.P(tw), T.P(HeaderHDip));
                UiKit.DrawMixed(g, c.Title, FHeadLat, FHeadCjk, T.Sub, r, c.Right ? StringAlignment.Far : StringAlignment.Near);
                if (sorted)
                {
                    float ax = c.Right ? cx + 12f : cx + w - 11f;
                    UiKit.DrawGlyph(g, _sortAsc ? "\uE70E" : "\uE70D", ax, HeaderHDip / 2f, 8f, T.Sub);
                }
            }
            x += w;
        }
        using var pen = new Pen(T.HeaderSep, 1f);
        g.DrawLine(pen, 0, headerPx - 1, Width, headerPx - 1);
    }

    private void DrawGridLines(Graphics g, int top, int bottom)
    {
        using var pen = new Pen(T.HeaderSep, 1f);
        float x = -_hscroll;
        for (int i = 0; i < Cols.Count; i++)
        {
            x += Cols[i].Width;
            int px = T.P(x);
            if (px > 0 && px < Width)
                g.DrawLine(pen, px, top, px, bottom);
        }
        // header separators
        x = -_hscroll;
        for (int i = 0; i < Cols.Count; i++)
        {
            x += Cols[i].Width;
            int px = T.P(x);
            if (px > 0 && px < Width)
                g.DrawLine(pen, px, 0, px, T.P(HeaderHDip) - 1);
        }
    }

    protected virtual bool DrawCell(Graphics g, TableRow row, int col, RectangleF cellPx, bool selected, bool hover) => false;

    private void DrawRows(Graphics g, int headerPx)
    {
        Color sel = T.Dark ? Color.FromArgb(45, 62, 79) : Color.FromArgb(229, 238, 247);
        Color hov = T.HoverRow;
        for (int vi = 0; vi < _view.Count; vi++)
        {
            var row = _view[vi];
            float top = HeaderHDip + vi * RowHDip - _scroll;
            float bot = top + RowHDip;
            if (bot <= HeaderHDip || top >= HeightDip - HBarDip) continue;
            int yPx = T.P(top);
            int hPx = T.P(RowHDip);
            bool isSel = ReferenceEquals(row, Selected);
            bool isHov = ReferenceEquals(row, _hover);
            if (isSel)
            {
                using var br = new SolidBrush(sel);
                g.FillRectangle(br, 0, yPx, Width, hPx);
            }
            else if (isHov)
            {
                using var br = new SolidBrush(hov);
                g.FillRectangle(br, 0, yPx, Width, hPx);
            }

            Color fg = UiKit.RowText;
            float cyDip = top + RowHDip / 2f;
            float cyPx = yPx + hPx / 2f;

            // 第 0 列：展开箭头、图标与名称
            if (Cols.Count > 0)
            {
                var c0 = Cols[0];
                float xBase = -_hscroll + row.Indent * 18f;
                float iconLeft = ShowIcons ? IconLeftDip + row.Indent * 18f : 14f + row.Indent * 18f;
                float textLeft = ShowIcons ? TextLeftDip + row.Indent * 18f : 14f + row.Indent * 18f;
                if (Expandable && row.Children != null && row.Children.Count > 0 && row.Indent == 0)
                {
                    float chevX = 20f + xBase;
                    if (chevX > -10f && chevX < WidthDip + 10f)
                        UiKit.DrawGlyph(g, row.Expanded ? "\uE70D" : "\uE76C", chevX, cyDip, 9f, T.Sub);
                }
                if (ShowIcons)
                {
                    int iconPx = T.P(16f);
                    var ir = new Rectangle(T.P(iconLeft) + (isHov || isSel ? 0 : 0), T.P(cyDip - 8f), iconPx, iconPx);
                    if (ir.Right > 0 && ir.Left < Width)
                    {
                        var fallback = row.IconColor.IsEmpty ? Color.FromArgb(0, 120, 212) : row.IconColor;
                        UiKit.DrawIcon(g, row.IconKey, row.Glyph, fallback, ir);
                    }
                }
                if (row.Cells.Length > 0)
                {
                    float nx = textLeft;
                    float nw = Math.Max(12f, c0.Width - (textLeft - (-_hscroll)) - 8f);
                    var nr = new RectangleF(T.P(nx), yPx, T.P(nw), hPx);
                    UiKit.DrawMixed(g, row.Cells[0], FRow, FCjk, fg, nr, StringAlignment.Near);
                }
            }

            // 其余列
            float x = (Cols.Count > 0 ? Cols[0].Width : 0f) - _hscroll;
            for (int ci = 1; ci < Cols.Count; ci++)
            {
                var c = Cols[ci];
                float cx = x;
                x += c.Width;
                if (cx + c.Width <= 0 || cx >= WidthDip) continue;
                var cr = new RectangleF(T.P(cx), yPx, T.P(c.Width), hPx);
                if (DrawCell(g, row, ci, cr, isSel, isHov)) continue;
                string val = ci < row.Cells.Length ? row.Cells[ci] : "";
                float lpad = c.Right ? 8f : 12f;
                float rpad = c.Right ? 10f : 10f;
                var tr = new RectangleF(T.P(cx + lpad), yPx, T.P(Math.Max(4f, c.Width - lpad - rpad)), hPx);
                UiKit.DrawMixed(g, val, FRow, FCjk, fg, tr, c.Right ? StringAlignment.Far : StringAlignment.Near);
            }
        }
    }

    private void DrawVScrollbar(Graphics g, int headerPx, int bottomBar)
    {
        if (MaxScroll <= 0.01f) return;
        float trackTop = HeaderHDip + 2f;
        float trackH = (Height - headerPx - bottomBar) / Math.Max(0.01f, T.Scale) - 4f;
        if (trackH <= 4f) return;
        float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, ContentH)));
        float thumbY = trackTop + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, MaxScroll), 0f, 1f);
        var r = new RectangleF(Width - T.P(9), T.P(thumbY), T.P(4), T.P(thumbH));
        UiKit.FillRound(g, r, T.P(2), Color.FromArgb(170, T.ScrollThumb));
    }

    private void DrawHScrollbar(Graphics g, int barY)
    {
        if (HMax <= 0.01f) return;
        float trackL = 4f;
        float trackW = WidthDip - 22f;
        if (trackW <= 2f) return;
        float thumbW = Math.Max(30f, trackW * Math.Min(1f, WidthDip / Math.Max(WidthDip, ContentW)));
        float thumbX = trackL + (trackW - thumbW) * Math.Clamp(_hscroll / Math.Max(0.01f, HMax), 0f, 1f);
        var r = new RectangleF(T.P(thumbX), barY + T.P(4f), T.P(thumbW), T.P(4f));
        UiKit.FillRound(g, r, T.P(2), Color.FromArgb(170, T.ScrollThumb));
    }

    private bool InVScrollbar(Point p)
    {
        if (MaxScroll <= 0.01f) return false;
        return p.X >= Width - T.P(16) && p.Y >= T.P(HeaderHDip);
    }

    private bool InHScrollbar(Point p)
    {
        if (!AllowHorizontalScroll || HMax <= 0.01f) return false;
        return p.Y >= Height - T.P(14);
    }

    private void UpdateDragScroll(Point p)
    {
        float yd = p.Y / Math.Max(0.01f, T.Scale);
        if (_dragV)
        {
            float trackTop = HeaderHDip + 2f;
            float trackH = ViewHDip - 4f;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, ContentH)));
            float frac = Math.Clamp((yd - _dragOffset - trackTop) / Math.Max(0.01f, trackH - thumbH), 0f, 1f);
            _scroll = frac * MaxScroll;
            Invalidate();
        }
        else if (_dragH)
        {
            float xd = p.X / Math.Max(0.01f, T.Scale);
            float trackL = 4f, trackW = WidthDip - 22f;
            float thumbW = Math.Max(30f, trackW * Math.Min(1f, WidthDip / Math.Max(WidthDip, ContentW)));
            float frac = Math.Clamp((xd - _dragOffset - trackL) / Math.Max(0.01f, trackW - thumbW), 0f, 1f);
            _hscroll = frac * HMax;
            Invalidate();
        }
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
        if (_dragV || _dragH)
        {
            if (e.Button == MouseButtons.Left) UpdateDragScroll(e.Location);
            return;
        }
        int edge = EdgeAt(e);
        if (edge != 0 && Host != null)
        {
            Cursor = Host.CursorForEdge(edge);
            if (_hover != null) { _hover = null; Invalidate(); }
            return;
        }
        Cursor = IsChevronHit(_hover, e.Location) ? Cursors.Hand : Cursors.Default;
        var row = RowAtPoint(e.Location);
        Cursor = IsChevronHit(row, e.Location) ? Cursors.Hand : Cursors.Default;
        if (!ReferenceEquals(row, _hover))
        {
            _hover = row;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragV && !_dragH && _hover != null)
        {
            _hover = null;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right) return;
        if (e.Button != MouseButtons.Left) return;
        Focus();
        int edge = EdgeAt(e);
        if (edge != 0 && Host != null) { Host.BeginManualResize(edge); return; }

        if (InVScrollbar(e.Location))
        {
            float yd = e.Y / Math.Max(0.01f, T.Scale);
            float trackTop = HeaderHDip + 2f, trackH = ViewHDip - 4f;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, ContentH)));
            float thumbTop = trackTop + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, MaxScroll), 0f, 1f);
            if (yd < thumbTop || yd > thumbTop + thumbH) _scroll = Math.Clamp((yd - trackTop - thumbH / 2f) / Math.Max(0.01f, trackH - thumbH), 0f, 1f) * MaxScroll;
            _dragV = true;
            _dragOffset = yd - (trackTop + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, MaxScroll), 0f, 1f));
            Capture = true;
            Invalidate();
            return;
        }
        if (InHScrollbar(e.Location))
        {
            float xd = e.X / Math.Max(0.01f, T.Scale);
            float trackL = 4f, trackW = WidthDip - 22f;
            float thumbW = Math.Max(30f, trackW * Math.Min(1f, WidthDip / Math.Max(WidthDip, ContentW)));
            float thumbLeft = trackL + (trackW - thumbW) * Math.Clamp(_hscroll / Math.Max(0.01f, HMax), 0f, 1f);
            if (xd < thumbLeft || xd > thumbLeft + thumbW) _hscroll = Math.Clamp((xd - trackL - thumbW / 2f) / Math.Max(0.01f, trackW - thumbW), 0f, 1f) * HMax;
            _dragH = true;
            _dragOffset = xd - (trackL + (trackW - thumbW) * Math.Clamp(_hscroll / Math.Max(0.01f, HMax), 0f, 1f));
            Capture = true;
            Invalidate();
            return;
        }

        float ydip = e.Y / Math.Max(0.01f, T.Scale);
        if (ydip < HeaderHDip)
        {
            int ci = ColAt(e.X / Math.Max(0.01f, T.Scale));
            if (ci >= 0 && ci < Cols.Count && Cols[ci].Sortable)
            {
                if (_sortCol == ci) _sortAsc = !_sortAsc;
                else { _sortCol = ci; _sortAsc = true; }
                ApplySort(Rows);
                RebuildView();
                Invalidate();
            }
            return;
        }

        var row = RowAtPoint(e.Location);
        if (row != null && IsChevronHit(row, e.Location) && row.Children != null && row.Children.Count > 0)
        {
            SelectRow(row);
            ToggleExpand(row);
            return;
        }
        if (row != null) SelectRow(row);
        else SelectRow(null);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragV || _dragH)
        {
            _dragV = false; _dragH = false;
            if (Capture) Capture = false;
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            var row = RowAtPoint(e.Location);
            if (row != null)
            {
                SelectRow(row);
                ShowContextMenu(row, PointToScreen(e.Location));
            }
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left) return;
        var row = RowAtPoint(e.Location);
        if (row != null) { SelectRow(row); RowActivated(row); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if ((Control.ModifierKeys & Keys.Shift) != 0 && AllowHorizontalScroll && HMax > 0.01f)
        {
            _hscroll = Math.Clamp(_hscroll - Math.Sign(e.Delta) * 68f, 0f, HMax);
            Invalidate();
            return;
        }
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * RowHDip * 3f, 0f, MaxScroll);
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) { _dragV = false; _dragH = false; }
    }

    public virtual bool HandleKey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if (key == Keys.Delete)
        {
            if (Selected != null) OnDeleteKey();
            return true;
        }
        if (key == Keys.Enter)
        {
            if (Selected != null) RowActivated(Selected);
            return true;
        }
        if (_view.Count == 0) return false;
        int idx = Selected == null ? -1 : _view.IndexOf(Selected);
        int page = Math.Max(1, (int)((HeightDip - HeaderHDip) / RowHDip) - 1);
        switch (key)
        {
            case Keys.Down: idx = Math.Min(_view.Count - 1, idx + 1); break;
            case Keys.Up: idx = idx < 0 ? 0 : Math.Max(0, idx - 1); break;
            case Keys.PageDown: idx = Math.Min(_view.Count - 1, Math.Max(0, idx) + page); break;
            case Keys.PageUp: idx = Math.Max(0, (idx < 0 ? 0 : idx) - page); break;
            case Keys.Home: idx = 0; break;
            case Keys.End: idx = _view.Count - 1; break;
            case Keys.Right:
                if (Selected != null && Selected.Children != null && Selected.Children.Count > 0 && !Selected.Expanded)
                {
                    ToggleExpand(Selected);
                    return true;
                }
                return false;
            case Keys.Left:
                if (Selected != null && Selected.Expanded)
                {
                    ToggleExpand(Selected);
                    return true;
                }
                if (Selected?.Parent != null)
                {
                    SelectRow(Selected.Parent);
                    return true;
                }
                return false;
            case Keys.Escape:
                SelectRow(null);
                return true;
            default: return false;
        }
        if (idx >= 0 && idx < _view.Count)
        {
            var target = _view[idx];
            SelectRow(target);
            float top = HeaderHDip + idx * RowHDip;
            if (top < HeaderHDip + _scroll) _scroll = Math.Max(0f, top - HeaderHDip);
            else if (top + RowHDip > HeaderHDip + _scroll + ViewHDip) _scroll = Math.Min(MaxScroll, top + RowHDip - HeaderHDip - ViewHDip);
            Invalidate();
        }
        return true;
    }

    protected virtual void OnDeleteKey() { }
    protected virtual void RowActivated(TableRow row) { }
    protected virtual void ShowContextMenu(TableRow row, Point screen) { }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (HandleKey(e.KeyData)) e.Handled = true;
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FRow.Dispose(); FCjk.Dispose(); FRowSemi.Dispose(); FCjkBold.Dispose();
            FHeadLat.Dispose(); FHeadCjk.Dispose();
        }
        base.Dispose(disposing);
    }

    // 供子类构造行时使用
    protected static TableRow MakeRow(params string[] cells) => new() { Cells = cells };
}
