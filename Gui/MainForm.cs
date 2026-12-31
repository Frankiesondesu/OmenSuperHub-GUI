using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OmenSuperHub.Gui;

namespace OmenSuperHub {
  static partial class Program {
    /// <summary>
    /// OmenSuperHub 控制中心主窗口（无边框、暗色主题、侧边栏导航）。
    /// 定义为 Program 的嵌套类，以便直接访问 Program 的静态状态与操作。
    /// </summary>
    internal sealed partial class MainForm : Form {
      private const int SidebarW = 216;
      private const int HeaderH = 74;
      private const int PadX = 28;

      private readonly List<NavButton> _navButtons = new List<NavButton>();
      private readonly List<PageBase> _pages = new List<PageBase>();
      private int _currentPage = -1;
      private Timer _timer;
      private Bitmap _logo;
      private int _hoverWinBtn = -1;
      private int _pressWinBtn = -1;
      private bool _lastPowerOnline;
      private string _lastPreset;
      private Rectangle _pageBounds;

      private Font _fTitle, _fSub, _fLogo, _fLogoSub, _fGroup, _fSmall, _fSmallBold, _fPill;

      [DllImport("user32.dll")]
      private static extern bool ReleaseCapture();
      [DllImport("user32.dll")]
      private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

      public MainForm() {
        using (Graphics sg = Graphics.FromHwnd(IntPtr.Zero)) {
          Theme.Scale = Math.Max(1f, sg.DpiX / 96f);
        }

        Text = "OMEN Super Hub";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.FontPx(13f);
        Size = new Size(Theme.S(1340), Theme.S(850));
        MinimumSize = new Size(Theme.S(1120), Theme.S(700));
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        try {
          Icon appIcon = Properties.Resources.fan;
          if (appIcon != null) {
            Icon = appIcon;
            using (Bitmap bmp = appIcon.ToBitmap()) {
              _logo = new Bitmap(bmp, Theme.S(32), Theme.S(32));
            }
          }
        } catch { }

        _fTitle = Theme.FontPx(24f, FontStyle.Bold);
        _fSub = Theme.FontPx(12.5f);
        _fLogo = Theme.FontPx(17f, FontStyle.Bold);
        _fLogoSub = Theme.FontPx(12f, FontStyle.Bold);
        _fGroup = Theme.FontPx(11f, FontStyle.Bold);
        _fSmall = Theme.FontPx(11.5f);
        _fSmallBold = Theme.FontPx(11.5f, FontStyle.Bold);
        _fPill = Theme.FontPx(11.5f, FontStyle.Bold);

        BuildNavigation();
        RegisterPages();
        LayoutChildren();
        SelectPage(0);

        _timer = new Timer { Interval = 500 };
        _timer.Tick += (s, e) => OnTick();
        _timer.Start();
      }

      private void BuildNavigation() {
        IconKind[] icons = { IconKind.Dashboard, IconKind.Preset, IconKind.Fan, IconKind.Perf, IconKind.Light, IconKind.Settings, IconKind.About };
        string[] texts = {
          Strings.NavDashboard, Strings.NavPresets, Strings.NavFans, Strings.NavPerformance,
          Strings.NavLighting, Strings.NavSettings, Strings.NavAbout
        };
        for (int i = 0; i < texts.Length; i++) {
          int index = i;
          var btn = new NavButton { Icon = icons[i], Text = texts[i], BackColor = Theme.Sidebar };
          btn.Activated += (s, e) => SelectPage(index);
          _navButtons.Add(btn);
          Controls.Add(btn);
        }
      }

      private void RegisterPages() {
        PageBase[] pages = {
          new PageDashboard(this),
          new PagePresets(this),
          new PageFans(this),
          new PagePerformance(this),
          new PageLighting(this),
          new PageSettings(this),
          new PageAbout(this),
        };
        for (int i = 0; i < pages.Length; i++) {
          PageBase page = pages[i];
          page.Visible = false;
          Controls.Add(page);
          _pages.Add(page);
        }
      }

