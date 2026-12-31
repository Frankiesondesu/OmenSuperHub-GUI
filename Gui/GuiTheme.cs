using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using OmenSuperHub.Gui;

namespace OmenSuperHub.Gui {
  /// <summary>
  /// 暗色主题与绘图辅助。所有自绘控件在 OnPaint 中先用 ScaleTransform 缩放到逻辑坐标（96 DPI 基准），
  /// 因此内部一律使用逻辑像素与像素字号。
  /// </summary>
  internal static class Theme {
    public static float Scale = 1f;

    public static readonly Color Bg = Color.FromArgb(15, 16, 21);
    public static readonly Color Sidebar = Color.FromArgb(20, 22, 29);
    public static readonly Color Card = Color.FromArgb(25, 28, 37);
    public static readonly Color CardHi = Color.FromArgb(32, 36, 47);
    public static readonly Color CardBorder = Color.FromArgb(40, 45, 58);
    public static readonly Color Input = Color.FromArgb(18, 20, 27);
    public static readonly Color Text = Color.FromArgb(234, 238, 245);
    public static readonly Color TextDim = Color.FromArgb(148, 156, 174);
    public static readonly Color TextFaint = Color.FromArgb(96, 104, 122);
    public static readonly Color Accent = Color.FromArgb(228, 52, 56);
    public static readonly Color AccentHi = Color.FromArgb(246, 78, 80);
    public static readonly Color AccentDim = Color.FromArgb(58, 30, 34);
    public static readonly Color Orange = Color.FromArgb(250, 140, 60);
    public static readonly Color Green = Color.FromArgb(70, 200, 130);
    public static readonly Color Blue = Color.FromArgb(78, 160, 255);
    public static readonly Color Yellow = Color.FromArgb(246, 196, 70);
    public static readonly Color Purple = Color.FromArgb(170, 124, 255);
    public static readonly Color Cyan = Color.FromArgb(70, 200, 220);
    public static readonly Color Track = Color.FromArgb(48, 54, 70);

    private static FontFamily _family;

    public static FontFamily Family {
      get {
        if (_family == null) {
          try { _family = new FontFamily("Microsoft YaHei UI"); }
          catch {
            try { _family = new FontFamily("Segoe UI"); }
            catch { _family = FontFamily.GenericSansSerif; }
          }
        }
        return _family;
      }
    }

    public static int S(int v) { return (int)Math.Round(v * Scale); }
    public static float S(float v) { return v * Scale; }

    /// <summary>以像素为单位的字号（逻辑像素）。10pt ≈ 13.3px。</summary>
    public static Font FontPx(float px, FontStyle style = FontStyle.Regular) {
      return new Font(Family, px, style, GraphicsUnit.Pixel);
    }

    public static Color A(Color c, int alpha) {
      if (alpha < 0) alpha = 0;
      if (alpha > 255) alpha = 255;
      return Color.FromArgb(alpha, c.R, c.G, c.B);
    }

