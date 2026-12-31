using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Hp.Bridge.Client.SDKs.McuSDK2.Common.DataStructure;
using HP.Omen.Core.Model.Device.Enums;
using OmenSuperHub.Gui;
using static OmenSuperHub.OmenLighting;

namespace OmenSuperHub {
  static partial class Program {
    internal sealed partial class MainForm {
      private sealed class PageLighting : PageBase {
        private sealed class LightBlock {
          public bool IsKeyboard;
          public LightingDevice Device;
          public Card Card;
          public SegmentedControl ProtocolSeg, BrightSeg, OnOffSeg, EffectSeg, SpeedSeg, DirSeg, ThemeSeg;
          public Label LblProtocol, LblBright, LblColor, LblEffect, LblSpeed, LblDir, LblTheme;
          public ColorSwatch[] Swatches = new ColorSwatch[4];
          public ModernButton AllColorBtn;
          public int SwatchCount;
          public Color[] Colors = new Color[4];
        }

        private LightBlock _kb, _lb;
        private KeyboardPreview _preview;
        private Timer _previewTimer;
        private int _previewEffect;
        private Card _perKeyCard;
        private Label _perKeyStaticLabel, _perKeyAnimLabel, _perKeyBrightLabel, _perKeyHint;
        private readonly ModernButton[] _perKeyColorBtns = new ModernButton[7];
        private SegmentedControl _perKeyAnimSeg, _perKeyBrightSeg;
        private Card _noneCard;
        private bool _syncing;
        private int _kbBrightness = 100, _lbBrightness = 100;

        private static readonly Color[] PresetColors = {
          Color.FromArgb(255, 0, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(0, 0, 255),
          Color.FromArgb(255, 255, 255), Color.FromArgb(0, 255, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 255, 0)
        };
        private static readonly int[] BrightValues = { 0, 25, 50, 75, 100, 128, 228 };
        private static readonly int[] BrightValuesDojo = { 0, 25, 50, 75, 100 };
        private static readonly int[] AnimEffectIds = { 2, 3, 4, 6, 7, 8, 9, 10, 11 };
        private static readonly int[] AnimEffectIdsBasic = { 2, 4 };
        private static readonly byte[] PerKeyAnimEff = { 2, 3, 4, 6, 7, 8, 9, 10, 11 };

        public PageLighting(MainForm host) : base(host) { }

        public override string PageTitle { get { return Strings.NavLighting; } }
        public override string PageSubtitle { get { return Strings.LightSubtitle; } }

        private static string[] AnimEffectNames() {
          return new[] {
            Strings.LightingAnimColorCycle, Strings.LightingAnimStarlight, Strings.LightingAnimBreathing, Strings.LightingAnimWave,
            Strings.LightingAnimRaindrop, Strings.LightingAnimAudioPulse, Strings.LightingAnimConfetti, Strings.LightingAnimSun, Strings.LightingAnimSwipe
          };
        }

        private static string[] AnimEffectNamesBasic() {
          return new[] { Strings.LightingAnimColorCycle, Strings.LightingAnimBreathing };
        }

        public override void Build() {
          bool any = false;
          if (kbType >= 0 || supportLightbar) {
            _preview = new KeyboardPreview { BackColor = Theme.Bg };
            Content.Controls.Add(_preview);
            _previewTimer = new Timer { Interval = 40 };
            Disposed += (s, e) => _previewTimer.Dispose();
            _previewTimer.Tick += (s, e) => {
              if (!Visible) { _previewTimer.Stop(); return; }
              if (Host.WindowState != FormWindowState.Minimized) _preview.Invalidate();
            };
          }
          if (kbType >= 0) {
            _kb = BuildBlock(true);
            Content.Controls.Add(_kb.Card);
            any = true;
          }
          if (supportLightbar) {
            _lb = BuildBlock(false);
            Content.Controls.Add(_lb.Card);
            any = true;
          }
          if (kbType == NbKeyboardLightingType.RgbPerKey) {
            BuildPerKey();
            any = true;
          }
          if (!any) {
            _noneCard = new Card { BackColor = Theme.Bg };
            Content.Controls.Add(_noneCard);
            var lbl = new Label {
              Text = Strings.LightNotSupported, Font = new Font(Theme.Family, 14f), ForeColor = Theme.TextDim,
              BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false
            };
            lbl.Name = "lblNone";
            _noneCard.Controls.Add(lbl);
          }
        }

        private LightBlock BuildBlock(bool isKeyboard) {
          var b = new LightBlock {
            IsKeyboard = isKeyboard,
            Device = isKeyboard ? LightingDevice.Keyboard : LightingDevice.LightBar
          };
          b.Card = new Card { BackColor = Theme.Bg };
          var defCols = DefaultStaticColors();
          for (int i = 0; i < 4; i++) b.Colors[i] = Color.FromArgb(defCols[i].R, defCols[i].G, defCols[i].B);

          AddLabel(b.Card, isKeyboard ? Strings.LightKeyboard : Strings.LightingLightBar, 12.5f, Theme.TextDim, "lblTitle", 18, 12, 300, 20);
          b.LblProtocol = AddLabel(b.Card, Strings.LightingWmiProtocol, 12f, Theme.TextDim, "lblProto", 18, 44, 92, 36);
          b.ProtocolSeg = new SegmentedControl { BackColor = Theme.Card };
          b.ProtocolSeg.Items = new[] { Strings.LightingProtocolBasic, Strings.LightingProtocolDojo };
          b.ProtocolSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            LightingControlInterface iface = b.ProtocolSeg.SelectedIndex == 1 ? LightingControlInterface.Dojo : LightingControlInterface.BasicFourZone;
            if (isKeyboard) kbControlInterface = iface; else lbControlInterface = iface;
            SaveConfig("ZoneInterface");
            UpdateAnimItems(b);
            Relayout();
            AfterGuiChange();
            LoadLightStateAsync();
          };
          b.Card.Controls.Add(b.ProtocolSeg);

          // 亮度
          b.LblBright = AddLabel(b.Card, Strings.LightingBrightness, 12f, Theme.TextDim, "lblBright", 18, 90, 92, 36);
          if (isKeyboard && kbType == 0) {
            b.OnOffSeg = new SegmentedControl { BackColor = Theme.Card };
            b.OnOffSeg.Items = new[] { Strings.LightingOn, Strings.LightingOff };
            b.OnOffSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              byte val = (byte)(b.OnOffSeg.SelectedIndex == 0 ? 228 : 100);
              _kbBrightness = val;
              SetZoneBrightness(b.Device, val, GetIface(b));
              AfterGuiChange();
            };
            b.Card.Controls.Add(b.OnOffSeg);
          } else {
            b.BrightSeg = new SegmentedControl { BackColor = Theme.Card };
            b.BrightSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              int idx = b.BrightSeg.SelectedIndex;
              int[] vals = CurrentBrightValues(b);
              if (idx < 0 || idx >= vals.Length) return;
              ApplyBrightness(b, (byte)vals[idx]);
            };
            b.Card.Controls.Add(b.BrightSeg);
            UpdateBrightItems(b);
          }

