// TaskMgr — 仿 Windows 11 任务管理器（性能页）
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace TaskMgr;

// 服务器整机二级配置窗口：先选内存容量，再选显卡数量，确认后整套套用
internal sealed class ServerConfigDialog : Form
{
    private readonly HardwarePreset _preset;
    private readonly double[] _memChoices;
    private readonly int[] _gpuChoices;
    private double _memGb;
    private int _gpuCount;

    public double SelectedMemoryGb => _memGb;
    public int SelectedGpuCount => _gpuCount;

    private const int TitleH = 48, FooterH = 64;
    private const int WM_SETTINGCHANGE = 0x001A, WM_THEMECHANGED = 0x031A;

    private readonly Font _fTitle = T.Make(T.FamCjk, 12);
    private readonly Font _fHeading = T.F(18, FontStyle.Bold);
    private readonly Font _fSection = T.F(14, FontStyle.Bold);
    private readonly Font _fBody = T.F(12);
    private readonly Font _fBodyBold = T.F(14, FontStyle.Bold);
    private readonly Font _fSmall = T.F(11);
    private readonly Image? _icoApp = MainForm.Res("app-icon");

    private readonly List<ChoiceBtn> _memButtons = new();
    private readonly List<ChoiceBtn> _gpuButtons = new();
    private readonly List<Label> _labels = new();
    private Label? _summaryCpu;
    private Label? _summaryGpu;
    private Panel? _sepPanel;
    private Panel? _footer;
    private Panel? _summaryPanel;
    private FlatBtn? _cancelBtn;
    private FlatBtn? _applyBtn;
    private bool _lastDark;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    public ServerConfigDialog(HardwarePreset preset)
    {
        _preset = preset;
        _memChoices = preset.ServerMemoryChoicesGb.Length > 0
            ? preset.ServerMemoryChoicesGb
            : new double[] { 256, 512, 768, 1024, 4096 };
        _gpuChoices = preset.ServerGpuChoices.Length > 0
            ? preset.ServerGpuChoices
            : new int[] { 1, 2, 4, 8 };
        _memGb = _memChoices.Contains(preset.ServerDefaultMemoryGb) ? preset.ServerDefaultMemoryGb : _memChoices[0];
        _gpuCount = _gpuChoices.Contains(preset.ServerDefaultGpuCount) ? preset.ServerDefaultGpuCount : _gpuChoices[0];

        Text = "任务管理器 — 配置服务器";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        T.Init(DeviceDpi / 96f);
        T.ApplyTheme(AppSettings.ThemeMode);
        _lastDark = T.Dark;
        ClientSize = new Size(S(640), S(520));
        BackColor = T.Bg;

        BuildUi();
        UpdateSelectionUi();
    }

    private int S(int dip) => T.P(dip);

    private void BuildUi()
    {
        int margin = S(24);
        int contentW = ClientSize.Width - margin * 2;

        // 服务器名称 / CPU 规格
        AddLabel(_preset.Title, margin, S(62), contentW, S(32), _fHeading, T.Text);
        AddLabel($"{_preset.ServerCpuShort} · {_preset.ServerCpuSummary}", margin, S(98), contentW, S(22), _fBody, T.Sub);

        _sepPanel = new Panel
        {
            Location = new Point(margin, S(132)),
            Size = new Size(contentW, Math.Max(1, S(1))),
            BackColor = T.HeaderLine
        };
        Controls.Add(_sepPanel);

        // 内存容量
        AddLabel("内存容量", margin, S(148), S(160), S(24), _fSection, T.Text);
        var memNote = AddLabel($"DDR5 ECC RDIMM · 最高 {_preset.ServerMemSpeedMhz} MT/s", margin + S(120), S(151),
            contentW - S(120), S(20), _fBody, T.Sub);
        memNote.TextAlign = ContentAlignment.MiddleRight;

        int memGap = S(10);
        int memW = (contentW - memGap * (_memChoices.Length - 1)) / _memChoices.Length;
        for (int i = 0; i < _memChoices.Length; i++)
        {
            double gb = _memChoices[i];
            var b = new ChoiceBtn
            {
                Text = $"{gb:0} GB",
                Font = T.F(14),
                BackColor = T.Bg,
                Location = new Point(margin + i * (memW + memGap), S(182)),
                Size = new Size(memW, S(48))
            };
            b.Click += (_, _) => { _memGb = gb; UpdateSelectionUi(); };
            Controls.Add(b);
            _memButtons.Add(b);
        }

        // 显卡数量
        AddLabel("显卡数量", margin, S(252), S(160), S(24), _fSection, T.Text);
        var gpuNote = AddLabel($"{_preset.ServerGpuName} · {_preset.ServerGpuMemGb:0} GB", margin + S(120), S(255),
            contentW - S(120), S(20), _fBody, T.Sub);
        gpuNote.TextAlign = ContentAlignment.MiddleRight;

        int gpuGap = S(10);
        int gpuW = (contentW - gpuGap * (_gpuChoices.Length - 1)) / _gpuChoices.Length;
        for (int i = 0; i < _gpuChoices.Length; i++)
        {
            int n = _gpuChoices[i];
            var b = new ChoiceBtn
            {
                Text = $"{n} 张",
                Font = T.F(14),
                BackColor = T.Bg,
                Location = new Point(margin + i * (gpuW + gpuGap), S(286)),
                Size = new Size(gpuW, S(48))
            };
            b.Click += (_, _) => { _gpuCount = n; UpdateSelectionUi(); };
            Controls.Add(b);
            _gpuButtons.Add(b);
        }

        // 配置预览
        _summaryPanel = new Panel
        {
            Location = new Point(margin, S(356)),
            Size = new Size(contentW, S(82)),
            BackColor = T.Card
        };
        _summaryPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = RoundRect(new Rectangle(0, 0, _summaryPanel.Width - 1, _summaryPanel.Height - 1), S(7));
            using var pen = new Pen(T.FieldLine, 1);
            g.DrawPath(pen, path);
        };
        Controls.Add(_summaryPanel);

