using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OmenSuperHub.Gui;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.GpuAppManager;

namespace OmenSuperHub {
  static partial class Program {
    internal static MainForm mainForm;
    private static System.Windows.Forms.Timer guiMenuRebuildTimer;

    /// <summary>显示（或激活）控制中心主窗口。</summary>
    internal static void ShowMainWindow() {
      try {
        if (mainForm == null || mainForm.IsDisposed) {
          mainForm = new MainForm();
          mainForm.FormClosed += (s, e) => {
            if (ReferenceEquals(mainForm, s)) mainForm = null;
          };
        }
        if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
        mainForm.Show();
        mainForm.Activate();
        mainForm.BringToFront();
        mainForm.NotifyStateChanged();
        int startPage = GetGuiStartPageArg();
        if (startPage > 0) mainForm.SelectPage(startPage);
      } catch (Exception ex) {
        Logger.Error("ShowMainWindow failed: " + ex);
        MessageBox.Show(Strings.GuiStartFailed + Environment.NewLine + ex.Message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private static int GetGuiStartPageArg() {
      string[] args = Environment.GetCommandLineArgs();
      for (int i = 0; i < args.Length; i++) {
        if (args[i].StartsWith("--gui-page=", StringComparison.OrdinalIgnoreCase)) {
          int page;
          if (int.TryParse(args[i].Substring("--gui-page=".Length), out page)) return page;
        }
      }
      return 0;
    }

    private static string DescribeControl(Control c) {
      string text = c.Text;
      if (!string.IsNullOrEmpty(text) && text.Length > 18) text = text.Substring(0, 18) + "...";
      text = text.Replace("\r", " ").Replace("\n", " ");
      return c.GetType().Name + "[" + c.Name + "]" + (string.IsNullOrEmpty(text) ? "" : " '" + text + "'");
    }

    /// <summary>检查同一容器内可见子控件是否重叠、Card 内控件是否越界。</summary>
    internal static void CheckGuiOverlaps(Control root, List<string> report) {
      foreach (Control c in root.Controls) {
        if (c.Visible) CheckGuiOverlaps(c, report);
      }
      var kids = new List<Control>();
      foreach (Control c in root.Controls) {
        if (c.Visible) kids.Add(c);
      }
      for (int i = 0; i < kids.Count; i++) {
        for (int j = i + 1; j < kids.Count; j++) {
          if (kids[i].Bounds.IntersectsWith(kids[j].Bounds)) {
            report.Add("OVERLAP @ " + DescribeControl(root) + " : " + DescribeControl(kids[i]) + " " + kids[i].Bounds + " <-> " + DescribeControl(kids[j]) + " " + kids[j].Bounds);
          }
        }
      }
      if (root is Card) {
        Rectangle pr = new Rectangle(0, 0, root.ClientSize.Width, root.ClientSize.Height);
        foreach (Control k in kids) {
          if (!pr.Contains(k.Bounds)) {
            report.Add("OUTSIDE " + DescribeControl(root) + " : " + DescribeControl(k) + " " + k.Bounds + " parent=" + root.ClientSize);
          }
        }
      }
    }

    /// <summary>离屏自检：窗口放到屏幕外，逐页渲染到 PNG，不占用屏幕。</summary>
    internal static void RunGuiSelfTest() {
      try {
        mainForm = new MainForm();
        mainForm.ShowInTaskbar = false;
        mainForm.StartPosition = FormStartPosition.Manual;
        mainForm.Location = new Point(-20000, -20000);
        mainForm.Show();
        Application.DoEvents();
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gui_selftest");
        Directory.CreateDirectory(dir);
        string[] names = { "page0_overview", "page1_presets", "page2_fans", "page3_perf", "page4_lighting", "page5_settings", "page6_about" };
        for (int p = 0; p < names.Length; p++) {
          mainForm.SelectPage(p);
          DateTime end = DateTime.Now.AddMilliseconds(1100);
          while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
          Application.DoEvents();
          using (Bitmap bmp = new Bitmap(mainForm.Width, mainForm.Height)) {
            mainForm.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            bmp.Save(Path.Combine(dir, names[p] + ".png"), ImageFormat.Png);
          }
          if (p == 3 || p == 5) {
            mainForm.ScrollCurrentToBottom();
            Application.DoEvents();
            System.Threading.Thread.Sleep(150);
            using (Bitmap bmp2 = new Bitmap(mainForm.Width, mainForm.Height)) {
              mainForm.DrawToBitmap(bmp2, new Rectangle(0, 0, bmp2.Width, bmp2.Height));
              bmp2.Save(Path.Combine(dir, names[p] + "_bottom.png"), ImageFormat.Png);
            }
          }
          Logger.Info("selftest page " + p + " " + mainForm.DebugPageState());
          var overlaps = new List<string>();
          CheckGuiOverlaps(mainForm, overlaps);
          if (overlaps.Count > 0) {
            Logger.Info("selftest page " + p + " overlaps=" + overlaps.Count);
            File.AppendAllLines(Path.Combine(dir, "overlap_report.txt"), overlaps.Select(o => "page" + p + " " + o));
          } else {
            Logger.Info("selftest page " + p + " overlaps=0");
          }
          File.WriteAllText(Path.Combine(dir, "state_page" + p + ".txt"), mainForm.DebugPageState());
        }
        mainForm.Close();
        mainForm = null;
        Logger.Info("selftest done");
      } catch (Exception ex) {
        Logger.Error("selftest failed: " + ex);
      }
    }

    internal static void CloseMainWindow() {
      if (mainForm != null && !mainForm.IsDisposed) {
        try { mainForm.Close(); } catch { }
      }
      mainForm = null;
    }

    /// <summary>GUI 内状态修改后调用：同步托盘文本、浮窗、托盘菜单与所有页面。</summary>
    internal static void AfterGuiChange(bool rebuildMenu = true) {
      try { UpdateTrayIconText(); } catch { }
      try { UpdateFloatingText(); } catch { }
      if (rebuildMenu) ScheduleTrayMenuRebuild();
      if (mainForm != null && !mainForm.IsDisposed) mainForm.NotifyStateChanged();
    }

    /// <summary>延迟重建托盘菜单以同步勾选状态（防抖，避免拖动滑块时频繁重建）。</summary>
    internal static void ScheduleTrayMenuRebuild() {
      if (trayIcon == null || trayIcon.ContextMenuStrip == null) return;
      if (guiMenuRebuildTimer == null) {
        guiMenuRebuildTimer = new System.Windows.Forms.Timer { Interval = 260 };
        guiMenuRebuildTimer.Tick += (s, e) => {
          guiMenuRebuildTimer.Stop();
          try {
            CloseOpenTrayMenus(trayIcon.ContextMenuStrip);
            BuildTrayMenu(trayIcon.ContextMenuStrip);
          } catch (Exception ex) {
            Logger.Error("GUI menu rebuild failed: " + ex.Message);
          }
        };
      }
      guiMenuRebuildTimer.Stop();
      guiMenuRebuildTimer.Start();
    }

    // ── GUI 侧的操作封装 ────────────────────────────────────────────────────

    internal static void GuiApplyPreset(string presetKey) {
      applyPresetLogic(presetKey);
      AfterGuiChange();
    }

    internal static string GetCustomPresetName(string presetKey) {
      switch (presetKey) {
        case "PresetCustom1": return presetCustom1Name;
        case "PresetCustom2": return presetCustom2Name;
        case "PresetCustom3": return presetCustom3Name;
        case "PresetCustom4": return presetCustom4Name;
        case "PresetCustom5": return presetCustom5Name;
        case "PresetCustom6": return presetCustom6Name;
        default: return presetKey;
      }
    }

    internal static void SetCustomPresetName(string presetKey, string name) {
      switch (presetKey) {
        case "PresetCustom1": presetCustom1Name = name; break;
        case "PresetCustom2": presetCustom2Name = name; break;
        case "PresetCustom3": presetCustom3Name = name; break;
        case "PresetCustom4": presetCustom4Name = name; break;
        case "PresetCustom5": presetCustom5Name = name; break;
        case "PresetCustom6": presetCustom6Name = name; break;
      }
    }

    internal static void GuiRenamePreset(string presetKey, string newName) {
      SetCustomPresetName(presetKey, newName);
      SaveConfig(presetKey + "Name");
      UpdateTrayIconText();
      AfterGuiChange();
    }

    internal static bool GuiSetFanTable(string table) {
      bool ok;
      if (table == "custom") {
        ok = ApplyCustomFanConfig();
      } else {
        fanTable = table;
        LoadFanConfig(table + ".txt");
        SaveConfig("FanTable");
        ok = true;
      }
      AfterGuiChange();
      return ok;
    }

    internal static void GuiSetFanControlMode(string mode) {
      if (mode == "auto") {
        fanControl = "auto";
        SetMaxFanSpeedOff();
        fanControlTimer.Change(0, 1000);
        SaveConfig("FanControl");
      } else if (mode == "max") {
        fanControl = "max";
        SetMaxFanSpeedOn();
        fanControlTimer.Change(Timeout.Infinite, Timeout.Infinite);
        SaveConfig("FanControl");
      }
      AfterGuiChange();
    }

    internal static void GuiSetFanManualRpm(int rpm) {
      int level = Math.Max(0, rpm / 100);
      fanControl = rpm + " RPM";
      SetMaxFanSpeedOff();
      fanControlTimer.Change(Timeout.Infinite, Timeout.Infinite);
      SetFanLevel((byte)level, (byte)level, Is3FanNb);
      SaveConfig("FanControl");
    }

    internal static void GuiSetFanResponse(string sensitivity) {
      tempSensitivity = sensitivity;
      switch (sensitivity) {
        case "realtime": respondSpeed = 1f; break;
        case "high": respondSpeed = 0.4f; break;
        case "medium": respondSpeed = 0.1f; break;
        default: respondSpeed = 0.04f; break;
      }
      SaveConfig("TempSensitivity");
      AfterGuiChange();
    }

    internal static void GuiStartCleanCreek() {
      if (!(isFanCleanSupported || isFanLegacyCleanSupported)) return;
      if (MessageBox.Show(Application.OpenForms.OfType<MainForm>().FirstOrDefault() ?? (Form)null,
            Strings.CleanCreekConfirmMessage, Strings.CleanCreekTitle,
            MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
        return;

      Logger.Info($"CleanCreek start: mode={fanControl}, path={(isFanCleanSupported ? "new" : "legacy")}");
      if (isFanCleanSupported && platformSettings != null) {
        SetMaxFanSpeedOff();
        fanControlTimer.Change(Timeout.Infinite, Timeout.Infinite);
        Action start = () => SetFanLevel(platformSettings.CleanCreekCpuFanSpeed, platformSettings.CleanCreekGpuFanSpeed, Is3FanNb, true);
        Action stop = () => GuiStopCleanCreekAndRestore(false);
        StartCleanCreekWithProgress(platformSettings.CleanCreekDuration, Strings.CleanCreekTitle, start, stop);
      } else if (isFanLegacyCleanSupported && platformSettings != null) {
        SetMaxFanSpeedOff();
        fanControlTimer.Change(Timeout.Infinite, Timeout.Infinite);
        Action start = () => SetLegacyCleanCreek(true);
        Action stop = () => GuiStopCleanCreekAndRestore(true);
        StartCleanCreekWithProgress(platformSettings.CleanCreekDuration, Strings.CleanCreekTitle, start, stop);
      }
    }

    private static void GuiStopCleanCreekAndRestore(bool legacy) {
      try {
        SetMaxFanSpeedOff();
        bool restored;
        if (legacy) {
          restored = ClearLegacyCleanCreekWithRetry();
        } else {
          int forwardSpeed = GetCleanCreekRestoreSpeed();
          Logger.Info($"CleanCreek stop: mode={fanControl}, forward level={forwardSpeed}, path=new");
          restored = SetFanLevelWithRetry(forwardSpeed, forwardSpeed, Is3FanNb);
        }
        if (!restored) Logger.Error($"CleanCreek stop: failed to restore forward rotation, path={(legacy ? "legacy" : "new")}");
      } catch (Exception ex) {
        Logger.Error($"CleanCreek stop: {ex.Message}");
      } finally {
        RestoreFanControl();
        AfterGuiChange();
      }
    }

    internal static void GuiSetCpuPower(int watts) {
      cpuPower = watts + " W";
      if (isCPUPowerControlSupported) SetCpuPowerLimit((byte)watts);
      SaveConfig("CpuPower");
    }

    internal static void GuiClearCpuPower() {
      cpuPower = "null";
      SaveConfig("CpuPower");
      AfterGuiChange();
    }

    internal static void GuiSetGpuPowerFlags() {
      SetGpuPowerState(tgpPower == "on", ppabPower == "on", dState == "normal" ? 1 : 2);
    }

    internal static void GuiSetTpp(int watts) {
      tppPower = watts + " W";
      SetConcurrentTdp((byte)watts);
      SaveConfig("TppPower");
    }

    internal static void GuiClearTpp() {
      tppPower = "null";
      SaveConfig("TppPower");
      AfterGuiChange();
    }

    internal static void GuiSetCpuMonitor(bool on) {
      if (on) {
        bool wasAllOff = !monitorCPU && !monitorGPU;
        monitorCPU = true;
        cpuTempReady = false;
        rawPowerCPU = 0f;
        rawFrequencyCPU = 0f;
        CPUPower = 0f;
        CPUFrequency = 0f;
        if (wasAllOff) {
          tempReady = false;
          gpuTempReady = false;
          StartHardwareMonitor();
        } else {
          SetCpuMonitorState(true);
        }
        SaveConfig("MonitorCPU");
      } else {
        if (!monitorGPU && fanControl == "auto") {
          MessageBox.Show(Application.OpenForms.OfType<MainForm>().FirstOrDefault() ?? (Form)null,
            Strings.MonitorAutoFanWarning, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
          return;
        }
        monitorCPU = false;
        cpuTempReady = false;
        rawPowerCPU = 0f;
        rawFrequencyCPU = 0f;
        CPUPower = 0f;
        CPUFrequency = 0f;
        SetCpuMonitorState(false);
        if (!monitorCPU && !monitorGPU) StopHardwareMonitor();
        SaveConfig("MonitorCPU");
      }
      AfterGuiChange();
    }

    internal static void GuiSetGpuMonitor(bool on) {
      if (!hasNVIDIAGpu) return;
      if (on) {
        bool wasAllOff = !monitorCPU && !monitorGPU;
        monitorGPU = true;
        gpuTempReady = false;
        rawPowerGPU = 0f;
        rawFrequencyGPU = 0f;
        GPUPower = 0f;
        GPUFrequency = 0f;
        if (hasStopAuto) autoStopMonitorGPU = false;
        hasStartAuto = false;
        autoStartMonitorGPU = true;
        if (wasAllOff) {
          tempReady = false;
          cpuTempReady = false;
          rawPowerCPU = 0f;
          rawFrequencyCPU = 0f;
          CPUPower = 0f;
          CPUFrequency = 0f;
          StartHardwareMonitor();
        } else {
          SetGpuMonitorState(true);
        }
        SaveConfig("MonitorGPU");
      } else {
        if (!monitorCPU && fanControl == "auto") {
          MessageBox.Show(Application.OpenForms.OfType<MainForm>().FirstOrDefault() ?? (Form)null,
            Strings.MonitorAutoFanWarning, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
          return;
        }
        monitorGPU = false;
        gpuTempReady = false;
        rawPowerGPU = 0f;
        rawFrequencyGPU = 0f;
        GPUPower = 0f;
        GPUFrequency = 0f;
        if (hasStartAuto) autoStartMonitorGPU = false;
        hasStopAuto = false;
        autoStopMonitorGPU = true;
        SetGpuMonitorState(false);
        if (!monitorCPU && !monitorGPU) StopHardwareMonitor();
        SaveConfig("MonitorGPU");
      }
      AfterGuiChange();
    }

    internal static void GuiSetMonitorRefresh(string rate) {
      monitorRefreshRate = rate;
      if (rate == "high") {
        tooltipUpdateTimer.Interval = 250;
        SetMonitorInterval(250);
      } else {
        monitorRefreshRate = "low";
        tooltipUpdateTimer.Interval = 1000;
        SetMonitorInterval(1000);
      }
      SaveConfig("MonitorRefreshRate");
      AfterGuiChange();
    }

    internal static void GuiSetTempDisplay(string mode) {
      tempDisplayMode = mode == "raw" ? "raw" : "smoothed";
      SaveConfig("TempDisplayMode");
      AfterGuiChange();
    }

    internal static bool GuiUnlockDb() {
      if (IsAbove50Series()) {
        MessageBox.Show(Strings.DbNo50Series, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        GuiResetDbFields();
        return false;
      }
      if (!powerOnline) {
        MessageBox.Show(Strings.PleaseConnectAC, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        GuiResetDbFields();
        return false;
      }
      if (!CheckDBVersion(1)) {
        GuiResetDbFields();
        return false;
      }
      if (MessageBox.Show(Strings.PerfDbUnlockWarning, Strings.DbUnlockTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        return false;
      if (!ChangeDBVersion(1)) {
        DBVersion = 2;
        countDB = 0;
        ChangeDBState(true);
        if (performanceControlMenu != null) { performanceControlMenu.Enabled = true; performanceControlMenu.ToolTipText = ""; }
        SaveConfig("DBVersion");
        MessageBox.Show(Strings.DbDriverChangeFailed, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        AfterGuiChange();
        return false;
      }
      DBVersion = 1;
      countDB = countDBInit;
      ChangeDBState(true);
      SetGpuPowerState(true, true);
      if (performanceControlMenu != null) {
        performanceControlMenu.Enabled = false;
        performanceControlMenu.ToolTipText = Strings.UnavailableReasonTip(countDB + 1);
      }
      SaveConfig("DBVersion");
      AfterGuiChange();
      return true;
    }

    private static void GuiResetDbFields() {
      DBVersion = 2;
      countDB = 0;
      if (performanceControlMenu != null) { performanceControlMenu.Enabled = true; performanceControlMenu.ToolTipText = ""; }
      SaveConfig("DBVersion");
      AfterGuiChange();
    }

    internal static bool GuiRestoreDbNormal() {
      if (!CheckDBVersion(2)) return false;
      DBVersion = 2;
      countDB = 0;
      if (performanceControlMenu != null) { performanceControlMenu.Enabled = true; performanceControlMenu.ToolTipText = ""; }
      ChangeDBState(true);
      SaveConfig("DBVersion");
      AfterGuiChange();
      return true;
    }

    internal static void GuiSetLanguage(string code) {
      if (appLanguage == code) return;
      CloseAllOpenForms();
      appLanguage = code;
      ApplyLanguage(appLanguage);
      SaveConfig("AppLanguage");
      RefreshMenu();
      if (uiContext != null) {
        uiContext.Post(_ => ShowMainWindow(), null);
      } else {
        ShowMainWindow();
      }
    }

    internal static void GuiSetAutoStart(bool on) {
      autoStart = on ? "on" : "off";
      bool value = on;
      System.Threading.Tasks.Task.Run(() => {
        try { if (value) AutoStartEnable(); else AutoStartDisable(); } catch (Exception ex) { Logger.Error("AutoStart: " + ex.Message); }
      });
      SaveConfig("AutoStart");
      AfterGuiChange();
    }

    internal static void GuiSetFloatingBar(bool on) {
      floatingBar = on ? "on" : "off";
      if (on) ShowFloatingForm(); else CloseFloatingForm();
      SaveConfig("FloatingBar");
      AfterGuiChange();
    }

    internal static void GuiSetFloatingSize(int px) {
      textSize = Math.Max(24, Math.Min(72, px));
      if (floatingForm != null && floatingForm.Visible) {
        try { floatingForm.SetText(monitorText(), textSize, floatingBarLoc, GetFloatingScreen()); } catch { }
      }
      SaveConfig("FloatingBarSize");
    }

    internal static void GuiSetFloatingLoc(string loc) {
      floatingBarLoc = loc;
      floatingPosX = floatingPosY = -1; // 回到锚点时清除自定义坐标
      UpdateFloatingText();
      SaveConfig("FloatingBarLoc");
      AfterGuiChange();
    }

    internal static void GuiSetFloatingDragMode(string mode) {
      floatingDragMode = mode;
      FloatingForm form;
      lock (_floatingLock) form = floatingForm;
      if (form != null && !form.IsDisposed) {
        try { form.SetDragMode(CurrentDragMode); } catch { }
      }
      SaveConfig("FloatingDragMode");
      AfterGuiChange();
    }

    // switch 模式下开启/关闭“允许拖动”
    internal static void GuiSetFloatingSwitchDrag(bool enabled) {
      FloatingForm form;
      lock (_floatingLock) form = floatingForm;
      if (form != null && !form.IsDisposed) {
        try { form.SetSwitchDragEnabled(enabled); } catch { }
      }
    }

    internal static void GuiSetFloatingScreen(string deviceName) {
      floatingBarScreen = deviceName ?? "";
      if (floatingBar == "on") {
        CloseFloatingForm();
        ShowFloatingForm();
      }
      SaveConfig("FloatingBarScreen");
      AfterGuiChange();
    }

    internal static void GuiSetCustomIcon(string kind) {
      if (kind == "custom" && !CheckCustomIcon()) return;
      customIcon = kind;
      if (kind == "original") { if (trayIcon != null) trayIcon.Icon = Properties.Resources.smallfan; }
      else if (kind == "custom") SetCustomIcon();
      else if (kind == "dynamic") UpdateDynamicIcon();
      SaveConfig("CustomIcon");
      AfterGuiChange();
    }

    internal static void GuiSetDataLocalize(bool on) {
      dataLocalize = on ? "on" : "off";
      SaveConfig("DataLocalize");
      AfterGuiChange();
    }

    internal static void GuiSetOmenKeyAction(string action) {
      ApplyOmenKeyAction(action);
      AfterGuiChange();
    }

    internal static void GuiSelectOmenKeyApp() {
      if (!IsOmenKeyAppTargetAvailable()) SelectOmenKeyApp();
      else ApplyOmenKeyAction(OmenKeyActions.App);
      AfterGuiChange();
    }

    internal static void GuiSelectOmenKeyShortcut() {
      if (string.IsNullOrWhiteSpace(omenKeyShortcut)) SelectOmenKeyShortcut();
      else ApplyOmenKeyAction(OmenKeyActions.Shortcut);
      AfterGuiChange();
    }

    internal static void GuiClearOmenKeyApp() {
      omenKeyAppPath = "";
      omenKeyAppName = "";
      SaveConfig("OmenKeyAppPath");
      SaveConfig("OmenKeyAppName");
      if (omenKey == OmenKeyActions.App) ApplyOmenKeyAction(OmenKeyActions.None);
      AfterGuiChange();
    }

    internal static void GuiClearOmenKeyShortcut() {
      omenKeyShortcut = "";
      SaveConfig("OmenKeyShortcut");
      if (omenKey == OmenKeyActions.Shortcut) ApplyOmenKeyAction(OmenKeyActions.None);
      AfterGuiChange();
    }

    internal static void GuiToggleOmenKeyCandidate(string presetKey) {
      var keys = GetOmenKeyPresetCandidateKeys();
      bool next = !keys.Contains(presetKey);
      if (SetOmenKeyPresetCandidate(presetKey, next)) SaveConfig("OmenKeyPresetCandidates");
      AfterGuiChange();
    }

    internal static void GuiSetMetricVisible(string key, bool visible) {
      switch (key) {
        case "ShowCPUTemp": showCPUTemp = visible; break;
        case "ShowCPUPower": showCPUPower = visible; break;
        case "ShowCPUFrequency": showCPUFrequency = visible; break;
        case "ShowGPUTemp": showGPUTemp = visible; break;
        case "ShowGPUPower": showGPUPower = visible; break;
        case "ShowGPUFrequency": showGPUFrequency = visible; break;
        default: return;
      }
      SaveConfig(key);
      RefreshMonitorDisplay();
      AfterGuiChange();
    }

    internal static void GuiSetMonitorFan(bool on) {
      monitorFan = on;
      SaveConfig("MonitorFan");
      RefreshMonitorDisplay();
      AfterGuiChange();
    }
  }
}