          // 静态颜色
          b.LblColor = AddLabel(b.Card, Strings.LightingStaticColor, 12f, Theme.TextDim, "lblColor", 18, 136, 92, 36);
          bool fourZone = !isKeyboard || kbType == NbKeyboardLightingType.FourZoneWithNumpad || kbType == NbKeyboardLightingType.FourZoneWithoutNumpad;
          b.SwatchCount = fourZone ? 4 : 1;
          for (int i = 0; i < b.SwatchCount; i++) {
            int zone = i;
            var sw = new ColorSwatch { BackColor = Theme.Card };
            sw.Click += (s, e) => {
              if (_syncing) return;
              ShowColorMenu(sw, b.Colors[zone], c => SetZoneColor(b, zone, c));
            };
            b.Swatches[i] = sw;
            b.Card.Controls.Add(sw);
          }
          if (fourZone) {
            b.AllColorBtn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card, Text = Strings.LightingAllZones };
            b.AllColorBtn.SetFontPx(11.5f, FontStyle.Bold);
            b.AllColorBtn.Click += (s, e) => {
              if (_syncing) return;
              ShowColorMenu(b.AllColorBtn, b.Colors[0], c => SetZoneColor(b, -1, c));
            };
            b.Card.Controls.Add(b.AllColorBtn);
          }

          // 动画
          if (supportAni) {
            b.LblEffect = AddLabel(b.Card, Strings.LightingEffect, 12f, Theme.TextDim, "lblEffect", 18, 186, 92, 36);
            b.EffectSeg = new SegmentedControl { BackColor = Theme.Card };
            b.EffectSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              int idx = b.EffectSeg.SelectedIndex;
              if (idx < 0) return;
              bool dojo = IsDojo(b);
              int[] ids = dojo ? AnimEffectIds : AnimEffectIdsBasic;
              if (idx >= ids.Length) return;
              currentAnimEffect = (byte)ids[idx];
              _previewEffect = ids[idx];
              ApplyAnim(b);
            };
            b.Card.Controls.Add(b.EffectSeg);

