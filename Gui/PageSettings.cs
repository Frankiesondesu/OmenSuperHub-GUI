using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OmenSuperHub.Gui;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PageSettings : PageBase {
        private Card _generalCard, _monitorCard, _overlayCard, _omenKeyCard;
        private SegmentedControl _langSeg, _iconSeg, _refreshSeg, _tempSeg, _overlayLocSeg, _overlayScreenSeg, _overlayDragModeSeg, _omenActionSeg;
        private ToggleSwitch _autoStartToggle, _localizeToggle;
        private ToggleSwitch _cpuMonToggle, _gpuMonToggle, _fanMonToggle;
        private readonly ToggleSwitch[] _metricToggles = new ToggleSwitch[6];
        private ToggleSwitch _overlayShowToggle;
        private ModernSlider _overlaySizeSlider;
        private ToggleSwitch[] _candidateToggles;
        private Label _omenAppLabel, _omenShortcutLabel, _omenHint;
        private ModernButton _omenPickApp, _omenClearApp, _omenPickShortcut, _omenClearShortcut;
        private string[] _candidateKeys;
        private string[] _screenDevices = new string[0];
        private bool _syncing;

        public PageSettings(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavSettings; } }
        public override string PageSubtitle { get { return Strings.SettingsSubtitle; } }

        public override void Build() {
          BuildGeneral();
          BuildMonitor();
          BuildOverlay();
          BuildOmenKey();
        }

        private Label AddCardLabel(Control parent, string text, float pt, Color color, string name, bool bold = false) {
          var lbl = new Label {
            Name = name, Text = text, Font = new Font(Theme.Family, pt, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color, BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
          };
          parent.Controls.Add(lbl);
          return lbl;
        }

        private void BuildGeneral() {
          _generalCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_generalCard);
          AddCardLabel(_generalCard, Strings.SettingsGeneralTitle, 12.5f, Theme.TextDim, "lblGenTitle");

          AddCardLabel(_generalCard, Strings.LanguageMenu, 12f, Theme.Text, "lblLang");
          _langSeg = new SegmentedControl { BackColor = Theme.Card };
          _langSeg.Items = new[] { Strings.LangSimplified, Strings.LangTraditional, Strings.LangEnglish };
          _langSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            string[] codes = { "zh-CN", "zh-TW", "en" };
            int idx = _langSeg.SelectedIndex;
            if (idx >= 0 && idx < codes.Length) GuiSetLanguage(codes[idx]);
          };
          _generalCard.Controls.Add(_langSeg);

          AddCardLabel(_generalCard, Strings.AutoStart, 12f, Theme.Text, "lblAutoStart");
          _autoStartToggle = new ToggleSwitch { BackColor = Theme.Card };
          _autoStartToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetAutoStart(_autoStartToggle.Checked);
          };
          _generalCard.Controls.Add(_autoStartToggle);

          AddCardLabel(_generalCard, Strings.IconMenu, 12f, Theme.Text, "lblIcon");
          _iconSeg = new SegmentedControl { BackColor = Theme.Card };
          _iconSeg.Items = new[] { Strings.IconOriginal, Strings.IconCustom, Strings.IconDynamic };
          _iconSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            string[] kinds = { "original", "custom", "dynamic" };
            int idx = _iconSeg.SelectedIndex;
            if (idx >= 0 && idx < kinds.Length) {
              GuiSetCustomIcon(kinds[idx]);
              SyncFromState();
            }
          };
          _generalCard.Controls.Add(_iconSeg);

          AddCardLabel(_generalCard, Strings.DataLocalize, 12f, Theme.Text, "lblLocalize");
          _localizeToggle = new ToggleSwitch { BackColor = Theme.Card };
          _localizeToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetDataLocalize(_localizeToggle.Checked);
          };
          _generalCard.Controls.Add(_localizeToggle);
        }

        private void BuildMonitor() {
          _monitorCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_monitorCard);
          AddCardLabel(_monitorCard, Strings.HwMonitor, 12.5f, Theme.TextDim, "lblMonTitle");

          AddCardLabel(_monitorCard, Strings.MonitorCpuLabel, 12f, Theme.Text, "lblMonCpu");
          _cpuMonToggle = new ToggleSwitch { BackColor = Theme.Card };
          _cpuMonToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetCpuMonitor(_cpuMonToggle.Checked);
            SyncFromState();
          };
          _monitorCard.Controls.Add(_cpuMonToggle);

          AddCardLabel(_monitorCard, Strings.MonitorGpuLabel, 12f, Theme.Text, "lblMonGpu");
          _gpuMonToggle = new ToggleSwitch { BackColor = Theme.Card };
          _gpuMonToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetGpuMonitor(_gpuMonToggle.Checked);
            SyncFromState();
          };
          _monitorCard.Controls.Add(_gpuMonToggle);

          AddCardLabel(_monitorCard, Strings.MonitorFanLabel, 12f, Theme.Text, "lblMonFan");
          _fanMonToggle = new ToggleSwitch { BackColor = Theme.Card };
          _fanMonToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetMonitorFan(_fanMonToggle.Checked);
          };
          _monitorCard.Controls.Add(_fanMonToggle);

          AddCardLabel(_monitorCard, Strings.MonitorRefresh, 12f, Theme.Text, "lblMonRefresh");
          _refreshSeg = new SegmentedControl { BackColor = Theme.Card };
          _refreshSeg.Items = new[] { Strings.MonitorRefreshHigh, Strings.MonitorRefreshLow };
          _refreshSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            GuiSetMonitorRefresh(_refreshSeg.SelectedIndex == 0 ? "high" : "low");
          };
          _monitorCard.Controls.Add(_refreshSeg);

          AddCardLabel(_monitorCard, Strings.TempDisplay, 12f, Theme.Text, "lblMonTemp");
          _tempSeg = new SegmentedControl { BackColor = Theme.Card };
          _tempSeg.Items = new[] { Strings.TempSmoothed, Strings.TempRaw };
          _tempSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            GuiSetTempDisplay(_tempSeg.SelectedIndex == 1 ? "raw" : "smoothed");
          };
          _monitorCard.Controls.Add(_tempSeg);

          AddCardLabel(_monitorCard, Strings.SettingsMetricShow, 12f, Theme.TextDim, "lblMetrics");
          string[] labels = {
            Strings.MonitorCpuTempLabel, Strings.MonitorCpuPowerLabel, Strings.MonitorCpuFrequencyLabel,
            Strings.MonitorGpuTempLabel, Strings.MonitorGpuPowerLabel, Strings.MonitorGpuFrequencyLabel
          };
          string[] keys = { "ShowCPUTemp", "ShowCPUPower", "ShowCPUFrequency", "ShowGPUTemp", "ShowGPUPower", "ShowGPUFrequency" };
          for (int i = 0; i < 6; i++) {
            string key = keys[i];
            var t = new ToggleSwitch { BackColor = Theme.Card, Text = labels[i] };
            t.CheckedChanged += (s, e) => {
              if (_syncing) return;
              GuiSetMetricVisible(key, t.Checked);
            };
            _metricToggles[i] = t;
            _monitorCard.Controls.Add(t);
          }
        }

        private void BuildOverlay() {
          _overlayCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_overlayCard);
          AddCardLabel(_overlayCard, Strings.FloatingBar, 12.5f, Theme.TextDim, "lblOvTitle");

          AddCardLabel(_overlayCard, Strings.SettingsOverlayShow, 12f, Theme.Text, "lblOvShow");
          _overlayShowToggle = new ToggleSwitch { BackColor = Theme.Card };
          _overlayShowToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetFloatingBar(_overlayShowToggle.Checked);
          };
          _overlayCard.Controls.Add(_overlayShowToggle);

          AddCardLabel(_overlayCard, Strings.SettingsOverlaySize, 12f, Theme.Text, "lblOvSize");
          _overlaySizeSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 24, Maximum = 72, Value = 40, Step = 4, Suffix = " px" };
          _overlaySizeSlider.ValueChanged += (s, e) => {
            if (_syncing) return;
            GuiSetFloatingSize(_overlaySizeSlider.Value);
          };
          _overlaySizeSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            AfterGuiChange();
          };
          _overlayCard.Controls.Add(_overlaySizeSlider);

          AddCardLabel(_overlayCard, Strings.SettingsOverlayLoc, 12f, Theme.Text, "lblOvLoc");
          _overlayLocSeg = new SegmentedControl { BackColor = Theme.Card };
          _overlayLocSeg.Items = new[] { Strings.FloatingLocLeft, Strings.FloatingLocRight };
          _overlayLocSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            GuiSetFloatingLoc(_overlayLocSeg.SelectedIndex == 1 ? "right" : "left");
          };
          _overlayCard.Controls.Add(_overlayLocSeg);

          AddCardLabel(_overlayCard, Strings.FloatingScreen, 12f, Theme.Text, "lblOvScreen");
          _overlayScreenSeg = new SegmentedControl { BackColor = Theme.Card };
          _overlayScreenSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            int idx = _overlayScreenSeg.SelectedIndex;
            if (idx >= 0 && idx < _screenDevices.Length) GuiSetFloatingScreen(_screenDevices[idx]);
          };
          _overlayCard.Controls.Add(_overlayScreenSeg);

          AddCardLabel(_overlayCard, Strings.FloatingDragMode, 12f, Theme.Text, "lblOvDragMode");
          _overlayDragModeSeg = new SegmentedControl { BackColor = Theme.Card };
          _overlayDragModeSeg.Items = new[] { Strings.FloatingDragDirect, Strings.FloatingDragAlt, Strings.FloatingDragSwitch };
          _overlayDragModeSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            string[] modes = { "direct", "alt", "switch" };
            int idx = _overlayDragModeSeg.SelectedIndex;
            if (idx >= 0 && idx < modes.Length) GuiSetFloatingDragMode(modes[idx]);
          };
          _overlayCard.Controls.Add(_overlayDragModeSeg);
        }

        private void BuildOmenKey() {
          _omenKeyCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_omenKeyCard);
          AddCardLabel(_omenKeyCard, Strings.OmenKeyMenu, 12.5f, Theme.TextDim, "lblOkTitle");
          AddCardLabel(_omenKeyCard, Strings.SettingsOmenKeyHint, 12f, Theme.Text, "lblOkAction");

          _omenActionSeg = new SegmentedControl { BackColor = Theme.Card };
          _omenActionSeg.Items = new[] {
            Strings.OmenKeyDefault, Strings.OmenKeyToggle, Strings.OmenKeySwitchPreset,
            Strings.OmenKeyLaunchApp, Strings.OmenKeyShortcut, Strings.OmenKeyNone
          };
          _omenActionSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            string[] actions = { OmenKeyActions.Default, OmenKeyActions.Overlay, OmenKeyActions.Preset, OmenKeyActions.App, OmenKeyActions.Shortcut, OmenKeyActions.None };
            int idx = _omenActionSeg.SelectedIndex;
            if (idx < 0 || idx >= actions.Length) return;
            if (actions[idx] == OmenKeyActions.App) GuiSelectOmenKeyApp();
            else if (actions[idx] == OmenKeyActions.Shortcut) GuiSelectOmenKeyShortcut();
            else GuiSetOmenKeyAction(actions[idx]);
            SyncFromState();
          };
          _omenKeyCard.Controls.Add(_omenActionSeg);

          AddCardLabel(_omenKeyCard, Strings.SettingsOmenKeyCandidates, 12f, Theme.TextDim, "lblOkCand");
          _candidateKeys = PresetOrder;
          _candidateToggles = new ToggleSwitch[_candidateKeys.Length];
          for (int i = 0; i < _candidateKeys.Length; i++) {
            string key = _candidateKeys[i];
            var t = new ToggleSwitch { BackColor = Theme.Card };
            t.CheckedChanged += (s, e) => {
              if (_syncing) return;
              GuiToggleOmenKeyCandidate(key);
              SyncFromState();
            };
            _candidateToggles[i] = t;
            _omenKeyCard.Controls.Add(t);
          }

          _omenAppLabel = AddCardLabel(_omenKeyCard, "", 12f, Theme.Text, "lblOkApp", true);
          _omenPickApp = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Text = Strings.OmenKeySelectDesktopApp };
          _omenPickApp.SetFontPx(11.5f, FontStyle.Bold);
          _omenPickApp.Click += (s, e) => { GuiSelectOmenKeyApp(); SyncFromState(); };
          _omenKeyCard.Controls.Add(_omenPickApp);
          _omenClearApp = new ModernButton { Kind = ButtonKind.Ghost, BackColor = Theme.Card, Text = Strings.SettingsOmenKeyClearApp };
          _omenClearApp.SetFontPx(11.5f, FontStyle.Bold);
          _omenClearApp.Click += (s, e) => { GuiClearOmenKeyApp(); SyncFromState(); };
          _omenKeyCard.Controls.Add(_omenClearApp);

          _omenShortcutLabel = AddCardLabel(_omenKeyCard, "", 12f, Theme.Text, "lblOkShortcut", true);
          _omenPickShortcut = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Text = Strings.OmenKeySetShortcut };
          _omenPickShortcut.SetFontPx(11.5f, FontStyle.Bold);
          _omenPickShortcut.Click += (s, e) => { GuiSelectOmenKeyShortcut(); SyncFromState(); };
          _omenKeyCard.Controls.Add(_omenPickShortcut);
          _omenClearShortcut = new ModernButton { Kind = ButtonKind.Ghost, BackColor = Theme.Card, Text = Strings.SettingsOmenKeyClearShortcut };
          _omenClearShortcut.SetFontPx(11.5f, FontStyle.Bold);
          _omenClearShortcut.Click += (s, e) => { GuiClearOmenKeyShortcut(); SyncFromState(); };
          _omenKeyCard.Controls.Add(_omenClearShortcut);

          _omenHint = AddCardLabel(_omenKeyCard, Strings.scrollHint, 11.5f, Theme.TextFaint, "lblOkHint");
        }

        // ── 布局 ─────────────────────────────────────────────────────────────

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(420, w - PadX * 2);
          int gap = 14;
          int y = 8;

          _generalCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(232));
          LayoutGeneral(contentW);
          y += 232 + gap;

          int monH = hasNVIDIAGpu ? 386 : 342;
          _monitorCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(monH));
          LayoutMonitor(contentW, monH);
          y += monH + gap;

          _overlayCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(276));
          LayoutOverlay(contentW);
          y += 276 + gap;

          int omenRows = (_candidateToggles.Length + 2) / 3;
          int omenH = 136 + omenRows * 34 + 4 + 122;
          _omenKeyCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(omenH));
          LayoutOmenKey(contentW);
          y += omenH + gap;

          SetContentHeight(y + 16);
        }

        private void LayoutRow(Control card, string labelName, Control control, int y, int labelW = 170, int ctrlW = 420) {
          int w = (int)(card.Width / Theme.Scale);
          Control lbl = card.Controls[labelName];
          if (lbl != null) lbl.SetBounds(Theme.S(18), Theme.S(y), Theme.S(labelW), Theme.S(34));
          if (control != null) control.SetBounds(Theme.S(18 + labelW + 8), Theme.S(y), Theme.S(Math.Min(ctrlW, Math.Max(120, w - 18 - labelW - 8 - 18))), Theme.S(34));
        }

        private void LayoutGeneral(int w) {
          _generalCard.Controls["lblGenTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          LayoutRow(_generalCard, "lblLang", _langSeg, 44, 170, 360);
          LayoutRow(_generalCard, "lblAutoStart", _autoStartToggle, 88, 170, 80);
          LayoutRow(_generalCard, "lblIcon", _iconSeg, 132, 170, 420);
          LayoutRow(_generalCard, "lblLocalize", _localizeToggle, 176, 170, 80);
        }

        private void LayoutMonitor(int w, int h) {
          _monitorCard.Controls["lblMonTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          LayoutRow(_monitorCard, "lblMonCpu", _cpuMonToggle, 44, 170, 80);
          int y = 88;
          if (hasNVIDIAGpu) {
            _monitorCard.Controls["lblMonGpu"].Visible = true;
            _gpuMonToggle.Visible = true;
            LayoutRow(_monitorCard, "lblMonGpu", _gpuMonToggle, y, 170, 80);
            y += 44;
          } else {
            // 无独显机型：隐藏 GPU 标签与开关，否则它们停在默认 (0,0) 压住卡片标题
            _monitorCard.Controls["lblMonGpu"].Visible = false;
            _gpuMonToggle.Visible = false;
          }
          LayoutRow(_monitorCard, "lblMonFan", _fanMonToggle, y, 170, 80);
          y += 44;
          LayoutRow(_monitorCard, "lblMonRefresh", _refreshSeg, y, 170, 260);
          y += 44;
          LayoutRow(_monitorCard, "lblMonTemp", _tempSeg, y, 170, 260);
          y += 44;
          _monitorCard.Controls["lblMetrics"].SetBounds(Theme.S(18), Theme.S(y + 4), Theme.S(w - 36), Theme.S(20));
          y += 32;
          int gap = 12;
          int colW = (w - 36 - gap * 2) / 3;
          for (int i = 0; i < 6; i++) {
            int col = i % 3, row = i / 3;
            _metricToggles[i].SetBounds(Theme.S(18 + col * (colW + gap)), Theme.S(y + row * 36), Theme.S(colW - 6), Theme.S(30));
          }
        }

        private void LayoutOverlay(int w) {
          _overlayCard.Controls["lblOvTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          LayoutRow(_overlayCard, "lblOvShow", _overlayShowToggle, 44, 170, 80);
          LayoutRow(_overlayCard, "lblOvSize", _overlaySizeSlider, 88, 170, 380);
          LayoutRow(_overlayCard, "lblOvLoc", _overlayLocSeg, 132, 170, 300);
          LayoutRow(_overlayCard, "lblOvScreen", _overlayScreenSeg, 176, 170, 420);
          LayoutRow(_overlayCard, "lblOvDragMode", _overlayDragModeSeg, 220, 170, 460);
        }

        private void LayoutOmenKey(int w) {
          _omenKeyCard.Controls["lblOkTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _omenKeyCard.Controls["lblOkAction"].SetBounds(Theme.S(18), Theme.S(40), Theme.S(200), Theme.S(20));
          _omenActionSeg.SetBounds(Theme.S(18), Theme.S(64), Theme.S(Math.Min(760, w - 36)), Theme.S(36));
          _omenKeyCard.Controls["lblOkCand"].SetBounds(Theme.S(18), Theme.S(110), Theme.S(w - 36), Theme.S(20));
          int gap = 10;
          int colW = (w - 36 - gap * 2) / 3;
          for (int i = 0; i < _candidateToggles.Length; i++) {
            int col = i % 3, row = i / 3;
            _candidateToggles[i].SetBounds(Theme.S(18 + col * (colW + gap)), Theme.S(136 + row * 34), Theme.S(colW - 6), Theme.S(28));
          }
          int y = 136 + ((_candidateToggles.Length + 2) / 3) * 34 + 4;
          _omenAppLabel.SetBounds(Theme.S(18), Theme.S(y), Theme.S(w - 320), Theme.S(32));
          _omenPickApp.SetBounds(Theme.S(w - 296), Theme.S(y), Theme.S(130), Theme.S(32));
          _omenClearApp.SetBounds(Theme.S(w - 158), Theme.S(y), Theme.S(140), Theme.S(32));
          y += 42;
          _omenShortcutLabel.SetBounds(Theme.S(18), Theme.S(y), Theme.S(w - 320), Theme.S(32));
          _omenPickShortcut.SetBounds(Theme.S(w - 296), Theme.S(y), Theme.S(130), Theme.S(32));
          _omenClearShortcut.SetBounds(Theme.S(w - 158), Theme.S(y), Theme.S(140), Theme.S(32));
          y += 42;
          _omenHint.SetBounds(Theme.S(18), Theme.S(y), Theme.S(w - 36), Theme.S(20));
        }

        // ── 同步 ─────────────────────────────────────────────────────────────

        public override void OnActivated() {
          RefreshScreens();
          SyncFromState();
        }

        private void RefreshScreens() {
          var screens = Screen.AllScreens.OrderBy(sc => sc.Primary ? 0 : 1).ThenBy(sc => sc.Bounds.Left).ToArray();
          _screenDevices = screens.Select(sc => sc.DeviceName).ToArray();
          string[] labels = new string[screens.Length];
          for (int i = 0; i < screens.Length; i++) {
            labels[i] = Strings.FloatingScreen + " " + (i + 1);
            if (screens[i].Primary) labels[i] += " (" + Strings.FloatingScreenPrimary + ")";
          }
          if (_overlayScreenSeg.Items == null || _overlayScreenSeg.Items.Length != labels.Length) {
            _overlayScreenSeg.Items = labels;
          }
        }

        public override void SyncFromState() {
          _syncing = true;
          try {
            int langIdx = appLanguage == "zh-TW" ? 1 : (appLanguage == "en" ? 2 : 0);
            _langSeg.SetSelectedSilent(langIdx);
            _autoStartToggle.SetCheckedSilent(autoStart == "on");
            int iconIdx = customIcon == "custom" ? 1 : (customIcon == "dynamic" ? 2 : 0);
            _iconSeg.SetSelectedSilent(iconIdx);
            _localizeToggle.SetCheckedSilent(dataLocalize == "on");

            _cpuMonToggle.SetCheckedSilent(monitorCPU);
            _gpuMonToggle.SetCheckedSilent(monitorGPU);
            _fanMonToggle.SetCheckedSilent(monitorFan);
            _refreshSeg.SetSelectedSilent(monitorRefreshRate == "high" ? 0 : 1);
            _tempSeg.SetSelectedSilent(tempDisplayMode == "raw" ? 1 : 0);
            bool[] metrics = { showCPUTemp, showCPUPower, showCPUFrequency, showGPUTemp, showGPUPower, showGPUFrequency };
            for (int i = 0; i < 6; i++) _metricToggles[i].SetCheckedSilent(metrics[i]);

            _overlayShowToggle.SetCheckedSilent(floatingBar == "on");
            _overlaySizeSlider.Value = Math.Max(24, Math.Min(72, textSize));
            _overlayLocSeg.SetSelectedSilent(floatingBarLoc == "right" ? 1 : 0);
            int screenIdx = -1;
            for (int i = 0; i < _screenDevices.Length; i++) {
              if (_screenDevices[i] == floatingBarScreen) { screenIdx = i; break; }
            }
            if (screenIdx < 0) {
              var primary = Screen.PrimaryScreen;
              for (int i = 0; i < _screenDevices.Length; i++) {
                if (_screenDevices[i] == primary.DeviceName) { screenIdx = i; break; }
              }
            }
            _overlayScreenSeg.SetSelectedSilent(screenIdx);
            string[] dragModes = { "direct", "alt", "switch" };
            int dragIdx = Array.IndexOf(dragModes, floatingDragMode);
            _overlayDragModeSeg.SetSelectedSilent(dragIdx < 0 ? 0 : dragIdx);

            string[] actions = { OmenKeyActions.Default, OmenKeyActions.Overlay, OmenKeyActions.Preset, OmenKeyActions.App, OmenKeyActions.Shortcut, OmenKeyActions.None };
            int actionIdx = Array.IndexOf(actions, omenKey);
            if (actionIdx < 0) actionIdx = 0;
            _omenActionSeg.SetSelectedSilent(actionIdx);

            var candidates = GetOmenKeyPresetCandidateKeys();
            var available = GetAvailablePresetKeys();
            for (int i = 0; i < _candidateKeys.Length; i++) {
              string key = _candidateKeys[i];
              bool avail = available.Contains(key);
              _candidateToggles[i].Visible = avail;
              _candidateToggles[i].Text = GetPresetDisplayName(key);
              _candidateToggles[i].SetCheckedSilent(candidates.Contains(key));
            }
            _omenAppLabel.Text = Strings.OmenKeyCurrentApp + ": " + GetOmenKeyAppDisplayName();
            _omenShortcutLabel.Text = Strings.OmenKeyCurrentShortcut + ": " + FormatOmenKeyShortcut(omenKeyShortcut);
          } finally {
            _syncing = false;
          }
        }

        public override void RefreshData() { }
      }
    }
  }
}