      public void SelectPage(int index) {
        if (index < 0 || index >= _pages.Count) return;
        if (_currentPage == index) return;
        PageBase page = _pages[index];
        page.Bounds = _pageBounds;
        page.EnsureBuilt();
        if (_currentPage >= 0) {
          _pages[_currentPage].Visible = false;
          _navButtons[_currentPage].Selected = false;
          _navButtons[_currentPage].Invalidate();
        }
        _currentPage = index;
        _navButtons[index].Selected = true;
        _navButtons[index].Invalidate();
        page.Visible = true;
        page.ResetScroll();
        page.OnActivated();
        page.SyncFromState();
        page.RefreshData();
        Invalidate();
      }

      public void ScrollCurrentToBottom() {
        if (_currentPage >= 0 && _currentPage < _pages.Count) _pages[_currentPage].ScrollToBottom();
      }

      public string DebugPageState() {
        var sb = new System.Text.StringBuilder();
        sb.Append("cur=").Append(_currentPage);
        for (int i = 0; i < _pages.Count; i++) {
          sb.Append(" p").Append(i).Append("=").Append(_pages[i].Visible ? "V" : "-").Append("(").Append(_pages[i].Bounds.Width).Append("x").Append(_pages[i].Bounds.Height).Append(")");
        }
        return sb.ToString();
      }

      // Hidden pages read the latest state when selected.
      public void NotifyStateChanged() {
        if (_currentPage < 0) return;
        _pages[_currentPage].SyncFromState();
        OnTick();
      }

      private void OnTick() {
        if (!Visible || WindowState == FormWindowState.Minimized) return;
        if (_currentPage >= 0) _pages[_currentPage].RefreshData();
        string preset = GetCurrentPresetDisplayName();
        if (_lastPowerOnline != powerOnline || _lastPreset != preset) {
          _lastPowerOnline = powerOnline;
          _lastPreset = preset;
          InvalidateHeader();
        }
      }

      private void InvalidateHeader() {
        if (!IsHandleCreated) return;
        Invalidate(new Rectangle(Theme.S(SidebarW), 0, Math.Max(1, ClientSize.Width - Theme.S(SidebarW)), Theme.S(HeaderH)));
        Invalidate(new Rectangle(0, Theme.S(560), Theme.S(SidebarW), Math.Max(1, ClientSize.Height - Theme.S(560))));
      }

      protected override CreateParams CreateParams {
        get {
          CreateParams cp = base.CreateParams;
          cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
          return cp;
        }
      }

      protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        LayoutChildren();
        UpdateRegion();
        Invalidate();
      }

      private void LayoutChildren() {
        int sidebarW = Theme.S(SidebarW);
        int headerH = Theme.S(HeaderH);
        int navTop = Theme.S(124);
        int navStep = Theme.S(46);
        for (int i = 0; i < _navButtons.Count; i++) {
          _navButtons[i].SetBounds(Theme.S(12), navTop + i * navStep, Theme.S(SidebarW - 24), Theme.S(42));
        }
        _pageBounds = new Rectangle(sidebarW, headerH, Math.Max(10, ClientSize.Width - sidebarW), Math.Max(10, ClientSize.Height - headerH));
        if (_currentPage >= 0) _pages[_currentPage].Bounds = _pageBounds;
      }

