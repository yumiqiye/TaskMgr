// TaskMgr — 仿 Windows 11 任务管理器
// Copyright (c) 2026 yumiqiye
// SPDX-License-Identifier: MIT

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskMgr;

// 设置页：完全按真机 TaskManager SettingsPage.xaml 的分组、卡片、下拉框与可展开复选项实现
internal sealed class SettingsPage : Control
{
    private sealed class Item
    {
        public string Kind = ""; // header / combo / expander / action
        public string Key = "";
        public string Title = "";
        public string Sub = "";
        public string Glyph = "";
        public string Link = "";
        public float Y, H;
        public bool Expanded;
        public (string key, string label)[]? Checks;
        public float HeaderH => string.IsNullOrEmpty(Link) ? 67f : 82f;
    }

    private readonly List<Item> _items = new();
    private readonly Dictionary<string, bool> _expanded = new()
    {
        ["windowmgr"] = true,
        ["otheropts"] = true,
        ["lkd"] = true
    };

    internal MainForm? Host;
    private Font FTitle = null!, FGroupLat = null!, FGroupCjk = null!;
    private Font FRowLat = null!, FRowCjk = null!, FSubLat = null!, FSubCjk = null!;
    private Font FComboLat = null!, FComboCjk = null!;
    private Font FCheckLat = null!, FCheckCjk = null!;

    private float _scroll, _maxScroll, _contentH;
    private float _cardLeft, _cardW;
    private bool _dragThumb;
    private float _dragOffset;
    private string _hoverKey = "";
    private string _flash = "";
    private bool _resetDlg;

    private const float TitleBlockDip = 59f; // 6 top + 28 line + 25 bottom
    private const float CardRadius = 4f;
    private const float GroupGap = 14f;
    private const float ItemGap = 8f;
    private const float CheckRowH = 48f;
    private const float ComboW = 200f;
    private const float ComboH = 32f;

    private static Color CardBg => T.Dark ? Color.FromArgb(45, 45, 45) : Color.FromArgb(250, 250, 250);
    private static Color CardHover => T.Dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(243, 243, 243);
    private static Color CardBorder => T.Dark ? Color.FromArgb(64, 64, 64) : Color.FromArgb(228, 228, 228);
    private static Color IconCol => T.Dark ? Color.FromArgb(232, 232, 232) : Color.FromArgb(52, 52, 52);
    private static Color LinkCol => T.Dark ? Color.FromArgb(76, 194, 255) : Color.FromArgb(0, 103, 192);
    private static Color ComboBg => T.Dark ? Color.FromArgb(48, 48, 48) : Color.White;
    private static Color ComboHover => T.Dark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(248, 248, 248);
    private static Color ComboBorder => T.Dark ? Color.FromArgb(96, 96, 96) : Color.FromArgb(190, 190, 190);
    private static Color CheckBorder => T.Dark ? Color.FromArgb(156, 156, 156) : Color.FromArgb(128, 128, 128);

