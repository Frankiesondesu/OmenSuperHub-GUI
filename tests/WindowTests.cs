using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using OmenSuperHub.Gui;

namespace OmenSuperHub {
  // The isolated test assembly uses these instead of Microsoft.Win32 and project resources.
  static class Registry { public static readonly RegistryKey CurrentUser = new RegistryKey(); }
  sealed class RegistryKey : IDisposable {
    public static int Opens;
    public static readonly List<string> Writes = new List<string>();
    string path;
    public RegistryKey CreateSubKey(string key) { return new RegistryKey { path = key }; }
    public void SetValue(string key, object value) { Writes.Add(path + "\\" + key + "=" + value); }
    public RegistryKey OpenSubKey(string key) { Opens++; return this; }
    public object GetValue(string key, object fallback) { return fallback; }
    public void Dispose() { }
  }
  namespace Properties { static class Resources { public static Icon fan { get { return null; } } } }

  static partial class Program {
    static readonly string[] PresetOrder = { "PresetExtreme", "PresetGpuPriority", "PresetLightUse", "PresetPowerSave", "PresetBalanced", "PresetPerformance",
      "PresetCustom1", "PresetCustom2", "PresetCustom3", "PresetCustom4", "PresetCustom5", "PresetCustom6" };
    static readonly int[] presetRevisions = new int[12];
    static string tempSensitivity = "high", tgpPower = "on", ppabPower = "on", dState = "normal", tppPower = "null",
      iccMax = "null", acLoadline = "null", cpuVoltageCore = "null", cpuVoltageCache = "null", monitorRefreshRate = "low", tempDisplayMode = "smoothed";
    static bool showCPUTemp = true, showCPUPower = true, showCPUFrequency = false, showGPUTemp = true, showGPUPower = true, showGPUFrequency = false;
    static bool IsBuiltInPreset(string key) { return Array.IndexOf(PresetOrder, key) < 6; }
    static int applications, presetNamesRevision;
    static string customName = "PresetCustom1";
    static string GetCurrentPresetDisplayName() { return GetPresetDisplayName(currentPreset); }
    static string GetPresetDisplayName(string key) { return key == "PresetCustom1" ? customName : key; }
    static string GetPresetTooltip(string key) { return key; }
    static bool IsPresetAvailable(string key) { return key != "PresetGpuPriority"; }
    static void GuiRenamePreset(string key, string name) { }
    static void GuiApplyPreset(string key) { currentPreset = key; applications++; }

    static void PresetTests() {
      var writes = RegistryKey.Writes;
      currentPreset = "PresetCustom1";
      SavePresetField("FanTable");
      Check(writes.Count == 28 && presetRevisions[6] == 1, "first custom edit saves complete preset and global mirror");
      writes.Clear();
      SavePresetField("FanTable");
      Check(writes.Count == 2 && writes[1] == @"Software\OmenSuperHub\PresetCustom1\FanTable=cool", "single field edit");
      writes.Clear();
      SavePresetField("ShowCPUFrequency");
      Check(writes.Count == 1 && writes[0] == @"Software\OmenSuperHub\PresetCustom1\ShowCPUFrequency=False", "per-preset metric");
      currentPreset = "PresetExtreme";
      writes.Clear();
      SavePresetField("ShowCPUFrequency");
      Check(writes.Count == 1 && writes[0] == @"Software\OmenSuperHub\ShowCPUFrequency=False", "global metric");
      writes.Clear();
      hasNVIDIAGpu = false;
      WritePresetFields(Registry.CurrentUser, true);
      Check(writes.Count == 22 && !writes.Exists(s => s.Contains("GpuClock=")), "no NVIDIA-only fields");
      hasNVIDIAGpu = true;
    }

    internal sealed partial class MainForm {
      // Dashboard, preset cards, sliders, layout and navigation are the production controls.
      // Substitute the other five pages to avoid hardware probes and desktop configuration.
      class Probe : PageBase {
        internal static int Syncs, Builds;
        public Probe(MainForm host) : base(host) { }
        public override string PageTitle { get { return "test"; } }
        public override string PageSubtitle { get { return "test"; } }
        public override void Build() { Builds++; }
        public override void SyncFromState() { Syncs++; }
      }
      class PageFans : Probe { public PageFans(MainForm host) : base(host) { } }
      class PagePerformance : Probe { public PagePerformance(MainForm host) : base(host) { } }
      class PageLighting : Probe { public PageLighting(MainForm host) : base(host) { } }
      class PageSettings : Probe { public PageSettings(MainForm host) : base(host) { } }
      class PageAbout : Probe { public PageAbout(MainForm host) : base(host) { } }

#if !BASELINE
      sealed class SliderScrollPage : ScrollPage {
        protected override bool ScrollOverSliders => true;
        public int ScrollOffset => -Content.Top;

