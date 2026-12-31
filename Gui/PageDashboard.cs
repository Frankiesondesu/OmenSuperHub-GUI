using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using OmenSuperHub.Gui;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.GpuAppManager;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PageDashboard : PageBase {
        private readonly MetricCard[] _metrics = new MetricCard[4];
        private LineChart _tempChart, _powerChart;
        private Card _presetCard, _fanCard, _hwCard;
        private Label _presetName, _presetDesc, _fanValue, _fanMode;
        private Label _hwTitle;
        private readonly Label[] _hwCols = new Label[6];
        private ModernButton[] _presetBtns;
        private string[] _presetKeys;
        private DateTime _lastSample = DateTime.MinValue;
        private int _hwInfoLoaded;
        private volatile string[] _hwTexts;
        private bool _hwApplied;
        private (bool cpu, bool gpu, bool available, bool cpuReady, bool gpuReady, bool ready,
                 float ct, float gt, float cp, float gp, float cf, float gf, int? cmax, int? gmax)? _metricsState;
        private (int first, int second, int third, bool three, string mode, string table)? _fanState;
        private string _displayedPreset;
        private int _displayedNamesRevision = -1;

        public PageDashboard(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavDashboard; } }
        public override string PageSubtitle { get { return Strings.DashSubtitle; } }

        public override void Build() {
          string[] titles = { Strings.MonitorCpuTempLabel, Strings.MonitorCpuPowerLabel, Strings.MonitorGpuTempLabel, Strings.MonitorGpuPowerLabel };
          Color[] colors = { Theme.Accent, Theme.Orange, Theme.Blue, Theme.Green };
          string[] units = { "°C", "W", "°C", "W" };
          for (int i = 0; i < 4; i++) {
            _metrics[i] = new MetricCard { Title = titles[i], Unit = units[i], AccentColor = colors[i], BackColor = Theme.Bg };
            Content.Controls.Add(_metrics[i]);
          }

          _tempChart = new LineChart { AutoRange = true, Unit = "°", BackColor = Theme.Bg };
          _tempChart.AddSeries("CPU", Theme.Accent);
          _tempChart.AddSeries("GPU", Theme.Blue);
          Content.Controls.Add(_tempChart);

          _powerChart = new LineChart { FixedMax = 0f, Unit = "W", BackColor = Theme.Bg };
          _powerChart.AddSeries("CPU", Theme.Orange);
          _powerChart.AddSeries("GPU", Theme.Green);
          Content.Controls.Add(_powerChart);

          // 当前预设卡片
          _presetCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_presetCard);
          _presetCard.Controls.Add(MakeLabel(Strings.DashPresetCard, 12.5f, Theme.TextDim, Theme.Card, ContentAlignment.MiddleLeft, "lblPresetTitle"));
          _presetName = MakeLabel("--", 21f, Theme.Text, Theme.Card, ContentAlignment.MiddleLeft, "lblPresetName", true);
          _presetCard.Controls.Add(_presetName);
          _presetDesc = MakeLabel("", 11.5f, Theme.TextDim, Theme.Card, ContentAlignment.TopLeft, "lblPresetDesc");
          _presetCard.Controls.Add(_presetDesc);
          _presetKeys = PresetOrder;
          _presetBtns = new ModernButton[_presetKeys.Length];
          for (int i = 0; i < _presetKeys.Length; i++) {
            string key = _presetKeys[i];
            var btn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Enabled = IsPresetAvailable(key) };
            btn.SetFontPx(12.5f, FontStyle.Bold);
            btn.Click += (s, e) => { GuiApplyPreset(key); };
            _presetBtns[i] = btn;
            _presetCard.Controls.Add(btn);
          }

          // 风扇卡片
          _fanCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_fanCard);
          _fanCard.Controls.Add(MakeLabel(Strings.DashFanCard, 12.5f, Theme.TextDim, Theme.Card, ContentAlignment.MiddleLeft, "lblFanTitle"));
          _fanValue = MakeLabel("--", 23f, Theme.Text, Theme.Card, ContentAlignment.MiddleLeft, "lblFanValue", true);
          _fanCard.Controls.Add(_fanValue);
          _fanMode = MakeLabel("", 12f, Theme.TextDim, Theme.Card, ContentAlignment.MiddleLeft, "lblFanMode", true);
          _fanCard.Controls.Add(_fanMode);

          // 硬件信息卡片
          _hwCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_hwCard);
          _hwTitle = MakeLabel(Strings.DashHardwareCard, 12.5f, Theme.TextDim, Theme.Card, ContentAlignment.MiddleLeft, "lblHwTitle");
          _hwCard.Controls.Add(_hwTitle);
          for (int i = 0; i < 6; i++) {
            _hwCols[i] = MakeLabel("", 12f, Theme.Text, Theme.Card, ContentAlignment.MiddleLeft, "lblHw" + i, true);
            _hwCard.Controls.Add(_hwCols[i]);
          }
        }

        private Label MakeLabel(string text, float pt, Color color, Color back, ContentAlignment align, string name, bool ellipsis = false) {
          return new Label {
            Name = name,
            Text = text,
            Font = new Font(Theme.Family, pt, FontStyle.Regular),
            ForeColor = color,
            BackColor = back,
            AutoSize = false,
            TextAlign = align,
            AutoEllipsis = ellipsis,
            UseMnemonic = false
          };
        }

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(400, w - PadX * 2);
          int gap = 14;

          int cw = (contentW - gap * 3) / 4;
          for (int i = 0; i < 4; i++) {
            _metrics[i].SetBounds(Theme.S(PadX + i * (cw + gap)), Theme.S(8), Theme.S(cw), Theme.S(118));
          }

          int halfW = (contentW - gap) / 2;
          int chartH = 320;
          _tempChart.SetBounds(Theme.S(PadX), Theme.S(140), Theme.S(halfW), Theme.S(chartH));
          _powerChart.SetBounds(Theme.S(PadX + halfW + gap), Theme.S(140), Theme.S(halfW), Theme.S(chartH));

          // 预设按钮 3 列排布，12 个预设占 4 行；卡片高度需容纳 4 行按钮
          int cardY = 140 + chartH + 14, cardH = 308;
          _presetCard.SetBounds(Theme.S(PadX), Theme.S(cardY), Theme.S(halfW), Theme.S(cardH));
          LayoutPresetCard(halfW, cardH);

          _fanCard.SetBounds(Theme.S(PadX + halfW + gap), Theme.S(cardY), Theme.S(halfW), Theme.S(cardH));
          LayoutFanCard(halfW, cardH);

          _hwCard.SetBounds(Theme.S(PadX), Theme.S(cardY + cardH + gap), Theme.S(contentW), Theme.S(96));
          LayoutHwCard(contentW, 96);

          SetContentHeight(cardY + cardH + gap + 96 + 22);
        }

        private void LayoutPresetCard(int w, int h) {
          int x = 18;
          Control title = _presetCard.Controls["lblPresetTitle"];
          title.SetBounds(Theme.S(x), Theme.S(12), Theme.S(w - x * 2), Theme.S(20));
          _presetName.SetBounds(Theme.S(x), Theme.S(34), Theme.S(w - x * 2), Theme.S(36));
          _presetDesc.SetBounds(Theme.S(x), Theme.S(74), Theme.S(w - x * 2), Theme.S(40));
          int btnGap = 8;
          int btnW = (w - x * 2 - btnGap * 2) / 3;
          int btnH = 34;
          for (int i = 0; i < _presetBtns.Length; i++) {
            int col = i % 3, row = i / 3;
            _presetBtns[i].SetBounds(
              Theme.S(x + col * (btnW + btnGap)),
              Theme.S(124 + row * (btnH + btnGap)),
              Theme.S(btnW), Theme.S(btnH));
          }
        }

        private void LayoutFanCard(int w, int h) {
          int x = 18;
          _fanCard.Controls["lblFanTitle"].SetBounds(Theme.S(x), Theme.S(12), Theme.S(w - x * 2), Theme.S(20));
          _fanValue.SetBounds(Theme.S(x), Theme.S(56), Theme.S(w - x * 2), Theme.S(46));
          _fanMode.SetBounds(Theme.S(x), Theme.S(122), Theme.S(w - x * 2), Theme.S(60));
        }

        private void LayoutHwCard(int w, int h) {
          int x = 18;
          _hwTitle.SetBounds(Theme.S(x), Theme.S(10), Theme.S(w - x * 2), Theme.S(20));
          int colW = (w - x * 2) / 3;
          for (int i = 0; i < 6; i++) {
            int col = i % 3, row = i / 3;
            _hwCols[i].SetBounds(Theme.S(x + col * colW), Theme.S(36 + row * 26), Theme.S(colW - 8), Theme.S(24));
          }
        }

        public override void OnActivated() {
          if (_hwInfoLoaded == 0) {
            _hwInfoLoaded = 1;
            LoadHardwareInfoAsync();
          }
        }

        private void LoadHardwareInfoAsync() {
          System.Threading.Tasks.Task.Run(() => {
            string cpu = "未知", gpu = "未知", adapter = "--";
            try { cpu = GetCpuModel(); } catch { }
            try { var gpus = GetAllGpuNamesList(); if (gpus != null && gpus.Count > 0) gpu = string.Join(" / ", gpus); } catch { }
            try { int ap = GetAdapterPower(); if (ap > 0) adapter = ap + "W"; } catch { }
            string[] cols = {
              Strings.SysModelName + ": " + (deviceDisplayName ?? "未知"),
              Strings.SysCpu + ": " + cpu,
              "GPU: " + gpu,
              Strings.SysBiosVersion + ": " + (biosVersion ?? "未知"),
              Strings.SysPawnIOState + ": " + (string.IsNullOrEmpty(pawnIOState) ? "--" : pawnIOState),
              Strings.SysAdapterPower + ": " + adapter
            };
            _hwTexts = cols;
          });
        }

        public override void RefreshData() {
          if (_hwTexts != null && !_hwApplied) {
            _hwApplied = true;
            for (int i = 0; i < 6 && i < _hwCols.Length; i++) _hwCols[i].Text = _hwTexts[i];
          }
          // Skip formatting and control updates when the UI timer outruns the monitor.
          var metrics = (monitorCPU, monitorGPU, hasNVIDIAGpu, cpuTempReady, gpuTempReady, tempReady,
                         CPUTemp, GPUTemp, CPUPower, GPUPower, CPUFrequency, GPUFrequency, maxCPUTemp, maxGPUTemp);
          if (_metricsState != metrics) {
            _metricsState = metrics;
            UpdateMetrics();
          }
          var speeds = fanSpeedNow;
          int f0, f1, f2;
          lock (speeds) { f0 = speeds[0] * 100; f1 = speeds[1] * 100; f2 = speeds.Count > 2 ? speeds[2] * 100 : 0; }
          var fans = (f0, f1, f2, Is3FanNb, fanControl, fanTable);
          if (_fanState != fans) {
            _fanState = fans;
            _fanValue.Text = Is3FanNb ? (f0 + " / " + f1 + " / " + f2 + " RPM") : (f0 + " / " + f1 + " RPM");
            _fanMode.Text = BuildFanModeText();
          }

          // Chart time must advance even at a constant temperature.
          DateTime now = DateTime.UtcNow;
          if ((now - _lastSample).TotalMilliseconds >= 980) {
            _lastSample = now;
            _tempChart.Push(monitorCPU && cpuTempReady && tempReady ? CPUTemp : float.NaN,
                            hasNVIDIAGpu && monitorGPU && gpuTempReady && tempReady ? GPUTemp : float.NaN);
            _powerChart.Push(monitorCPU && cpuTempReady ? CPUPower : float.NaN,
                             hasNVIDIAGpu && monitorGPU && gpuTempReady ? GPUPower : float.NaN);
          }
        }

        private void UpdateMetrics() {
          // CPU 温度
          if (monitorCPU && cpuTempReady) {
            float ct = CPUTemp;
            _metrics[0].Value = ct.ToString("0");
            int cmax = maxCPUTemp ?? 100;
            _metrics[0].Sub = Strings.DashMaxTemp + " " + cmax + "°C";
            _metrics[0].Ratio = cmax > 0 ? ct / cmax : -1f;
          } else {
            _metrics[0].Value = "--";
            _metrics[0].Sub = monitorCPU ? Strings.MonitorPrepareLabel : Strings.StatusMonitorOff;
            _metrics[0].Ratio = -1f;
          }
          if (monitorCPU && cpuTempReady) {
            _metrics[1].Value = CPUPower > 0 ? CPUPower.ToString("0") : "--";
            _metrics[1].Sub = CPUFrequency > 0 ? string.Format(Strings.DashFreq + " {0:0.00} GHz", CPUFrequency / 1000f) : Strings.DashFreq + " --";
          } else {
            _metrics[1].Value = "--";
            _metrics[1].Sub = Strings.DashFreq + " --";
          }

          // GPU 温度
          if (hasNVIDIAGpu) {
            if (monitorGPU && gpuTempReady && tempReady) {
              float gt = GPUTemp;
              _metrics[2].Value = gt.ToString("0");
              int gmax = maxGPUTemp ?? 90;
              _metrics[2].Sub = Strings.DashMaxTemp + " " + gmax + "°C";
              _metrics[2].Ratio = gmax > 0 ? gt / gmax : -1f;
            } else {
              _metrics[2].Value = "--";
              _metrics[2].Sub = monitorGPU ? Strings.MonitorPrepareLabel : Strings.StatusMonitorOff;
              _metrics[2].Ratio = -1f;
            }
            if (monitorGPU && gpuTempReady) {
              _metrics[3].Value = GPUPower > 0 ? GPUPower.ToString("0") : "--";
              _metrics[3].Sub = GPUFrequency > 0 ? string.Format(Strings.DashFreq + " {0:0} MHz", GPUFrequency) : Strings.DashFreq + " --";
            } else {
              _metrics[3].Value = "--";
              _metrics[3].Sub = Strings.DashFreq + " --";
            }
          } else {
            _metrics[2].Value = "--";
            _metrics[2].Sub = Strings.StatusNoGpu;
            _metrics[2].Ratio = -1f;
            _metrics[3].Value = "--";
            _metrics[3].Sub = Strings.StatusNoGpu;
          }

        }

        public override void SyncFromState() {
          bool namesChanged = _displayedNamesRevision != presetNamesRevision;
          if (!namesChanged && _displayedPreset == currentPreset) return;
          _displayedPreset = currentPreset;
          _displayedNamesRevision = presetNamesRevision;
          _presetName.Text = GetCurrentPresetDisplayName();
          _presetDesc.Text = GetPresetDescription(currentPreset);
          for (int i = 0; i < _presetBtns.Length; i++) {
            bool sel = _presetKeys[i] == currentPreset;
            if (_presetBtns[i].Selected != sel) {
              _presetBtns[i].Selected = sel;
              _presetBtns[i].Invalidate();
            }
            if (namesChanged) _presetBtns[i].Text = GetPresetDisplayName(_presetKeys[i]);
          }
        }

        private string BuildFanModeText() {
          string mode;
          if (fanControl == "auto") mode = Strings.FanAuto;
          else if (fanControl != null && fanControl.Contains("max")) mode = Strings.FanMax;
          else mode = Strings.DashManualRpm + " " + (fanControl ?? "--");
          string table;
          if (fanTable != null && fanTable.Contains("silent")) table = Strings.FanSilentMode;
          else if (fanTable != null && fanTable.Contains("balanced")) table = Strings.FanBalancedMode;
          else if (fanTable != null && fanTable.Contains("custom")) table = Strings.FanCustomMode;
          else table = Strings.FanCoolMode;
          return string.Format(Strings.DashFanModeFormat, mode, table);
        }

        private string GetPresetDescription(string key) {
          string tooltip = GetPresetTooltip(key);
          return tooltip.Length > 0 ? tooltip : Strings.DashPresetCustomDesc;
        }
      }
    }
  }
}
