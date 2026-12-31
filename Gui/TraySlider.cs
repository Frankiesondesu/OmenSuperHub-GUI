using System;
using System.Windows.Forms;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed class CustomTrackBar : TrackBar {
      internal bool Dragging { get; private set; }
      internal event Action DragCompleted;

      internal void BeginDrag() { Dragging = true; }
      internal void EndDrag() {
        if (!Dragging) return;
        Dragging = false;
        DragCompleted?.Invoke();
      }

      protected override void WndProc(ref Message m) {
        const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_MOUSEWHEEL = 0x20A, WM_CAPTURECHANGED = 0x215;
        if (m.Msg == WM_MOUSEWHEEL) {
          int delta = (short)(m.WParam.ToInt64() >> 16);
          Value = Math.Max(Minimum, Math.Min(Maximum, Value + Math.Sign(delta)));
          m.Result = IntPtr.Zero;
          return;
        }
        // The native trackbar can raise ValueChanged before WinForms fires MouseDown.
        if (m.Msg == WM_LBUTTONDOWN) BeginDrag();
        base.WndProc(ref m);
        if (m.Msg == WM_LBUTTONUP || m.Msg == WM_CAPTURECHANGED) EndDrag();
      }
    }

    internal sealed class ToolStripTrackBar : ToolStripControlHost {
      private bool syncing, pending;
      internal CustomTrackBar Slider => (CustomTrackBar)Control;

      internal ToolStripTrackBar() : base(new CustomTrackBar()) {
        AutoSize = false;
        Width = 800;
        Slider.Dock = DockStyle.Fill;
      }

      internal int Minimum { get => Slider.Minimum; set => Slider.Minimum = value; }
      internal int Maximum { get => Slider.Maximum; set => Slider.Maximum = value; }
      internal int TickFrequency { get => Slider.TickFrequency; set => Slider.TickFrequency = value; }
      internal int Value {
        get => Slider.Value;
        set {
          pending = false;
          syncing = true;
          try { Slider.Value = Math.Max(Minimum, Math.Min(Maximum, value)); }
          finally { syncing = false; }
        }
      }

      internal event EventHandler ValueChanged {
        add => Slider.ValueChanged += value;
        remove => Slider.ValueChanged -= value;
      }

      internal void BindCommit(ToolStripMenuItem label, Func<int, string> format, Action<int> commit) {
        void Preview() { label.Text = string.Format(Strings.CurrentSliderValueTemp, format(Value)); }
        Preview();
        ValueChanged += (s, e) => Preview();
        BindCommit(commit);
      }

      internal void BindCommit(Action<int> commit) {
        ValueChanged += (s, e) => {
          if (syncing) return;
          if (Slider.Dragging) pending = true;
          else commit(Value);
        };
        Slider.DragCompleted += () => {
          if (!pending) return;
          pending = false;
          commit(Value);
        };
      }
    }
  }
}