            b.LblSpeed = AddLabel(b.Card, Strings.LightingSpeed, 12f, Theme.TextDim, "lblSpeed", 18, 232, 92, 36);
            b.SpeedSeg = new SegmentedControl { BackColor = Theme.Card };
            b.SpeedSeg.Items = new[] { Strings.LightingSpeedSlow, Strings.LightingSpeedMedium, Strings.LightingSpeedFast };
            b.SpeedSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              currentAnimSpeed = (byte)Math.Max(0, Math.Min(2, b.SpeedSeg.SelectedIndex));
              ApplyAnim(b);
            };
            b.Card.Controls.Add(b.SpeedSeg);

            b.LblDir = AddLabel(b.Card, Strings.LightingDirection, 12f, Theme.TextDim, "lblDir", 18, 278, 92, 36);
            b.DirSeg = new SegmentedControl { BackColor = Theme.Card };
            b.DirSeg.Items = new[] { Strings.LightingDirLeft, Strings.LightingDirRight };
            b.DirSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              currentAnimDirection = (byte)Math.Max(0, Math.Min(1, b.DirSeg.SelectedIndex));
              ApplyAnim(b);
            };
            b.Card.Controls.Add(b.DirSeg);

            b.LblTheme = AddLabel(b.Card, Strings.LightingTheme, 12f, Theme.TextDim, "lblTheme", 18, 324, 92, 36);
            b.ThemeSeg = new SegmentedControl { BackColor = Theme.Card };
            b.ThemeSeg.Items = new[] {
              Strings.LightingThemeGalaxy, Strings.LightingThemeVolcano, Strings.LightingThemeJungle,
              Strings.LightingThemeOcean, Strings.LightingThemeCustom
            };
            b.ThemeSeg.SelectedIndexChanged += (s, e) => {
              if (_syncing) return;
              currentAnimTheme = (byte)Math.Max(0, Math.Min(4, b.ThemeSeg.SelectedIndex));
              ApplyAnim(b);
            };
            b.Card.Controls.Add(b.ThemeSeg);

            UpdateAnimItems(b);
          }

          return b;
        }

        private void BuildPerKey() {
          _perKeyCard = new Card { BackColor = Theme.Bg };
          Content.Controls.Add(_perKeyCard);
          AddLabel(_perKeyCard, Strings.LightingPerKeyTitle, 12.5f, Theme.TextDim, "lblPkTitle", 18, 12, 300, 20);
          _perKeyStaticLabel = AddLabel(_perKeyCard, Strings.LightingPerKeyStaticColor, 12f, Theme.TextDim, "lblPkStatic", 18, 46, 92, 36);
          for (int i = 0; i < 7; i++) {
            int idx = i;
            var btn = new ModernButton { Kind = ButtonKind.Secondary, BackColor = Theme.Card };
            btn.SetFontPx(11.5f, FontStyle.Bold);
            btn.Click += (s, e) => { ApplyPerKeyStaticColor(PresetColors[idx]); };
            _perKeyColorBtns[i] = btn;
            _perKeyCard.Controls.Add(btn);
          }
          _perKeyAnimLabel = AddLabel(_perKeyCard, Strings.LightingPerKeyAnimation, 12f, Theme.TextDim, "lblPkAnim", 18, 92, 92, 36);
          _perKeyAnimSeg = new SegmentedControl { BackColor = Theme.Card };
          _perKeyAnimSeg.Items = AnimEffectNames();
          _perKeyAnimSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            int idx = _perKeyAnimSeg.SelectedIndex;
            if (idx >= 0 && idx < PerKeyAnimEff.Length) ApplyPerKeyAnimation(PerKeyAnimEff[idx]);
          };
          _perKeyCard.Controls.Add(_perKeyAnimSeg);
          _perKeyBrightLabel = AddLabel(_perKeyCard, Strings.LightingPerKeyBrightness, 12f, Theme.TextDim, "lblPkBright", 18, 138, 92, 36);
          _perKeyBrightSeg = new SegmentedControl { BackColor = Theme.Card };
          _perKeyBrightSeg.Items = new[] { "0%", "25%", "50%", "75%", "100%" };
          _perKeyBrightSeg.SelectedIndexChanged += (s, e) => {
            if (_syncing) return;
            byte level = (byte)(Math.Max(0, Math.Min(4, _perKeyBrightSeg.SelectedIndex)) * 25);
            ApplyPerKeyBrightness(level);
          };
          _perKeyCard.Controls.Add(_perKeyBrightSeg);
          _perKeyHint = AddLabel(_perKeyCard, Strings.LightingPerKeyHint, 11.5f, Theme.TextFaint, "lblPkHint", 18, 190, 300, 20);
        }

        private Label AddLabel(Control parent, string text, float pt, Color color, string name, int x, int y, int w, int h) {
          var lbl = new Label {
            Name = name, Text = text, Font = new Font(Theme.Family, pt), ForeColor = color, BackColor = Theme.Card,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
          };
          parent.Controls.Add(lbl);
          lbl.SetBounds(Theme.S(x), Theme.S(y), Theme.S(w), Theme.S(h));
          return lbl;
        }

        private bool IsDojo(LightBlock b) {
          LightingControlInterface iface = b.IsKeyboard ? kbControlInterface : lbControlInterface;
          return iface == LightingControlInterface.Dojo;
        }

        private LightingControlInterface GetIface(LightBlock b) {
          return b.IsKeyboard ? kbControlInterface : lbControlInterface;
        }

        private void UpdateAnimItems(LightBlock b) {
          UpdateBrightItems(b);
          if (b.EffectSeg == null) return;
          bool dojo = IsDojo(b);
          b.EffectSeg.Items = dojo ? AnimEffectNames() : AnimEffectNamesBasic();
          int[] ids = dojo ? AnimEffectIds : AnimEffectIdsBasic;
          int sel = Array.IndexOf(ids, (int)currentAnimEffect);
          b.EffectSeg.SetSelectedSilent(sel);
          bool dirVisible = dojo;
          b.LblDir.Visible = dirVisible; b.DirSeg.Visible = dirVisible;
          b.LblTheme.Visible = dirVisible; b.ThemeSeg.Visible = dirVisible;
        }

        private int[] CurrentBrightValues(LightBlock b) {
          return IsDojo(b) ? BrightValuesDojo : BrightValues;
        }

        private void UpdateBrightItems(LightBlock b) {
          if (b.BrightSeg == null) return;
          int[] vals = CurrentBrightValues(b);
          string[] items = new string[vals.Length];
          for (int i = 0; i < vals.Length; i++) items[i] = vals[i] + "%";
          b.BrightSeg.Items = items;
        }

        private static int NearestIndex(int[] vals, int value) {
          int best = 0;
          for (int i = 1; i < vals.Length; i++) {
            if (Math.Abs(vals[i] - value) < Math.Abs(vals[best] - value)) best = i;
          }
          return best;
        }

        /// <summary>修改亮度。Dojo 没有独立亮度命令，必须连同当前静态颜色/动画一起重发。</summary>
        private void ApplyBrightness(LightBlock b, byte val) {
          if (b.IsKeyboard) _kbBrightness = val; else _lbBrightness = val;
          LightingControlInterface iface = GetIface(b);
          if (iface == LightingControlInterface.Dojo) {
            try {
              if (currentAnimEffect >= 2) {
                List<System.Windows.Media.Color> custom = null;
                if (currentAnimTheme == 4) {
                  custom = new List<System.Windows.Media.Color>();
                  for (int i = 0; i < 4; i++) {
                    Color cc = b.Colors[i];
                    custom.Add(System.Windows.Media.Color.FromRgb(cc.R, cc.G, cc.B));
                  }
                }
                SetZoneAnimation(b.Device, currentAnimEffect, currentAnimSpeed, currentAnimDirection, currentAnimTheme,
                    custom, val, iface);
              } else {
                var list = new List<System.Windows.Media.Color>();
                for (int i = 0; i < 4; i++) {
                  Color cc = b.Colors[i];
                  list.Add(System.Windows.Media.Color.FromRgb(cc.R, cc.G, cc.B));
                }
                SetZoneStaticColor(b.Device, list, val, iface);
              }
            } catch (Exception ex) { Logger.Error("Lighting brightness: " + ex.Message); }
          } else {
            try { SetZoneBrightness(b.Device, val, iface); } catch (Exception ex) { Logger.Error("Lighting brightness: " + ex.Message); }
          }
          if (b.IsKeyboard) {
            lightKbBrightness = val;
            SaveLightingState();
          }
          SyncPreview();
          AfterGuiChange();
        }

        private void ApplyAnim(LightBlock b) {
          try {
            List<System.Windows.Media.Color> custom = null;
            if (currentAnimTheme == 4) {
              var cols = GetZoneStaticColor();
              if (cols != null) custom = cols.ToList();
            }
            SetZoneAnimation(b.Device, currentAnimEffect, currentAnimSpeed, currentAnimDirection, currentAnimTheme,
                custom, (byte)(b.IsKeyboard ? _kbBrightness : _lbBrightness), GetIface(b));
          } catch (Exception ex) { Logger.Error("Lighting animation: " + ex.Message); }
          if (b.IsKeyboard) {
            lightKbMode = 1;
            lightKbEffect = currentAnimEffect;
            lightKbSpeed = currentAnimSpeed;
            lightKbDir = currentAnimDirection;
            lightKbTheme = currentAnimTheme;
            lightKbBrightness = (byte)_kbBrightness;
            SaveLightingState();
          }
          AfterGuiChange();
        }

        private void SetZoneColor(LightBlock b, int zone, Color c) {
          bool fourZone = b.SwatchCount == 4;
          if (zone < 0) {
            for (int i = 0; i < 4; i++) b.Colors[i] = c;
          } else if (fourZone) {
            b.Colors[zone] = c;
          } else {
            for (int i = 0; i < 4; i++) b.Colors[i] = c;
          }
          var list = new List<System.Windows.Media.Color>();
          for (int i = 0; i < 4; i++) {
            Color cc = b.Colors[i];
            list.Add(System.Windows.Media.Color.FromRgb(cc.R, cc.G, cc.B));
          }
          try {
            SetZoneStaticColor(b.Device, list, (byte)(b.IsKeyboard ? _kbBrightness : _lbBrightness), GetIface(b));
          } catch (Exception ex) { Logger.Error("Lighting color: " + ex.Message); }
          if (b.IsKeyboard) {
            lightKbMode = 0;
            lightKbEffect = 0;
            lightKbBrightness = (byte)_kbBrightness;
            lightKbColors = FormatLightingColors(list.ToArray());
            SaveLightingState();
          }
          UpdateSwatches(b);
          _previewEffect = 0;
          currentAnimEffect = 0;
          SyncPreview();
          AfterGuiChange();
        }

        private void UpdateSwatches(LightBlock b) {
          for (int i = 0; i < b.SwatchCount; i++) {
            b.Swatches[i].SetColorSilent(b.Colors[i]);
          }
        }

        private void ShowColorMenu(Control anchor, Color current, Action<Color> onPick) {
          var menu = new ContextMenuStrip { Font = new Font(Theme.Family, 12f) };
          string[] names = {
            Strings.LightingColorRed, Strings.LightingColorGreen, Strings.LightingColorBlue,
            Strings.LightingColorWhite, Strings.LightingColorCyan, Strings.LightingColorMagenta, Strings.LightingColorYellow
          };
          for (int i = 0; i < PresetColors.Length; i++) {
            Color c = PresetColors[i];
            menu.Items.Add(names[i], null, (s, e) => onPick(c));
          }
          menu.Items.Add(new ToolStripSeparator());
          menu.Items.Add(Strings.LightingCustom, null, (s, e) => {
            using (var cd = new ColorDialog { FullOpen = true, Color = current }) {
              if (cd.ShowDialog(Host) == DialogResult.OK) onPick(cd.Color);
            }
          });
          menu.Show(anchor, new Point(0, anchor.Height));
        }

        // ── 逐键 RGB ────────────────────────────────────────────────────────

        private void ApplyPerKeyStaticColor(Color c) {
          int handle = OpenPerKeyKeyboard();
          if (handle <= 0) {
            MessageBox.Show(Host, Strings.KeyboardConnectFail, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
          }
          try {
            const int keyCount = 144;
            byte[] r = new byte[keyCount], g = new byte[keyCount], b = new byte[keyCount];
            for (int i = 0; i < keyCount; i++) { r[i] = c.R; g[i] = c.G; b[i] = c.B; }
            SetPerKeyStaticColor(handle, r, g, b).Wait();
            StorePerKeyToFlash(handle).Wait();
            perKeyStaticColorSel = ColorName(c);
            perKeyAnimationSel = null;
          } catch (Exception ex) { Logger.Error(ex.Message); }
          finally { CloseDeviceAsync(handle).Wait(); }
          AfterGuiChange();
        }

        private void ApplyPerKeyAnimation(byte eff) {
          int handle = OpenPerKeyKeyboard();
          if (handle <= 0) {
            MessageBox.Show(Host, Strings.KeyboardConnectFail, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
          }
          try {
            var setting = new LightingSetting();
            byte mcuEff;
            switch (eff) {
              case 2: mcuEff = 7; break;
              case 3: mcuEff = 2; break;
              case 4: mcuEff = 8; break;
              case 6: mcuEff = 10; break;
              case 7: mcuEff = 13; break;
              case 9: mcuEff = 14; break;
              case 10: mcuEff = 15; break;
              case 11: mcuEff = 16; break;
              default: mcuEff = 4; break;
            }
            setting.Effect = mcuEff;
            setting.LedSpeed = 1;
            setting.Direction = 0;
            setting.Brightness = 100;
            setting.ColorNumber = 4;
            setting.ShowMode = 0;
            SetPerKeyAnimation(handle, setting).Wait();
            perKeyAnimationSel = PerKeyAnimName(eff);
            perKeyStaticColorSel = null;
          } catch (Exception ex) { Logger.Error(ex.Message); }
          finally { CloseDeviceAsync(handle).Wait(); }
          AfterGuiChange();
        }

        private void ApplyPerKeyBrightness(byte level) {
          int handle = OpenPerKeyKeyboard();
          if (handle <= 0) {
            MessageBox.Show(Host, Strings.KeyboardConnectFail, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
          }
          try {
            SetPerKeyBrightness(handle, level).Wait();
            perKeyBrightnessSel = level;
          } catch (Exception ex) { Logger.Error(ex.Message); }
          finally { CloseDeviceAsync(handle).Wait(); }
          AfterGuiChange();
        }

        private string ColorName(Color c) {
          if (c == PresetColors[0]) return Strings.LightingColorRed;
          if (c == PresetColors[1]) return Strings.LightingColorGreen;
          if (c == PresetColors[2]) return Strings.LightingColorBlue;
          if (c == PresetColors[3]) return Strings.LightingColorWhite;
          if (c == PresetColors[4]) return Strings.LightingColorCyan;
          if (c == PresetColors[5]) return Strings.LightingColorMagenta;
          if (c == PresetColors[6]) return Strings.LightingColorYellow;
          return null;
        }

        private string PerKeyAnimName(byte eff) {
          string[] names = AnimEffectNames();
          int idx = Array.IndexOf(PerKeyAnimEff, eff);
          return idx >= 0 ? names[idx] : null;
        }

        // ── 布局 ─────────────────────────────────────────────────────────────

        protected override void Relayout() {
          int w = ViewWidth;
          int contentW = Math.Max(420, w - PadX * 2);
          int gap = 14;
          int y = 8;
          if (_preview != null) {
            _preview.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(272));
            y += 272 + gap;
          }
          if (_kb != null) {
            int h = BlockHeight(_kb);
            _kb.Card.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h));
            LayoutBlock(_kb, contentW, h);
            y += h + gap;
          }
          if (_lb != null) {
            int h = BlockHeight(_lb);
            _lb.Card.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(h));
            LayoutBlock(_lb, contentW, h);
            y += h + gap;
          }
          if (_perKeyCard != null) {
            _perKeyCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(226));
            LayoutPerKey(contentW);
            y += 226 + gap;
          }
          if (_noneCard != null) {
            _noneCard.SetBounds(Theme.S(PadX), Theme.S(y), Theme.S(contentW), Theme.S(140));
            var lbl = _noneCard.Controls["lblNone"];
            if (lbl != null) lbl.SetBounds(Theme.S(18), Theme.S(18), Theme.S(contentW - 36), Theme.S(104));
            y += 140 + gap;
          }
          SetContentHeight(y + 16);
        }

        private int BlockHeight(LightBlock b) {
          int lastY = 136;
          if (supportAni) {
            lastY = 232;
            if (IsDojo(b)) lastY = 324;
          }
          return lastY + 52;
        }

        private void LayoutBlock(LightBlock b, int w, int h) {
          int ctrlX = 114;
          int ctrlW = Math.Max(160, Math.Min(680, w - ctrlX - 18));
          b.Card.Controls["lblTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          b.LblProtocol.SetBounds(Theme.S(18), Theme.S(44), Theme.S(92), Theme.S(36));
          b.ProtocolSeg.SetBounds(Theme.S(ctrlX), Theme.S(44), Theme.S(Math.Min(320, ctrlW)), Theme.S(36));
          b.LblBright.SetBounds(Theme.S(18), Theme.S(90), Theme.S(92), Theme.S(36));
          if (b.OnOffSeg != null) b.OnOffSeg.SetBounds(Theme.S(ctrlX), Theme.S(90), Theme.S(Math.Min(220, ctrlW)), Theme.S(36));
          if (b.BrightSeg != null) b.BrightSeg.SetBounds(Theme.S(ctrlX), Theme.S(90), Theme.S(ctrlW), Theme.S(36));
          b.LblColor.SetBounds(Theme.S(18), Theme.S(136), Theme.S(92), Theme.S(36));
          int sx = ctrlX;
          for (int i = 0; i < b.SwatchCount; i++) {
            b.Swatches[i].SetBounds(Theme.S(sx), Theme.S(137), Theme.S(62), Theme.S(34));
            sx += 62 + 8;
          }
          if (b.AllColorBtn != null) {
            b.AllColorBtn.SetBounds(Theme.S(sx + 4), Theme.S(137), Theme.S(96), Theme.S(34));
          }
          if (supportAni) {
            b.LblEffect.SetBounds(Theme.S(18), Theme.S(186), Theme.S(92), Theme.S(36));
            b.EffectSeg.SetBounds(Theme.S(ctrlX), Theme.S(186), Theme.S(ctrlW), Theme.S(36));
            b.LblSpeed.SetBounds(Theme.S(18), Theme.S(232), Theme.S(92), Theme.S(36));
            b.SpeedSeg.SetBounds(Theme.S(ctrlX), Theme.S(232), Theme.S(Math.Min(300, ctrlW)), Theme.S(36));
            b.LblDir.SetBounds(Theme.S(18), Theme.S(278), Theme.S(92), Theme.S(36));
            b.DirSeg.SetBounds(Theme.S(ctrlX), Theme.S(278), Theme.S(Math.Min(300, ctrlW)), Theme.S(36));
            b.LblTheme.SetBounds(Theme.S(18), Theme.S(324), Theme.S(92), Theme.S(36));
            b.ThemeSeg.SetBounds(Theme.S(ctrlX), Theme.S(324), Theme.S(ctrlW), Theme.S(36));
          }
        }

        private void LayoutPerKey(int w) {
          int ctrlX = 114;
          int ctrlW = Math.Max(160, Math.Min(680, w - ctrlX - 18));
          _perKeyCard.Controls["lblPkTitle"].SetBounds(Theme.S(18), Theme.S(12), Theme.S(w - 36), Theme.S(20));
          _perKeyStaticLabel.SetBounds(Theme.S(18), Theme.S(46), Theme.S(92), Theme.S(36));
          int btnW = Math.Max(52, (ctrlW - 6 * 6) / 7);
          for (int i = 0; i < 7; i++) {
            _perKeyColorBtns[i].Text = PerKeyColorName(i);
            _perKeyColorBtns[i].SetBounds(Theme.S(ctrlX + i * (btnW + 6)), Theme.S(47), Theme.S(btnW), Theme.S(34));
          }
          _perKeyAnimLabel.SetBounds(Theme.S(18), Theme.S(92), Theme.S(92), Theme.S(36));
          _perKeyAnimSeg.SetBounds(Theme.S(ctrlX), Theme.S(92), Theme.S(ctrlW), Theme.S(36));
          _perKeyBrightLabel.SetBounds(Theme.S(18), Theme.S(138), Theme.S(92), Theme.S(36));
          _perKeyBrightSeg.SetBounds(Theme.S(ctrlX), Theme.S(138), Theme.S(Math.Min(360, ctrlW)), Theme.S(36));
          _perKeyHint.SetBounds(Theme.S(18), Theme.S(190), Theme.S(w - 36), Theme.S(20));
        }

        private string PerKeyColorName(int i) {
          switch (i) {
            case 0: return Strings.LightingColorRed;
            case 1: return Strings.LightingColorGreen;
            case 2: return Strings.LightingColorBlue;
            case 3: return Strings.LightingColorWhite;
            case 4: return Strings.LightingColorCyan;
            case 5: return Strings.LightingColorMagenta;
            default: return Strings.LightingColorYellow;
          }
        }

        // ── 激活 / 同步 ──────────────────────────────────────────────────────

        public override void OnActivated() {
          // 每次进入页面都从键盘重新读取实际状态，避免用键盘 Fn 键或其它软件改过之后页面显示过期
          LoadLightStateAsync();
        }

        private void SyncPreview() {
          if (_preview == null) return;
          LightBlock b = _kb ?? _lb;
          _preview.ShowKeyboard = kbType >= 0;
          _preview.ShowLightBar = supportLightbar;
          _preview.UseFourZones = _kb == null || _kb.SwatchCount == 4;
          if (b != null) {
            _preview.ZoneColors = b.Colors;
            _preview.Brightness = b.IsKeyboard ? _kbBrightness : _lbBrightness;
          }
          _preview.Effect = supportAni ? _previewEffect : 0;
          _preview.Speed = currentAnimSpeed;
          _preview.Direction = currentAnimDirection;
          _preview.ThemeId = currentAnimTheme;
          _previewTimer.Enabled = Visible && _preview.Effect >= 2;
          _preview.Invalidate();
        }

        private bool _loadingLight;

        /// <summary>把读到的硬件亮度对齐到页面可选档位。读不到/无效时保留 fallback，绝不擅自变成 0。</summary>
        private static byte SnapBrightness(LightingControlInterface iface, byte raw, byte fallback) {
          if (iface == LightingControlInterface.Dojo) {
            // 旧协议读回：bit7 置位表示开启（低 7 位为亮度）；没有 bit7 时按 0~100 直读；0 视为无效
            if (raw == 0) return fallback;
            int level = (raw & 0x80) != 0 ? (raw & 0x7F) : raw;
            if (level > 100) level = 100;
            int[] vals = BrightValuesDojo;
            return (byte)vals[NearestIndex(vals, level)];
          }
          return raw;
        }

        private void LoadLightStateAsync() {
          if (_loadingLight) return;
          _loadingLight = true;
          Task.Run(() => {
            try {
              // 启动时不向硬件下发灯光，因此以硬件当前实际状态为准回读显示；
              // 回读失败时才回退到 OSH 上次保存的值，避免界面显示与真实灯光不一致。
              bool hasSaved = !string.IsNullOrEmpty(lightKbColors);
              LightingControlInterface kbIface = kbControlInterface;
              var hwCols = _kb != null ? GetZoneStaticColor(kbIface) : null;
              var kbCols = hwCols != null ? hwCols : (hasSaved ? ParseLightingColors(lightKbColors) : null);
              byte kbBrightness = lightKbBrightness;
              if (_kb != null) {
                byte raw;
                if (TryGetZoneBrightness(out raw)) kbBrightness = SnapBrightness(kbIface, raw, lightKbBrightness);
              }
              int hwAnim = supportAni ? GetCurrentAnimationEffect() : -1;
              int anim = hwAnim >= 0 ? hwAnim : (hasSaved ? (int)lightKbEffect : -1);
              bool useSavedAnim = hwAnim < 0 && hasSaved;
              LightingControlInterface lbIface = lbControlInterface;
              var lbCols = _lb != null ? GetZoneStaticColor(lbIface) : null;
              byte lbRaw = 0;
              bool lbBrOk = _lb != null && TryGetZoneBrightness(out lbRaw);
              BeginInvoke(new Action(() => {
                try {
                  if (_kb != null) {
                    _kbBrightness = kbBrightness;
                    if (kbCols != null && kbCols.Length == 4) {
                      for (int i = 0; i < 4; i++) _kb.Colors[i] = Color.FromArgb(kbCols[i].R, kbCols[i].G, kbCols[i].B);
                    }
                  }
                  if (_lb != null) {
                    if (lbBrOk) _lbBrightness = SnapBrightness(lbIface, lbRaw, (byte)_lbBrightness);
                    if (lbCols != null && lbCols.Length == 4) {
                      for (int i = 0; i < 4; i++) _lb.Colors[i] = Color.FromArgb(lbCols[i].R, lbCols[i].G, lbCols[i].B);
                    }
                  }
                  if (supportAni) {
                    if (useSavedAnim) {
                      currentAnimEffect = lightKbEffect;
                      currentAnimSpeed = (byte)Math.Max(0, Math.Min(2, lightKbSpeed));
                      currentAnimDirection = (byte)Math.Max(0, Math.Min(1, lightKbDir));
                      currentAnimTheme = (byte)Math.Max(0, Math.Min(4, lightKbTheme));
                      _previewEffect = lightKbEffect >= 2 ? lightKbEffect : 0;
                    } else if (anim >= 0) {
                      currentAnimEffect = (byte)(anim >= 2 ? anim : 0);
                      _previewEffect = anim >= 2 ? anim : 0;
                    }
                  }
                  SyncFromState();
                } finally { _loadingLight = false; }
              }));
            } catch { _loadingLight = false; }
          });
        }

        public override void SyncFromState() {
          _syncing = true;
          try {
            if (_kb != null) SyncBlock(_kb);
            if (_lb != null) SyncBlock(_lb);
            if (_perKeyCard != null) {
              for (int i = 0; i < 7; i++) {
                string nm = PerKeyColorName(i);
                if (_perKeyColorBtns[i].Text != nm) _perKeyColorBtns[i].Text = nm;
              }
              int animIdx = perKeyAnimationSel == null ? -1 : Array.IndexOf(AnimEffectNames(), perKeyAnimationSel);
              _perKeyAnimSeg.SetSelectedSilent(animIdx);
              int bIdx = perKeyBrightnessSel < 0 ? -1 : perKeyBrightnessSel / 25;
              _perKeyBrightSeg.SetSelectedSilent(bIdx);
            }
          } finally {
            _syncing = false;
          }
          SyncPreview();
        }

        private void SyncBlock(LightBlock b) {
          LightingControlInterface iface = GetIface(b);
          b.ProtocolSeg.SetSelectedSilent(iface == LightingControlInterface.Dojo ? 1 : 0);
          UpdateAnimItems(b);
          if (b.IsKeyboard && kbType == 0) {
            b.OnOffSeg.SetSelectedSilent(_kbBrightness == 228 ? 0 : 1);
          } else {
            int[] vals = CurrentBrightValues(b);
            int cur = b.IsKeyboard ? _kbBrightness : _lbBrightness;
            int idx = Array.IndexOf(vals, cur);
            if (idx < 0) idx = NearestIndex(vals, cur);
            b.BrightSeg.SetSelectedSilent(idx);
          }
          UpdateSwatches(b);
          if (b.SpeedSeg != null) b.SpeedSeg.SetSelectedSilent(Math.Max(0, Math.Min(2, (int)currentAnimSpeed)));
          if (b.DirSeg != null) b.DirSeg.SetSelectedSilent(Math.Max(0, Math.Min(1, (int)currentAnimDirection)));
          if (b.ThemeSeg != null) b.ThemeSeg.SetSelectedSilent(Math.Max(0, Math.Min(4, (int)currentAnimTheme)));
        }

        public override void RefreshData() { }
      }
    }
  }
}