    public static Color Mix(Color a, Color b, float t) {
      if (t < 0f) t = 0f;
      if (t > 1f) t = 1f;
      return Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t),
        (int)(a.B + (b.B - a.B) * t));
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius) {
      var p = new GraphicsPath();
      if (r.Width <= 0f || r.Height <= 0f) return p;
      float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
      if (d <= 0.5f) { p.AddRectangle(r); return p; }
      p.AddArc(r.X, r.Y, d, d, 180, 90);
      p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
      p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
      p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
      p.CloseFigure();
      return p;
    }

    public static void FillRound(Graphics g, Color c, RectangleF r, float radius) {
      using (var path = RoundRect(r, radius))
      using (var b = new SolidBrush(c)) g.FillPath(b, path);
    }

    public static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color c1, Color c2, float angle) {
      using (var path = RoundRect(r, radius))
      using (var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), c1, c2, angle)) {
        g.FillPath(b, path);
      }
    }

    public static void StrokeRound(Graphics g, Color c, RectangleF r, float radius, float width = 1f) {
      using (var path = RoundRect(r, radius))
      using (var pen = new Pen(c, width)) g.DrawPath(pen, path);
    }

    public static void FillCircle(Graphics g, Color c, float cx, float cy, float radius) {
      using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - radius, cy - radius, radius * 2f, radius * 2f);
    }

    public static void DrawText(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false) {
      if (string.IsNullOrEmpty(s)) return;
      using (var b = new SolidBrush(c))
      using (var sf = new StringFormat(StringFormat.GenericDefault)) {
        sf.Alignment = h;
        sf.LineAlignment = v;
        if (wrap) {
          sf.Trimming = StringTrimming.None;
          sf.FormatFlags = sf.FormatFlags & ~StringFormatFlags.NoWrap;
        } else {
          sf.Trimming = StringTrimming.EllipsisCharacter;
          sf.FormatFlags |= StringFormatFlags.NoWrap;
        }
        g.DrawString(s, f, b, r, sf);
      }
    }

    public static float MeasureWidth(Graphics g, string s, Font f) {
      if (string.IsNullOrEmpty(s)) return 0f;
      using (var sf = new StringFormat(StringFormat.GenericDefault)) {
        sf.FormatFlags |= StringFormatFlags.NoWrap;
        return g.MeasureString(s, f, 4000, sf).Width;
      }
    }

    public static void DrawIcon(Graphics g, IconKind kind, RectangleF r, Color c) {
      float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
      float w = r.Width, h = r.Height;
      using (var pen = new Pen(c, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
      using (var brush = new SolidBrush(c)) {
        switch (kind) {
          case IconKind.Dashboard: {
              float s = w * 0.36f;
              FillRound(g, c, new RectangleF(r.X + 1.5f, r.Y + 1.5f, s, s), 2.5f);
              FillRound(g, c, new RectangleF(r.Right - 1.5f - s, r.Y + 1.5f, s, s), 2.5f);
              FillRound(g, c, new RectangleF(r.X + 1.5f, r.Bottom - 1.5f - s, s, s), 2.5f);
              FillRound(g, c, new RectangleF(r.Right - 1.5f - s, r.Bottom - 1.5f - s, s, s), 2.5f);
              break;
            }
          case IconKind.Preset: {
              PointF[] pts = new PointF[] {
                new PointF(r.X + w * 0.60f, r.Y + h * 0.04f),
                new PointF(r.X + w * 0.24f, r.Y + h * 0.56f),
                new PointF(r.X + w * 0.46f, r.Y + h * 0.56f),
                new PointF(r.X + w * 0.38f, r.Y + h * 0.96f),
                new PointF(r.X + w * 0.78f, r.Y + h * 0.42f),
                new PointF(r.X + w * 0.55f, r.Y + h * 0.42f),
              };
              g.FillPolygon(brush, pts);
              break;
            }
          case IconKind.Fan: {
              for (int i = 0; i < 3; i++) {
                using (var leaf = new GraphicsPath()) {
                  leaf.AddEllipse(cx - w * 0.115f, cy - h * 0.44f, w * 0.23f, h * 0.44f);
                  using (var m = new Matrix()) {
                    m.RotateAt(i * 120f, new PointF(cx, cy));
                    leaf.Transform(m);
                  }
                  g.FillPath(brush, leaf);
                }
              }
              g.FillEllipse(brush, cx - w * 0.11f, cy - h * 0.11f, w * 0.22f, h * 0.22f);
              break;
            }
          case IconKind.Perf: {
              RectangleF arc = new RectangleF(r.X + 1.5f, r.Y + 3f, w - 3f, h - 3f);
              g.DrawArc(pen, arc, 180f, 180f);
              g.DrawLine(pen, r.X + 2.5f, cy + 2.5f, r.Right - 2.5f, cy + 2.5f);
              g.DrawLine(pen, cx, cy + 2.5f, cx + w * 0.26f, cy - h * 0.20f);
              g.FillEllipse(brush, cx - 2f, cy + 0.5f, 4f, 4f);
              break;
            }
          case IconKind.Light: {
              g.DrawEllipse(pen, cx - w * 0.26f, r.Y + 1f, w * 0.52f, h * 0.52f);
              g.DrawLine(pen, cx - w * 0.15f, r.Y + h * 0.68f, cx + w * 0.15f, r.Y + h * 0.68f);
              g.DrawLine(pen, cx - w * 0.10f, r.Y + h * 0.84f, cx + w * 0.10f, r.Y + h * 0.84f);
              g.DrawLine(pen, cx, r.Y + h * 0.52f, cx, r.Y + h * 0.68f);
              break;
            }
          case IconKind.Settings: {
              for (int i = 0; i < 3; i++) {
                float y = r.Y + h * (0.20f + i * 0.30f);
                g.DrawLine(pen, r.X + 2f, y, r.Right - 2f, y);
                float kx = i == 0 ? 0.68f : (i == 1 ? 0.34f : 0.56f);
                float x = r.X + w * kx;
                g.FillEllipse(new SolidBrush(Theme.Card), x - 3.6f, y - 3.6f, 7.2f, 7.2f);
                using (var pb = new SolidBrush(c)) g.FillEllipse(pb, x - 2.4f, y - 2.4f, 4.8f, 4.8f);
              }
              break;
            }
          case IconKind.About: {
              g.DrawEllipse(pen, r.X + 1f, r.Y + 1f, w - 2f, h - 2f);
              g.FillEllipse(brush, cx - 1.4f, r.Y + h * 0.24f, 2.8f, 2.8f);
              g.DrawLine(pen, cx, r.Y + h * 0.44f, cx, r.Y + h * 0.74f);
              break;
            }
        }
      }
    }
  }

  internal enum IconKind { Dashboard, Preset, Fan, Perf, Light, Settings, About }

  /// <summary>自绘控件基类：双缓冲、不抢占焦点、统一缩放。</summary>
  internal abstract class CanvasControl : Control {
    /// <summary>鼠标悬停时显示的说明文字（为空时由 GuiHelp 自动按邻近标签匹配）。</summary>
    public string Help;
    protected CanvasControl() {
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
               ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
      SetStyle(ControlStyles.Selectable, false);
      TabStop = false;
    }

    protected float W { get { return ClientSize.Width / Theme.Scale; } }
    protected float H { get { return ClientSize.Height / Theme.Scale; } }

    protected void Prepare(Graphics g) {
      g.SmoothingMode = SmoothingMode.AntiAlias;
      g.PixelOffsetMode = PixelOffsetMode.HighQuality;
      g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
      g.InterpolationMode = InterpolationMode.HighQualityBicubic;
      g.ScaleTransform(Theme.Scale, Theme.Scale);
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 卡片
  // ───────────────────────────────────────────────────────────────────────────
  internal class Card : CanvasControl {
    public float Radius = 14f;
    public Color FillColor = Theme.Card;
    public Color BorderColor = Theme.CardBorder;

    public Card() { BackColor = Theme.Bg; }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(Theme.Bg);
      Theme.FillRound(g, FillColor, new RectangleF(0, 0, W, H), Radius);
      if (BorderColor.A > 0) Theme.StrokeRound(g, BorderColor, new RectangleF(0.5f, 0.5f, W - 1f, H - 1f), Radius, 1f);
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 按钮
  // ───────────────────────────────────────────────────────────────────────────
  internal enum ButtonKind { Primary, Secondary, Ghost, Danger }

  internal sealed class ModernButton : CanvasControl {
    public ButtonKind Kind = ButtonKind.Secondary;
    public bool Selected;
    public float Radius = 9f;
    public float FontPx = 13.5f;
    private bool _hover, _down;
    private Font _font;

    public ModernButton() {
      BackColor = Theme.Card;
      Cursor = Cursors.Hand;
      _font = Theme.FontPx(FontPx, FontStyle.Bold);
    }

    public void SetFontPx(float px, FontStyle style = FontStyle.Bold) {
      if (_font != null) _font.Dispose();
      FontPx = px;
      _font = Theme.FontPx(px, style);
      Invalidate();
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Enabled) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { if (_down) { _down = false; Invalidate(); } base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      var r = new RectangleF(0.5f, 0.5f, w - 1f, h - 1f);
      Color fill, border, fore;

      if (!Enabled) {
        fill = Theme.Mix(BackColor, Theme.Card, 0.6f);
        border = Theme.Mix(Theme.CardBorder, BackColor, 0.4f);
        fore = Theme.TextFaint;
      } else {
        switch (Kind) {
          case ButtonKind.Primary:
          case ButtonKind.Danger:
            fill = _down ? Theme.Mix(Theme.Accent, Color.Black, 0.18f) : (_hover ? Theme.AccentHi : Theme.Accent);
            border = Color.Transparent;
            fore = Color.White;
            break;
          case ButtonKind.Ghost:
            fill = _down ? Theme.CardHi : (_hover ? Theme.CardHi : Color.Transparent);
            border = Color.Transparent;
            fore = _hover ? Theme.Text : Theme.TextDim;
            break;
          default:
            if (Selected) {
              fill = Theme.AccentDim;
              border = Theme.Accent;
              fore = Theme.Text;
            } else {
              fill = _down ? Theme.Mix(Theme.CardHi, Color.Black, 0.15f) : (_hover ? Theme.Mix(Theme.CardHi, Color.White, 0.06f) : Theme.CardHi);
              border = Theme.CardBorder;
              fore = Theme.Text;
            }
            break;
        }
      }

      if (fill.A > 0) Theme.FillRound(g, fill, r, Radius);
      if (border.A > 0) Theme.StrokeRound(g, border, r, Radius, 1f);
      Theme.DrawText(g, Text, _font, fore, new RectangleF(8f, 0f, w - 16f, h), StringAlignment.Center, StringAlignment.Center);
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 开关
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class ToggleSwitch : CanvasControl {
    private bool _checked;
    public event EventHandler CheckedChanged;
    public Color OnColor = Theme.Accent;
    private bool _hover;
    private Font _font;

    public ToggleSwitch() {
      BackColor = Theme.Card;
      Cursor = Cursors.Hand;
      _font = Theme.FontPx(13f);
    }

    public bool Checked {
      get { return _checked; }
      set { if (_checked != value) { _checked = value; Invalidate(); } }
    }

    public void SetCheckedSilent(bool v) {
      if (_checked != v) { _checked = v; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e) {
      bool fire = e.Button == MouseButtons.Left && Enabled && ClientRectangle.Contains(e.Location);
      base.OnMouseUp(e);
      if (!fire) return;
      _checked = !_checked;
      Invalidate();
      var h = CheckedChanged;
      if (h != null) h(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float h = H;
      float trackW = 42f, trackH = 24f;
      float ty = (h - trackH) / 2f;
      Color track = !Enabled ? Theme.Mix(Theme.Track, BackColor, 0.4f) : (_checked ? OnColor : (_hover ? Theme.Mix(Theme.Track, Theme.Text, 0.12f) : Theme.Track));
      Theme.FillRound(g, track, new RectangleF(0, ty, trackW, trackH), trackH / 2f);
      float knob = 18f;
      float kx = _checked ? trackW - knob - 3f : 3f;
      Theme.FillCircle(g, Enabled ? Color.White : Theme.TextFaint, kx + knob / 2f, ty + trackH / 2f, knob / 2f);
      if (!string.IsNullOrEmpty(Text)) {
        Theme.DrawText(g, Text, _font, Enabled ? Theme.Text : Theme.TextFaint,
            new RectangleF(trackW + 10f, 0, W - trackW - 10f, h), StringAlignment.Near, StringAlignment.Center);
      }
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 滑块
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class ModernSlider : CanvasControl {
    private int _min = 0, _max = 100, _value = 0, _step = 1;
    private bool _dragging;
    private int _dragStart;
    private bool _hover;
    private Font _fontVal;
    public string Suffix = "";
    public Func<int, string> Formatter;
    public Color AccentColor = Theme.Accent;
    public bool ShowValue = true;
    public float ValueWidth = 82f;
    public event EventHandler ValueChanged;
    public event EventHandler DragCompleted;

    public ModernSlider() {
      BackColor = Theme.Card;
      Cursor = Cursors.Hand;
      _fontVal = Theme.FontPx(13f, FontStyle.Bold);
    }

    public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
    public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }
    public int Step { get { return _step; } set { _step = value; } }

    public int Value {
      get { return _value; }
      set {
        // A preset or other external update supersedes any pending drag.
        if (_dragging) { _dragging = false; Capture = false; }
        int v = Clamp(value);
        if (v != _value) { _value = v; Invalidate(); }
      }
    }

    public string ValueText {
      get {
        if (Formatter != null) return Formatter(_value);
        return _value + Suffix;
      }
    }

    private int Clamp(int v) {
      if (v < _min) v = _min;
      if (v > _max) v = _max;
      if (_step > 0) v = _min + (int)Math.Round((double)(v - _min) / _step) * _step;
      if (v > _max) v = _max;
      if (v < _min) v = _min;
      return v;
    }

    private float TrackWidth {
      get { return Math.Max(1f, W - (ShowValue ? ValueWidth : 0f)); }
    }

    private void SetFromX(float x) {
      float pad = 10f;
      float usable = Math.Max(1f, TrackWidth - pad * 2f);
      float ratio = (x - pad) / usable;
      if (ratio < 0f) ratio = 0f;
      if (ratio > 1f) ratio = 1f;
      int raw = _min + (int)Math.Round(ratio * (_max - _min));
      int nv = Clamp(raw);
      if (nv != _value) {
        _value = nv;
        Invalidate();
        var h = ValueChanged;
        if (h != null) h(this, EventArgs.Empty);
      }
    }

    protected override void OnMouseDown(MouseEventArgs e) {
      if (e.Button == MouseButtons.Left && Enabled) {
        _dragStart = _value;
        _dragging = true;
        Capture = true;
        SetFromX(e.X / Theme.Scale);
      }
      base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e) {
      if (_dragging) SetFromX(e.X / Theme.Scale);
      base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e) {
      if (_dragging && e.Button == MouseButtons.Left) {
        _dragging = false;
        Capture = false;
        var h = DragCompleted;
        if (h != null) h(this, EventArgs.Empty);
      }
      base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e) {
      if (_dragging && !Capture) {
        _dragging = false;
        Value = _dragStart;
      }
      base.OnMouseCaptureChanged(e);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnMouseWheel(MouseEventArgs e) {
      // Give the page a chance to scroll before changing or committing a value.
      var wheel = e as HandledMouseEventArgs ?? new HandledMouseEventArgs(e.Button, e.Clicks, e.X, e.Y, e.Delta);
      base.OnMouseWheel(wheel);
      if (wheel.Handled || !Enabled || _dragging || e.Delta == 0) return;
      int step = _step > 0 ? _step : Math.Max(1, (_max - _min) / 50);
      int nv = Clamp(_value + (e.Delta > 0 ? step : -step));
      if (nv != _value) {
        _value = nv;
        Invalidate();
        var h = ValueChanged;
        if (h != null) h(this, EventArgs.Empty);
        var d = DragCompleted;
        if (d != null) d(this, EventArgs.Empty);
      }
      wheel.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      float tw = TrackWidth;
      float cy = h / 2f;
      float trackH = 5f;
      float pad = 10f;
      float usable = Math.Max(1f, tw - pad * 2f);

      Color trackColor = Enabled ? Theme.Track : Theme.Mix(Theme.Track, BackColor, 0.5f);
      Color fillColor = Enabled ? AccentColor : Theme.Mix(AccentColor, BackColor, 0.55f);

      Theme.FillRound(g, trackColor, new RectangleF(pad, cy - trackH / 2f, usable, trackH), trackH / 2f);

      float ratio = _max > _min ? (float)(_value - _min) / (_max - _min) : 0f;
      if (ratio < 0f) ratio = 0f;
      if (ratio > 1f) ratio = 1f;
      float fillW = usable * ratio;
      if (fillW > 0.5f) Theme.FillRound(g, fillColor, new RectangleF(pad, cy - trackH / 2f, fillW, trackH), trackH / 2f);

      float kx = pad + fillW;
      float kr = _dragging || _hover ? 9.5f : 8.5f;
      Theme.FillCircle(g, Theme.A(Theme.Bg, 120), kx, cy + 0.5f, kr + 1.5f);
      Theme.FillCircle(g, Enabled ? Color.White : Theme.TextFaint, kx, cy, kr);
      if (Enabled) Theme.FillCircle(g, fillColor, kx, cy, kr - 4.2f);

      if (ShowValue) {
        Theme.DrawText(g, ValueText, _fontVal, Enabled ? Theme.Text : Theme.TextFaint,
            new RectangleF(tw, 0, w - tw, h), StringAlignment.Far, StringAlignment.Center);
      }
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 分段选择
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class SegmentedControl : CanvasControl {
    private string[] _items = new string[0];
    private int _selected = -1;
    private int _hoverIndex = -1;
    private Font _font;
    public Color AccentColor = Theme.Accent;
    public event EventHandler SelectedIndexChanged;

    public SegmentedControl() {
      BackColor = Theme.Card;
      Cursor = Cursors.Hand;
      _font = Theme.FontPx(12.5f, FontStyle.Bold);
    }

    public string[] Items {
      get { return _items; }
      set {
        _items = value ?? new string[0];
        if (_selected >= _items.Length) _selected = -1;
        Invalidate();
      }
    }

    public int SelectedIndex {
      get { return _selected; }
      set { if (_selected != value) { _selected = value; Invalidate(); } }
    }

    public void SetSelectedSilent(int index) {
      if (_selected != index) { _selected = index; Invalidate(); }
    }

    private int IndexFromX(float x) {
      if (_items.Length == 0) return -1;
      float itemW = W / _items.Length;
      int idx = (int)(x / itemW);
      if (idx < 0) idx = 0;
      if (idx >= _items.Length) idx = _items.Length - 1;
      return idx;
    }

    protected override void OnMouseMove(MouseEventArgs e) {
      int idx = IndexFromX(e.X / Theme.Scale);
      if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
      base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e) {
      if (e.Button == MouseButtons.Left && Enabled) {
        int idx = IndexFromX(e.X / Theme.Scale);
        if (idx >= 0 && idx != _selected) {
          _selected = idx;
          Invalidate();
          var h = SelectedIndexChanged;
          if (h != null) h(this, EventArgs.Empty);
        }
      }
      base.OnMouseDown(e);
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      Theme.FillRound(g, Enabled ? Theme.Input : Theme.Mix(Theme.Input, BackColor, 0.5f), new RectangleF(0, 0, w, h), 9f);
      if (_items.Length == 0) return;
      float itemW = w / _items.Length;
      for (int i = 0; i < _items.Length; i++) {
        var r = new RectangleF(i * itemW + 3f, 3f, itemW - 6f, h - 6f);
        bool sel = i == _selected;
        if (sel) {
          Theme.FillRound(g, Enabled ? AccentColor : Theme.Mix(AccentColor, Theme.Input, 0.6f), r, 7f);
        } else if (i == _hoverIndex && Enabled) {
          Theme.FillRound(g, Theme.CardHi, r, 7f);
        }
        Color fore = !Enabled ? Theme.TextFaint : (sel ? Color.White : (i == _hoverIndex ? Theme.Text : Theme.TextDim));
        Theme.DrawText(g, _items[i], _font, fore, r, StringAlignment.Center, StringAlignment.Center);
      }
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 侧边栏导航项
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class NavButton : CanvasControl {
    public IconKind Icon = IconKind.Dashboard;
    public bool Selected;
    public event EventHandler Activated;
    private bool _hover, _down;
    private Font _font, _fontSel;

    public NavButton() {
      BackColor = Theme.Sidebar;
      Cursor = Cursors.Hand;
      _font = Theme.FontPx(13.5f);
      _fontSel = Theme.FontPx(13.5f, FontStyle.Bold);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) {
      bool fire = _down && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
      _down = false;
      Invalidate();
      base.OnMouseUp(e);
      if (fire) {
        var h = Activated;
        if (h != null) h(this, EventArgs.Empty);
      }
    }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(Theme.Sidebar);
      float w = W, h = H;
      var r = new RectangleF(0, 2f, w, h - 4f);
      if (Selected) {
        Theme.FillRound(g, Theme.AccentDim, r, 10f);
        Theme.FillRound(g, Theme.Accent, new RectangleF(0f, h / 2f - 9f, 3f, 18f), 1.5f);
      } else if (_hover) {
        Theme.FillRound(g, Theme.CardHi, r, 10f);
      }
      var iconRect = new RectangleF(18f, (h - 19f) / 2f, 19f, 19f);
      Theme.DrawIcon(g, Icon, iconRect, Selected ? Theme.AccentHi : (_hover ? Theme.Text : Theme.TextDim));
      Theme.DrawText(g, Text, Selected ? _fontSel : _font, Selected ? Theme.Text : (_hover ? Theme.Text : Theme.TextDim),
          new RectangleF(50f, 0, w - 56f, h), StringAlignment.Near, StringAlignment.Center);
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 指标卡
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class MetricCard : CanvasControl {
    private string _title = "", _value = "--", _unit = "", _sub = "";
    private float _ratio = -1f;
    private Color _accent = Theme.Accent;
    private Font _fTitle, _fValue, _fUnit, _fSub;

    public MetricCard() {
      BackColor = Theme.Bg;
      _fTitle = Theme.FontPx(12.5f);
      _fValue = Theme.FontPx(32f, FontStyle.Bold);
      _fUnit = Theme.FontPx(13f);
      _fSub = Theme.FontPx(11.5f);
    }

    public string Title { get { return _title; } set { if (_title != value) { _title = value; Invalidate(); } } }
    public string Value { get { return _value; } set { if (_value != value) { _value = value; Invalidate(); } } }
    public string Unit { get { return _unit; } set { if (_unit != value) { _unit = value; Invalidate(); } } }
    public string Sub { get { return _sub; } set { if (_sub != value) { _sub = value; Invalidate(); } } }
    public float Ratio { get { return _ratio; } set { if (Math.Abs(_ratio - value) > 0.004f) { _ratio = value; Invalidate(); } } }
    public Color AccentColor { get { return _accent; } set { if (_accent != value) { _accent = value; Invalidate(); } } }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      Theme.FillRound(g, Theme.Card, new RectangleF(0, 0, w, h), 14f);
      Theme.StrokeRound(g, Theme.CardBorder, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 14f, 1f);

      // 左侧强调色条
      Theme.FillRound(g, _accent, new RectangleF(16f, 16f, 3f, 14f), 1.5f);
      Theme.DrawText(g, _title, _fTitle, Theme.TextDim, new RectangleF(26f, 12f, w - 42f, 22f), StringAlignment.Near, StringAlignment.Center);

      Theme.DrawText(g, _value, _fValue, Theme.Text, new RectangleF(16f, 36f, w - 32f, 40f), StringAlignment.Near, StringAlignment.Center);
      if (!string.IsNullOrEmpty(_unit)) {
        float vw = Theme.MeasureWidth(g, _value, _fValue);
        Theme.DrawText(g, _unit, _fUnit, Theme.TextDim, new RectangleF(16f + Math.Min(vw, w - 50f) + 4f, 44f, 60f, 26f), StringAlignment.Near, StringAlignment.Center);
      }
      Theme.DrawText(g, _sub, _fSub, Theme.TextFaint, new RectangleF(16f, 78f, w - 32f, 18f), StringAlignment.Near, StringAlignment.Center);

      if (_ratio >= 0f) {
        float barX = 16f, barW = w - 32f, barY = h - 16f, barH = 4f;
        Theme.FillRound(g, Theme.Track, new RectangleF(barX, barY, barW, barH), 2f);
        float rr = Math.Max(0f, Math.Min(1f, _ratio));
        if (rr > 0.01f) Theme.FillRound(g, _accent, new RectangleF(barX, barY, Math.Max(4f, barW * rr), barH), 2f);
      }
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 折线图
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class LineChart : CanvasControl {
    private sealed class SeriesData {
      public string Name;
      public Color Color;
      public float[] Values;
      public int Count;
    }

    private readonly List<SeriesData> _series = new List<SeriesData>();
    private Font _fAxis, _fLegend, _fLegendVal;
    public int Capacity = 90;
    public float FixedMax = 0f;
    public float Min = 0f;
    public string Unit = "";
    public bool ShowLegend = true;
    /// <summary>true 时按数据范围自动取整缩放（适合温度这类波动范围小的曲线）。</summary>
    public bool AutoRange = false;

    public LineChart() {
      BackColor = Theme.Bg;
      _fAxis = Theme.FontPx(10.5f);
      _fLegend = Theme.FontPx(12.5f);
      _fLegendVal = Theme.FontPx(12.5f, FontStyle.Bold);
    }

    public void AddSeries(string name, Color color) {
      _series.Add(new SeriesData { Name = name, Color = color, Values = new float[Capacity] });
    }

    public void Push(params float[] values) {
      for (int i = 0; i < _series.Count; i++) {
        var s = _series[i];
        float v = i < values.Length ? values[i] : float.NaN;
        if (s.Count < Capacity) {
          s.Values[s.Count++] = v;
        } else {
          Array.Copy(s.Values, 1, s.Values, 0, Capacity - 1);
          s.Values[Capacity - 1] = v;
        }
      }
      Invalidate();
    }

    public void Clear() {
      for (int i = 0; i < _series.Count; i++) _series[i].Count = 0;
      Invalidate();
    }

    private void GetRange(out float min, out float max) {
      min = Min;
      if (FixedMax > 0f) { max = FixedMax; return; }
      float m = float.MinValue, mn = float.MaxValue;
      bool any = false;
      for (int i = 0; i < _series.Count; i++) {
        var s = _series[i];
        for (int j = 0; j < s.Count; j++) {
          float v = s.Values[j];
          if (float.IsNaN(v)) continue;
          any = true;
          if (v > m) m = v;
          if (v < mn) mn = v;
        }
      }
      if (!any) { min = 0f; max = 100f; return; }
      if (AutoRange) {
        // 温度这类小范围波动：按数据范围取整，并留出上下边距，让变化更明显
        min = (float)Math.Floor((mn - 3f) / 10f) * 10f;
        if (min < 0f) min = 0f;
        max = (float)Math.Ceiling((m + 3f) / 10f) * 10f;
        if (max - min < 20f) max = min + 20f;
        return;
      }
      // 功耗：从 0 起，挑一个刚好容纳峰值的刻度
      float[] steps = { 20f, 40f, 50f, 60f, 80f, 100f, 150f, 200f, 250f, 300f, 400f, 500f };
      max = 500f;
      for (int i = 0; i < steps.Length; i++) {
        if (steps[i] >= m * 1.2f) { max = steps[i]; break; }
      }
      min = 0f;
    }

    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      Theme.FillRound(g, Theme.Card, new RectangleF(0, 0, w, h), 14f);
      Theme.StrokeRound(g, Theme.CardBorder, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 14f, 1f);

      float left = 42f, right = 14f, top = ShowLegend ? 38f : 14f, bottom = 16f;
      float pw = Math.Max(10f, w - left - right);
      float ph = Math.Max(10f, h - top - bottom);
      float min, max;
      GetRange(out min, out max);
      if (max <= min) max = min + 1f;
      if (min < 0f) min = 0f;

      // 图例
      if (ShowLegend) {
        float lx = left;
        for (int i = 0; i < _series.Count; i++) {
          var s = _series[i];
          Theme.FillCircle(g, s.Color, lx + 5f, 19f, 5f);
          string name = s.Name;
          Theme.DrawText(g, name, _fLegend, Theme.TextDim, new RectangleF(lx + 16f, 6f, 120f, 26f), StringAlignment.Near, StringAlignment.Center);
          float nw = Theme.MeasureWidth(g, name, _fLegend);
          string val = "--";
          if (s.Count > 0) {
            float cur = s.Values[s.Count - 1];
            if (!float.IsNaN(cur)) val = cur.ToString("0") + Unit;
          }
          Theme.DrawText(g, val, _fLegendVal, s.Color, new RectangleF(lx + 20f + nw, 6f, 80f, 26f), StringAlignment.Near, StringAlignment.Center);
          lx += 20f + nw + Theme.MeasureWidth(g, val, _fLegendVal) + 24f;
        }
      }

      // 网格 + Y 轴标签
      using (var gridPen = new Pen(Theme.A(Theme.CardBorder, 150), 1f))
      using (var axisBrush = new SolidBrush(Theme.TextFaint)) {
        for (int i = 0; i <= 4; i++) {
          float y = top + ph - ph * i / 4f;
          g.DrawLine(gridPen, left, y, left + pw, y);
          float v = min + (max - min) * i / 4f;
          string label = v.ToString("0");
          Theme.DrawText(g, label, _fAxis, Theme.TextFaint, new RectangleF(0, y - 8f, left - 6f, 16f), StringAlignment.Far, StringAlignment.Center);
        }
      }

      // 折线
      bool anyData = false;
      for (int si = 0; si < _series.Count; si++) {
        var s = _series[si];
        if (s.Count < 2) { if (s.Count == 1 && !float.IsNaN(s.Values[0])) anyData = true; continue; }
        using (var path = new GraphicsPath())
        using (var fill = new GraphicsPath())
        using (var pen = new Pen(s.Color, 3.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) {
          bool started = false;
          float lastX = 0f, lastY = 0f;
          float firstX = 0f, firstY = 0f;
          for (int j = 0; j < s.Count; j++) {
            float v = s.Values[j];
            if (float.IsNaN(v)) { started = false; continue; }
            float x = left + pw * (Capacity - s.Count + j) / (float)(Capacity - 1);
            float y = top + ph - ph * (v - min) / (max - min);
            if (y < top) y = top;
            if (y > top + ph) y = top + ph;
            if (!started) {
              path.StartFigure(); fill.StartFigure();
              fill.AddLine(x, top + ph, x, y);
              firstX = x; firstY = y;
              started = true;
            } else {
              path.AddLine(lastX, lastY, x, y);
              fill.AddLine(lastX, lastY, x, y);
            }
            lastX = x; lastY = y;
            anyData = true;
          }
          if (started) {
            fill.AddLine(lastX, lastY, lastX, top + ph);
            fill.CloseFigure();
            using (var brush = new SolidBrush(Theme.A(s.Color, 30))) g.FillPath(brush, fill);
          }
          g.DrawPath(pen, path);
          if (started) {
            Theme.FillCircle(g, s.Color, lastX, lastY, 4.6f);
            Theme.FillCircle(g, Theme.Card, lastX, lastY, 2.0f);
          }
        }
      }

      if (!anyData) {
        Theme.DrawText(g, Strings.MonitorPrepareLabel, _fLegend, Theme.TextFaint, new RectangleF(left, top, pw, ph), StringAlignment.Center, StringAlignment.Center);
      }
    }
  }

  // ───────────────────────────────────────────────────────────────────────────
  // 颜色色块
  // ───────────────────────────────────────────────────────────────────────────
  internal sealed class ColorSwatch : CanvasControl {
    public Color SwatchColor = Color.Black;
    private bool _hover;

    public ColorSwatch() {
      BackColor = Theme.Card;
      Cursor = Cursors.Hand;
    }

    public void SetColorSilent(Color c) {
      if (SwatchColor != c) { SwatchColor = c; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
      var g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;
      var r = new RectangleF(1f, 1f, w - 2f, h - 2f);
      Theme.FillRound(g, SwatchColor, r, 9f);
      Color border = _hover ? Theme.Text : Theme.CardBorder;
      Theme.StrokeRound(g, border, r, 9f, _hover ? 2f : 1f);
    }
  }

}

namespace OmenSuperHub {
  // ───────────────────────────────────────────────────────────────────────────
  // 可滚动页面基类
  // ───────────────────────────────────────────────────────────────────────────
  internal class ScrollPage : UserControl {
    protected readonly Panel Content;
    private int _contentHeight;
    private int _scrollY;
    private const int ScrollbarArea = 10;
    private const float ThumbWidth = 5f;
    private const float ThumbMinHeight = 40f;
    private bool _thumbDragging;
    private float _dragStartY;      // 按下时鼠标逻辑 Y（未缩放）
    private float _dragStartThumbTop; // 按下时滑块顶部逻辑 Y
    private int _dragStartScroll;

    public ScrollPage() {
      SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
               ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
      BackColor = Theme.Bg;
      Content = new Panel();
      Content.BackColor = Theme.Bg;
      Content.Location = new Point(0, 0);
      Controls.Add(Content);
      MouseWheel += OnWheel;
      Content.MouseWheel += OnWheel;
      MouseDown += OnScrollbarMouseDown;
      MouseMove += OnScrollbarMouseMove;
      MouseUp += OnScrollbarMouseUp;
      MouseLeave += (s, e) => { if (!_thumbDragging) Cursor = Cursors.Default; };
    }

    public int ViewWidth { get { return Math.Max(100, (int)Math.Round(ClientSize.Width / Theme.Scale) - ScrollbarArea); } }
    public int ViewHeight { get { return (int)Math.Round(ClientSize.Height / Theme.Scale); } }

    protected bool LayoutReady;

    protected void SetContentHeight(int h) {
      _contentHeight = h;
      Content.Height = Theme.S(h);
      Content.Width = ClientSize.Width - Theme.S(ScrollbarArea);
      ClampScroll();
      ApplyScroll();
    }

    private int MaxScroll { get { return Math.Max(0, _contentHeight - ViewHeight); } }

    private void ClampScroll() {
      int max = MaxScroll;
      if (_scrollY > max) _scrollY = max;
      if (_scrollY < 0) _scrollY = 0;
    }

    private void ApplyScroll() {
      Content.Top = -Theme.S(_scrollY);
      Invalidate();
    }

    protected virtual bool ScrollOverSliders => false;

    private void OnWheel(object sender, MouseEventArgs e) {
      // Keep the slider inert even when the page fits or has reached a scroll limit.
      if (sender is ModernSlider && e is HandledMouseEventArgs wheel) wheel.Handled = true;
      int max = MaxScroll;
      if (max <= 0) return;
      _scrollY -= Math.Sign(e.Delta) * 70;
      ClampScroll();
      ApplyScroll();
    }

    // ── 侧边滚动条交互 ─────────────────────────────────────────────────────
    // e.Location 是实际像素；滚动条几何用逻辑坐标（未乘缩放），比较时统一换算。
    private float ViewW { get { return ClientSize.Width / Theme.Scale; } }
    private float ViewH { get { return ClientSize.Height / Theme.Scale; } }
    private float ThumbHeight { get { return Math.Max(ThumbMinHeight, ViewH * ViewH / Math.Max(1f, _contentHeight)); } }
    private float ThumbTop {
      get {
        int max = MaxScroll;
        return max <= 0 ? 0 : (ViewH - ThumbHeight) * (_scrollY / (float)max);
      }
    }
    // 滚动条热区：右侧 ScrollbarArea 宽度，从 x = ViewW - ScrollbarArea 起
    private bool IsInScrollbar(float lx) { return lx >= ViewW - ScrollbarArea && lx <= ViewW; }

    private void OnScrollbarMouseDown(object sender, MouseEventArgs e) {
      int max = MaxScroll;
      if (max <= 0 || e.Button != MouseButtons.Left) return;
      float lx = e.Location.X / Theme.Scale;
      float ly = e.Location.Y / Theme.Scale;
      if (!IsInScrollbar(lx)) return;

      float thumbTop = ThumbTop, thumbH = ThumbHeight;
      if (ly >= thumbTop && ly <= thumbTop + thumbH) {
        // 命中滑块：记录按下位置、滑块顶部与当前滚动值
        _thumbDragging = true;
        _dragStartY = ly;
        _dragStartThumbTop = thumbTop;
        _dragStartScroll = _scrollY;
        Capture = true;
        Cursor = Cursors.Hand;
      } else {
        // 点击轨道：按点击位置跳转一页
        int dir = ly < thumbTop ? -1 : 1;
        _scrollY += dir * (int)Math.Max(1, ViewH - thumbH);
        ClampScroll();
        ApplyScroll();
      }
    }

    private void OnScrollbarMouseMove(object sender, MouseEventArgs e) {
      int max = MaxScroll;
      float lx = e.Location.X / Theme.Scale;
      float ly = e.Location.Y / Theme.Scale;
      if (_thumbDragging) {
        float trackSpan = Math.Max(1f, ViewH - ThumbHeight);
        float newThumbTop = _dragStartThumbTop + (ly - _dragStartY);
        _scrollY = (int)Math.Round(newThumbTop / trackSpan * max);
        ClampScroll();
        ApplyScroll();
      } else if (max > 0) {
        Cursor = IsInScrollbar(lx) ? Cursors.Hand : Cursors.Default;
      }
    }

    private void OnScrollbarMouseUp(object sender, MouseEventArgs e) {
      if (e.Button != MouseButtons.Left || !_thumbDragging) return;
      _thumbDragging = false;
      Capture = false;
      Cursor = Cursors.Default;
    }

    public void HookWheel() {
      HookWheelRecursive(Content);
    }

    private void HookWheelRecursive(Control root) {
      foreach (Control c in root.Controls) {
        if (!(c is ModernSlider) || ScrollOverSliders) c.MouseWheel += OnWheel;
        if (c.HasChildren) HookWheelRecursive(c);
      }
    }

    public void ResetScroll() {
      _scrollY = 0;
      ApplyScroll();
    }

    public void ScrollToBottom() {
      _scrollY = MaxScroll;
      ApplyScroll();
    }

    protected override void OnResize(EventArgs e) {
      base.OnResize(e);
      Content.Width = ClientSize.Width - Theme.S(ScrollbarArea);
      ClampScroll();
      ApplyScroll();
      if (LayoutReady) Relayout();
    }

    protected virtual void Relayout() { }

    protected override void OnPaint(PaintEventArgs e) {
      base.OnPaint(e);
      int max = MaxScroll;
      if (max > 0) {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(Theme.Scale, Theme.Scale);
        float w = ClientSize.Width / Theme.Scale;
        // 拖动时高亮滑块
        Color thumbColor = _thumbDragging ? Color.FromArgb(120, 130, 160) : Color.FromArgb(78, 84, 104);
        Theme.FillRound(g, thumbColor, new RectangleF(w - 8f, ThumbTop, ThumbWidth, ThumbHeight), 2.5f);
      }
    }
  }

  internal abstract class PageBase : ScrollPage {
    protected readonly Program.MainForm Host;
    protected const int PadX = 28;

    protected PageBase(Program.MainForm host) {
      Host = host;
      Dock = DockStyle.None;
      BackColor = Theme.Bg;
    }

    public abstract string PageTitle { get; }
    public abstract string PageSubtitle { get; }
    public virtual void Build() { }
    public virtual void RefreshData() { }
    public virtual void OnActivated() { }
    public virtual void SyncFromState() { }

    public bool IsBuilt { get { return LayoutReady; } }
    private bool _helpAttached;

    protected override void OnVisibleChanged(EventArgs e) {
      base.OnVisibleChanged(e);
      // Label.Visible includes the visibility of every ancestor, including the form.
      if (Visible && IsBuilt && !_helpAttached) {
        _helpAttached = true;
        GuiHelp.Attach(this);
      }
    }

    public void EnsureBuilt() {
      if (IsBuilt) return;
      Build();
      HookWheel();
      LayoutReady = true;
      Relayout();
    }
  }
}
