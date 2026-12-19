using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OmenSuperHub {
  public partial class FloatingForm : Form {
    private const int ContentPadding = 10;
    private const int ScreenMargin = 10;

    private PictureBox displayPictureBox;

    // ── 拖动支持 ───────────────────────────────────────────────────────────
    public enum DragMode { Direct, Alt, Switch }
    private DragMode _dragMode;
    private bool _switchDragEnabled;      // switch 模式下由用户开启的可拖状态
    private bool _dragging;
    private Point _dragStartMouse;        // 屏幕坐标
    private Point _dragStartForm;
    private readonly string _anchorLoc;
    private readonly Screen _anchorScreen;
    /// <summary>拖动结束时回调，参数为最终屏幕坐标，供宿主持久化。</summary>
    public Action<Point> PositionChanged;
    /// <summary>切换可拖状态时回调，供宿主刷新“穿透/可点”窗口样式。</summary>
    internal Action<bool> DragStateChanged;

    private sealed class DisplayLine {
      public string Title;
      public string Value;
      public float TitleWidth;
      public float ValueWidth;
    }

    public FloatingForm(string text, int textSize, string loc, Screen screen,
                        DragMode dragMode, Point? customPos, Action<Point> positionChanged) {
      this.FormBorderStyle = FormBorderStyle.None;
      this.TopMost = true;
      this.ShowInTaskbar = false;
      this.StartPosition = FormStartPosition.Manual;

      _anchorLoc = loc;
      _anchorScreen = screen;
      _dragMode = dragMode;
      PositionChanged = positionChanged;

      displayPictureBox = new PictureBox();
      displayPictureBox.BackColor = Color.Transparent;
      displayPictureBox.SizeMode = PictureBoxSizeMode.AutoSize;
      this.Controls.Add(displayPictureBox);
      this.HandleCreated += (s, e) => RenderCurrentImage();

      ApplySupersampling(text, textSize, screen);
      AdjustFormSize();
      if (customPos.HasValue)
        SetCustomPosition(customPos.Value, screen);
      else
        SetAnchoredPosition(loc, screen);

      ApplyDragStyle();
      WireDragEvents();
    }

    /// <summary>当前是否应接收鼠标（可拖）：direct 恒可拖；switch 看开关；alt 靠全局钩子，窗口本身始终穿透。</summary>
    private bool IsMouseInteractive {
      get {
        if (_dragMode == DragMode.Direct) return true;
        if (_dragMode == DragMode.Switch) return _switchDragEnabled;
        return false; // Alt 模式窗口保持穿透，由全局钩子驱动
      }
    }

    private void ApplySupersampling(string text, int textSize, Screen screen) {
      if (string.IsNullOrEmpty(text) || textSize <= 0)
        return;

      var workingArea = (screen ?? Screen.PrimaryScreen).WorkingArea;
      int maxBitmapWidth = Math.Max(1, workingArea.Width - ScreenMargin * 2);
      float maxContentWidth = Math.Max(1, maxBitmapWidth - ContentPadding * 2);
      Bitmap newBitmap = null;

      try {
        using (var measureBitmap = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
        using (var measureGraphics = Graphics.FromImage(measureBitmap))
        using (var font = new Font("Calibri", textSize, FontStyle.Bold, GraphicsUnit.World))
        using (var format = CreateTextFormat()) {
          var lines = BuildDisplayLines(text, font, measureGraphics, format, maxContentWidth);
          float lineHeight = (float)Math.Ceiling(font.GetHeight(measureGraphics));
          float widestLine = 1;
          foreach (var line in lines)
            widestLine = Math.Max(widestLine, line.TitleWidth + line.ValueWidth);

          int bitmapWidth = Math.Min(maxBitmapWidth,
            Math.Max(1, (int)Math.Ceiling(widestLine) + ContentPadding * 2));
          int bitmapHeight = Math.Max(1,
            (int)Math.Ceiling(lineHeight * lines.Count) + ContentPadding * 2);

          newBitmap = new Bitmap(bitmapWidth, bitmapHeight, PixelFormat.Format32bppArgb);
          using (Graphics graphics = Graphics.FromImage(newBitmap)) {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // graphics.Clear(Color.FromArgb(180, 0, 0, 0));
            //透明
            graphics.Clear(Color.Transparent);

            float y = ContentPadding;
            using (Brush valueBrush = new SolidBrush(Color.FromArgb(255, 128, 0))) {
              foreach (var line in lines) {
                float x = ContentPadding;
                if (!string.IsNullOrEmpty(line.Title)) {
                  string titleKey = line.Title.TrimEnd(':').Trim();
                  using (Brush titleBrush = new SolidBrush(GetColorForTitle(titleKey)))
                    graphics.DrawString(line.Title, font, titleBrush, new PointF(x, y), format);
                  x += line.TitleWidth;
                }

                graphics.DrawString(line.Value, font, valueBrush, new PointF(x, y), format);
                y += lineHeight;
              }
            }
          }
        }
      } catch (ArgumentException ex) {
        newBitmap?.Dispose();
        System.Diagnostics.Debug.WriteLine($"Bitmap 创建失败: {ex.Message}");
        return;
      }

      var oldImage = displayPictureBox.Image;
      displayPictureBox.Image = newBitmap;
      displayPictureBox.Size = newBitmap.Size;
      oldImage?.Dispose();
    }

    private static StringFormat CreateTextFormat() {
      var format = (StringFormat)StringFormat.GenericTypographic.Clone();
      format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
      return format;
    }

    private static float MeasureText(Graphics graphics, string text, Font font, StringFormat format) {
      if (string.IsNullOrEmpty(text)) return 0;
      return graphics.MeasureString(text, font, int.MaxValue, format).Width;
    }

    private static List<DisplayLine> BuildDisplayLines(string text, Font font,
        Graphics graphics, StringFormat format, float maxContentWidth) {
      var result = new List<DisplayLine>();
      string[] sourceLines = text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

      foreach (string sourceLine in sourceLines) {
        int separatorIndex = sourceLine.IndexOf(':');
        string title = separatorIndex >= 0 ? sourceLine.Substring(0, separatorIndex).Trim() + ":" : "";
        string value = separatorIndex >= 0 ? sourceLine.Substring(separatorIndex + 1).Trim() : sourceLine.Trim();
        string valuePrefix = title.Length > 0 ? " " : "";
        float titleWidth = MeasureText(graphics, title, font, format);
        string[] segments = value.Split(new[] { ',' }, StringSplitOptions.None);
        string current = "";
        bool firstOutputLine = true;

        for (int i = 0; i < segments.Length; i++) {
          string segment = segments[i].Trim();
          if (i < segments.Length - 1) segment += ",";
          string candidate = current.Length == 0 ? segment : current + " " + segment;
          float prefixWidth = firstOutputLine ? titleWidth : 0;
          float candidateWidth = MeasureText(graphics, valuePrefix + candidate, font, format);

          if (current.Length > 0 && prefixWidth + candidateWidth > maxContentWidth) {
            AddDisplayLine(result, firstOutputLine ? title : "", valuePrefix + current,
              font, graphics, format);
            firstOutputLine = false;
            valuePrefix = "";
            current = segment;
          } else {
            current = candidate;
          }
        }

        AddDisplayLine(result, firstOutputLine ? title : "", valuePrefix + current,
          font, graphics, format);
      }

      if (result.Count == 0)
        AddDisplayLine(result, "", " ", font, graphics, format);
      return result;
    }

    private static void AddDisplayLine(List<DisplayLine> lines, string title, string value,
        Font font, Graphics graphics, StringFormat format) {
      lines.Add(new DisplayLine {
        Title = title,
        Value = value,
        TitleWidth = MeasureText(graphics, title, font, format),
        ValueWidth = MeasureText(graphics, value, font, format)
      });
    }

    private Color GetColorForTitle(string title) {
      switch (title) {
        case "CPU": return Color.FromArgb(0, 128, 192);
        case "GPU": return Color.FromArgb(0, 128, 192);
        case "Fan": return Color.FromArgb(0, 128, 64);
        default:    return Color.FromArgb(0, 128, 192);
      }
    }

    public void SetText(string text, int textSize, string loc, Screen screen = null) {
      if (InvokeRequired) {
        BeginInvoke(new Action(() => SetText(text, textSize, loc, screen)));
        return;
      }
      if (textSize <= 0) return;
      ApplySupersampling(text, textSize, screen);
      var oldSize = this.Size;
      AdjustFormSize();
      // 拖动到自定义位置后，刷新文字不再把它拉回锚点；仅在锚点模式下重新定位。
      if (loc == "custom") {
        ClampToScreen(screen ?? _anchorScreen ?? Screen.PrimaryScreen);
      } else {
        SetAnchoredPosition(loc, screen);
      }
      RenderCurrentImage();
    }

    private void AdjustFormSize() {
      this.Size = displayPictureBox.Size;
      displayPictureBox.Location = Point.Empty;
    }

    protected override void OnMove(EventArgs e) {
      base.OnMove(e);
      if (displayPictureBox.Image is Bitmap bmp && IsHandleCreated)
        RenderLayered(bmp);
    }

    protected override CreateParams CreateParams {
      get {
        CreateParams cp = base.CreateParams;
        cp.ExStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE;
        // 仅当窗口应接收鼠标时才去掉穿透；Alt 模式窗口始终穿透，靠全局钩子驱动
        if (!IsMouseInteractive) cp.ExStyle |= WS_EX_TRANSPARENT;
        return cp;
      }
    }

    /// <summary>运行时切换鼠标穿透样式（CreateParams 只在句柄创建时生效，之后要用 SetWindowLong）。</summary>
    private void ApplyDragStyle() {
      if (!IsHandleCreated) return;
      IntPtr hwnd = this.Handle;
      int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
      if (IsMouseInteractive)
        exStyle &= ~WS_EX_TRANSPARENT;
      else
        exStyle |= WS_EX_TRANSPARENT;
      SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
      DragStateChanged?.Invoke(IsMouseInteractive);
    }

    /// <summary>由宿主在 switch 模式切换“允许拖动”开关时调用。</summary>
    public void SetSwitchDragEnabled(bool enabled) {
      if (_dragMode != DragMode.Switch) return;
      _switchDragEnabled = enabled;
      if (!enabled && _dragging) _dragging = false;
      ApplyDragStyle();
    }

    /// <summary>由宿主切换拖动模式（构造后变更）。</summary>
    public void SetDragMode(DragMode mode) {
      _dragMode = mode;
      _switchDragEnabled = false;
      _dragging = false;
      if (mode == DragMode.Alt) InstallAltHook(); else UninstallAltHook();
      ApplyDragStyle();
    }

    // ── Alt 模式：低级鼠标钩子 ──────────────────────────────────────────────
    private IntPtr _altHookHandle = IntPtr.Zero;
    private NativeCallBack _altHookProc;
    private delegate IntPtr NativeCallBack(int nCode, IntPtr wParam, IntPtr lParam);

    private void InstallAltHook() {
      if (_altHookHandle != IntPtr.Zero) return;
      _altHookProc = AltHookProc; // 保持委托存活
      _altHookHandle = SetWindowsHookEx(WH_MOUSE_LL, _altHookProc, IntPtr.Zero, 0);
    }

    private void UninstallAltHook() {
      if (_altHookHandle == IntPtr.Zero) return;
      UnhookWindowsHookEx(_altHookHandle);
      _altHookHandle = IntPtr.Zero;
      _altHookProc = null;
    }

    private IntPtr AltHookProc(int nCode, IntPtr wParam, IntPtr lParam) {
      if (nCode >= 0 && _dragMode == DragMode.Alt && IsHandleCreated &&
          (GetAsyncKeyState(VK_MENU) & 0x8000) != 0) {
        int msg = wParam.ToInt32();
        int x = Marshal.ReadInt32(lParam, 0);
        int y = Marshal.ReadInt32(lParam, 4);
        var pos = new Point(x, y);

        if (msg == WM_LBUTTONDOWN && IsCursorInWindow(pos)) {
          _dragging = true;
          _dragStartMouse = pos;
          _dragStartForm = GetWindowLocation();
          _lastAltDragPos = _dragStartForm;
        } else if (msg == WM_MOUSEMOVE && _dragging) {
          var wa = (_anchorScreen ?? Screen.PrimaryScreen).WorkingArea;
          int nx = Clamp(_dragStartForm.X + x - _dragStartMouse.X, wa.Left, wa.Right - this.Width);
          int ny = Clamp(_dragStartForm.Y + y - _dragStartMouse.Y, wa.Top, wa.Bottom - this.Height);
          // 钩子在 SYSTEM 线程，直接移动窗口句柄（线程安全），不触碰 Form.Location
          SetWindowPos(this.Handle, IntPtr.Zero, nx, ny, this.Width, this.Height,
                       SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
          _lastAltDragPos = new Point(nx, ny);
        } else if (msg == WM_LBUTTONUP && _dragging) {
          _dragging = false;
          Point final = _lastAltDragPos;
          try { BeginInvoke(new Action(() => PositionChanged?.Invoke(final))); } catch { }
        }
      }
      return CallNextHookEx(_altHookHandle, nCode, wParam, lParam);
    }

    private Point _lastAltDragPos;

    private bool IsCursorInWindow(Point pos) {
      NativeRect rect;
      if (!GetWindowRect(this.Handle, out rect)) return false;
      return pos.X >= rect.Left && pos.X < rect.Right && pos.Y >= rect.Top && pos.Y < rect.Bottom;
    }

    private Point GetWindowLocation() {
      NativeRect rect;
      if (GetWindowRect(this.Handle, out rect)) return new Point(rect.Left, rect.Top);
      return this.Location;
    }

    public void SetPositionTopLeft(Screen screen = null) {
      SetAnchoredPosition("left", screen);
    }

    public void SetPositionTopRight(int textSize, Screen screen = null) {
      SetAnchoredPosition("right", screen);
    }

    private void SetAnchoredPosition(string loc, Screen screen) {
      var wa = (screen ?? Screen.PrimaryScreen).WorkingArea;
      int desiredX = loc == "left"
        ? wa.Left + ScreenMargin
        : wa.Right - this.Width - ScreenMargin;
      int desiredY = wa.Top + ScreenMargin;
      int x = Clamp(desiredX, wa.Left, wa.Right - this.Width);
      int y = Clamp(desiredY, wa.Top, wa.Bottom - this.Height);
      this.Location = new Point(x, y);
    }

    /// <summary>设置自定义坐标并钳制到工作区内，避免超出屏幕。</summary>
    private void SetCustomPosition(Point pos, Screen screen) {
      this.Location = ClampPoint(pos, (screen ?? Screen.PrimaryScreen).WorkingArea, this.Size);
    }

    private void ClampToScreen(Screen screen) {
      var wa = (screen ?? Screen.PrimaryScreen).WorkingArea;
      var p = ClampPoint(this.Location, wa, this.Size);
      if (p != this.Location) this.Location = p;
    }

    private static Point ClampPoint(Point p, Rectangle wa, Size size) {
      int x = Clamp(p.X, wa.Left, wa.Right - size.Width);
      int y = Clamp(p.Y, wa.Top, wa.Bottom - size.Height);
      return new Point(x, y);
    }

    private static int Clamp(int value, int min, int max) {
      if (max < min) return min;
      return Math.Max(min, Math.Min(value, max));
    }

    // ── 鼠标拖动 ───────────────────────────────────────────────────────────
    private void WireDragEvents() {
      // direct / switch 模式：窗口自身接收鼠标消息来拖动
      this.MouseDown += (s, e) => {
        if (e.Button != MouseButtons.Left || !IsMouseInteractive) return;
        _dragging = true;
        _dragStartMouse = Control.MousePosition;
        _dragStartForm = this.Location;
      };
      this.MouseMove += (s, e) => {
        if (!_dragging || !IsMouseInteractive) return;
        Point cur = Control.MousePosition;
        int dx = cur.X - _dragStartMouse.X;
        int dy = cur.Y - _dragStartMouse.Y;
        var wa = (_anchorScreen ?? Screen.PrimaryScreen).WorkingArea;
        int nx = Clamp(_dragStartForm.X + dx, wa.Left, wa.Right - this.Width);
        int ny = Clamp(_dragStartForm.Y + dy, wa.Top, wa.Bottom - this.Height);
        this.Location = new Point(nx, ny);
      };
      this.MouseUp += (s, e) => {
        if (e.Button != MouseButtons.Left || !_dragging) return;
        _dragging = false;
        PositionChanged?.Invoke(this.Location);
      };
    }

    protected override void Dispose(bool disposing) {
      if (disposing) UninstallAltHook();
      base.Dispose(disposing);
    }

    private void RenderCurrentImage() {
      if (displayPictureBox.Image is Bitmap bitmap && IsHandleCreated)
        RenderLayered(bitmap);
    }

    private void RenderLayered(Bitmap bitmap) {
      if (bitmap == null) return;

      IntPtr screenDC  = GetDC(IntPtr.Zero);
      IntPtr memDC     = CreateCompatibleDC(screenDC);
      IntPtr hBitmap   = bitmap.GetHbitmap(Color.FromArgb(0));
      IntPtr oldBitmap = SelectObject(memDC, hBitmap);

      NativeSize  size  = new NativeSize(bitmap.Width, bitmap.Height);
      NativePoint ptSrc = new NativePoint(0, 0);
      NativePoint ptDst = new NativePoint(this.Left, this.Top);

      BLENDFUNCTION blend = new BLENDFUNCTION {
        BlendOp             = AC_SRC_OVER,
        BlendFlags          = 0,
        SourceConstantAlpha = 255,
        AlphaFormat         = AC_SRC_ALPHA
      };

      UpdateLayeredWindow(this.Handle, screenDC, ref ptDst, ref size,
                          memDC, ref ptSrc, 0, ref blend, ULW_ALPHA);

      SelectObject(memDC, oldBitmap);
      DeleteObject(hBitmap);
      DeleteDC(memDC);
      ReleaseDC(IntPtr.Zero, screenDC);
    }

    // ── 常量 ─────────────────────────────────────────────────────────────
    private const int  WS_EX_LAYERED     = 0x80000;
    private const int  WS_EX_TRANSPARENT = 0x20;
    private const int  WS_EX_NOACTIVATE  = 0x08000000;
    private const int  ULW_ALPHA         = 0x02;
    private const byte AC_SRC_OVER       = 0x00;
    private const byte AC_SRC_ALPHA      = 0x01;
    private const int  GWL_EXSTYLE       = -20;
    private const int  WH_MOUSE_LL       = 14;
    private const int  VK_MENU           = 0x12;
    private const int  WM_LBUTTONDOWN    = 0x0201;
    private const int  WM_LBUTTONUP      = 0x0202;
    private const int  WM_MOUSEMOVE      = 0x0200;
    private const uint SWP_NOSIZE        = 0x0001;
    private const uint SWP_NOZORDER      = 0x0004;
    private const uint SWP_NOACTIVATE    = 0x0010;

    // ── 结构体 ───────────────────────────────────────────────────────────
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize  { public int cx, cy; public NativeSize(int x, int y)  { cx = x; cy = y; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int x,  y;  public NativePoint(int x, int y) { this.x = x; this.y = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    // ── P/Invoke ─────────────────────────────────────────────────────────
    [DllImport("user32.dll")] static extern bool   UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize, IntPtr hdcSrc, ref NativePoint pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int idHook, NativeCallBack lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int    ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")]  static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")]  static extern bool   DeleteDC(IntPtr hDC);
    [DllImport("gdi32.dll")]  static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")]  static extern bool   DeleteObject(IntPtr hObject);
  }
}
