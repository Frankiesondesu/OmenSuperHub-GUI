using System;
using System.Drawing;
using System.Windows.Forms;
using OmenSuperHub.Gui;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PageFans : PageBase {
        private Card _curveCard, _controlCard, _advCard;
        private readonly ModernButton[] _modeBtns = new ModernButton[4];
        private readonly ModernButton[] _editBtns = new ModernButton[4];
        private readonly string[] _tables = { "silent", "cool", "balanced", "custom" };
        private SegmentedControl _fanModeSeg;
        private ModernSlider _rpmSlider;
        private Label _rpmNow, _rpmHint;
        private SegmentedControl _respSeg;
        private ToggleSwitch _protectToggle;
        private Label _protectDesc;
        private ModernButton _cleanBtn;
        private Label _cleanDesc;
        private Label _note;
        private bool _syncing;

        public PageFans(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavFans; } }
        public override string PageSubtitle { get { return Strings.FansSubtitle; } }

        public override void Build() {
          // ── 风扇曲线卡片 ──
          _curveCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_curveCard);
          AddCardLabel(_curveCard, Strings.FansCurveTitle, 12.5f, Theme.TextDim, "lblCurveTitle");
          AddCardLabel(_curveCard, Strings.FansCurveDesc, 12f, Theme.Text, "lblCurveDesc");
          for (int i = 0; i < _tables.Length; i++) {
            int idx = i;
            var btn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card };
            btn.SetFontPx(13.5f, FontStyle.Bold);
            btn.Click += (s, e) => {
              if (GuiSetFanTable(_tables[idx])) AfterGuiChange();
            };
            _modeBtns[i] = btn;
            _curveCard.Controls.Add(btn);

            var edit = new ModernButton { Kind = ButtonKind.Ghost, BackColor = Theme.Card, Text = Strings.FansEditCurve };
            edit.SetFontPx(12f, FontStyle.Bold);
            edit.Click += (s, e) => { ShowFanCurveEditor(_tables[idx] + ".txt"); };
            _editBtns[i] = edit;
            _curveCard.Controls.Add(edit);
          }

          // ── 风扇控制卡片 ──
          _controlCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_controlCard);
          AddCardLabel(_controlCard, Strings.FansControlTitle, 12.5f, Theme.TextDim, "lblCtrlTitle");
          _fanModeSeg = new SegmentedControl { BackColor = Theme.Card };
          _fanModeSeg.Items = new[] { Strings.FanAuto, Strings.FanMax, Strings.DashManualRpm };
          _fanModeSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            if (_fanModeSeg.SelectedIndex == 0) GuiSetFanControlMode("auto");
            else if (_fanModeSeg.SelectedIndex == 1) GuiSetFanControlMode("max");
            else GuiSetFanManualRpm(_rpmSlider.Value * 100);
            ApplyFanModeEnabled();
            AfterGuiChange();
          };
          _controlCard.Controls.Add(_fanModeSeg);

          _rpmSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 64, Value = 32, Step = 1 };
          _rpmSlider.Formatter = v => (v * 100) + " RPM";
          _rpmSlider.ValueChanged += (s, e) => {
            if (_syncing) return;
            if (_fanModeSeg.SelectedIndex == 2) GuiSetFanManualRpm(_rpmSlider.Value * 100);
          };
          _rpmSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            if (_fanModeSeg.SelectedIndex == 2) AfterGuiChange();
          };
          _controlCard.Controls.Add(_rpmSlider);

          _rpmHint = AddCardLabel(_controlCard, Strings.FansManualHint, 11.5f, Theme.TextFaint, "lblRpmHint");
          _rpmNow = AddCardLabel(_controlCard, "", 13f, Theme.Text, "lblRpmNow", true);

          // ── 高级设置卡片 ──
          _advCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_advCard);
          AddCardLabel(_advCard, Strings.FansAdvancedTitle, 12.5f, Theme.TextDim, "lblAdvTitle");
          AddCardLabel(_advCard, Strings.FanResponseSpeed, 12.5f, Theme.Text, "lblResp");
          _respSeg = new SegmentedControl { BackColor = Theme.Card };
          _respSeg.Items = new[] { Strings.FanRespRealtime, Strings.FanRespHigh, Strings.FanRespMedium, Strings.FanRespLow };
          _respSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            string[] values = { "realtime", "high", "medium", "low" };
            int idx = _respSeg.SelectedIndex;
            if (idx >= 0 && idx < values.Length) GuiSetFanResponse(values[idx]);
          };
          _advCard.Controls.Add(_respSeg);

          _protectToggle = new ToggleSwitch { BackColor = Theme.Card, Text = Strings.FanAutoProtect };
          _protectToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            autoFanProtect = _protectToggle.Checked ? "on" : "off";
            SaveConfig("AutoFanProtect");
            AfterGuiChange();
          };
          _advCard.Controls.Add(_protectToggle);
          _protectDesc = AddCardLabel(_advCard, Strings.FanAutoProtectNote, 11.5f, Theme.TextFaint, "lblProtectDesc");

          if (isFanCleanSupported || isFanLegacyCleanSupported) {
            _cleanBtn = new ModernButton {
              Kind = ButtonKind.Secondary, BackColor = Theme.Card,
              Text = isFanCleanSupported ? Strings.CleanCreekMenuItem : Strings.CleanCreekLegacyMenuItem
            };
            _cleanBtn.SetFontPx(12.5f, FontStyle.Bold);
            _cleanBtn.Click += (s, e) => { GuiStartCleanCreek(); };
            _advCard.Controls.Add(_cleanBtn);
            _cleanDesc = AddCardLabel(_advCard, Strings.FansCleanDesc, 11.5f, Theme.TextFaint, "lblCleanDesc");
          }

          _note = new Label {
            Text = Strings.FansNote,
            Font = new Font(Theme.Family, 11.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Theme.Bg,
            AutoSize = false,
            TextAlign = ContentAlignment.TopLeft,
            UseMnemonic = false
          };
          Content.Controls.Add(_note);

          // 初始化滑块范围
          int maxTick = platformMaxFanSpeed > 0 ? (int)(platformMaxFanSpeed * 1.1 / 100) : 64;
          if (maxTick < 10) maxTick = 64;
          _rpmSlider.Maximum = maxTick;
        }

        private Label AddCardLabel(Control parent, string text, float pt, Color color, string name, bool bold = false) {
          var lbl = new Label {
            Name = name,
            Text = text,
            Font = new Font(Theme.Family, pt, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color,
            BackColor = Theme.Card,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
          };
          parent.Controls.Add(lbl);
          return lbl;
        }

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(400, w - PadX * 2);
          int gap = 14;

          int y = 8;
          // 曲线卡片
          int h1 = 186;
          _curveCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h1));
          LayoutCurveCard(contentW, h1);
          y += h1 + gap;

          // 控制卡片
          int h2 = 232;
          _controlCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h2));
          LayoutControlCard(contentW, h2);
          y += h2 + gap;

          // 高级卡片
          int h3 = 224;
          _advCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h3));
          LayoutAdvCard(contentW, h3);
          y += h3 + gap;

          _note.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(52));
          y += 52;
          SetContentHeight(y + 20);
        }

        private void LayoutCurveCard(int w, int h) {
          _curveCard.Controls["lblCurveTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _curveCard.Controls["lblCurveDesc"].SetBounds(Theme.S(18), Theme.S(34), Theme.S(w - 36), Theme.S(22));
          int gap = 10;
          int cols = _tables.Length;
          int colW = (w - 36 - gap * (cols - 1)) / cols;
          for (int i = 0; i < cols; i++) {
            int x = 18 + i * (colW + gap);
            _modeBtns[i].SetBounds(Theme.S(x), Theme.S(68), Theme.S(colW), Theme.S(44));
            _editBtns[i].SetBounds(Theme.S(x), Theme.S(120), Theme.S(colW), Theme.S(34));
          }
        }

        private void LayoutControlCard(int w, int h) {
          _controlCard.Controls["lblCtrlTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          int segW = Math.Min(420, w - 36);
          _fanModeSeg.SetBounds(Theme.S(18), Theme.S(40), Theme.S(segW), Theme.S(38));
          _rpmSlider.SetBounds(Theme.S(18), Theme.S(92), Theme.S(w - 36), Theme.S(36));
          _rpmHint.SetBounds(Theme.S(18), Theme.S(132), Theme.S(w - 36), Theme.S(20));
          _rpmNow.SetBounds(Theme.S(18), Theme.S(160), Theme.S(w - 36), Theme.S(24));
        }

        private void LayoutAdvCard(int w, int h) {
          _advCard.Controls["lblAdvTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _advCard.Controls["lblResp"].SetBounds(Theme.S(18), Theme.S(40), Theme.S(200), Theme.S(22));
          int segW = Math.Min(420, w - 36);
          _respSeg.SetBounds(Theme.S(18), Theme.S(66), Theme.S(segW), Theme.S(38));

          _protectToggle.SetBounds(Theme.S(18), Theme.S(120), Theme.S(220), Theme.S(30));
          _protectDesc.SetBounds(Theme.S(250), Theme.S(114), Theme.S(w - 268), Theme.S(46));

          if (_cleanBtn != null) {
            _cleanBtn.SetBounds(Theme.S(18), Theme.S(172), Theme.S(140), Theme.S(34));
            _cleanDesc.SetBounds(Theme.S(172), Theme.S(166), Theme.S(w - 190), Theme.S(46));
          }
        }

        private void ApplyFanModeEnabled() {
          bool manual = _fanModeSeg.SelectedIndex == 2;
          _rpmSlider.Enabled = manual;
          _rpmHint.Text = manual ? Strings.FansManualHint : Strings.FansManualDisabledHint;
        }

        public override void RefreshData() {
          int f0, f1, f2;
          lock (fanSpeedNow) { f0 = fanSpeedNow[0] * 100; f1 = fanSpeedNow[1] * 100; f2 = fanSpeedNow.Count > 2 ? fanSpeedNow[2] * 100 : 0; }
          string now = Is3FanNb ? (f0 + " / " + f1 + " / " + f2 + " RPM") : (f0 + " / " + f1 + " RPM");
          string text = string.Format(Strings.FansCurrentNow, now);
          if (_rpmNow.Text != text) _rpmNow.Text = text;

          // 曲线模式选中状态（曲线编辑器可能在外部修改）
          int tableIdx = 1; // 默认降温
          if (fanTable != null) {
            if (fanTable.Contains("silent")) tableIdx = 0;
            else if (fanTable.Contains("cool")) tableIdx = 1;
            else if (fanTable.Contains("balanced")) tableIdx = 2;
            else if (fanTable.Contains("custom")) tableIdx = 3;
          }
          for (int i = 0; i < _tables.Length; i++) {
            bool sel = i == tableIdx;
            if (_modeBtns[i].Selected != sel) { _modeBtns[i].Selected = sel; _modeBtns[i].Invalidate(); }
            string label = i == 0 ? Strings.FanSilentMode :
                           i == 1 ? Strings.FanCoolMode :
                           i == 2 ? Strings.FanBalancedMode :
                           Strings.FanCustomMode;
            if (_modeBtns[i].Text != label) _modeBtns[i].Text = label;
          }
        }

        public override void SyncFromState() {
          _syncing = true;
          try {
            int modeIdx;
            if (fanControl == "auto") modeIdx = 0;
            else if (fanControl != null && fanControl.Contains("max")) modeIdx = 1;
            else modeIdx = 2;
            _fanModeSeg.SetSelectedSilent(modeIdx);
            ApplyFanModeEnabled();

            if (fanControl != null && fanControl.Contains(" RPM")) {
              int rpm;
              if (int.TryParse(fanControl.Replace(" RPM", "").Trim(), out rpm)) {
                _rpmSlider.Value = rpm / 100;
              }
            }

            int respIdx = 1;
            if (tempSensitivity == "realtime") respIdx = 0;
            else if (tempSensitivity == "high") respIdx = 1;
            else if (tempSensitivity == "medium") respIdx = 2;
            else respIdx = 3;
            _respSeg.SetSelectedSilent(respIdx);

            _protectToggle.SetCheckedSilent(autoFanProtect == "on");
          } finally {
            _syncing = false;
          }
          RefreshData();
        }

        public override void OnActivated() {
          SyncFromState();
        }
      }
    }
  }
}
