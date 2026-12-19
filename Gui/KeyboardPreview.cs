using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OmenSuperHub.Gui {
  /// <summary>
  /// 键盘 / 灯条灯效实时预览：根据当前分区颜色、亮度与动画效果逐帧绘制。
  /// </summary>
  internal sealed class KeyboardPreview : CanvasControl {
    public Color[] ZoneColors = { Color.FromArgb(255, 0, 0), Color.FromArgb(255, 0, 0), Color.FromArgb(255, 0, 0), Color.FromArgb(255, 0, 0) };
    public int Brightness = 100;
    public int Effect = 0;        // 0 = 静态颜色；2/3/4/6/7/8/9/10/11 = 动画效果
    public int Speed = 1;         // 0 慢 / 1 中 / 2 快
    public int Direction = 0;     // 0 左 / 1 右
    public int ThemeId = 0;       // 0 银河 / 1 火山 / 2 丛林 / 3 海洋 / 4 自定义
    public bool ShowKeyboard = true;
    public bool ShowLightBar = false;
    public bool UseFourZones = true;

    private DateTime _start = DateTime.UtcNow;
    private Font _fTitle, _fHint;

    private static readonly float[][] Rows = {
      new[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 2f },
      new[] { 1.5f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1.5f },
      new[] { 1.75f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 2.25f },
      new[] { 2.25f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 2.75f },
      new[] { 1.25f, 1.25f, 1.25f, 5f, 1.25f, 1.25f, 1.25f, 1.25f, 1.25f },
    };
    private const float RowUnits = 15f;

    private static readonly Color KeyCap = Color.FromArgb(24, 26, 34);
    private static readonly Color CaseColor = Color.FromArgb(13, 14, 19);

    public KeyboardPreview() {
      BackColor = Theme.Card;
      _fTitle = Theme.FontPx(12.5f);
      _fHint = Theme.FontPx(11f);
    }

    public void Restart() { _start = DateTime.UtcNow; }

    private static float SpeedFactor(int speed) {
      return speed == 0 ? 0.55f : (speed == 2 ? 1.8f : 1f);
    }

    private static float Hash(int a, int b) {
      unchecked {
        uint h = (uint)(a * 374761393 + b * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / (float)0x1000000;
      }
    }

    private static Color Hsv(float h, float s, float v) {
      h = h % 360f;
      if (h < 0f) h += 360f;
      float c = v * s;
      float x = c * (1f - Math.Abs((h / 60f) % 2f - 1f));
      float m = v - c;
      float r, g, b;
      if (h < 60f) { r = c; g = x; b = 0f; }
      else if (h < 120f) { r = x; g = c; b = 0f; }
      else if (h < 180f) { r = 0f; g = c; b = x; }
      else if (h < 240f) { r = 0f; g = x; b = c; }
      else if (h < 300f) { r = x; g = 0f; b = c; }
      else { r = c; g = 0f; b = x; }
      return Color.FromArgb((int)((r + m) * 255f), (int)((g + m) * 255f), (int)((b + m) * 255f));
    }

    private Color ThemeColor() {
      switch (ThemeId) {
        case 0: return Color.FromArgb(120, 96, 255);   // 银河
        case 1: return Color.FromArgb(255, 92, 48);    // 火山
        case 2: return Color.FromArgb(64, 200, 110);   // 丛林
        case 3: return Color.FromArgb(52, 140, 255);   // 海洋
        default: return ZoneColors[0];
      }
    }

    /// <summary>计算某个键在时间 t 时的发光颜色（已含亮度）。</summary>
    private Color ComputeGlow(float t, float nx, float ny, int zone, int keyIndex) {
      float bright = Math.Min(1f, Math.Max(0f, Brightness / 100f));
      if (bright <= 0.001f) return CaseColor;

      Color baseCol = ThemeId == 4 ? ZoneColors[zone] : ThemeColor();
      float glow = 1f;
      float sf = SpeedFactor(Speed);
      float dir = Direction == 0 ? 1f : -1f;

      switch (Effect) {
        case 2: { // 色彩循环
            float hue = (t * 60f * sf * dir + nx * 120f) % 360f;
            baseCol = Hsv(hue, 1f, 1f);
            glow = 1f;
            break;
          }
        case 3: { // 星光
            float ph = Hash(keyIndex, 11) * 6.283f;
            float v = (float)Math.Sin(t * 2.6f * sf + ph * 3f);
            glow = v > 0.55f ? 0.55f + (v - 0.55f) * 1.4f : 0.16f;
            if (v > 0.55f) baseCol = Color.FromArgb(235, 240, 255);
            break;
          }
        case 4: { // 呼吸
            glow = 0.28f + 0.72f * (0.5f + 0.5f * (float)Math.Sin(t * 2.1f * sf));
            break;
          }
        case 6: { // 波浪
            float p = Direction == 0 ? nx : 1f - nx;
            glow = 0.22f + 0.78f * (0.5f + 0.5f * (float)Math.Sin(t * 3.2f * sf - p * 9.5f));
            break;
          }
        case 7: { // 雨滴
            float phase = ny * 0.55f + nx * 0.35f + t * 0.9f * sf;
            phase -= (float)Math.Floor(phase);
            glow = phase < 0.2f ? 1f - phase / 0.2f * 0.9f : 0.1f;
            break;
          }
        case 8: { // 音频脉冲
            float a = 0.5f + 0.5f * (float)Math.Sin(t * 9f * sf + keyIndex * 1.31f);
            float b = 0.55f + 0.45f * Hash(keyIndex, (int)(t * 7f));
            glow = 0.18f + 0.82f * a * b;
            break;
          }
        case 9: { // 五彩纸屑
            int slot = (int)(t * 2.6f * sf);
            float r = Hash(keyIndex * 7 + 3, slot);
            if (r > 0.55f) {
              glow = 0.75f + 0.25f * Hash(keyIndex, slot + 5);
              baseCol = Hsv(Hash(keyIndex, slot + 17) * 360f, 0.95f, 1f);
            } else {
              glow = 0.14f;
            }
            break;
          }
        case 10: { // 太阳
            float dx = nx - 0.5f, dy = ny - 0.55f;
            float d = (float)Math.Sqrt(dx * dx + dy * dy * 1.6f);
            glow = Math.Max(0.06f, 1f - d * 1.7f);
            baseCol = ThemeId == 4 ? ZoneColors[zone] : Color.FromArgb(255, 196, 96);
            break;
          }
        case 11: { // 滑动
            float p = Direction == 0 ? nx : 1f - nx;
            float pos = ((t * 0.55f * sf) % 1.25f) - 0.12f;
            float band = Math.Max(0f, 1f - Math.Abs(p - pos) * 6.5f);
            glow = 0.12f + 0.88f * band;
            break;
          }
        default: // 静态
          glow = 1f;
          break;
      }

      float k = Math.Min(1f, Math.Max(0f, glow * bright));
      return Theme.Mix(KeyCap, baseCol, k * 0.92f);
    }

    protected override void OnPaint(PaintEventArgs e) {
      Graphics g = e.Graphics;
      Prepare(g);
      g.Clear(BackColor);
      float w = W, h = H;

      Theme.FillRound(g, Theme.Card, new RectangleF(0, 0, w, h), 14f);
      Theme.StrokeRound(g, Theme.CardBorder, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 14f, 1f);

      Theme.DrawText(g, Strings.LightPreviewTitle, _fTitle, Theme.TextDim, new RectangleF(18f, 10f, 200f, 22f), StringAlignment.Near, StringAlignment.Center);
      Theme.DrawText(g, Strings.LightPreviewHint, _fHint, Theme.TextFaint, new RectangleF(w - 258f, 10f, 240f, 22f), StringAlignment.Far, StringAlignment.Center);

      float t = (float)(DateTime.UtcNow - _start).TotalSeconds;
      float areaTop = 38f;
      float areaH = h - areaTop - 14f;
      float barH = ShowLightBar ? 10f : 0f;
      float barGap = ShowLightBar ? 10f : 0f;

      float kbW = Math.Min(w - 40f, 760f);
      float kbX = (w - kbW) / 2f;
      float kbY = areaTop;
      float kbH = areaH;

      if (ShowLightBar) {
        // 灯条
        Color barCol = Theme.Mix(KeyCap, ThemeId == 4 ? ZoneColors[0] : ThemeColor(), Math.Min(1f, Brightness / 100f) * 0.92f);
        Theme.FillRound(g, barCol, new RectangleF(kbX, kbY, kbW, barH), 5f);
        Theme.StrokeRound(g, Theme.CardBorder, new RectangleF(kbX, kbY, kbW, barH), 5f, 1f);
        kbY += barH + barGap;
        kbH -= barH + barGap;
      }

      if (ShowKeyboard) {
        // 键盘底壳
        Theme.FillRound(g, CaseColor, new RectangleF(kbX, kbY, kbW, kbH), 12f);
        Theme.StrokeRound(g, Theme.CardBorder, new RectangleF(kbX + 0.5f, kbY + 0.5f, kbW - 1f, kbH - 1f), 12f, 1f);

        float innerPad = 12f;
        float rowGap = 3.5f;
        float colGap = 3.5f;
        float innerW = kbW - innerPad * 2f;
        float innerH = kbH - innerPad * 2f;
        float keyH = (innerH - rowGap * (Rows.Length - 1)) / Rows.Length;
        float unit = innerW / RowUnits;

        int keyIndex = 0;
        for (int r = 0; r < Rows.Length; r++) {
          float y = kbY + innerPad + r * (keyH + rowGap);
          float x = kbX + innerPad;
          float ny = (r + 0.5f) / Rows.Length;
          for (int k = 0; k < Rows[r].Length; k++) {
            float kw = Rows[r][k] * unit - colGap;
            float nx = (x - kbX) / kbW;
            int zone = UseFourZones ? Math.Min(3, Math.Max(0, (int)(nx * 4f))) : 0;
            Color c = ComputeGlow(t, nx, ny, zone, keyIndex);
            var keyRect = new RectangleF(x, y, kw, keyH);
            Theme.FillRound(g, c, keyRect, 4f);
            // 键帽高光边
            using (var pen = new Pen(Theme.A(Color.White, 18), 1f)) {
              using (var path = Theme.RoundRect(new RectangleF(x + 0.5f, y + 0.5f, kw - 1f, keyH - 1f), 4f)) g.DrawPath(pen, path);
            }
            x += Rows[r][k] * unit;
            keyIndex++;
          }
        }
      }
    }
  }
}