        public SliderScrollPage(ModernSlider slider) {
          Size = new Size(Theme.S(560), Theme.S(180));
          var card = new Card();
          Content.Controls.Add(card);
          card.Controls.Add(slider);
          SetContentHeight(500);
          HookWheel();
        }
      }
#endif

      private static void SliderTests() {
        using (var slider = new ModernSlider { Minimum = 10, Maximum = 254, ShowValue = false, Width = Theme.S(508) }) {
          int commits = 0, last = 0;
          EventHandler commit = (s, e) => { commits++; last = slider.Value; };
          // Match the enabled CPU slider bindings in PagePerformance for each version.
#if BASELINE
          slider.ValueChanged += commit;
#else
          slider.DragCompleted += commit;
#endif
          void Mouse(string method, int x, int delta = 0) {
            var args = new MouseEventArgs(MouseButtons.Left, 1, Theme.S(x), 10, delta);
            typeof(ModernSlider).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(slider, new object[] { args });
          }
          slider.Value = 10;
          Check(commits == 0, "GUI silent update");
          Mouse("OnMouseDown", 10);
          for (int x = 11; x <= 498; x++) Mouse("OnMouseMove", x);
#if !BASELINE
          Check(commits == 0, "GUI drag previews only");
#endif
          Mouse("OnMouseUp", 498);
          Console.WriteLine("CPU slider sweep 10..254 W: {0} commit callbacks", commits);
#if BASELINE
          Check(commits == 244, "baseline CPU commits");
#else
          Check(commits == 1, "one GUI commit");
#endif
          Check(last == 254, "final value");
          int before = commits;
          Mouse("OnMouseWheel", 498, -120);
          Check(commits == before + 1 && last == 253, "ordinary slider still accepts the wheel");
#if !BASELINE
          Mouse("OnMouseDown", 50); slider.Capture = false; Mouse("OnMouseUp", 50);
          Check(commits == before + 1 && slider.Value == 253, "lost capture discards preview");
          Mouse("OnMouseDown", 50); slider.Value = 88; Mouse("OnMouseUp", 50);
          Check(commits == before + 1 && slider.Value == 88, "preset cancels GUI drag");
          using (var page = new SliderScrollPage(slider)) {
            int changes = 0;
            slider.ValueChanged += (s, e) => changes++;
            before = commits;
            Mouse("OnMouseWheel", 100, -120);
            Check(page.ScrollOffset == Theme.S(70), "wheel over nested slider scrolls down once");
            Mouse("OnMouseWheel", 100, 120);
            Check(page.ScrollOffset == 0, "wheel over slider scrolls back up");
            Mouse("OnMouseWheel", 100, 120);
            page.ScrollToBottom();
            Mouse("OnMouseWheel", 100, -120);
            page.Height = Theme.S(600);
            Mouse("OnMouseWheel", 100, -120);
            Check(slider.Value == 88 && changes == 0 && commits == before, "no wheel edit even at bounds or with no overflow");
            Mouse("OnMouseDown", 10); Mouse("OnMouseMove", 498); Mouse("OnMouseUp", 498);
            Check(slider.Value == 254 && commits == before + 1, "drag still commits on a scroll-only page");
          }
#endif
        }
#if !BASELINE
        using (var host = new ToolStripTrackBar { Maximum = 254 })
        using (var label = new ToolStripMenuItem()) {
          int commits = 0, last = 0;
          host.BindCommit(label, v => v + " W", v => { commits++; last = v; });
          host.Value = 120;
          Check(commits == 0 && label.Text.Contains("120 W"), "tray silent update");
          host.Slider.BeginDrag();
          for (int i = 121; i <= 200; i++) host.Slider.Value = i;
          Check(commits == 0 && label.Text.Contains("200 W"), "tray preview");
          host.Slider.EndDrag(); host.Slider.EndDrag();
          Check(commits == 1 && last == 200, "one tray commit");
          host.Slider.BeginDrag(); host.Slider.Value = 190; host.Value = 90; host.Slider.EndDrag();
          Check(commits == 1 && host.Value == 90, "programmatic restore cancels pending commit");
          host.Slider.Value = 91;
          Check(commits == 2 && last == 91, "tray key change");
        }
        using (var first = new ToolStripMenuItem("On") { Tag = "fan" })
        using (var second = new ToolStripMenuItem("Off") { Tag = "fan", Checked = true })
        using (var unrelated = new ToolStripMenuItem("On") { Tag = "power", Checked = true }) {
          var menu = new TrayMenuState();
          menu.Add(first); menu.Add(second); menu.Add(unrelated);
          menu.Select("fan", "On");
          Check(first.Checked && !second.Checked && unrelated.Checked, "tray duplicate labels isolated");
          menu.Select("fan", null, unrelated);
          Check(first.Checked && unrelated.Checked, "wrong group ignored");
          menu.SetChecked("power", "On", false);
          Check(!unrelated.Checked && first.Checked, "single check update");
        }
#endif
      }