        var cap = new Label
        {
            Text = "配置预览",
            ForeColor = T.Sub, BackColor = T.Card, Font = _fSmall,
            AutoSize = true, Location = new Point(S(16), S(10))
        };
        _summaryPanel.Controls.Add(cap);
        _labels.Add(cap);

        _summaryCpu = new Label
        {
            ForeColor = T.Text, BackColor = T.Card, Font = _fBodyBold,
            AutoSize = false, AutoEllipsis = true,
            Location = new Point(S(16), S(32)),
            Size = new Size(contentW - S(32), S(24))
        };
        _summaryPanel.Controls.Add(_summaryCpu);

        _summaryGpu = new Label
        {
            ForeColor = T.Sub, BackColor = T.Card, Font = _fBody,
            AutoSize = false, AutoEllipsis = true,
            Location = new Point(S(16), S(54)),
            Size = new Size(contentW - S(32), S(20))
        };
        _summaryPanel.Controls.Add(_summaryGpu);

        // 底部操作栏
        _footer = new Panel
        {
            Location = new Point(0, ClientSize.Height - S(FooterH)),
            Size = new Size(ClientSize.Width, S(FooterH)),
            BackColor = T.Card
        };
        _footer.Paint += (_, e) =>
        {
            using var pen = new Pen(T.HeaderLine, 1);
            e.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
        };
        Controls.Add(_footer);

        var copyright = new Label
        {
            Text = "© 2026 yumiqiye · MIT License",
            ForeColor = T.Sub, BackColor = T.Card, Font = _fSmall,
            AutoSize = true, Location = new Point(S(24), S(25))
        };
        _footer.Controls.Add(copyright);
        _labels.Add(copyright);

        _cancelBtn = new FlatBtn
        {
            Text = "取消",
            Primary = false,
            BackColor = T.Card,
            ForeColor = T.Text,
            Font = T.F(14),
            Size = new Size(S(100), S(34)),
            Location = new Point(ClientSize.Width - S(240), S(15))
        };
        _cancelBtn.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _footer.Controls.Add(_cancelBtn);

