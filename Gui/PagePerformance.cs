using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HP.Omen.Core.Common.NVidiaApi;
using HP.Omen.Core.Model.Device.Enums;
using HP.Omen.Core.Model.Device.Models;
using OmenSuperHub.CpuVoltage;
using OmenSuperHub.Gui;
using OmenSuperHub.IccMax;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.GpuAppManager;
using static HP.Omen.Core.Model.Device.Models.GraphicsSwitcherHelper;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PagePerformance : PageBase {
        // CPU
        private Card _cpuCard, _loadLineCard, _voltageCard, _iccCard;
        private ToggleSwitch _cpuLimitToggle, _smartPowerToggle;
        private ModernSlider _cpuPowerSlider, _pl4Slider;
        private SegmentedControl _loadLineSeg;
        private ModernSlider _vCoreSlider, _vCacheSlider;
        private ModernButton _vCoreApply, _vCoreReset, _vCacheApply, _vCacheReset, _vCoreNotSet, _vCacheNotSet;
        private Label _vStatus, _vCoreLabel, _vCacheLabel;
        private ModernSlider _iccSlider;
        private ModernButton _iccApply, _iccNotSet, _iccUnlimited, _iccRefresh;
        private Label _iccStatus, _iccSliderLabel;
        // GPU
        private Card _gpuPowerCard, _gpuTuneCard, _dbCard, _gfxCard;
        private ToggleSwitch _tgpToggle, _ppabToggle, _tppToggle;
        private SegmentedControl _dStateSeg;
        private ModernSlider _tppSlider;
        private ModernSlider _coreSlider, _memSlider, _clockSlider, _fpsSlider;
        private ModernButton _coreReset, _memReset, _clockReset, _fpsReset;
        private Label _dbStatus, _gfxStatus, _gpuAppsLabel;
        private ModernButton _dbUnlock, _dbNormal, _gfxRestart, _gfxHotSwitch, _gpuAppsRefresh;
        private SegmentedControl _gfxSeg;
        private readonly List<GraphicsSwitcherMode> _gfxModes = new List<GraphicsSwitcherMode>();
        private bool _syncing;
        private bool _voltageInited, _iccInited;
        private bool _gfxInit;
        private int _clockMinTick = 21, _clockMaxTick = 63;

        public PagePerformance(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavPerformance; } }
        public override string PageSubtitle { get { return Strings.PerfSubtitle; } }

        public override void Build() {
          BuildCpuPowerCard();
          BuildLoadLineCard();
          BuildVoltageCard();
          BuildIccCard();
          BuildGpuPowerCard();
          BuildGpuTuneCard();
          BuildDbCard();
          BuildGfxCard();
        }

        // ── 构建各卡片 ──────────────────────────────────────────────────────

        private void BuildCpuPowerCard() {
          _cpuCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_cpuCard);
          AddCardLabel(_cpuCard, Strings.CpuPowerMenu, 12.5f, Theme.TextDim, "lblCpuTitle");
          AddCardLabel(_cpuCard, Strings.PerfCpuPowerTip, 11.5f, Theme.TextFaint, "lblCpuHint", false, true);

          _cpuLimitToggle = new ToggleSwitch { BackColor = Theme.Card, Text = Strings.PerfCpuEnable };
          _cpuLimitToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            if (_cpuLimitToggle.Checked) {
              _cpuPowerSlider.Enabled = true;
              GuiSetCpuPower(_cpuPowerSlider.Value);
            } else {
              _cpuPowerSlider.Enabled = false;
              GuiClearCpuPower();
            }
          };
          _cpuCard.Controls.Add(_cpuLimitToggle);

          _cpuPowerSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 10, Maximum = IsTwoBytePL4Supported() ? 300 : 254, Value = 100, Step = 1, Suffix = " W" };
          _cpuPowerSlider.ValueChanged += (s, e) => {
            if (_syncing) return;
            if (_cpuLimitToggle.Checked) GuiSetCpuPower(_cpuPowerSlider.Value);
          };
          _cpuPowerSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            if (_cpuLimitToggle.Checked) AfterGuiChange();
          };
          _cpuCard.Controls.Add(_cpuPowerSlider);

          _smartPowerToggle = new ToggleSwitch { BackColor = Theme.Card, Text = Strings.PerfSmartPowerEnable };
          _smartPowerToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            GuiSetSmartPower(_smartPowerToggle.Checked);
          };
          _cpuCard.Controls.Add(_smartPowerToggle);
          AddCardLabel(_cpuCard, Strings.PerfSmartPowerTip, 10.5f, Theme.TextFaint, "lblSmartTip", false, true);

          AddCardLabel(_cpuCard, Strings.PerfPl4Label, 11.5f, Theme.TextFaint, "lblPl4Hint", false, true);
          _pl4Slider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 254, Value = 0, Step = 1, Suffix = " W" };
          _pl4Slider.ValueChanged += (s, e) => {
            if (_syncing) return;
            GuiSetPl4(_pl4Slider.Value);
          };
          _pl4Slider.DragCompleted += (s, e) => {
            if (_syncing) return;
            AfterGuiChange();
          };
          _cpuCard.Controls.Add(_pl4Slider);
        }

        private void BuildLoadLineCard() {
          _loadLineCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_loadLineCard);
          AddCardLabel(_loadLineCard, Strings.AcLoadLineMenu, 12.5f, Theme.TextDim, "lblLlTitle");
          _loadLineSeg = new SegmentedControl { BackColor = Theme.Card };
          _loadLineSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            int idx = _loadLineSeg.SelectedIndex;
            if (idx <= 0) {
              acLoadline = "null";
              SaveConfig("AcLoadLine");
            } else {
              acLoadline = idx.ToString();
              SetLoadLine(idx);
              SaveConfig("AcLoadLine");
            }
            AfterGuiChange();
          };
          _loadLineCard.Controls.Add(_loadLineSeg);
        }

        private void BuildVoltageCard() {
          _voltageCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_voltageCard);
          AddCardLabel(_voltageCard, Strings.CpuVoltageMenu, 12.5f, Theme.TextDim, "lblVTitle");
          _vStatus = AddCardLabel(_voltageCard, Strings.CpuVoltageDetecting, 12f, Theme.Text, "lblVStatus", true);

          _vCoreLabel = AddCardLabel(_voltageCard, Strings.CpuVoltageCoreMenu, 12f, Theme.TextDim, "lblVCore");
          _vCoreSlider = new ModernSlider { BackColor = Theme.Card, Minimum = -100, Maximum = 0, Value = 0, Step = 1 };
          _vCoreSlider.Formatter = v => v + " mV";
          _vCoreSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            ApplyCpuVoltageValue(false, _vCoreSlider.Value);
          };
          _voltageCard.Controls.Add(_vCoreSlider);
          _vCoreApply = MakeSmallButton(Strings.PerfApply, Theme.Card, ButtonKind.Primary);
          _vCoreApply.Click += (s, e) => { if (!_syncing) ApplyCpuVoltageValue(false, _vCoreSlider.Value); };
          _voltageCard.Controls.Add(_vCoreApply);
          _vCoreReset = MakeSmallButton(Strings.CpuVoltageRestoreDefault, Theme.Card, ButtonKind.Secondary);
          _vCoreReset.Click += (s, e) => { if (!_syncing) ApplyCpuVoltageValue(false, 0); };
          _voltageCard.Controls.Add(_vCoreReset);

          _vCacheLabel = AddCardLabel(_voltageCard, Strings.CpuVoltageCacheMenu, 12f, Theme.TextDim, "lblVCache");
          _vCacheSlider = new ModernSlider { BackColor = Theme.Card, Minimum = -100, Maximum = 0, Value = 0, Step = 1 };
          _vCacheSlider.Formatter = v => v + " mV";
          _vCacheSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            ApplyCpuVoltageValue(true, _vCacheSlider.Value);
          };
          _voltageCard.Controls.Add(_vCacheSlider);
          _vCacheApply = MakeSmallButton(Strings.PerfApply, Theme.Card, ButtonKind.Primary);
          _vCacheApply.Click += (s, e) => { if (!_syncing) ApplyCpuVoltageValue(true, _vCacheSlider.Value); };
          _voltageCard.Controls.Add(_vCacheApply);
          _vCacheReset = MakeSmallButton(Strings.CpuVoltageRestoreDefault, Theme.Card, ButtonKind.Secondary);
          _vCacheReset.Click += (s, e) => { if (!_syncing) ApplyCpuVoltageValue(true, 0); };
          _voltageCard.Controls.Add(_vCacheReset);

          _vCoreNotSet = MakeSmallButton(Strings.PerfNotSetCore, Theme.Card, ButtonKind.Ghost);
          _vCoreNotSet.Click += (s, e) => {
            cpuVoltageCore = "null";
            SaveConfig("CpuVoltageCoreOffset");
            AfterGuiChange();
          };
          _voltageCard.Controls.Add(_vCoreNotSet);
          _vCacheNotSet = MakeSmallButton(Strings.PerfNotSetCache, Theme.Card, ButtonKind.Ghost);
          _vCacheNotSet.Click += (s, e) => {
            cpuVoltageCache = "null";
            SaveConfig("CpuVoltageCacheOffset");
            AfterGuiChange();
          };
          _voltageCard.Controls.Add(_vCacheNotSet);
        }

        private void BuildIccCard() {
          _iccCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_iccCard);
          AddCardLabel(_iccCard, Strings.IccMaxMenu, 12.5f, Theme.TextDim, "lblIccTitle");
          _iccStatus = AddCardLabel(_iccCard, Strings.IccMaxXtuDetecting, 12f, Theme.Text, "lblIccStatus", true);

          _iccSliderLabel = AddCardLabel(_iccCard, Strings.IccMaxCurrent, 12f, Theme.TextDim, "lblIccCur");
          _iccSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 0, Value = 0, Step = 1 };
          _iccSlider.Formatter = v => {
            IccMaxXtuInfo info = IccMaxService.XtuInfo;
            if (info == null || info.SupportedValues == null || info.SupportedValues.Length == 0) return "--";
            int i = Math.Max(0, Math.Min(info.SupportedValues.Length - 1, v));
            return IccMaxService.FormatAmps(info.SupportedValues[i]);
          };
          _iccCard.Controls.Add(_iccSlider);

          _iccApply = MakeSmallButton(Strings.PerfApply, Theme.Card, ButtonKind.Primary);
          _iccApply.Click += (s, e) => {
            if (_syncing || iccMaxApplyingUi || iccMaxProbingUi) return;
            IccMaxXtuInfo info = IccMaxService.XtuInfo;
            if (info == null || info.SupportedValues == null || info.SupportedValues.Length == 0) return;
            int i = Math.Max(0, Math.Min(info.SupportedValues.Length - 1, _iccSlider.Value));
            decimal amps = info.SupportedValues[i];
            StartIccMaxXtuApply(amps, IccMaxService.FormatAmps(amps), false, null, true, true);
          };
          _iccCard.Controls.Add(_iccApply);

          _iccNotSet = MakeSmallButton(Strings.NotSet, Theme.Card, ButtonKind.Secondary);
          _iccNotSet.Click += (s, e) => {
            iccMax = "null";
            SaveConfig("IccMax");
            AfterGuiChange();
          };
          _iccCard.Controls.Add(_iccNotSet);

          _iccUnlimited = MakeSmallButton(Strings.Unlimited, Theme.Card, ButtonKind.Secondary);
          _iccUnlimited.Click += (s, e) => {
            IccMaxXtuInfo info = IccMaxService.XtuInfo;
            if (info == null || !info.SupportsUnlimited) return;
            StartIccMaxXtuApply(info.UnlimitedValue, IccMaxService.UnlimitedConfigValue, true, null, true, true);
          };
          _iccCard.Controls.Add(_iccUnlimited);

          _iccRefresh = MakeSmallButton(Strings.IccMaxRefresh, Theme.Card, ButtonKind.Ghost);
          _iccRefresh.SetFontPx(11.5f, FontStyle.Bold);
          _iccRefresh.Click += (s, e) => { if (!_syncing) StartIccMaxProbe(); };
          _iccCard.Controls.Add(_iccRefresh);
        }

        private void BuildGpuPowerCard() {
          _gpuPowerCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_gpuPowerCard);
          AddCardLabel(_gpuPowerCard, Strings.GpuPowerControlMenu, 12.5f, Theme.TextDim, "lblGpuPowTitle");

          _tgpToggle = new ToggleSwitch { BackColor = Theme.Card, Text = "TGP" };
          _tgpToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            tgpPower = _tgpToggle.Checked ? "on" : "off";
            GuiSetGpuPowerFlags();
            SaveConfig("TgpPower");
            AfterGuiChange();
          };
          _gpuPowerCard.Controls.Add(_tgpToggle);

          _ppabToggle = new ToggleSwitch { BackColor = Theme.Card, Text = "PPAB" };
          _ppabToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            ppabPower = _ppabToggle.Checked ? "on" : "off";
            GuiSetGpuPowerFlags();
            SaveConfig("PpabPower");
            AfterGuiChange();
          };
          _gpuPowerCard.Controls.Add(_ppabToggle);

          AddCardLabel(_gpuPowerCard, Strings.DStateSubMenu, 12f, Theme.TextDim, "lblDState");
          _dStateSeg = new SegmentedControl { BackColor = Theme.Card };
          _dStateSeg.Items = new[] { Strings.Standard, Strings.LowPower };
          _dStateSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            dState = _dStateSeg.SelectedIndex == 1 ? "low" : "normal";
            GuiSetGpuPowerFlags();
            SaveConfig("DState");
            AfterGuiChange();
          };
          _gpuPowerCard.Controls.Add(_dStateSeg);

          _tppToggle = new ToggleSwitch { BackColor = Theme.Card, Text = Strings.PerfTppEnable };
          _tppToggle.CheckedChanged += (s, e) => {
            if (_syncing) return;
            if (_tppToggle.Checked) {
              _tppSlider.Enabled = true;
              GuiSetTpp(_tppSlider.Value);
            } else {
              _tppSlider.Enabled = false;
              GuiClearTpp();
            }
          };
          _gpuPowerCard.Controls.Add(_tppToggle);

          _tppSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 20, Maximum = 254, Value = 60, Step = 1, Suffix = " W" };
          _tppSlider.ValueChanged += (s, e) => {
            if (_syncing) return;
            if (_tppToggle.Checked) GuiSetTpp(_tppSlider.Value);
          };
          _tppSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            if (_tppToggle.Checked) AfterGuiChange();
          };
          _gpuPowerCard.Controls.Add(_tppSlider);
        }

        private void BuildGpuTuneCard() {
          _gpuTuneCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_gpuTuneCard);
          AddCardLabel(_gpuTuneCard, Strings.PerfGpuTuneTitle, 12.5f, Theme.TextDim, "lblTuneTitle");

          // 核心超频
          AddCardLabel(_gpuTuneCard, Strings.GpuCoreOverclock, 12f, Theme.TextDim, "lblCore");
          _coreSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 18, Value = 0, Step = 1 };
          _coreSlider.Formatter = v => (v * 15) + " MHz";
          _coreSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            gpuCoreOverclock = _coreSlider.Value * 15;
            int val = gpuCoreOverclock;
            Task.Run(() => SetCoreClockOffset(val));
            SaveConfig("GpuCoreOverclock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_coreSlider);
          _coreReset = MakeSmallButton(Strings.PerfReset, Theme.Card, ButtonKind.Secondary);
          _coreReset.Click += (s, e) => {
            if (_syncing) return;
            gpuCoreOverclock = -1;
            Task.Run(() => SetCoreClockOffset(0));
            SaveConfig("GpuCoreOverclock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_coreReset);

          // 显存超频
          AddCardLabel(_gpuTuneCard, Strings.GpuMemoryOverclock, 12f, Theme.TextDim, "lblMem");
          _memSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 16, Value = 0, Step = 1 };
          _memSlider.Formatter = v => (v * 100) + " MHz";
          _memSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            gpuMemoryOverclock = _memSlider.Value * 100;
            int val = gpuMemoryOverclock;
            Task.Run(() => SetMemoryClockOffset(val));
            SaveConfig("GpuMemoryOverclock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_memSlider);
          _memReset = MakeSmallButton(Strings.PerfReset, Theme.Card, ButtonKind.Secondary);
          _memReset.Click += (s, e) => {
            if (_syncing) return;
            gpuMemoryOverclock = -1;
            Task.Run(() => SetMemoryClockOffset(0));
            SaveConfig("GpuMemoryOverclock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_memReset);

          // GPU 频率限制
          AddCardLabel(_gpuTuneCard, Strings.GpuClockMenu, 12f, Theme.TextDim, "lblClock");
          _clockSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 21, Maximum = 63, Value = 21, Step = 1 };
          _clockSlider.Formatter = v => (v * 10) + " MHz";
          _clockSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            gpuClock = _clockSlider.Value * 10;
            int val = gpuClock;
            Task.Run(() => SetGPUClockLimit(val));
            SaveConfig("GpuClock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_clockSlider);
          _clockReset = MakeSmallButton(Strings.Unlimited, Theme.Card, ButtonKind.Secondary);
          _clockReset.Click += (s, e) => {
            if (_syncing) return;
            gpuClock = 0;
            Task.Run(() => SetGPUClockReset());
            SaveConfig("GpuClock");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_clockReset);

          // 最大帧率
          AddCardLabel(_gpuTuneCard, Strings.MaxFrameRateMenu, 12f, Theme.TextDim, "lblFps");
          _fpsSlider = new ModernSlider { BackColor = Theme.Card, Minimum = 0, Maximum = 0, Value = 0, Step = 1 };
          _fpsSlider.Formatter = v => {
            if (frameRateMap == null || frameRateMap.Count == 0) return "--";
            int fps = IndexToFrameRate(v);
            return fps <= 0 ? Strings.Unlimited : fps + " FPS";
          };
          _fpsSlider.DragCompleted += (s, e) => {
            if (_syncing) return;
            maxFrameRate = IndexToFrameRate(_fpsSlider.Value);
            int val = maxFrameRate;
            Task.Run(() => NvApiWrapper.NVAPI_SetMaxFrameRate(val));
            SaveConfig("MaxFrameRate");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_fpsSlider);
          _fpsReset = MakeSmallButton(Strings.Unlimited, Theme.Card, ButtonKind.Secondary);
          _fpsReset.Click += (s, e) => {
            if (_syncing) return;
            maxFrameRate = -1;
            Task.Run(() => NvApiWrapper.NVAPI_SetMaxFrameRate(0));
            SaveConfig("MaxFrameRate");
            AfterGuiChange();
          };
          _gpuTuneCard.Controls.Add(_fpsReset);
        }

        private void BuildDbCard() {
          _dbCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_dbCard);
          AddCardLabel(_dbCard, Strings.DbVersionMenu, 12.5f, Theme.TextDim, "lblDbTitle");
          _dbStatus = AddCardLabel(_dbCard, "", 12f, Theme.Text, "lblDbStatus", true);
          _dbUnlock = MakeSmallButton(Strings.PerfUnlockDb, Theme.Card, ButtonKind.Primary);
          _dbUnlock.Click += (s, e) => { if (!_syncing) GuiUnlockDb(); };
          _dbCard.Controls.Add(_dbUnlock);
          _dbNormal = MakeSmallButton(Strings.DbNormal, Theme.Card, ButtonKind.Secondary);
          _dbNormal.Click += (s, e) => { if (!_syncing) GuiRestoreDbNormal(); };
          _dbCard.Controls.Add(_dbNormal);
        }

        private void BuildGfxCard() {
          _gfxCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_gfxCard);
          AddCardLabel(_gfxCard, Strings.GraphicsMode, 12.5f, Theme.TextDim, "lblGfxTitle");
          _gfxStatus = AddCardLabel(_gfxCard, Strings.GfxOnlyInternal, 11.5f, Theme.TextFaint, "lblGfxStatus", false, true);

          _gfxSeg = new SegmentedControl { BackColor = Theme.Card };
          _gfxSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            ApplyGfxMode(_gfxSeg.SelectedIndex);
          };
          _gfxCard.Controls.Add(_gfxSeg);

          _gfxRestart = MakeSmallButton(Strings.GpuRestartMenu, Theme.Card, ButtonKind.Secondary);
          _gfxRestart.Click += (s, e) => {
            if (MessageBox.Show(Host, Strings.GpuRestartConfirm, Strings.GpuRestartTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) {
              Task.Run(() => RestartGpu());
            }
          };
          _gfxCard.Controls.Add(_gfxRestart);

          _gfxHotSwitch = MakeSmallButton(Strings.HotSwitch, Theme.Card, ButtonKind.Secondary);
          _gfxHotSwitch.Click += (s, e) => {
            if (NvApiWrapper.NVAPI_SYS_UIControl(true) != 0)
              MessageBox.Show(Host, Strings.DdsInitFail, Strings.Warning, MessageBoxButtons.OK, MessageBoxIcon.Warning);
          };
          _gfxCard.Controls.Add(_gfxHotSwitch);

          _gpuAppsRefresh = MakeSmallButton(Strings.GpuAppsRefresh, Theme.Card, ButtonKind.Ghost);
          _gpuAppsRefresh.Click += (s, e) => { if (!_syncing) RefreshGpuApps(); };
          _gfxCard.Controls.Add(_gpuAppsRefresh);

          _gpuAppsLabel = AddCardLabel(_gfxCard, "", 11.5f, Theme.TextDim, "lblGpuApps", false, true);
        }

        private ModernButton MakeSmallButton(string text, Color back, ButtonKind kind) {
          var b = new ModernButton { Kind = kind, BackColor = back, Text = text };
          b.SetFontPx(11.5f, FontStyle.Bold);
          return b;
        }

        private Label AddCardLabel(Control parent, string text, float pt, Color color, string name, bool bold = false, bool wrap = false) {
          var lbl = new Label {
            Name = name,
            Text = text,
            Font = new Font(Theme.Family, pt, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color,
            BackColor = Theme.Card,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
          };
          parent.Controls.Add(lbl);
          return lbl;
        }

        // ── 布局 ─────────────────────────────────────────────────────────────

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(420, w - PadX * 2);
          int gap = 14;
          int y = 8;

          _cpuCard.Visible = isCPUPowerControlSupported;
          if (isCPUPowerControlSupported) {
            _cpuCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(266));
            LayoutCpuCard(contentW);
            y += 266 + gap;
          }

          bool hasLoadLine = IsLoadLineSupported();
          _loadLineCard.Visible = hasLoadLine;
          if (hasLoadLine) {
            _loadLineCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(100));
            LayoutLoadLineCard(contentW);
            y += 100 + gap;
          }

          bool intel = CpuVoltageService.IsIntelCpu();
          _voltageCard.Visible = intel;
          if (intel) {
            _voltageCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(206));
            LayoutVoltageCard(contentW);
            y += 206 + gap;
          }

          bool iccSupported = IccMaxService.IsIntelPlatform() || IccMaxService.SupportsWmiIccMax(platformSettings);
          _iccCard.Visible = iccSupported;
          if (iccSupported) {
            _iccCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(168));
            LayoutIccCard(contentW);
            y += 168 + gap;
          }

          _gpuPowerCard.Visible = hasNVIDIAGpu;
          if (hasNVIDIAGpu) {
            bool tpp = platformSettings != null && platformSettings.TppSupport;
            _tppToggle.Visible = tpp;
            _tppSlider.Visible = tpp;
            int h = tpp ? 222 : 140;
            _gpuPowerCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h));
            LayoutGpuPowerCard(contentW, h);
            y += h + gap;
          }

          _gpuTuneCard.Visible = hasNVIDIAGpu;
          if (hasNVIDIAGpu) {
            _gpuTuneCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(216));
            LayoutGpuTuneCard(contentW);
            y += 216 + gap;
          }

          _dbCard.Visible = hasNVIDIAGpu;
          if (hasNVIDIAGpu) {
            _dbCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(124));
            LayoutDbCard(contentW);
            y += 124 + gap;
          }

          // 显卡模式切换走 BIOS WMI，不依赖当前是否检测到独显；
          // 集显（UMA）模式下独显被 BIOS 屏蔽时也必须保留入口，否则无法切回混合/独显。
          bool hasGfx = GetSupportedGfxModes() != 0;
          _gfxCard.Visible = hasGfx;
          if (hasGfx) {
            int h = 236;
            _gfxCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h));
            LayoutGfxCard(contentW, h);
            y += h + gap;
          }

          SetContentHeight(y + 16);
        }

        private void LayoutCpuCard(int w) {
          _cpuCard.Controls["lblCpuTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _cpuCard.Controls["lblCpuHint"].SetBounds(Theme.S(18), Theme.S(34), Theme.S(w - 36), Theme.S(34));
          _cpuLimitToggle.SetBounds(Theme.S(18), Theme.S(74), Theme.S(220), Theme.S(30));
          _cpuPowerSlider.SetBounds(Theme.S(18), Theme.S(108), Theme.S(w - 36), Theme.S(36));
          _smartPowerToggle.SetBounds(Theme.S(18), Theme.S(150), Theme.S(260), Theme.S(30));
          _cpuCard.Controls["lblSmartTip"].SetBounds(Theme.S(290), Theme.S(150), Theme.S(w - 308), Theme.S(30));
          _cpuCard.Controls["lblPl4Hint"].SetBounds(Theme.S(18), Theme.S(186), Theme.S(w - 36), Theme.S(22));
          _pl4Slider.SetBounds(Theme.S(18), Theme.S(212), Theme.S(w - 36), Theme.S(36));
        }

        private void LayoutLoadLineCard(int w) {
          _loadLineCard.Controls["lblLlTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _loadLineSeg.SetBounds(Theme.S(18), Theme.S(44), Theme.S(Math.Min(640, w - 36)), Theme.S(38));
        }

        private void LayoutVoltageCard(int w) {
          _voltageCard.Controls["lblVTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _vStatus.SetBounds(Theme.S(18), Theme.S(34), Theme.S(w - 36), Theme.S(22));

          int labelW = 64, btnW = 78, gap = 8;
          int sliderW = Math.Max(80, w - 18 - labelW - 8 - btnW - gap - btnW - 18);

          _vCoreLabel.SetBounds(Theme.S(18), Theme.S(64), Theme.S(labelW), Theme.S(32));
          _vCoreSlider.SetBounds(Theme.S(18 + labelW + 8), Theme.S(63), Theme.S(sliderW), Theme.S(34));
          _vCoreApply.SetBounds(Theme.S(18 + labelW + 8 + sliderW + gap), Theme.S(64), Theme.S(btnW), Theme.S(32));
          _vCoreReset.SetBounds(Theme.S(18 + labelW + 8 + sliderW + gap + btnW + gap), Theme.S(64), Theme.S(btnW), Theme.S(32));

          _vCacheLabel.SetBounds(Theme.S(18), Theme.S(106), Theme.S(labelW), Theme.S(32));
          _vCacheSlider.SetBounds(Theme.S(18 + labelW + 8), Theme.S(105), Theme.S(sliderW), Theme.S(34));
          _vCacheApply.SetBounds(Theme.S(18 + labelW + 8 + sliderW + gap), Theme.S(106), Theme.S(btnW), Theme.S(32));
          _vCacheReset.SetBounds(Theme.S(18 + labelW + 8 + sliderW + gap + btnW + gap), Theme.S(106), Theme.S(btnW), Theme.S(32));

          _vCoreNotSet.SetBounds(Theme.S(18), Theme.S(152), Theme.S(130), Theme.S(32));
          _vCacheNotSet.SetBounds(Theme.S(156), Theme.S(152), Theme.S(130), Theme.S(32));
        }

        private void LayoutIccCard(int w) {
          _iccCard.Controls["lblIccTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _iccStatus.SetBounds(Theme.S(18), Theme.S(34), Theme.S(w - 36), Theme.S(22));
          _iccSliderLabel.SetBounds(Theme.S(18), Theme.S(60), Theme.S(w - 36), Theme.S(20));
          int btnW = 64, gap = 8;
          int sliderW = Math.Max(80, w - 18 - btnW - gap - 76 - 18);
          _iccSlider.SetBounds(Theme.S(18), Theme.S(88), Theme.S(sliderW), Theme.S(34));
          _iccApply.SetBounds(Theme.S(18 + sliderW + gap), Theme.S(88), Theme.S(btnW), Theme.S(32));
          _iccNotSet.SetBounds(Theme.S(18 + sliderW + gap + btnW + gap), Theme.S(88), Theme.S(76), Theme.S(32));
          _iccUnlimited.SetBounds(Theme.S(18), Theme.S(128), Theme.S(120), Theme.S(30));
          _iccRefresh.SetBounds(Theme.S(146), Theme.S(128), Theme.S(180), Theme.S(30));
        }

        private void LayoutGpuPowerCard(int w, int h) {
          _gpuPowerCard.Controls["lblGpuPowTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _tgpToggle.SetBounds(Theme.S(18), Theme.S(40), Theme.S(160), Theme.S(30));
          _ppabToggle.SetBounds(Theme.S(190), Theme.S(40), Theme.S(160), Theme.S(30));
          _gpuPowerCard.Controls["lblDState"].SetBounds(Theme.S(18), Theme.S(84), Theme.S(70), Theme.S(32));
          _dStateSeg.SetBounds(Theme.S(92), Theme.S(81), Theme.S(240), Theme.S(38));
          if (_tppToggle.Visible) {
            _tppToggle.SetBounds(Theme.S(18), Theme.S(132), Theme.S(180), Theme.S(30));
            _tppSlider.SetBounds(Theme.S(18), Theme.S(170), Theme.S(w - 36), Theme.S(36));
          }
        }

        private void LayoutGpuTuneCard(int w) {
          _gpuTuneCard.Controls["lblTuneTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          int labelW = 112, btnW = 64, gap = 8;
          int sliderW = Math.Max(80, w - 18 - labelW - 8 - btnW - 18);
          LayoutTuneRow(_gpuTuneCard, "lblCore", _coreSlider, _coreReset, 44, labelW, sliderW, btnW, gap);
          LayoutTuneRow(_gpuTuneCard, "lblMem", _memSlider, _memReset, 84, labelW, sliderW, btnW, gap);
          LayoutTuneRow(_gpuTuneCard, "lblClock", _clockSlider, _clockReset, 124, labelW, sliderW, btnW, gap);
          LayoutTuneRow(_gpuTuneCard, "lblFps", _fpsSlider, _fpsReset, 164, labelW, sliderW, btnW, gap);
        }

        private void LayoutTuneRow(Control card, string labelName, ModernSlider slider, ModernButton reset, int y, int labelW, int sliderW, int btnW, int gap) {
          card.Controls[labelName].SetBounds(Theme.S(18), Theme.S(y), Theme.S(labelW), Theme.S(32));
          slider.SetBounds(Theme.S(18 + labelW + 8), Theme.S(y - 1), Theme.S(sliderW), Theme.S(34));
          reset.SetBounds(Theme.S(18 + labelW + 8 + sliderW + gap), Theme.S(y), Theme.S(btnW), Theme.S(32));
        }

        private void LayoutDbCard(int w) {
          _dbCard.Controls["lblDbTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _dbStatus.SetBounds(Theme.S(18), Theme.S(36), Theme.S(w - 36), Theme.S(22));
          _dbUnlock.SetBounds(Theme.S(18), Theme.S(72), Theme.S(140), Theme.S(34));
          _dbNormal.SetBounds(Theme.S(168), Theme.S(72), Theme.S(140), Theme.S(34));
        }

        private void LayoutGfxCard(int w, int h) {
          _gfxCard.Controls["lblGfxTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _gfxStatus.SetBounds(Theme.S(18), Theme.S(34), Theme.S(w - 36), Theme.S(34));
          _gfxSeg.SetBounds(Theme.S(18), Theme.S(74), Theme.S(Math.Min(600, w - 36)), Theme.S(38));
          _gfxRestart.SetBounds(Theme.S(18), Theme.S(124), Theme.S(130), Theme.S(32));
          _gfxHotSwitch.SetBounds(Theme.S(156), Theme.S(124), Theme.S(120), Theme.S(32));
          _gpuAppsRefresh.SetBounds(Theme.S(284), Theme.S(124), Theme.S(110), Theme.S(32));
          _gpuAppsLabel.SetBounds(Theme.S(18), Theme.S(164), Theme.S(w - 36), Theme.S(60));
        }

        // ── 激活 / 刷新 / 同步 ───────────────────────────────────────────────

        public override void OnActivated() {
          if (CpuVoltageService.IsIntelCpu() && !cpuVoltageProbeStarted) StartCpuVoltageProbe();
          if (IccMaxService.IsIntelPlatform() && !IccMaxService.XtuProbed && !iccMaxProbingUi) StartIccMaxProbe();
          // 显卡模式切换走 BIOS WMI，不依赖 hasNVIDIAGpu；UMA 模式下也必须初始化选项
          if (!_gfxInit && GetSupportedGfxModes() != 0) {
            _gfxInit = true;
            InitGfxSegments();
          }
          if (hasNVIDIAGpu) {
            if (nvidiaApiAvailable) {
              if (frameRateMap == null || frameRateMap.Count == 0) InitFrameRateMap();
              if (frameRateMap != null && frameRateMap.Count > 0) {
                _fpsSlider.Maximum = frameRateMap.Count - 1;
                _fpsSlider.Visible = true;
                _fpsReset.Visible = true;
              } else {
                _fpsSlider.Visible = false;
                _fpsReset.Visible = false;
              }
            } else {
              _fpsSlider.Visible = false;
              _fpsReset.Visible = false;
            }
            RefreshGpuApps();
          }
          SyncFromState();
        }

        private void InitGfxSegments() {
          _gfxModes.Clear();
          List<string> labels = new List<string>();
          byte supported = GetSupportedGfxModes();
          bool supportsUMA = (supported & 0x01) != 0;
          bool supportsHybrid = (supported & 0x02) != 0;
          bool supportsDiscrete = (supported & 0x04) != 0;
          bool supportsDDS = (supported & 0x08) != 0;
          if (supportsDDS || NvGraphicsMode == GraphicsSwitcherMode.Optimus) { _gfxModes.Add(GraphicsSwitcherMode.Optimus); labels.Add("NVIDIA Advanced Optimus"); }
          if (supportsDiscrete || NvGraphicsMode == GraphicsSwitcherMode.Discrete) { _gfxModes.Add(GraphicsSwitcherMode.Discrete); labels.Add("Discrete"); }
          if (supportsUMA || NvGraphicsMode == GraphicsSwitcherMode.UMAMode) { _gfxModes.Add(GraphicsSwitcherMode.UMAMode); labels.Add("UMA"); }
          if (supportsHybrid || NvGraphicsMode == GraphicsSwitcherMode.Hybrid) { _gfxModes.Add(GraphicsSwitcherMode.Hybrid); labels.Add("Hybrid"); }
          _gfxSeg.Items = labels.ToArray();
          bool hot = supportHotSwitch && nvidiaApiAvailable && (NvGraphicsMode == GraphicsSwitcherMode.Optimus || NvGraphicsMode == GraphicsSwitcherMode.Hybrid);
          _gfxHotSwitch.Visible = hot;
        }

        private void ApplyGfxMode(int index) {
          if (index < 0 || index >= _gfxModes.Count) return;
          GraphicsSwitcherMode mode = _gfxModes[index];
          if (mode == GraphicsSwitcherMode.UMAMode) {
            if (MessageBox.Show(Host, Strings.GfxUMAConfirm, Strings.GfxUMATitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) {
              SyncFromState();
              return;
            }
          }
          string name = mode == GraphicsSwitcherMode.Optimus ? "NVIDIA Advanced Optimus" :
                        mode == GraphicsSwitcherMode.Discrete ? "Discrete" :
                        mode == GraphicsSwitcherMode.UMAMode ? "UMA" : "Hybrid";
          if (SetGfxMode(mode)) {
            MessageBox.Show(Host, Strings.GfxSwitchedTo(name), Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Information);
          } else {
            SetGfxMode(NvGraphicsMode);
            MessageBox.Show(Host, Strings.GfxUnsupported, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Information);
            SyncFromState();
          }
        }

        private void RefreshGpuApps() {
          try {
            var apps = GetGpuApps();
            if (apps == null || apps.Count == 0) {
              _gpuAppsLabel.Text = Strings.GpuAppsMenu + ": " + Strings.GpuAppsNone;
              return;
            }
            string text = Strings.GpuAppsMenu + ": " + string.Join(", ", apps.Take(8).Select(a => a.ProcessName + " (" + a.ProcessId + ")"));
            _gpuAppsLabel.Text = text;
          } catch {
            _gpuAppsLabel.Text = Strings.GpuAppsMenu + ": --";
          }
        }

        public override void RefreshData() {
          if (!Visible) return;

          // CPU 降压状态
          if (_voltageCard.Visible) RefreshVoltageStatus();
          // IccMax 状态
          if (_iccCard.Visible) RefreshIccStatus();
          // DB 状态
          if (_dbCard.Visible) RefreshDbStatus();
        }

        private void RefreshVoltageStatus() {
          CpuVoltageBackendKind backend;
          CpuVoltageReading reading;
          string lastError, xtuError;
          if (!CpuVoltageService.TryGetSnapshot(out backend, out reading, out lastError, out xtuError)) {
            _vStatus.Text = Strings.CpuVoltageDetecting;
            return;
          }
          bool busy = cpuVoltageBusyUi || cpuVoltageProbingUi;
          string status;
          if (busy) status = Strings.CpuVoltageDetecting;
          else if (backend == CpuVoltageBackendKind.Xtu) status = Strings.CpuVoltageStatusXtuDirect;
          else if (backend == CpuVoltageBackendKind.Bios) status = string.IsNullOrEmpty(xtuError) ? Strings.CpuVoltageStatusBios : Strings.CpuVoltageStatusBiosFallback;
          else status = Strings.CpuVoltageStatusUnavailable;

          bool hasCore = !busy && reading != null && reading.CoreEnabled && (backend == CpuVoltageBackendKind.Xtu || backend == CpuVoltageBackendKind.Bios);
          bool hasCache = !busy && reading != null && reading.SupportsCache && reading.CacheEnabled && backend == CpuVoltageBackendKind.Xtu;

          string coreText = hasCore ? (reading.ValuesKnown ? reading.Core + " mV" : "--") : "--";
          string cacheText = hasCache ? (reading.ValuesKnown && reading.Cache.HasValue ? reading.Cache.Value + " mV" : "--") : "--";
          string full = status + "  ·  Core: " + coreText + "  ·  Cache: " + cacheText;
          if (_vStatus.Text != full) _vStatus.Text = full;

          _vCoreSlider.Enabled = hasCore;
          _vCoreApply.Enabled = hasCore;
          _vCoreReset.Enabled = hasCore;
          _vCoreNotSet.Enabled = hasCore;
          _vCacheSlider.Enabled = hasCache;
          _vCacheApply.Enabled = hasCache;
          _vCacheReset.Enabled = hasCache;
          _vCacheNotSet.Enabled = hasCache;

          if (!_voltageInited && hasCore) {
            _voltageInited = true;
            _syncing = true;
            try {
              int coreVal = reading.ValuesKnown ? reading.Core : (CpuVoltageService.ParseOffset(cpuVoltageCore) ?? 0);
              _vCoreSlider.Value = Math.Max(-100, Math.Min(0, coreVal));
              if (hasCache) {
                int cacheVal = reading.ValuesKnown && reading.Cache.HasValue ? reading.Cache.Value : (CpuVoltageService.ParseOffset(cpuVoltageCache) ?? 0);
                _vCacheSlider.Value = Math.Max(-100, Math.Min(0, cacheVal));
              }
            } finally { _syncing = false; }
          }
        }

        private void RefreshIccStatus() {
          if (!IccMaxService.IsIntelPlatform()) {
            _iccStatus.Text = Strings.PerfIccNotSupported;
            _iccSlider.Enabled = false;
            _iccApply.Enabled = false;
            _iccNotSet.Enabled = false;
            _iccUnlimited.Enabled = false;
            _iccRefresh.Enabled = false;
            return;
          }
          IccMaxXtuInfo info = IccMaxService.XtuInfo;
          bool supported = !iccMaxProbingUi && info != null && info.SupportedValues != null && info.SupportedValues.Length >= 2;
          bool busy = iccMaxProbingUi || iccMaxApplyingUi;
          string status;
          if (iccMaxApplyingUi) status = Strings.IccMaxApplyInProgress;
          else if (iccMaxProbingUi || (!IccMaxService.XtuProbed && !supported)) status = Strings.IccMaxXtuDetecting;
          else if (supported) status = string.Format(Strings.IccMaxXtuRange, IccMaxService.FormatNumber(info.MinFinite), IccMaxService.FormatNumber(info.MaxFinite), IccMaxService.FormatNumber(info.Step));
          else status = Strings.IccMaxXtuUnsupported;

          string cur = supported ? (info.ActiveIsUnlimited ? Strings.Unlimited : IccMaxService.FormatAmps(info.ActiveRaw)) : "--";
          string full = status + "  ·  " + Strings.IccMaxCurrent + " " + cur;
          if (_iccStatus.Text != full) _iccStatus.Text = full;

          _iccSlider.Enabled = supported && !busy;
          _iccApply.Enabled = supported && !busy;
          _iccNotSet.Enabled = !busy;
          _iccUnlimited.Enabled = supported && info.SupportsUnlimited && !busy;
          _iccRefresh.Enabled = !busy;

          if (supported && !busy) {
            int maxIndex = info.SupportedValues.Length - 1;
            if (_iccSlider.Maximum != maxIndex) _iccSlider.Maximum = maxIndex;
            if (!_iccInited || !_iccSlider.Enabled) {
              _iccInited = true;
              _syncing = true;
              try {
                _iccSlider.Value = FindIccMaxInitialIndex(info);
              } finally { _syncing = false; }
            }
          }
        }

        private bool _dbWasUnlocked;

        private void RefreshDbStatus() {
          bool unlocked = DBVersion == 1;
          if (unlocked) {
            _dbStatus.Text = Strings.DbUnlocked + " · " + Strings.UnavailableReasonTip(countDB + 1);
          } else {
            _dbStatus.Text = Strings.DbNormal;
          }
          _dbUnlock.Enabled = !unlocked;
          _dbNormal.Enabled = unlocked;
          if (unlocked == _dbWasUnlocked) return;
          _dbWasUnlocked = unlocked;
          if (unlocked) {
            // 解锁 DB 期间锁定 GPU 功耗/调节控件
            SetChildrenEnabled(_gpuPowerCard, false);
            SetChildrenEnabled(_gpuTuneCard, false);
          } else {
            SyncFromState();
          }
        }

        private void SetChildrenEnabled(Control parent, bool enabled) {
          foreach (Control c in parent.Controls) {
            if (c is Label) continue;
            if (c.Enabled != enabled) c.Enabled = enabled;
          }
        }

        public override void SyncFromState() {
          _syncing = true;
          try {
            // CPU 功耗
            if (isCPUPowerControlSupported) {
              bool limited = cpuPower != "null" && cpuPower != "max";
              _cpuLimitToggle.SetCheckedSilent(limited);
              _cpuPowerSlider.Enabled = limited;
              if (cpuPower == "max") {
                _cpuPowerSlider.Value = 254;
                _cpuLimitToggle.SetCheckedSilent(true);
                _cpuPowerSlider.Enabled = true;
              } else if (limited) {
                int watts;
                string raw = cpuPower.Replace(" W", "").Trim();
                if (int.TryParse(raw, out watts) && watts >= 10 && watts <= _cpuPowerSlider.Maximum) _cpuPowerSlider.Value = watts;
              }
              _smartPowerToggle.SetCheckedSilent(smartPower == "on");
              int pl4 = 0;
              if (pl4Power != null && pl4Power.Contains(" W")) {
                int.TryParse(pl4Power.Replace(" W", "").Trim(), out pl4);
              }
              _pl4Slider.Value = Math.Max(0, Math.Min(254, pl4));
            }
            // AC Load line
            if (IsLoadLineSupported()) {
              int levels = GetLoadLineSupportLevels();
              if (_loadLineSeg.Items == null || _loadLineSeg.Items.Length != levels + 1) {
                string[] items = new string[levels + 1];
                items[0] = Strings.NotSet;
                for (int i = 1; i <= levels; i++) items[i] = (180 - 10 * i).ToString();
                _loadLineSeg.Items = items;
              }
              int ll = 0;
              int parsed;
              if (acLoadline != "null" && int.TryParse(acLoadline, out parsed)) ll = parsed;
              _loadLineSeg.SetSelectedSilent(Math.Max(0, Math.Min(levels, ll)));
            }
            // GPU 功耗
            if (hasNVIDIAGpu) {
              _tgpToggle.SetCheckedSilent(tgpPower == "on");
              _ppabToggle.SetCheckedSilent(ppabPower == "on");
              _dStateSeg.SetSelectedSilent(dState == "low" ? 1 : 0);
              bool tppOn = tppPower != "null" && tppPower != "max";
              _tppToggle.SetCheckedSilent(tppOn || tppPower == "max");
              _tppSlider.Enabled = tppOn || tppPower == "max";
              if (platformSettings != null && platformSettings.TppSupport) {
                if (tppPower == "max") _tppSlider.Value = 254;
                else if (tppOn) {
                  int tw;
                  if (int.TryParse(tppPower.Replace(" W", "").Trim(), out tw)) _tppSlider.Value = Math.Max(20, Math.Min(254, tw));
                }
              }
              // GPU 调节
              _coreSlider.Value = gpuCoreOverclock >= 0 ? Math.Max(0, Math.Min(18, gpuCoreOverclock / 15)) : 0;
              _memSlider.Value = gpuMemoryOverclock >= 0 ? Math.Max(0, Math.Min(16, gpuMemoryOverclock / 100)) : 0;
              int clockMax = graphicsBoostClock > 0 ? (graphicsBoostClock + 300) / 10 : 63;
              if (clockMax < 21) clockMax = 21;
              _clockMaxTick = clockMax;
              if (_clockSlider.Maximum != clockMax) _clockSlider.Maximum = clockMax;
              int clockTick = gpuClock >= 210 ? Math.Max(21, Math.Min(clockMax, gpuClock / 10)) : 21;
              _clockSlider.Value = clockTick;
              if (nvidiaApiAvailable && frameRateMap != null && frameRateMap.Count > 0) {
                if (maxFrameRate >= 0) _fpsSlider.Value = FrameRateToIndex(maxFrameRate);
                else _fpsSlider.Value = 0;
              }
            }
            // 显卡模式（走 BIOS WMI，独立于 hasNVIDIAGpu：UMA 模式下也要能正确显示当前模式）
            if (_gfxInit && _gfxModes.Count > 0) {
              int idx = _gfxModes.IndexOf(NvGraphicsMode);
              if (idx < 0) {
                var cur = GetGfxMode();
                idx = _gfxModes.IndexOf(cur);
              }
              _gfxSeg.SetSelectedSilent(idx);
            }
          } finally {
            _syncing = false;
          }
          RefreshDbStatus();
        }
      }
    }
  }
}
