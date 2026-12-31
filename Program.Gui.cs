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
        string report = Path.Combine(dir, "overlap_report.txt");
        string completed = Path.Combine(dir, "completed.txt");
        File.Delete(completed);
        File.WriteAllText(report, "");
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
            File.AppendAllLines(report, overlaps.Select(o => "page" + p + " " + o));
          } else {
            Logger.Info("selftest page " + p + " overlaps=0");
          }
          File.WriteAllText(Path.Combine(dir, "state_page" + p + ".txt"), mainForm.DebugPageState());
        }
        mainForm.Close();
        mainForm = null;
        File.WriteAllText(completed, typeof(Program).Module.ModuleVersionId.ToString());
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

    /// <summary>同步托盘、浮窗和当前页面。已经更新菜单的操作可跳过重建。</summary>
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
      if (!IsPresetAvailable(presetKey)) return;
      applyPresetLogic(presetKey);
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
      presetNamesRevision++;
      SaveConfig(presetKey + "Name");
      AfterGuiChange(false);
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
      if (ok) SyncFanTableMenu();
      AfterGuiChange(false);
      return ok;
    }

    static int fanProtectionPending;

    // Sensor callbacks can arrive from two worker threads. Recheck on the UI thread
    // before switching modes, so a queued warning cannot undo a subsequent user action.
    static bool NeedsFanProtection() {
      if (autoFanProtect != "on" || !monitorCPU || !cpuTempReady || !platformMaxFanSpeed.HasValue ||
          smoothedCPUTemp <= (maxCPUTemp ?? 97) - 2 || !fanControl.EndsWith(" RPM", StringComparison.Ordinal)) return false;
      int rpm;
      if (monitorFan) {
        lock (fanSpeedNow) rpm = (fanSpeedNow[0] + fanSpeedNow[1]) * 50;
      } else if (!int.TryParse(fanControl.Replace(" RPM", ""), out rpm)) rpm = 0;
      return platformMaxFanSpeed.Value <= 0 || rpm < platformMaxFanSpeed.Value * 0.8;
    }

    static void CheckManualFanProtection() {
      if (uiContext == null || !NeedsFanProtection() || Interlocked.Exchange(ref fanProtectionPending, 1) != 0) return;
      uiContext.Post(_ => {
        try {
          if (exiting || !NeedsFanProtection()) return;
          fanTable = "cool";
          LoadFanConfig("cool.txt");
          UpdateCheckedState("fanTableGroup", Strings.FanCoolMode);
          SaveConfig("FanTable");
          GuiSetFanControlMode("auto");
          trayIcon.ShowBalloonTip(3000, Strings.HighTempBalloonTitle,
            Strings.HighTempBalloonText(maxCPUTemp ?? 97, smoothedCPUTemp), ToolTipIcon.Warning);
        } finally { Interlocked.Exchange(ref fanProtectionPending, 0); }
      }, null);
    }

    internal static void GuiSetFanControlMode(string mode) {
      if (mode != "auto" && mode != "max") return;
      fanControl = mode;
      if (EnsureFanMonitor()) GuiSetMonitor(cpu: true, on: true, refresh: false);
      RestoreFanControl();
      SaveConfig("FanControl");
      AfterGuiChange(false);
    }

    internal static void GuiSetFanManualRpm(int rpm) {
      if (rpm < 0 || rpm > 25500 || rpm % 100 != 0) return;
      fanControl = rpm + " RPM";
      RestoreFanControl();
      SaveConfig("FanControl");
      AfterGuiChange(false);
    }

    internal static void GuiSetFanResponse(string sensitivity) {
      tempSensitivity = sensitivity;
      SetFanResponseCoeffs(sensitivity);
      SaveConfig("TempSensitivity");
      SyncFanResponseMenu();
      AfterGuiChange(false);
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
        StopFanAutoTimer();
        Action start = () => SetFanLevel(platformSettings.CleanCreekCpuFanSpeed, platformSettings.CleanCreekGpuFanSpeed, Is3FanNb, true);
        Action stop = () => GuiStopCleanCreekAndRestore(false);
        StartCleanCreekWithProgress(platformSettings.CleanCreekDuration, Strings.CleanCreekTitle, start, stop);
      } else if (isFanLegacyCleanSupported && platformSettings != null) {
        SetMaxFanSpeedOff();
        StopFanAutoTimer();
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
        AfterGuiChange(false);
      }
    }

    internal static void GuiSetGpuPowerFlags(string name) {
      SetGpuPowerState(tgpPower == "on", ppabPower == "on", dState == "normal" ? 1 : 2);
      SaveConfig(name);
      SyncGpuPowerMenu();
      AfterGuiChange(false);
    }

    internal static void GuiSetTpp(int watts) {
      if (watts < 20 || watts > 254 || platformSettings == null || !platformSettings.TppSupport) return;
      tppRevision++;
      tppPower = watts + " W";
      SetConcurrentTdp((byte)watts);
      SaveConfig("TppPower");
      if (tppTrackBar != null) tppTrackBar.Value = watts;
      UpdateCheckedState("tppPowerGroup", Strings.SetTppSlider);
      AfterGuiChange(false);
    }

    internal static void GuiClearTpp() {
      tppRevision++;
      tppPower = "null";
      SaveConfig("TppPower");
      UpdateCheckedState("tppPowerGroup", Strings.NotSet);
      AfterGuiChange(false);
    }

    internal static void GuiSetCpuMonitor(bool on) {
      GuiSetMonitor(true, on);
    }

    internal static void GuiSetGpuMonitor(bool on) {
      if (hasNVIDIAGpu) GuiSetMonitor(false, on);
    }

    private static void GuiSetMonitor(bool cpu, bool on, bool refresh = true) {
      if (!on && !(cpu ? monitorGPU : monitorCPU) && fanControl == "auto") {
        MessageBox.Show(mainForm, Strings.MonitorAutoFanWarning, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        AfterGuiChange(false);
        return;
      }
      if (cpu) monitorCPU = on; else monitorGPU = on;
      ResetReadings(cpu, !cpu);
      if (!monitorCPU && !monitorGPU) StopHardwareMonitor();
      else if (hwMonitorProcess == null) StartHardwareMonitor();
      else if (cpu) SetCpuMonitorState(on);
      else SetGpuMonitorState(on);
      SaveConfig(cpu ? "MonitorCPU" : "MonitorGPU");
      if (cpu) UpdateCheckedState("monitorCPUGroup", on ? Strings.MonitorCpuOn : Strings.MonitorCpuOff);
      else UpdateCheckedState("monitorGPUGroup", on ? Strings.MonitorGpuOn : Strings.MonitorGpuOff);
      if (refresh) AfterGuiChange(false);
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
      UpdateCheckedState("monitorRefreshGroup", monitorRefreshRate == "high" ? Strings.MonitorRefreshHigh : Strings.MonitorRefreshLow);
      AfterGuiChange(false);
    }

    internal static void GuiSetTempDisplay(string mode) {
      tempDisplayMode = mode == "raw" ? "raw" : "smoothed";
      SaveConfig("TempDisplayMode");
      UpdateCheckedState("tempDisplayGroup", tempDisplayMode == "raw" ? Strings.TempRaw : Strings.TempSmoothed);
      AfterGuiChange(false);
    }

    private static System.Windows.Forms.Timer dbTimer;

    private static void SetDbTimerEnabled(bool enabled) {
      if (enabled) {
        dbTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        dbTimer.Tick += (s, e) => QueueDbTick();
        dbTimer.Start();
      } else {
        dbTimer?.Dispose();
        dbTimer = null;
      }
    }

    private static void SyncDbMenu() {
      if (performanceControlMenu != null) {
        performanceControlMenu.Enabled = activeDb == null;
        performanceControlMenu.ToolTipText = DbProgressText();
      }
      UpdateCheckedState("DBGroup", DBVersion == 1 ? Strings.DbUnlocked : Strings.DbNormal);
    }

    private static void ShowDbWarning(string warning) {
      MessageBox.Show(mainForm, warning, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    internal static bool GuiUnlockDb() {
      if (activeDb != null) return false;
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
        ChangeDBState(true);
        GuiResetDbFields();
        MessageBox.Show(Strings.DbDriverChangeFailed, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
        return false;
      }
      if (!StartDbCountdown(false)) return false;
      AfterGuiChange(false);
      return true;
    }

    private static void GuiResetDbFields() {
      DBVersion = 2;
      SyncDbMenu();
      SaveConfig("DBVersion");
      AfterGuiChange(false);
    }

    internal static bool GuiRestoreDbNormal() {
      if (activeDb != null) {
        FinishDb(activeDb, false);
        return true;
      }
      if (!CheckDBVersion(2)) return false;
      if (!ChangeDBState(true)) { ShowDbWarning(Strings.DbDriverChangeFailed); return false; }
      GuiResetDbFields();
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
      UpdateCheckedState("autoStartGroup", on ? Strings.Enable : Strings.Disable);
      AfterGuiChange(false);
    }

    internal static void GuiSetFloatingBar(bool on) {
      floatingBar = on ? "on" : "off";
      if (on) ShowFloatingForm(); else CloseFloatingForm();
      SaveConfig("FloatingBar");
      UpdateCheckedState("floatingBarGroup", on ? Strings.FloatingShow : Strings.FloatingHide);
      AfterGuiChange(false);
    }

    internal static void GuiSetFloatingSize(int px) {
      textSize = Math.Max(24, Math.Min(72, px));
      if (textSizeTrackBar != null) textSizeTrackBar.Value = textSize / 4;
      SaveConfig("FloatingBarSize");
      AfterGuiChange(false);
    }

    internal static void GuiSetFloatingLoc(string loc) {
      floatingBarLoc = loc;
      floatingPosX = floatingPosY = -1; // 回到锚点时清除自定义坐标
      SaveConfig("FloatingBarLoc");
      UpdateCheckedState("floatingBarLocGroup", loc == "left" ? Strings.FloatingLocLeft : Strings.FloatingLocRight);
      AfterGuiChange(false);
    }

    // 开启/关闭 Alt 拖动（设置页与托盘菜单共用）
    internal static void GuiSetFloatingAltDrag(bool enabled) {
      floatingAltDrag = enabled;
      FloatingForm form;
      lock (_floatingLock) form = floatingForm;
      if (form != null && !form.IsDisposed) {
        try { form.SetAltDragEnabled(enabled); } catch { }
      }
      SaveConfig("FloatingAltDrag");
      AfterGuiChange(false);
    }

    internal static void GuiSetFloatingScreen(string deviceName) {
      floatingBarScreen = deviceName ?? "";
      if (floatingBar == "on") {
        CloseFloatingForm();
        ShowFloatingForm();
      }
      SaveConfig("FloatingBarScreen");
      AfterGuiChange(false);
    }

    internal static void GuiSetCustomIcon(string kind) {
      if (kind == "custom" && !CheckCustomIcon()) return;
      customIcon = kind;
      if (kind == "original") { if (trayIcon != null) trayIcon.Icon = Properties.Resources.smallfan; }
      else if (kind == "custom") SetCustomIcon();
      else if (kind == "dynamic") UpdateDynamicIcon();
      SaveConfig("CustomIcon");
      UpdateCheckedState("customIconGroup", kind == "custom" ? Strings.IconCustom : kind == "dynamic" ? Strings.IconDynamic : Strings.IconOriginal);
      AfterGuiChange(false);
    }

    internal static void GuiSetDataLocalize(bool on) {
      dataLocalize = on ? "on" : "off";
      SaveConfig("DataLocalize");
      UpdateCheckedState("dataLocalizeGroup", on ? Strings.Enable : Strings.Disable);
      AfterGuiChange(false);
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
      UpdateMonitorMetricCheckedStates();
      AfterGuiChange(false);
    }

    internal static void GuiSetMonitorFan(bool on) {
      monitorFan = on;
      SaveConfig("MonitorFan");
      UpdateCheckedState("monitorFanGroup", on ? Strings.MonitorFanOn : Strings.MonitorFanOff);
      AfterGuiChange(false);
    }
  }
}