        _applyBtn = new FlatBtn
        {
            Text = "应用配置",
            Primary = true,
            BackColor = T.Save,
            ForeColor = Color.White,
            Font = T.F(14),
            Size = new Size(S(116), S(34)),
            Location = new Point(ClientSize.Width - S(130), S(15))
        };
        _applyBtn.Click += (_, _) => Accept();
        _footer.Controls.Add(_applyBtn);
    }

    private Label AddLabel(string text, int x, int y, int w, int h, Font font, Color color)
    {
        var l = new Label
        {
            Text = text,
            ForeColor = color,
            BackColor = T.Bg,
            Font = font,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(x, y),
            Size = new Size(w, h)
        };
        Controls.Add(l);
        _labels.Add(l);
        return l;
    }

    private void UpdateSelectionUi()
    {
        for (int i = 0; i < _memButtons.Count; i++)
        {
            _memButtons[i].Selected = Math.Abs(_memChoices[i] - _memGb) < 0.01;
            _memButtons[i].Invalidate();
        }
        for (int i = 0; i < _gpuButtons.Count; i++)
        {
            _gpuButtons[i].Selected = _gpuChoices[i] == _gpuCount;
            _gpuButtons[i].Invalidate();
        }
        if (_summaryCpu != null)
            _summaryCpu.Text = $"{_preset.ServerCpuShort} · {_memGb:0} GB DDR5 ECC RDIMM";
        if (_summaryGpu != null)
        {
            double totalVram = _gpuCount * _preset.ServerGpuMemGb;
            _summaryGpu.Text = $"{_gpuCount} × {_preset.ServerGpuName}（{_preset.ServerGpuMemGb:0} GB × {_gpuCount}，合计 {totalVram:0} GB 显存）";
        }
    }

    private void Accept()
    {
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return true;
        }
        if (keyData == Keys.Enter && !(ActiveControl is Button))
        {
            Accept();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyDwm();
    }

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
        if (!IsHandleCreated || T.ThemeMode != "system") { _lastDark = T.Dark; return; }
        try
        {
            T.ApplyTheme("system");
            if (T.Dark == _lastDark) return;
            _lastDark = T.Dark;
            ApplyDwm();
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed) return;
                ApplyThemeColors();
                Invalidate(true);
            }));
        }
        catch { }
    }

    private void ApplyThemeColors()
    {
        BackColor = T.Bg;
        foreach (var l in _labels)
        {
            l.BackColor = l.Parent == _summaryPanel || l.Parent == _footer ? T.Card : T.Bg;
            l.ForeColor = l.Font.Bold ? T.Text : T.Sub;
        }
        if (_summaryCpu != null)
        {
            _summaryCpu.BackColor = T.Card;
            _summaryCpu.ForeColor = T.Text;
        }
        if (_summaryGpu != null)
        {
            _summaryGpu.BackColor = T.Card;
            _summaryGpu.ForeColor = T.Sub;
        }
        if (_sepPanel != null) _sepPanel.BackColor = T.HeaderLine;
        _summaryPanel!.BackColor = T.Card;
        _summaryPanel.Invalidate();
        _footer!.BackColor = T.Card;
        _footer.Invalidate();
        foreach (var b in _memButtons.Concat(_gpuButtons))
        {
            b.BackColor = T.Bg;
            b.Invalidate();
        }
        if (_cancelBtn != null)
        {
            _cancelBtn.BackColor = T.Card;
            _cancelBtn.ForeColor = T.Text;
            _cancelBtn.Invalidate();
        }
        if (_applyBtn != null)
        {
            _applyBtn.BackColor = T.Save;
            _applyBtn.ForeColor = Color.White;
            _applyBtn.Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(T.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using (var br = new SolidBrush(T.Rail)) g.FillRectangle(br, new Rectangle(0, 0, Width, S(TitleH)));
        if (_icoApp != null)
            g.DrawImage(_icoApp, new Rectangle(T.P(17.4f), T.P(15.3f), T.P(16.4f), T.P(16.4f)));
        using (var b = new SolidBrush(T.Text)) g.DrawString("任务管理器 — 配置服务器", _fTitle, b, S(54), S(17));

        var closeRect = new Rectangle(Width - S(46), 0, S(46), S(TitleH));
        using (var cf = new Font("Segoe Fluent Icons", 10f * 0.75f, FontStyle.Regular, GraphicsUnit.Point))
            TextRenderer.DrawText(g, "\uE8BB", cf, closeRect, T.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        using (var pen = new Pen(T.HeaderLine, 1)) g.DrawLine(pen, 0, S(TitleH), Width, S(TitleH));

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
            if (e.X >= Width - S(46))
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            try
            {
                User32.ReleaseCapture();
                User32.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            }
            catch { }
        }
    }

    // 离屏验证用：直接指定选项并渲染到 PNG
    internal void DebugSave(string path, double? memGb = null, int? gpuCount = null)
    {
        if (memGb.HasValue) _memGb = memGb.Value;
        if (gpuCount.HasValue) _gpuCount = gpuCount.Value;
        UpdateSelectionUi();
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-4000, -4000);
        ShowInTaskbar = false;
        Opacity = 0;
        Show();
        Application.DoEvents();
        using var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        Close();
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

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _fTitle.Dispose();
            _fHeading.Dispose();
            _fSection.Dispose();
            _fBody.Dispose();
            _fBodyBold.Dispose();
            _fSmall.Dispose();
        }
    }

    private sealed class ChoiceBtn : Button
    {
        public bool Selected;
        private bool _hover;

        public ChoiceBtn()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = RoundRect(rect, T.P(7));
            Color fill = Selected ? T.Pill : _hover ? T.HoverRow : T.Card;
            using (var sb = new SolidBrush(fill)) g.FillPath(sb, path);
            Color border = Selected ? T.Accent : T.FieldLine;
            using (var pen = new Pen(border, Selected ? Math.Max(1.5f, T.Q(1.5f)) : 1f))
                g.DrawPath(pen, path);
            if (Selected)
            {
                using var ab = new SolidBrush(T.Accent);
                g.FillRectangle(ab, new Rectangle(T.P(9), T.P(14), T.P(3), Height - T.P(28)));
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, T.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}