    public SettingsPage(Profile p)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        BackColor = T.Dark ? Color.FromArgb(25, 25, 25) : Color.White;
        FTitle = T.Make(T.FamCjk, 20f, FontStyle.Bold);
        FGroupLat = T.Make(T.FamLatinSemi, 14f);
        FGroupCjk = T.Make(T.FamCjk, 14f, FontStyle.Bold);
        FRowLat = T.Make(T.FamLatin, 14f);
        FRowCjk = T.Make(T.FamCjk, 14f);
        FSubLat = T.Make(T.FamLatin, 12f);
        FSubCjk = T.Make(T.FamCjk, 12f);
        FComboLat = T.Make(T.FamLatin, 14f);
        FComboCjk = T.Make(T.FamCjk, 14f);
        FCheckLat = T.Make(T.FamLatin, 14f);
        FCheckCjk = T.Make(T.FamCjk, 14f);
    }

    public void Relayout()
    {
        BackColor = T.Dark ? Color.FromArgb(25, 25, 25) : Color.White;
        ApplyRoundedRegion();
        BuildLayout();
        Invalidate();
    }

    public void RefreshTheme()
    {
        BackColor = T.Dark ? Color.FromArgb(25, 25, 25) : Color.White;
        Invalidate();
    }

    internal void CancelDialog()
    {
        if (!_resetDlg) return;
        _resetDlg = false;
        _hoverKey = "";
        Invalidate();
    }

    private float WidthDip => Width / Math.Max(0.01f, T.Scale);
    private float HeightDip => Height / Math.Max(0.01f, T.Scale);
    private float ViewHDip => Math.Max(1f, HeightDip - TitleBlockDip);

    private void ApplyRoundedRegion()
    {
        try
        {
            if (Width <= 0 || Height <= 0) return;
            using var path = new GraphicsPath();
            float d = Math.Max(1f, T.P(8f));
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddLine(d, 0, Width, 0);
            path.AddLine(Width, 0, Width, Height);
            path.AddLine(Width, Height, 0, Height);
            path.CloseFigure();
            var old = Region;
            Region = new Region(path);
            old?.Dispose();
        }
        catch { }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyRoundedRegion();
        BuildLayout();
    }

    private void BuildLayout()
    {
        _items.Clear();
        float wDip = WidthDip;
        float avail = Math.Max(100f, wDip - 48f);
        _cardW = Math.Min(1250f, avail);
        _cardLeft = 24f + Math.Max(0f, (avail - _cardW) / 2f);

        float y = 0f;
        void Header(string text)
        {
            _items.Add(new Item { Kind = "header", Title = text, Y = y, H = 30f });
            y += 30f;
        }
        void Card(string kind, string key, string title, string sub, string glyph)
        {
            _items.Add(new Item { Kind = kind, Key = key, Title = title, Sub = sub, Glyph = glyph, Y = y, H = 69f });
            y += 69f + ItemGap;
        }
        void Expander(string key, string title, string sub, string glyph, (string, string)[] checks, string link = "")
        {
            bool exp = _expanded.GetValueOrDefault(key, true);
            var item = new Item
            {
                Kind = "expander", Key = key, Title = title, Sub = sub, Glyph = glyph, Checks = checks,
                Link = link, Expanded = exp, Y = y
            };
            float hh = item.HeaderH;
            item.H = hh + (exp ? 1f + checks.Length * CheckRowH + 4f : 0f);
            _items.Add(item);
            y += item.H + ItemGap;
        }

        Header("外观");
        Card("combo", "apptheme", "应用主题", "选择要显示的应用主题", "\uE790");
        y += GroupGap;

        Header("常规");
        Card("combo", "startpage", "默认起始页", "指定启动任务管理器时显示的页面", "\uEB3B");
        Card("combo", "speed", "实时更新速度", "选择更新系统资源使用情况报告的频率", "\uEC49");
        Expander("windowmgr", "窗口管理", "指定默认任务管理器窗口行为", "\uEE40", new[]
        {
            ("topmost", "置于顶层"),
            ("minonuse", "使用时最小化"),
            ("hidewhenmin", "最小化时隐藏")
        });
        Expander("otheropts", "其他选项", "显示完整帐户名，显示所有进程的历史记录，确认对话框设置", "\uE71D", new[]
        {
            ("fullname", "显示完整账户名"),
            ("showhistory", "显示所有进程的历史记录"),
            ("ecomode", "应用效率模式前询问我")
        });
        y += GroupGap;

        Header("高级");
        Expander("lkd", "实时内核内存转储选项", "如果内存不足，则中止，捕获虚拟机监控程序页面，包括非必要页面，捕获用户页面", "\uEEA0", new[]
        {
            ("dumpabort", "如果内存不足，则中止"),
            ("dumphyper", "捕获虚拟机监控程序页面"),
            ("dumpnonessential", "包括非必要页面"),
            ("dumpuser", "捕获用户页面")
        }, "了解详细信息");
        y += GroupGap;

        Header("重置设置");
        Card("action", "reset", "重置设置", "将所有设置重置为默认设置", "");
        y += GroupGap;

        Header("反馈");
        Card("action", "feedback", "反馈", "发送反馈", "");
        y += 83f;
        _contentH = y;
        _maxScroll = Math.Max(0f, _contentH - ViewHDip);
        _scroll = Math.Clamp(_scroll, 0f, _maxScroll);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        // 标题区（固定）
        float titleCenterY = 6f + 14f;
        var tr = new RectangleF(T.P(_cardLeft), T.P(titleCenterY - 18f), T.P(Math.Min(500f, _cardW)), T.P(36f));
        UiKit.DrawMixed(g, "设置", FTitle, FTitle, T.Text, tr, StringAlignment.Near);
        if (!string.IsNullOrEmpty(_flash))
        {
            var fr = new RectangleF(T.P(_cardLeft), T.P(titleCenterY - 14f), T.P(_cardW), T.P(28f));
            UiKit.DrawMixed(g, _flash, FSubLat, FSubCjk, T.Sub, fr, StringAlignment.Far);
        }

        // 内容滚动区
        int topPx = T.P(TitleBlockDip);
        var st = g.Save();
        g.SetClip(new Rectangle(0, topPx, Width, Math.Max(0, Height - topPx)));
        g.TranslateTransform(0, topPx);

        foreach (var it in _items)
        {
            float yTop = it.Y - _scroll;
            if (yTop + it.H < -2f || yTop > HeightDip + 2f) continue;
            if (it.Kind == "header")
            {
                DrawGroupHeader(g, it, yTop);
                continue;
            }
            DrawCard(g, it, yTop);
        }
        g.Restore(st);

        DrawScrollbar(g, topPx);
        if (_resetDlg) DrawResetDialog(g);
    }

    private RectangleF ResetDialogRectDip()
    {
        float w = Math.Min(548f, Math.Max(260f, WidthDip - 48f));
        float h = 236f;
        return new RectangleF((WidthDip - w) / 2f, Math.Max(16f, (HeightDip - h) / 2f), w, h);
    }

    private (RectangleF primary, RectangleF cancel) ResetButtonsDip(RectangleF dlg)
    {
        float pw = 96f, cw = 84f, bh = 32f;
        float by = dlg.Bottom - 24f - bh;
        var primary = new RectangleF(dlg.Right - 24f - pw, by, pw, bh);
        var cancel = new RectangleF(primary.Left - 8f - cw, by, cw, bh);
        return (primary, cancel);
    }

    private void DrawResetDialog(Graphics g)
    {
        using (var dim = new SolidBrush(Color.FromArgb(96, 0, 0, 0)))
            g.FillRectangle(dim, 0, 0, Width, Height);

        var d = ResetDialogRectDip();
        var dr = new RectangleF(T.P(d.X), T.P(d.Y), T.P(d.Width), T.P(d.Height));
        Color bg = T.Dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(249, 249, 249);
        Color bd = T.Dark ? Color.FromArgb(72, 72, 72) : Color.FromArgb(224, 224, 224);
        UiKit.FillRound(g, dr, T.Q(8f), bg);
        UiKit.StrokeRound(g, new RectangleF(dr.X + T.Q(0.5f), dr.Y + T.Q(0.5f), dr.Width - T.Q(1f), dr.Height - T.Q(1f)), T.Q(8f), bd, 1f);

        float tx = d.X + 24f, tw = d.Width - 48f;
        var tr = new RectangleF(T.P(tx), T.P(d.Y + 24f), T.P(tw), T.P(34f));
        UiKit.DrawMixed(g, "是否要将所有设置重置为默认设置?", FTitle, FTitle, T.Text, tr, StringAlignment.Near);
        var br = new RectangleF(T.P(tx), T.P(d.Y + 66f), T.P(tw), T.P(56f));
        UiKit.DrawMixed(g, "此操作会将所有设置重置为默认值。是否要继续？", FRowLat, FRowCjk, T.Text, br, StringAlignment.Near);

        var (pd, cd) = ResetButtonsDip(d);
        var pr = new RectangleF(T.P(pd.X), T.P(pd.Y), T.P(pd.Width), T.P(pd.Height));
        var cr = new RectangleF(T.P(cd.X), T.P(cd.Y), T.P(cd.Width), T.P(cd.Height));
        Color pFill = _hoverKey == "dlg:reset" ? T.Dark ? Color.FromArgb(88, 150, 205) : Color.FromArgb(0, 103, 192) : T.Accent;
        UiKit.FillRound(g, pr, T.Q(4f), pFill);
        var pt = new RectangleF(pr.X, pr.Y, pr.Width, pr.Height);
        UiKit.DrawMixed(g, "重置", FComboLat, FComboCjk, Color.White, pt, StringAlignment.Center);
        if (_hoverKey == "dlg:cancel")
            UiKit.FillRound(g, cr, T.Q(4f), T.Dark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(240, 240, 240));
        UiKit.DrawMixed(g, "取消", FComboLat, FComboCjk, T.Text, cr, StringAlignment.Center);
    }

    private void DrawGroupHeader(Graphics g, Item it, float yTop)
    {
        var r = new RectangleF(T.P(_cardLeft), T.P(yTop + 2f), T.P(_cardW), T.P(24f));
        UiKit.DrawMixed(g, it.Title, FGroupLat, FGroupCjk, T.Text, r, StringAlignment.Near);
    }

    private void DrawCard(Graphics g, Item it, float yTop)
    {
        float x = _cardLeft, w = _cardW, h = it.H;
        var card = new RectangleF(T.P(x), T.P(yTop), T.P(w), T.P(h));
        bool hover = _hoverKey == it.Key;
        Color fill = CardBg;
        if (hover && (it.Kind == "action" || it.Kind == "expander")) fill = CardHover;
        UiKit.FillRound(g, card, T.Q(CardRadius), fill);
        UiKit.StrokeRound(g, new RectangleF(card.X + T.Q(0.5f), card.Y + T.Q(0.5f), card.Width - T.Q(1f), card.Height - T.Q(1f)), T.Q(CardRadius), CardBorder, 1f);

        float hh = it.Kind == "expander" ? it.HeaderH : 69f;
        bool hasSub = !string.IsNullOrEmpty(it.Sub);
        // 真机 EntityItem：Padding 22，图标盒 24×24，IconContentPresenter 右边距 23 -> 有图标时文字从 69 DIP 开始；
        // 无图标（重置设置/反馈）时图标列折叠，文字从 22 DIP 开始
        bool hasIcon = !string.IsNullOrEmpty(it.Glyph);
        if (hasIcon) UiKit.DrawGlyph(g, it.Glyph, x + 34f, yTop + hh / 2f, 20f, IconCol);

        float tx = x + (hasIcon ? 69f : 22f);
        float titleCenter = yTop + 23f;
        var titleR = new RectangleF(T.P(tx), T.P(titleCenter - 13f), T.P(Math.Max(20f, w - (tx - x) - 16f)), T.P(26f));
        UiKit.DrawMixed(g, it.Title, FRowLat, FRowCjk, T.Text, titleR, StringAlignment.Near);
        if (hasSub)
        {
            var subR = new RectangleF(T.P(tx), T.P(yTop + 34f), T.P(Math.Max(20f, w - (tx - x) - 16f)), T.P(20f));
            UiKit.DrawMixed(g, it.Sub, FSubLat, FSubCjk, T.Sub, subR, StringAlignment.Near);
        }
        if (!string.IsNullOrEmpty(it.Link))
        {
            var lr = new RectangleF(T.P(tx), T.P(yTop + 52f), T.P(240f), T.P(20f));
            UiKit.DrawMixed(g, it.Link, FSubLat, FSubCjk, LinkCol, lr, StringAlignment.Near);
        }

        if (it.Kind == "combo")
        {
            var cr = ComboRect(it, yTop);
            bool ch = _hoverKey == "combo:" + it.Key;
            UiKit.FillRound(g, cr, T.Q(4f), ch ? ComboHover : ComboBg);
            UiKit.StrokeRound(g, new RectangleF(cr.X + T.Q(0.5f), cr.Y + T.Q(0.5f), cr.Width - T.Q(1f), cr.Height - T.Q(1f)), T.Q(4f), ComboBorder, 1f);
            string disp = GetComboDisplay(it.Key);
            var textR = new RectangleF(cr.X + T.Q(11f), cr.Y, cr.Width - T.Q(38f), cr.Height);
            UiKit.DrawMixed(g, disp, FComboLat, FComboCjk, T.Text, textR, StringAlignment.Near);
            UiKit.DrawGlyph(g, "\uE70D", cr.X / T.Scale + (cr.Width - T.Q(14f)) / T.Scale, yTop + 34f, 9f, T.Sub);
        }
        else if (it.Kind == "expander")
        {
            UiKit.DrawGlyph(g, it.Expanded ? "\uE70D" : "\uE76C", x + w - 22f, yTop + it.HeaderH / 2f, 10f, T.Sub);
            if (it.Expanded && it.Checks != null)
            {
                float sepY = yTop + it.HeaderH;
                using var pen = new Pen(T.HeaderSep, 1f);
                g.DrawLine(pen, T.P(x + 1f), T.P(sepY), T.P(x + w - 1f), T.P(sepY));
                for (int i = 0; i < it.Checks.Length; i++)
                {
                    float ry = sepY + 1f + i * CheckRowH;
                    var (ck, label) = it.Checks[i];
                    DrawCheckRow(g, x, yTop: ry, w, ck, label);
                }
            }
        }
    }

    private void DrawCheckRow(Graphics g, float cardLeft, float yTop, float w, string key, string label)
    {
        bool val = GetBool(key);
        float boxX = cardLeft + 63f;
        float cy = yTop + CheckRowH / 2f;
        float box = 20f;
        var br = new RectangleF(T.P(boxX), T.P(cy - box / 2f), T.P(box), T.P(box));
        if (_hoverKey == "check:" + key)
        {
            var rowHover = new RectangleF(T.P(cardLeft + 50f), T.P(yTop + 4f), T.P(w - 66f), T.P(CheckRowH - 8f));
            UiKit.FillRound(g, rowHover, T.Q(4f), T.Dark ? Color.FromArgb(54, 54, 54) : Color.FromArgb(243, 243, 243));
        }
        if (val)
        {
            UiKit.FillRound(g, br, T.Q(4f), T.Save);
            UiKit.StrokeRound(g, br, T.Q(4f), T.Save, 1f);
            UiKit.DrawGlyph(g, "\uE73E", boxX + box / 2f, cy, 12f, Color.White);
        }
        else
        {
            UiKit.FillRound(g, br, T.Q(4f), T.Dark ? Color.FromArgb(40, 40, 40) : Color.White);
            UiKit.StrokeRound(g, new RectangleF(br.X + T.Q(0.75f), br.Y + T.Q(0.75f), br.Width - T.Q(1.5f), br.Height - T.Q(1.5f)), T.Q(4f), CheckBorder, 1.4f);
        }
        var lr = new RectangleF(T.P(boxX + 30f), T.P(cy - 13f), T.P(Math.Max(20f, cardLeft + w - boxX - 46f)), T.P(26f));
        UiKit.DrawMixed(g, label, FCheckLat, FCheckCjk, T.Text, lr, StringAlignment.Near);
    }

    private RectangleF ComboRect(Item it, float yTop)
    {
        float cw = Math.Min(ComboW, Math.Max(130f, _cardW - 69f - 16f - 20f));
        float cx = _cardLeft + _cardW - 16f - cw;
        float cy = yTop + (69f - ComboH) / 2f;
        return new RectangleF(T.P(cx), T.P(cy), T.P(cw), T.P(ComboH));
    }

    private void DrawScrollbar(Graphics g, int topPx)
    {
        if (_maxScroll <= 0.01f) return;
        float viewH = ViewHDip;
        float trackTop = 2f, trackH = viewH - 4f;
        if (trackH <= 4f) return;
        float thumbH = Math.Max(24f, trackH * Math.Min(1f, viewH / Math.Max(viewH, _contentH)));
        float thumbY = trackTop + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, _maxScroll), 0f, 1f);
        var r = new RectangleF(Width - T.P(9), topPx + T.P(thumbY), T.P(4), T.P(thumbH));
        UiKit.FillRound(g, r, T.P(2), Color.FromArgb(170, T.ScrollThumb));
    }

    // ---------- 选项数据 ----------
    private static readonly (string label, string val)[] ThemeOpts = { ("使用系统设置", "system"), ("浅色", "light"), ("深色", "dark") };
    private static readonly (string label, string val)[] StartPageOpts =
    {
        ("进程", "proc"), ("性能", "perf"), ("应用历史记录", "hist"), ("启动应用", "startup"),
        ("用户", "users"), ("详细信息", "details"), ("服务", "services")
    };
    private static readonly (string label, string val)[] SpeedOpts = { ("高", "high"), ("常规", "normal"), ("低", "low"), ("已暂停", "paused") };

    private string GetComboDisplay(string key)
    {
        switch (key)
        {
            case "apptheme":
            {
                string mode = T.NormalizeMode(AppSettings.ThemeMode);
                foreach (var o in ThemeOpts) if (o.val == mode) return o.label;
                return ThemeOpts[0].label;
            }
            case "startpage":
            {
                string pg = AppSettings.DefaultStartPage;
                foreach (var o in StartPageOpts) if (o.val == pg) return o.label;
                return StartPageOpts[0].label;
            }
            default:
            {
                string sp = AppSettings.UpdateSpeed;
                foreach (var o in SpeedOpts) if (o.val == sp) return o.label;
                return SpeedOpts[1].label;
            }
        }
    }

    private (string label, string val)[] ComboOptions(string key) => key switch
    {
        "apptheme" => ThemeOpts,
        "startpage" => StartPageOpts,
        _ => SpeedOpts
    };

    private static bool GetBool(string key) => key switch
    {
        "topmost" => AppSettings.AlwaysOnTop,
        "minonuse" => AppSettings.MinimizeOnUse,
        "hidewhenmin" => AppSettings.HideWhenMinimized,
        "fullname" => AppSettings.ShowFullAccountName,
        "showhistory" => AppSettings.ShowHistory,
        "ecomode" => AppSettings.ShowEcoModeConfirm,
        "dumpabort" => AppSettings.DumpAbortOnLowMemory,
        "dumphyper" => AppSettings.DumpCaptureHypervisor,
        "dumpnonessential" => AppSettings.DumpCaptureNonEssential,
        "dumpuser" => AppSettings.DumpCaptureUserPages,
        _ => false
    };

    private void SetBool(string key, bool val)
    {
        switch (key)
        {
            case "topmost": AppSettings.AlwaysOnTop = val; break;
            case "minonuse": AppSettings.MinimizeOnUse = val; break;
            case "hidewhenmin": AppSettings.HideWhenMinimized = val; break;
            case "fullname": AppSettings.ShowFullAccountName = val; break;
            case "showhistory": AppSettings.ShowHistory = val; break;
            case "ecomode": AppSettings.ShowEcoModeConfirm = val; break;
            case "dumpabort": AppSettings.DumpAbortOnLowMemory = val; break;
            case "dumphyper": AppSettings.DumpCaptureHypervisor = val; break;
            case "dumpnonessential": AppSettings.DumpCaptureNonEssential = val; break;
            case "dumpuser": AppSettings.DumpCaptureUserPages = val; break;
        }
        AppSettings.Save();
        Host?.ApplyRuntimeSettings();
        if (key == "fullname") Host?.ReloadUserOptions();
        Invalidate();
    }

    private void ApplyCombo(string key, string val)
    {
        if (key == "apptheme")
        {
            Host?.ApplyThemeMode(val);
            BackColor = T.Dark ? Color.FromArgb(25, 25, 25) : Color.White;
        }
        else if (key == "startpage")
        {
            AppSettings.DefaultStartPage = val;
            AppSettings.Save();
        }
        else
        {
            AppSettings.UpdateSpeed = val;
            AppSettings.Save();
            Host?.ApplyRuntimeSettings();
        }
        Invalidate();
    }

    private void OpenCombo(Item it, Point screenPt)
    {
        var opts = ComboOptions(it.Key);
        string cur = GetComboDisplay(it.Key);
        var items = new List<ChartMenuItem>();
        foreach (var o in opts)
        {
            string val = o.val;
            items.Add(new ChartMenuItem
            {
                Text = o.label,
                Radio = true,
                Checked = o.label == cur,
                OnClick = () => ApplyCombo(it.Key, val)
            });
        }
        ChartPopupMenu.ShowMenu(items, screenPt, FindForm());
    }

    private async void Flash(string text)
    {
        _flash = text;
        Invalidate();
        try
        {
            await Task.Delay(2200);
            if (_flash == text)
            {
                _flash = "";
                if (IsHandleCreated && !IsDisposed) Invalidate();
            }
        }
        catch { }
    }

    private void DoReset()
    {
        AppSettings.ThemeMode = "system";
        AppSettings.DefaultStartPage = "proc";
        AppSettings.UpdateSpeed = "normal";
        AppSettings.AlwaysOnTop = false;
        AppSettings.MinimizeOnUse = false;
        AppSettings.HideWhenMinimized = false;
        AppSettings.ShowFullAccountName = false;
        AppSettings.ShowHistory = false;
        AppSettings.ShowEcoModeConfirm = true;
        AppSettings.DumpAbortOnLowMemory = false;
        AppSettings.DumpCaptureHypervisor = false;
        AppSettings.DumpCaptureNonEssential = false;
        AppSettings.DumpCaptureUserPages = false;
        AppSettings.Save();
        Host?.ApplyThemeMode("system");
        Host?.ApplyRuntimeSettings();
        BackColor = T.Dark ? Color.FromArgb(25, 25, 25) : Color.White;
        Invalidate();
    }

    private Item? ItemAt(float yd)
    {
        foreach (var it in _items)
            if (yd >= it.Y && yd < it.Y + it.H) return it;
        return null;
    }

    private string HitKey(Point p)
    {
        float xd = p.X / Math.Max(0.01f, T.Scale);
        float yd = p.Y / Math.Max(0.01f, T.Scale) - TitleBlockDip + _scroll;
        if (_resetDlg)
        {
            float ydRaw = p.Y / Math.Max(0.01f, T.Scale);
            var (pd, cd) = ResetButtonsDip(ResetDialogRectDip());
            if (xd >= pd.X && xd <= pd.Right && ydRaw >= pd.Y && ydRaw <= pd.Bottom) return "dlg:reset";
            if (xd >= cd.X && xd <= cd.Right && ydRaw >= cd.Y && ydRaw <= cd.Bottom) return "dlg:cancel";
            return "";
        }
        foreach (var it in _items)
        {
            if (yd < it.Y || yd >= it.Y + it.H) continue;
            if (it.Kind == "header") return "";
            if (it.Kind == "combo")
            {
                float rel = yd - it.Y;
                if (xd >= _cardLeft && xd <= _cardLeft + _cardW && rel >= 0 && rel <= 69f) return "combo:" + it.Key;
                return "";
            }
            if (it.Kind == "expander")
            {
                float rel = yd - it.Y;
                if (rel < it.HeaderH) return "exp:" + it.Key;
                if (it.Expanded && it.Checks != null)
                {
                    int idx = (int)((rel - it.HeaderH - 1f) / CheckRowH);
                    if (idx >= 0 && idx < it.Checks.Length) return "check:" + it.Checks[idx].key;
                }
                return "";
            }
            if (it.Kind == "action") return "act:" + it.Key;
        }
        return "";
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
            float yd = e.Y / Math.Max(0.01f, T.Scale) - TitleBlockDip;
            float trackTop = 2f, trackH = ViewHDip - 4f;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, _contentH)));
            float frac = Math.Clamp((yd - _dragOffset - trackTop) / Math.Max(0.01f, trackH - thumbH), 0f, 1f);
            _scroll = frac * _maxScroll;
            Invalidate();
            return;
        }
        if (_resetDlg)
        {
            Cursor = Cursors.Default;
            string dh = HitKey(e.Location);
            if (dh != _hoverKey) { _hoverKey = dh; Invalidate(); }
            return;
        }
        int edge = EdgeAt(e);
        if (edge != 0 && Host != null)
        {
            Cursor = Host.CursorForEdge(edge);
            if (_hoverKey != "") { _hoverKey = ""; Invalidate(); }
            return;
        }
        Cursor = Cursors.Default;
        string hk = HitKey(e.Location);
        if (hk != _hoverKey)
        {
            _hoverKey = hk;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragThumb && _hoverKey != "") { _hoverKey = ""; Invalidate(); }
    }

    private bool InScrollbar(Point p)
    {
        if (_maxScroll <= 0.01f) return false;
        return p.X >= Width - T.P(16) && p.Y >= T.P(TitleBlockDip);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right) return;
        if (e.Button != MouseButtons.Left) return;
        Focus();
        if (_resetDlg)
        {
            string dh = HitKey(e.Location);
            if (dh == "dlg:reset") { _resetDlg = false; _hoverKey = ""; DoReset(); }
            else if (dh == "dlg:cancel") { _resetDlg = false; _hoverKey = ""; Invalidate(); }
            return;
        }
        int edge = EdgeAt(e);
        if (edge != 0 && Host != null) { Host.BeginManualResize(edge); return; }

        if (InScrollbar(e.Location))
        {
            float yd = e.Y / Math.Max(0.01f, T.Scale);
            float trackH = ViewHDip - 4f;
            float thumbH = Math.Max(24f, trackH * Math.Min(1f, ViewHDip / Math.Max(ViewHDip, _contentH)));
            float relY = yd - TitleBlockDip;
            float thumbTop = 2f + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, _maxScroll), 0f, 1f);
            if (relY < thumbTop || relY > thumbTop + thumbH)
                _scroll = Math.Clamp((relY - 2f - thumbH / 2f) / Math.Max(0.01f, trackH - thumbH), 0f, 1f) * _maxScroll;
            _dragThumb = true;
            _dragOffset = relY - (2f + (trackH - thumbH) * Math.Clamp(_scroll / Math.Max(0.01f, _maxScroll), 0f, 1f));
            Capture = true;
            Invalidate();
            return;
        }

        float yContent = e.Y / Math.Max(0.01f, T.Scale) - TitleBlockDip + _scroll;
        var it = ItemAt(yContent);
        if (it == null) return;
        if (it.Kind == "combo")
        {
            OpenCombo(it, PointToScreen(new Point((int)(( _cardLeft + _cardW - 16f) * T.Scale), e.Y)));
            return;
        }
        if (it.Kind == "expander")
        {
            float rel = yContent - it.Y;
            if (rel < it.HeaderH)
            {
                _expanded[it.Key] = !_expanded.GetValueOrDefault(it.Key, true);
                BuildLayout();
                Invalidate();
                return;
            }
            if (it.Expanded && it.Checks != null)
            {
                int idx = (int)((rel - it.HeaderH - 1f) / CheckRowH);
                if (idx >= 0 && idx < it.Checks.Length)
                {
                    string ck = it.Checks[idx].key;
                    SetBool(ck, !GetBool(ck));
                }
            }
            return;
        }
        if (it.Kind == "action")
        {
            if (it.Key == "reset")
            {
                _resetDlg = true;
                _hoverKey = "";
                Invalidate();
            }
            else if (it.Key == "feedback") Flash("已打开反馈中心");
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragThumb)
        {
            _dragThumb = false;
            if (Capture) Capture = false;
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) _dragThumb = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_resetDlg) return;
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * 72f, 0f, _maxScroll);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_resetDlg)
        {
            if (e.KeyCode == Keys.Escape) { _resetDlg = false; _hoverKey = ""; Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { _resetDlg = false; _hoverKey = ""; DoReset(); e.Handled = true; }
            return;
        }
        float page = Math.Max(40f, ViewHDip - CheckRowH);
        switch (e.KeyCode)
        {
            case Keys.PageDown: _scroll = Math.Min(_maxScroll, _scroll + page); Invalidate(); e.Handled = true; break;
            case Keys.PageUp: _scroll = Math.Max(0f, _scroll - page); Invalidate(); e.Handled = true; break;
            case Keys.Home: _scroll = 0f; Invalidate(); e.Handled = true; break;
            case Keys.End: _scroll = _maxScroll; Invalidate(); e.Handled = true; break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            FTitle.Dispose(); FGroupLat.Dispose(); FGroupCjk.Dispose();
            FRowLat.Dispose(); FRowCjk.Dispose(); FSubLat.Dispose(); FSubCjk.Dispose();
            FComboLat.Dispose(); FComboCjk.Dispose(); FCheckLat.Dispose(); FCheckCjk.Dispose();
        }
        base.Dispose(disposing);
    }
}