      internal static void WindowTests() {
        currentPreset = PresetOrder[0];
        tempReady = cpuTempReady = gpuTempReady = true;
        fanSpeedNow = new System.Collections.Generic.List<int> { 20, 20, 0 };
        using (var form = new MainForm { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) }) {
          form.Show();
          form._timer.Stop();
          Console.WriteLine("Other five pages built on startup: " + Probe.Builds);
#if !BASELINE
          Check(Probe.Builds == 0 && RegistryKey.Opens == 0, "lazy startup");
#endif
          form.SelectPage(1);
          form.SelectPage(0);
          for (int i = 0; i < 100; i++) form.NotifyStateChanged();
          int invalidations = 0;
          form.Invalidated += (s, e) => invalidations++;
          const int count = 1000;
          var times = new double[5];
          var watch = new Stopwatch();
          for (int run = 0; run < times.Length; run++) {
            RegistryKey.Opens = Probe.Syncs = invalidations = 0;
            watch.Restart();
            for (int i = 0; i < count; i++) form.NotifyStateChanged();
            watch.Stop();
            times[run] = watch.Elapsed.TotalMilliseconds;
#if !BASELINE
            Check(RegistryKey.Opens == 0 && Probe.Syncs == 0 && invalidations == 0, "no hidden page or header work");
#endif
          }
          Array.Sort(times);
          Console.WriteLine("Dashboard {0} notifications (median of 5): {1:F4} ms, simulated registry opens={2}, other five page syncs={3}, form invalidations={4}",
            count, times[2], RegistryKey.Opens, Probe.Syncs, invalidations);
#if !BASELINE
          powerOnline = !powerOnline; form.OnTick();
          Check(invalidations > 0, "power header invalidation");
          currentPreset = "PresetCustom1"; form.NotifyStateChanged();
          var dashboard = form._pages[0].Controls.Find("lblPresetName", true)[0];
          Check(dashboard.Text == customName, "dashboard follows preset change");
          customName = "Work"; presetNamesRevision++; form.NotifyStateChanged();
          Check(dashboard.Text == customName, "dashboard follows rename");
          form.OnKeyDown(new KeyEventArgs(Keys.Control | Keys.D2));
          Check(form._currentPage == 1 && RegistryKey.Opens == 0, "reuse preset summaries");
          presetRevisions[8]++;
          form.NotifyStateChanged();
          Check(RegistryKey.Opens == 1, "invalidate exactly one custom summary");
          form.OnKeyDown(new KeyEventArgs(Keys.Control | Keys.F2));
          Check(applications == 0, "unavailable shortcut");
          form.OnKeyDown(new KeyEventArgs(Keys.Control | Keys.F12));
          form.OnKeyDown(new KeyEventArgs(Keys.Control | Keys.F12));
          Check(applications == 1 && currentPreset == "PresetCustom6", "repeat shortcut");
          for (int i = 0; i < 7; i++) form.SelectPage(i);
          form.Width -= 60;
          for (int i = 0; i < 7; i++) {
            form.SelectPage(i);
            Check(form._pages[i].Visible && form._pages[i].Right == form.ClientSize.Width, "bounds after resize: " + i);
          }
          Check(Probe.Builds == 5, "build once per page");
#endif
          form.Close();
        }
        SliderTests();
      }
    }
  }
}
