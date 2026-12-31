using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using OmenSuperHub.Gui;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PagePresets : PageBase {
        private sealed class PresetCardView {
          public string Key;
          public Card Card;
          public Label NameLabel, TagLabel, DescLabel;
          public ModernButton ApplyBtn, RenameBtn;
          public int SummaryRevision = -1;
        }

        private string[] _keys;
        private PresetCardView[] _cards;
        private Label _intro;

        public PagePresets(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavPresets; } }
        public override string PageSubtitle { get { return Strings.PresetsSubtitle; } }

        public override void Build() {
          _intro = new Label {
            Text = Strings.PresetsIntro,
            Font = new Font(Theme.Family, 12f),
            ForeColor = Theme.TextDim,
            BackColor = Theme.Bg,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
          };
          Content.Controls.Add(_intro);

          _keys = PresetOrder;
          _cards = new PresetCardView[_keys.Length];
          for (int i = 0; i < _keys.Length; i++) {
            string key = _keys[i];
            var view = new PresetCardView { Key = key };
            view.Card = new Card { BackColor = Theme.Bg };
            Content.Controls.Add(view.Card);

            view.NameLabel = new Label {
              Font = new Font(Theme.Family, 17f, FontStyle.Bold),
              ForeColor = Theme.Text, BackColor = Theme.Card,
              AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
              AutoEllipsis = true, UseMnemonic = false
            };
            view.Card.Controls.Add(view.NameLabel);

            view.TagLabel = new Label {
              Font = new Font(Theme.Family, 11.5f, FontStyle.Bold),
              ForeColor = Theme.AccentHi, BackColor = Theme.Card,
              AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
              UseMnemonic = false
            };
            view.Card.Controls.Add(view.TagLabel);

            view.DescLabel = new Label {
              Font = new Font(Theme.Family, 11.5f),
              ForeColor = Theme.TextDim, BackColor = Theme.Card,
              AutoSize = false, TextAlign = ContentAlignment.TopLeft,
              UseMnemonic = false
            };
            view.Card.Controls.Add(view.DescLabel);

            view.ApplyBtn = new ModernButton { Kind = ButtonKind.Primary, BackColor = Theme.Card };
            view.ApplyBtn.SetFontPx(12.5f, FontStyle.Bold);
            view.ApplyBtn.Click += (s, e) => { GuiApplyPreset(key); };
            view.Card.Controls.Add(view.ApplyBtn);

            view.RenameBtn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Text = Strings.PresetRename };
            view.RenameBtn.SetFontPx(12.5f, FontStyle.Bold);
            view.RenameBtn.Click += (s, e) => { PromptRename(key); };
            view.Card.Controls.Add(view.RenameBtn);

            _cards[i] = view;
          }
        }

        private void PromptRename(string key) {
          string current = GetPresetDisplayName(key);
          using (var dlg = new Form {
            Text = Strings.PresetRenameTitle,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false,
            BackColor = Theme.Card, ForeColor = Theme.Text,
            ClientSize = new Size(Theme.S(400), Theme.S(160)),
            Font = new Font(Theme.Family, 12f)
          }) {
            var lbl = new Label {
              Text = Strings.PresetRenamePrompt, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
              Location = new Point(Theme.S(18), Theme.S(16)), Size = new Size(Theme.S(364), Theme.S(24)),
              ForeColor = Theme.Text, BackColor = Theme.Card
            };
            var box = new TextBox {
              Text = current, Location = new Point(Theme.S(18), Theme.S(48)), Size = new Size(Theme.S(364), Theme.S(28)),
              Font = new Font(Theme.Family, 12f), BackColor = Theme.Input, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle
            };
            var ok = new Button {
              Text = Strings.OK, DialogResult = DialogResult.OK,
              Location = new Point(Theme.S(296), Theme.S(100)), Size = new Size(Theme.S(86), Theme.S(36)),
              FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Color.White
            };
            ok.FlatAppearance.BorderSize = 0;
            var cancel = new Button {
              Text = Strings.Cancel, DialogResult = DialogResult.Cancel,
              Location = new Point(Theme.S(200), Theme.S(100)), Size = new Size(Theme.S(86), Theme.S(36)),
              FlatStyle = FlatStyle.Flat, BackColor = Theme.CardHi, ForeColor = Theme.Text
            };
            cancel.FlatAppearance.BorderColor = Theme.CardBorder;
            dlg.Controls.Add(lbl);
            dlg.Controls.Add(box);
            dlg.Controls.Add(ok);
            dlg.Controls.Add(cancel);
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;

            if (dlg.ShowDialog(Host) == DialogResult.OK) {
              string result = box.Text.Trim();
              if (string.IsNullOrEmpty(result)) {
                MessageBox.Show(Host, Strings.PresetRenameEmpty, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
              }
              GuiRenamePreset(key, result);
            }
          }
        }

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(400, w - PadX * 2);
          int gap = 14;
          _intro.SetBounds(Theme.S(PadX), Theme.S(6), Theme.S(contentW), Theme.S(30));
          int cardW = (contentW - gap * 2) / 3;
          int cardH = 206;
          int top = 44;
          for (int i = 0; i < _cards.Length; i++) {
            int col = i % 3, row = i / 3;
            int x = PadX + col * (cardW + gap);
            int y = top + row * (cardH + gap);
            PresetCardView v = _cards[i];
            v.Card.SetBounds(Theme.S(x), Theme.S(y), Theme.S(cardW), Theme.S(cardH));
            v.NameLabel.SetBounds(Theme.S(18), Theme.S(14), Theme.S(cardW - 36), Theme.S(30));
            v.TagLabel.SetBounds(Theme.S(18), Theme.S(46), Theme.S(cardW - 36), Theme.S(18));
            v.DescLabel.SetBounds(Theme.S(18), Theme.S(70), Theme.S(cardW - 36), Theme.S(66));
            v.ApplyBtn.SetBounds(Theme.S(18), Theme.S(cardH - 50), Theme.S(96), Theme.S(34));
            bool custom = v.Key.StartsWith("PresetCustom");
            v.RenameBtn.Visible = custom;
            v.RenameBtn.SetBounds(Theme.S(18 + 96 + 8), Theme.S(cardH - 50), Theme.S(96), Theme.S(34));
          }
          int rows = (_cards.Length + 2) / 3;
          SetContentHeight(top + rows * cardH + (rows - 1) * gap + 24);
        }

        public override void SyncFromState() {
          for (int i = 0; i < _cards.Length; i++) {
            PresetCardView v = _cards[i];
            bool custom = v.Key.StartsWith("PresetCustom");
            bool active = v.Key == currentPreset;
            v.NameLabel.Text = GetPresetDisplayName(v.Key);
            v.TagLabel.Text = (custom ? Strings.PresetCustom : Strings.PresetBuiltIn) + "  ·  Ctrl+F" + (i + 1);
            v.TagLabel.ForeColor = custom ? Theme.Cyan : Theme.AccentHi;
            if (!custom) v.DescLabel.Text = GetBuiltInDesc(v.Key);
            else {
              int revision = System.Threading.Volatile.Read(ref presetRevisions[i]);
              if (v.SummaryRevision != revision) {
                v.DescLabel.Text = BuildCustomSummary(v.Key);
                v.SummaryRevision = revision;
              }
            }
            v.ApplyBtn.Text = active ? Strings.PresetInUse : Strings.PresetApply;
            v.ApplyBtn.Enabled = !active && IsPresetAvailable(v.Key);
            v.ApplyBtn.Kind = active ? ButtonKind.Secondary : ButtonKind.Primary;
            v.ApplyBtn.Selected = active;
            v.ApplyBtn.Invalidate();
          }
        }

        public override void RefreshData() { }

        private string GetBuiltInDesc(string key) {
          return GetPresetTooltip(key);
        }

        private string BuildCustomSummary(string key) {
          try {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\OmenSuperHub\" + key)) {
              if (k == null) return Strings.PresetCustomEmpty;
              string cpu = (string)k.GetValue("CpuPower", "null");
              string fanTable = (string)k.GetValue("FanTable", "cool");
              string fanControl = (string)k.GetValue("FanControl", "auto");
              int maxFps = (int)k.GetValue("MaxFrameRate", -1);
              int core = (int)k.GetValue("GpuCoreOverclock", -1);
              int mem = (int)k.GetValue("GpuMemoryOverclock", -1);
              string cpuText = cpu == "null" ? Strings.NotSet : cpu;
              string fanText = fanTable.Contains("silent") ? Strings.FanSilentMode :
                               fanTable.Contains("balanced") ? Strings.FanBalancedMode :
                               (fanTable.Contains("custom") ? Strings.FanCustomMode : Strings.FanCoolMode);
              string fanCtrlText = fanControl == "auto" ? Strings.FanAuto : (fanControl.Contains("max") ? Strings.FanMax : fanControl);
              string gpuText = (core >= 0 ? "+" + core + "MHz" : "") + (mem >= 0 ? " / +" + mem + "MHz" : "");
              if (gpuText.Trim().Length == 0) gpuText = Strings.NotSet;
              string fpsText = maxFps < 0 ? Strings.NotSet : (maxFps == 0 ? Strings.Unlimited : maxFps + " FPS");
              return string.Format("{0}: {1}\n{2}: {3} / {4}\nGPU: {5}\n{6}: {7}",
                Strings.MonitorCpuPowerLabel, cpuText,
                Strings.FanConfig, fanText, fanCtrlText,
                gpuText,
                Strings.MaxFrameRateMenu, fpsText);
            }
          } catch {
            return Strings.PresetCustomEmpty;
          }
        }
      }
    }
  }
}