      private void UpdateRegion() {
        if (WindowState == FormWindowState.Maximized) {
          Region = null;
          return;
        }
        using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), Theme.S(13f))) {
          Region = new Region(path);
        }
      }

      // ── 窗口按钮 ──────────────────────────────────────────────────────────
      private RectangleF WinBtnRect(int index, float w) {
        float bw = 42f, bh = 30f;
        float x = w - (3 - index) * bw - 8f;
        return new RectangleF(x, 6f, bw, bh);
      }

      private int HitWindowButton(Point clientPoint) {
        float x = clientPoint.X / Theme.Scale, y = clientPoint.Y / Theme.Scale;
        float w = ClientSize.Width / Theme.Scale;
        if (y < 0 || y > 40f) return -1;
        for (int i = 0; i < 3; i++) {
          if (WinBtnRect(i, w).Contains(x, y)) return i;
        }
        return -1;
      }

      private void ToggleMaximize() {
        if (WindowState == FormWindowState.Maximized) {
          WindowState = FormWindowState.Normal;
        } else {
          MaximizedBounds = Screen.FromControl(this).WorkingArea;
          WindowState = FormWindowState.Maximized;
        }
      }

      protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        int hit = HitWindowButton(e.Location);
        if (hit != _hoverWinBtn) {
          _hoverWinBtn = hit;
          Invalidate(new Rectangle(0, 0, ClientSize.Width, Theme.S(44)));
        }
      }

      protected override void OnMouseLeave(EventArgs e) {
        base.OnMouseLeave(e);
        if (_hoverWinBtn != -1) {
          _hoverWinBtn = -1;
          Invalidate(new Rectangle(0, 0, ClientSize.Width, Theme.S(44)));
        }
      }

      protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int hit = HitWindowButton(e.Location);
        if (hit >= 0) {
          _pressWinBtn = hit;
          return;
        }
        float x = e.X / Theme.Scale, y = e.Y / Theme.Scale;
        bool inHeader = y < HeaderH && x > SidebarW;
        bool inLogo = x <= SidebarW && y < 84f;
        if (inHeader || inLogo) {
          if (WindowState == FormWindowState.Maximized && inHeader && y < 40f) return;
          DragWindow();
        }
      }

      protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        if (_pressWinBtn >= 0) {
          int hit = HitWindowButton(e.Location);
          int btn = _pressWinBtn;
          _pressWinBtn = -1;
          if (hit == btn) {
            if (btn == 0) WindowState = FormWindowState.Minimized;
            else if (btn == 1) ToggleMaximize();
            else if (btn == 2) Close();
          }
        }
      }

      private void DragWindow() {
        MaximizedBounds = Screen.FromControl(this).WorkingArea;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
      }

      protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.Modifiers == Keys.Control && e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F12) {
          string preset = PresetOrder[e.KeyCode - Keys.F1];
          if (preset != currentPreset && IsPresetAvailable(preset)) GuiApplyPreset(preset);
          e.SuppressKeyPress = true;
          return;
        }
        if (e.Modifiers == Keys.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D7) {
          SelectPage(e.KeyCode - Keys.D1);
          e.Handled = true;
          return;
        }
        if (e.KeyCode == Keys.Escape) {
          if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
          else Close();
        }
      }

      protected override void Dispose(bool disposing) {
        if (disposing && !IsDisposed) {
          _timer?.Dispose();
          _logo?.Dispose();
          _fTitle?.Dispose(); _fSub?.Dispose(); _fLogo?.Dispose(); _fLogoSub?.Dispose();
          _fGroup?.Dispose(); _fSmall?.Dispose(); _fSmallBold?.Dispose(); _fPill?.Dispose();
        }
        base.Dispose(disposing);
      }

      // ── 绘制 ──────────────────────────────────────────────────────────────
      protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(Theme.Scale, Theme.Scale);
        float w = ClientSize.Width / Theme.Scale;
        float h = ClientSize.Height / Theme.Scale;
        g.Clear(Theme.Bg);

        // 侧边栏
        using (var sb = new SolidBrush(Theme.Sidebar)) g.FillRectangle(sb, 0, 0, SidebarW, h);
        using (var pen = new Pen(Theme.CardBorder)) g.DrawLine(pen, SidebarW, 0, SidebarW, h);

        // Logo 区
        float logoY = 26f;
        if (_logo != null) {
          g.DrawImage(_logo, 18f, logoY, 32f, 32f);
        } else {
          Theme.FillRoundGradient(g, new RectangleF(18f, logoY, 32f, 32f), 9f, Theme.Accent, Theme.AccentHi, 45f);
        }
        Theme.DrawText(g, "OMEN", _fLogo, Theme.Text, new RectangleF(58f, logoY - 3f, 150f, 22f), StringAlignment.Near, StringAlignment.Center);
        Theme.DrawText(g, "Super Hub", _fLogoSub, Theme.AccentHi, new RectangleF(58f, logoY + 15f, 150f, 18f), StringAlignment.Near, StringAlignment.Center);

        Theme.DrawText(g, Strings.AppSubtitle.ToUpperInvariant(), _fGroup, Theme.TextFaint, new RectangleF(22f, 92f, 170f, 18f), StringAlignment.Near, StringAlignment.Center);

        // 侧边栏底部：当前预设
        float by = h - 74f;
        Theme.FillRound(g, Theme.Card, new RectangleF(14f, by, SidebarW - 28f, 52f), 11f);
        Theme.FillCircle(g, Theme.Accent, 28f, by + 26f, 4.5f);
        Theme.DrawText(g, Strings.DashCurrentPreset, _fSmall, Theme.TextFaint, new RectangleF(40f, by + 7f, SidebarW - 60f, 16f), StringAlignment.Near, StringAlignment.Center);
        Theme.DrawText(g, GetCurrentPresetDisplayName(), _fSmallBold, Theme.Text, new RectangleF(40f, by + 23f, SidebarW - 60f, 20f), StringAlignment.Near, StringAlignment.Center);

        // 标题区
        if (_currentPage >= 0 && _currentPage < _pages.Count) {
          PageBase page = _pages[_currentPage];
          Theme.DrawText(g, page.PageTitle, _fTitle, Theme.Text, new RectangleF(SidebarW + PadX, 12f, w - SidebarW - 360f, 38f), StringAlignment.Near, StringAlignment.Center);
          Theme.DrawText(g, page.PageSubtitle, _fSub, Theme.TextDim, new RectangleF(SidebarW + PadX, 47f, w - SidebarW - 360f, 22f), StringAlignment.Near, StringAlignment.Center);
        }

        DrawStatusPills(g, w);
        DrawWindowButtons(g, w);
      }

      private void DrawStatusPills(Graphics g, float w) {
        float right = w - 14f;
        float y = 38f, hh = 24f;

        // 当前预设
        string preset = GetCurrentPresetDisplayName();
        float pw = Theme.MeasureWidth(g, preset, _fPill) + 26f;
        float px = right - pw;
        Theme.FillRound(g, Theme.AccentDim, new RectangleF(px, y, pw, hh), hh / 2f);
        Theme.FillCircle(g, Theme.AccentHi, px + 12f, y + hh / 2f, 3.5f);
        Theme.DrawText(g, preset, _fPill, Theme.Text, new RectangleF(px + 20f, y, pw - 24f, hh), StringAlignment.Near, StringAlignment.Center);
        right = px - 8f;

        // 电源状态
        bool ac = powerOnline;
        string power = ac ? Strings.StatusAcPower : Strings.StatusBattery;
        float pw2 = Theme.MeasureWidth(g, power, _fPill) + 26f;
        float px2 = right - pw2;
        Color pc = ac ? Theme.Green : Theme.Yellow;
        Theme.FillRound(g, Theme.A(pc, 26), new RectangleF(px2, y, pw2, hh), hh / 2f);
        Theme.FillCircle(g, pc, px2 + 12f, y + hh / 2f, 3.5f);
        Theme.DrawText(g, power, _fPill, pc, new RectangleF(px2 + 20f, y, pw2 - 24f, hh), StringAlignment.Near, StringAlignment.Center);
      }

      private void DrawWindowButtons(Graphics g, float w) {
        for (int i = 0; i < 3; i++) {
          RectangleF r = WinBtnRect(i, w);
          bool hover = _hoverWinBtn == i;
          if (hover) {
            Theme.FillRound(g, i == 2 ? Theme.Accent : Theme.CardHi, r, 8f);
          }
          Color c = hover ? Color.White : Theme.TextDim;
          float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
          using (var pen = new Pen(c, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) {
            if (i == 0) {
              g.DrawLine(pen, cx - 5f, cy, cx + 5f, cy);
            } else if (i == 1) {
              if (WindowState == FormWindowState.Maximized) {
                g.DrawRectangle(pen, cx - 4f, cy - 3f, 7f, 6f);
                g.DrawLines(pen, new PointF[] { new PointF(cx - 6f, cy - 1f), new PointF(cx - 6f, cy - 5f), new PointF(cx + 1f, cy - 5f) });
              } else {
                g.DrawRectangle(pen, cx - 5f, cy - 5f, 10f, 10f);
              }
            } else {
              g.DrawLine(pen, cx - 5f, cy - 5f, cx + 5f, cy + 5f);
              g.DrawLine(pen, cx + 5f, cy - 5f, cx - 5f, cy + 5f);
            }
          }
        }
      }
    }
  }
}
