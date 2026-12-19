using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using OmenSuperHub.Gui;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.GpuAppManager;
using static OmenSuperHub.OmenLighting;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PageAbout : PageBase {
        private Card _aboutCard, _infoCard, _sensorCard, _disclaimerCard;
        private PictureBox _logo;
        private Label _nameLabel, _verLabel, _descLabel;
        private ModernButton _githubBtn, _helpBtn, _sensorRefreshBtn;
        private readonly Label[] _sensorLabels = new Label[4];
        private readonly Label[] _sensorValues = new Label[4];
        private readonly List<Label> _infoNames = new List<Label>();
        private readonly List<Label> _infoValues = new List<Label>();
        private Label _disclaimer;
        private bool _infoLoaded;
        private bool _sensorLoading;

        public PageAbout(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavAbout; } }
        public override string PageSubtitle { get { return Strings.AboutSubtitle; } }

        public override void Build() {
          // 关于卡片
          _aboutCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_aboutCard);
          _logo = new PictureBox { BackColor = Theme.Card, SizeMode = PictureBoxSizeMode.Zoom };
          try {
            Icon ic = Properties.Resources.fan;
            if (ic != null) _logo.Image = ic.ToBitmap();
          } catch { }
          _aboutCard.Controls.Add(_logo);
          _nameLabel = AddLabel(_aboutCard, "OMEN Super Hub", 20f, Theme.Text, "lblName", true);
          Version v = Assembly.GetExecutingAssembly().GetName().Version;
          _verLabel = AddLabel(_aboutCard, Strings.AboutVersion + " " + (v != null ? v.ToString(3) : "--"), 11.5f, Theme.TextDim, "lblVer");
          _descLabel = AddLabel(_aboutCard, Strings.AboutDesc, 12f, Theme.TextDim, "lblDesc");
          _githubBtn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Text = "GitHub" };
          _githubBtn.SetFontPx(12.5f, FontStyle.Bold);
          _githubBtn.Click += (s, e) => {
            try { Process.Start("https://github.com/breadeding/OmenSuperHub"); } catch { }
          };
          _aboutCard.Controls.Add(_githubBtn);
          _helpBtn = new ModernButton { Kind = ButtonKind.Primary, BackColor = Theme.Card, Text = Strings.AboutHelpBtn };
          _helpBtn.SetFontPx(12.5f, FontStyle.Bold);
          _helpBtn.Click += (s, e) => { try { HelpForm.Instance.Show(); HelpForm.Instance.Activate(); } catch { } };
          _aboutCard.Controls.Add(_helpBtn);

          // 本机信息卡片
          _infoCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_infoCard);
          AddLabel(_infoCard, Strings.SysInfo, 12.5f, Theme.TextDim, "lblInfoTitle");
          for (int i = 0; i < 14; i++) {
            _infoNames.Add(AddLabel(_infoCard, "", 11.5f, Theme.TextFaint, "lblInfoN" + i));
            _infoValues.Add(AddLabel(_infoCard, "", 12f, Theme.Text, "lblInfoV" + i));
          }

          // 传感器卡片
          _sensorCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_sensorCard);
          AddLabel(_sensorCard, Strings.AboutSensorsTitle, 12.5f, Theme.TextDim, "lblSensorTitle");
          string[] sensorNames = { Strings.SysIRSensor, Strings.SysAmbient, Strings.SysPCH, Strings.SysVR };
          for (int i = 0; i < 4; i++) {
            _sensorLabels[i] = AddLabel(_sensorCard, sensorNames[i], 12f, Theme.TextDim, "lblSensorN" + i);
            _sensorValues[i] = AddLabel(_sensorCard, "--", 14f, Theme.Text, "lblSensorV" + i, true);
          }
          _sensorRefreshBtn = new ModernButton { Kind = ButtonKind.Ghost, BackColor = Theme.Card, Text = Strings.AboutSensorRefresh };
          _sensorRefreshBtn.SetFontPx(11.5f, FontStyle.Bold);
          _sensorRefreshBtn.Click += (s, e) => { LoadSensorsAsync(); };
          _sensorCard.Controls.Add(_sensorRefreshBtn);

          // 免责声明
          _disclaimerCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_disclaimerCard);
          _disclaimer = new Label {
            Text = Strings.AboutDisclaimer, Font = new Font(Theme.Family, 11.5f), ForeColor = Theme.TextFaint,
            BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.TopLeft, UseMnemonic = false
          };
          _disclaimerCard.Controls.Add(_disclaimer);
        }

        private Label AddLabel(Control parent, string text, float pt, Color color, string name, bool bold = false) {
          var lbl = new Label {
            Name = name, Text = text, Font = new Font(Theme.Family, pt, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color, BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false, AutoEllipsis = true
          };
          parent.Controls.Add(lbl);
          return lbl;
        }

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(420, w - PadX * 2);
          int gap = 14;
          int y = 8;

          _aboutCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(150));
          LayoutAbout(contentW);
          y += 150 + gap;

          int infoH = 40 + 7 * 30 + 14;
          _infoCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(infoH));
          LayoutInfo(contentW, infoH);
          y += infoH + gap;

          _sensorCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(118));
          LayoutSensors(contentW);
          y += 118 + gap;

          _disclaimerCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(86));
          _disclaimer.SetBounds(Theme.S(18), Theme.S(14), Theme.S(contentW - 36), Theme.S(60));
          y += 86 + gap;

          SetContentHeight(y + 16);
        }

        private void LayoutAbout(int w) {
          _logo.SetBounds(Theme.S(20), Theme.S(22), Theme.S(64), Theme.S(64));
          _nameLabel.SetBounds(Theme.S(100), Theme.S(18), Theme.S(w - 120), Theme.S(34));
          _verLabel.SetBounds(Theme.S(100), Theme.S(52), Theme.S(w - 120), Theme.S(20));
          _descLabel.SetBounds(Theme.S(100), Theme.S(74), Theme.S(w - 400), Theme.S(46));
          _helpBtn.SetBounds(Theme.S(w - 20 - 130), Theme.S(98), Theme.S(130), Theme.S(34));
          _githubBtn.SetBounds(Theme.S(w - 20 - 130 - 10 - 100), Theme.S(98), Theme.S(100), Theme.S(34));
        }

        private void LayoutInfo(int w, int h) {
          _infoCard.Controls["lblInfoTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          int colW = (w - 36) / 2;
          for (int i = 0; i < _infoNames.Count; i++) {
            int col = i / 7, row = i % 7;
            int x = 18 + col * colW;
            int y = 40 + row * 30;
            _infoNames[i].SetBounds(Theme.S(x), Theme.S(y), Theme.S(134), Theme.S(26));
            _infoValues[i].SetBounds(Theme.S(x + 136), Theme.S(y), Theme.S(colW - 144), Theme.S(26));
          }
        }

        private void LayoutSensors(int w) {
          _sensorCard.Controls["lblSensorTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36 - 96), Theme.S(20));
          int colW = (w - 36) / 4;
          for (int i = 0; i < 4; i++) {
            int x = 18 + i * colW;
            _sensorLabels[i].SetBounds(Theme.S(x), Theme.S(40), Theme.S(colW - 8), Theme.S(22));
            _sensorValues[i].SetBounds(Theme.S(x), Theme.S(64), Theme.S(colW - 8), Theme.S(28));
          }
          _sensorRefreshBtn.SetBounds(Theme.S(w - 18 - 80), Theme.S(12), Theme.S(80), Theme.S(26));
        }

        public override void OnActivated() {
          if (!_infoLoaded) {
            _infoLoaded = true;
            LoadInfoAsync();
          }
          if (!_sensorLoading) LoadSensorsAsync();
        }

        private void LoadInfoAsync() {
          Task.Run(() => {
            string[] names = {
              Strings.SysModelName, Strings.SysModelValidation, Strings.SysBoardProduct, Strings.SysBiosVersion,
              Strings.SysCpu, Strings.SysCpuTjMax, "GPU", Strings.SysNvidiaTjMax, Strings.SysNvidiaPower,
              Strings.AboutMemory, Strings.SysKbType, Strings.SysPawnIOState, Strings.SysAdapterPower, Strings.AboutOs
            };
            string[] values = new string[names.Length];
            values[0] = deviceDisplayName ?? "--";
            try { values[1] = Validation(deviceDisplayName); } catch { values[1] = "--"; }
            values[2] = string.IsNullOrEmpty(systemSSID) ? "--" : systemSSID;
            values[3] = string.IsNullOrEmpty(biosVersion) ? "--" : biosVersion;
            try { values[4] = GetCpuModel(); } catch { values[4] = "--"; }
            values[5] = maxCPUTemp.HasValue ? maxCPUTemp.Value + "°C" : "--";
            try {
              var gpus = GetAllGpuNamesList();
              values[6] = gpus != null && gpus.Count > 0 ? string.Join(" / ", gpus) : "--";
            } catch { values[6] = "--"; }
            values[7] = maxGPUTemp.HasValue ? maxGPUTemp.Value + "°C" : "--";
            try {
              if (hasNVIDIAGpu) {
                float[] lim = GetGpuPowerLimits();
                values[8] = lim[0] == -2f ? "--W / --W" : string.Format("{0:F0}W / {1:F0}W", lim[0], lim[1]);
              } else values[8] = "--";
            } catch { values[8] = "--"; }
            try { values[9] = GetTotalPhysicalMemoryText(); } catch { values[9] = "--"; }
            try { values[10] = GetKeyboardTypeName(kbType); } catch { values[10] = "--"; }
            try {
              if (!IsPawnIOInstalled()) values[11] = Strings.SysPawnIONotInstalled;
              else values[11] = string.IsNullOrEmpty(pawnIOState) ? GetPawnIOState() : pawnIOState;
            } catch { values[11] = "--"; }
            try { int ap = GetAdapterPower(); values[12] = ap > 0 ? ap + "W" : "--"; } catch { values[12] = "--"; }
            values[13] = Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " x64" : " x86");

            try {
              if (IsHandleCreated && !IsDisposed) {
                BeginInvoke(new Action(() => {
                  for (int i = 0; i < _infoNames.Count && i < names.Length; i++) {
                    _infoNames[i].Text = names[i];
                    _infoValues[i].Text = values[i];
                  }
                }));
              }
            } catch { }
          });
        }

        private void LoadSensorsAsync() {
          _sensorLoading = true;
          Task.Run(() => {
            string[] values = new string[4];
            for (int i = 0; i < 4; i++) {
              try { values[i] = FormatSensorTemperature(GetSensorTemperature((byte)i)); }
              catch { values[i] = "--"; }
            }
            try {
              if (IsHandleCreated && !IsDisposed) {
                BeginInvoke(new Action(() => {
                  for (int i = 0; i < 4; i++) _sensorValues[i].Text = values[i];
                  _sensorLoading = false;
                }));
              }
            } catch { _sensorLoading = false; }
          });
        }

        public override void RefreshData() {
          if (_infoValues.Count > 7) {
            if (maxCPUTemp.HasValue && _infoValues[5].Text == "--") _infoValues[5].Text = maxCPUTemp.Value + "°C";
            if (maxGPUTemp.HasValue && _infoValues[7].Text == "--") _infoValues[7].Text = maxGPUTemp.Value + "°C";
          }
        }
      }
    }
  }
}
