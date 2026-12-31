// Linked with the real controller sources, never with Program.Main or the BIOS/XTU backends.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HP.Omen.Core.Common.NVidiaApi {
  static class NvApiWrapper {
    public static void NVAPI_SetMaxFrameRate(int fps) { }
    public static int NVAPI_GetMaxFrameRate() { return 60; }
  }
}

namespace OmenSuperHub {
  static class OmenHardware {
    internal static readonly List<int> Power = new List<int>(), Fans = new List<int>();
    internal static bool Accept = true;
    internal static int Samples, Pl4;
    internal static Action OnSample;
    internal static int GetSensorTemperature(int sensor) {
      Samples++;
      if (OnSample != null) OnSample();
      return sensor == 2 ? 95 : 40;
    }
    internal static bool IsTwoBytePL4Supported() { return true; }
    internal static bool SetCpuPowerLimit(byte watts) { Power.Add(watts); return Accept; }
    internal static bool SetCpuPowerLimitTwoByte(int a, int b) {
      if (a != b || a <= 254) throw new InvalidOperationException();
      Power.Add(a); return Accept;
    }
    internal static void SetCpuPowerLimit4(byte watts) { Pl4 = watts; }
    internal static bool GpuBoost;
    internal static void SetGpuPowerState(bool tgp, bool ppab, int state = 1) { GpuBoost = tgp && ppab && state == 1; }
    internal static float GetFittingTemperature() { return 0; }
    internal static bool SetFanLevel(int a, int b, bool three) { Fans.Add(a); return Accept; }
    internal static void SetMaxFanSpeedOn() { }
    internal static void SetMaxFanSpeedOff() { }
    internal static string GetCpuModel() { return "CPU"; }
    internal static int GetAdapterPower() { return 230; }
  }

  static class GpuAppManager {
    internal static readonly List<bool> DbChanges = new List<bool>();
    internal static Func<float[]> ReadLimits;
    internal static bool DeviceAvailable = true;
    internal static float[] GetGpuPowerLimits() { return ReadLimits(); }
    internal static bool ChangeDBState(bool enabled) { DbChanges.Add(enabled); return DeviceAvailable; }
    internal static void SetCoreClockOffset(int mhz) { }
    internal static void SetMemoryClockOffset(int mhz) { }
    internal static void SetGPUClockLimit(int mhz) { }
    internal static void SetGPUClockReset() { }
    internal static List<string> GetAllGpuNamesList() { return new List<string> { "GPU" }; }
  }

  static class Logger {
    internal const string logFileName = "offline.log";
    internal static void Info(string message) { }
    internal static void Error(string message) { Console.WriteLine("  simulated: " + message); }
  }

  static partial class Program {
    static readonly FakePlatform platformSettings = new FakePlatform();
    sealed class FakePlatform {
      public int PchOverheatThreshold = 90, PchOverheatThreshold2 = 80, VrOverheatThreshold = 90,
        VrOverheatThreshold2 = 80, AmbientOverheatThreshold = 60, AdapterPeakPower = 230, GpuPowerRatio = 1,
        NbPL1UpperBoundGaming = 90, NbPL1UpperBoundDefault = 55, UnleashedModeMinPL1 = 35;
      public bool VrOverheatSupport = true, Win11PowerModeSyncSupport = false;
    }
    sealed class Slider { public int Value; }
    static readonly Slider cpuPowerTrackBar = new Slider(), fanTrackBar = new Slider();
    static readonly Slider gpuCoreOverclockTrackBar = new Slider(), gpuMemoryOverclockTrackBar = new Slider(),
      gpuClockTrackBar = new Slider(), maxFrameRateTrackBar = new Slider();
    static int gpuCoreOverclock, gpuMemoryOverclock, gpuClock, maxFrameRate, graphicsBoostClock = 0;
    static bool nvidiaApiAvailable = true;
    static int FrameRateToIndex(int fps) { return fps; }
    static bool isCPUPowerControlSupported = true, powerOnline = true, hasNVIDIAGpu = true;
    static string currentPreset = "PresetExtreme", cpuPower = "120 W", fanControl = "auto", fanTable = "cool";
    static string deviceDisplayName = "TEST", biosVersion = "TEST", pawnIOState = "TEST";
    static int checks;
    static int? platformMaxFanSpeed = 5000, maxCPUTemp = 97, maxGPUTemp = 90;
    static bool tempReady, monitorCPU = true, monitorGPU = true, cpuTempReady, gpuTempReady = false,
      isAmbientSensorSupported = false, monitorFan = false, Is3FanNb = false;
    static float CPUPower = 0, GPUPower = 0, CPUTemp = 50, GPUTemp = 50, smoothedCPUTemp = 50,
      smoothedGPUTemp = 50, CPUFrequency = 0, GPUFrequency = 0;
    static List<int> fanSpeedNow = new List<int> { 20, 20, 0 };
    static Timer fanControlTimer = null;
    static void SaveConfig(string key) { }
    static void UpdateCheckedState(string group, string label) { }
    static void AfterGuiChange(bool rebuild) { }

    static void Check(bool ok, string description) {
      if (!ok) throw new Exception(description);
      checks++;
    }

    static void PowerTests() {
      var p = new SmartPowerPolicy();
      Check(SmartPowerPolicy.Allowed("PresetExtreme") && SmartPowerPolicy.Allowed("PresetPerformance"), "strong presets");
      foreach (string key in new[] { "PresetGpuPriority", "PresetBalanced", "PresetLightUse", "PresetPowerSave", "PresetCustom1", null })
        Check(!SmartPowerPolicy.Allowed(key), "preset gate: " + key);
      foreach (string text in new[] { null, "null", "-1 W", "bad W", "0 W", "301 W", "255 W" })
        Check(SmartPowerPolicy.ParseWatts(text, 254) == 0, "invalid setting: " + text);
      Check(SmartPowerPolicy.ParseWatts("max", 300) == 254, "legacy max");
      Check(SmartPowerPolicy.ParseWatts("300 W", 300) == 300, "wide setting");
      Check(SmartPowerPolicy.ParseWatts("5 W", 254) == 5 && SmartPowerPolicy.ParseWatts("4 W", 254) == 0, "CPU floor");
      Check(SmartPowerPolicy.ParseWatts("19 W", 254, 20) == 0 && SmartPowerPolicy.ParseWatts("20 W", 254, 20) == 20, "TPP floor");
      Check(p.Target(0, 40, 230, 1, 90, 55, 35) == 0, "unset means no auto write");
      p.Applied(1000, 120);
      Check(!p.ShouldWrite(30999, 90) && p.ShouldWrite(31000, 90), "30 second cooldown");
      Check(!p.ShouldWrite(31000, 113) && p.ShouldWrite(31000, 112), "8 W deadband");
      Check(!p.ShouldWrite(90000, 120) && !p.ShouldWrite(90000, 0), "no duplicate or unset writes");
      Check(p.Target(120, 35, 230, 1, 90, 55, 35) == 90, "enter gaming");
      for (int i = 0; i < 50; i++) Check(p.Target(120, 16, 230, 1, 90, 55, 35) == 90, "gaming hysteresis");
      Check(p.Target(120, 0, 230, 1, 90, 55, 35) == 120, "exit gaming");
      p.ResetLoad();
      Check(!p.ShouldWrite(1001, 90) && p.SampleDue(1001), "preset reset preserves cooldown");
      p.Sample(1001, 86, 40, 40, 90, 80, 90, 80, 60);
      Check(p.ThermalFanPercent == 80 && !p.SampleDue(6000) && p.SampleDue(6001), "warn and resample during cooldown");
      p.Sample(6001, 90, 40, 40, 90, 80, 90, 80, 60);
      Check(p.Target(120, 0, 230, 1, 90, 55, 35) == 55 && p.ThermalFanPercent == 100, "hot PCH");
      Check(p.ShouldWrite(6001, 55, 55) && !p.ShouldWrite(6001, 90, 55), "only emergency reduction bypasses cooldown");
      p.Applied(6001, 55);
      Check(!p.ShouldWrite(6002, 45, 55) && !p.ShouldWrite(6002, 120, 55), "no repeated thermal override");
      p.Sample(11001, 0, 40, 40, 90, 80, 90, 80, 60);
      Check(p.ThermalFanPercent == 100, "failed sensor retains alarm");
      p.Sample(16001, 75, 95, 40, 90, 80, 90, 80, 60);
      Check(p.ThermalFanPercent == 100, "hot VR");
      p.Sample(21001, 75, 75, 60, 90, 80, 90, 80, 60);
      Check(p.ThermalFanPercent == 100 && p.Target(120, 0, 230, 1, 90, 55, 35) == 120, "ambient only");
      p.Sample(26001, 75, 75, 55, 90, 80, 90, 80, 60);
      Check(p.ThermalFanPercent == 0, "alarm release");
      for (int b = 5; b <= 300; b++) {
        int cap = p.Target(b, b * 2, 230, 1, 90, 55, 35);
        Check(cap <= b && cap >= Math.Min(b, 35), "baseline and platform floor: " + b);
      }

      // Exercise real integration including re-entry and an intervening configuration change.
      GuiSetSmartPower(true);
      OmenHardware.OnSample = () => { SmartPowerTick(); ChangePowerConfiguration(() => currentPreset = "PresetBalanced"); };
      SmartPowerTick();
      Check(OmenHardware.Samples == 3 && OmenHardware.Power.Count == 0, "stale sample discarded");
      OmenHardware.OnSample = null;
      ChangePowerConfiguration(() => { currentPreset = "PresetExtreme"; SmartPowerTick(); });
      Check(OmenHardware.Samples == 3, "transition excludes timer");
      GuiSetCpuPower(300);
      SmartPowerTick();
      Check(thermalFanPercent == 100 && OmenHardware.Power.Count == 2 && OmenHardware.Power[1] == 55, "thermal ceiling during manual cooldown");
      SmartPowerTick();
      Check(OmenHardware.Power.Count == 2 && OmenHardware.Samples == 6, "no duplicate thermal write or sensor read");
      RestoreCPUPower();
      Check(OmenHardware.Power[2] == 300, "wide restore");
      GuiSetPl4(300);
      Check(OmenHardware.Pl4 == 254, "PL4 remains one byte");
      activeDb = new DbAttempt(); GuiSetCpuPower(100); activeDb = null;
      Check(OmenHardware.Power.Count == 3, "DB owns power");
      OmenHardware.Accept = false; GuiSetCpuPower(115); OmenHardware.Accept = true;
      Check(cpuPower == "300 W", "failed write does not overwrite saved value");
      GuiClearCpuPower(); RestoreCPUPower();
      Check(OmenHardware.Power.Count == 4, "unset restore");
      GuiSetSmartPower(false);
    }

    static void FanTests() {
      var curve = new FanCurve(new[] { 80, 40, 80 }, new[] { 3000, 1000, 4000 });
      Check(curve.At(10) == 1000 && curve.At(60) == 2500 && curve.At(99) == 4000, "curve and duplicate knots");
      Check(curve.At(0) < 0 && curve.At(float.NaN) < 0 && curve.At(float.PositiveInfinity) < 0, "invalid temperature ignored");
      var p = new FanPolicy();
      Check(!p.NextRpm(-1, 0, false, false).HasValue, "no sample");
      Check(p.NextRpm(3500, 2000, true, false) == 2300, "ramp from feedback");
      p.Applied(2300);
      Check(p.NextRpm(5000, 0, false, true) == 3100, "near limit");
      Check(p.NextRpm(1000, 0, false, false) == 2200, "slow cooldown");
      Check(!p.NextRpm(2300, 1700, true, false).HasValue && !p.NextRpm(2300, 1700, true, false).HasValue &&
            p.NextRpm(2300, 1700, true, false) == 2300, "three ticks to resync");
      Check(p.MinimumRpm(150, 0, 5000) == 5000 && p.MinimumRpm(120, 0, 5000) == 5000, "power hysteresis");
      p.ResetLoad();
      Check(p.MinimumRpm(0, 80, 5000) == 4000, "thermal fan floor");
      LoadFanConfigFromLists(new List<int> { 50 }, new List<int> { 2900 }, new List<int> { 50 }, new List<int> { 3500 });
      fanTimerActive = true;
      FanAutoTick();
      Check(OmenHardware.Fans.Count == 0, "no zero RPM command before first temperature");
      tempReady = cpuTempReady = true;
      OmenHardware.Accept = false; FanAutoTick(); OmenHardware.Accept = true; FanAutoTick(); FanAutoTick();
      Check(OmenHardware.Fans.Count == 2 && OmenHardware.Fans[1] == 29, "retry failed fan write, suppress duplicate");
      gpuTempReady = true; FanAutoTick();
      Check(OmenHardware.Fans[2] == 32, "GPU raises fan target");
      fanTimerActive = false; FanAutoTick();
      Check(OmenHardware.Fans.Count == 3, "stopped timer ignores queued tick");
    }

    static void GpuTests() {
      // Hold the first writer until queued requests have been superseded, without timing sleeps.
      using (var entered = new ManualResetEventSlim())
      using (var release = new ManualResetEventSlim()) {
        var writes = new List<int>();
        var first = new GpuSetting(v => { entered.Set(); release.Wait(5000); writes.Add(v); });
        var second = new GpuSetting(writes.Add);
        Task started = first.Schedule(1);
        Check(entered.Wait(5000), "GPU worker started");
        Task stale = first.Schedule(2), latest = first.Schedule(3), canceled = second.Schedule(4);
        second.Schedule(null);
        release.Set();
        Check(Task.WaitAll(new[] { started, stale, latest, canceled }, 5000), "GPU queue drained");
        Check(writes.Count == 2 && writes[0] == 1 && writes[1] == 3, "preset supersedes queued GPU writes");
      }
      ApplyClockLimit(1900, false);
      Check(gpuClock == 630 && gpuClockTrackBar.Value == 63, "GPU clock fallback");
      graphicsBoostClock = 2300;
      ApplyClockLimit(2599, false);
      Check(gpuClock == 2590 && gpuClockTrackBar.Value == 259, "10 MHz granularity");
      ApplyCoreOffset(-1, false); ApplyMemoryOffset(1601, false); ApplyFrameLimit(-1, false);
      Check(gpuCoreOverclock == -1 && gpuMemoryOverclock == -1 && maxFrameRate == -1 && maxFrameRateTrackBar.Value == 60,
        "unset offsets and existing FPS");
    }

    [STAThread]
    static int Main() {
      try {
#if !BASELINE
        PowerTests();
        FanTests();
        GpuTests();
        PresetTests();
        MonitorTests();
        DynamicBoostTests();
#endif
        MainForm.WindowTests();
        Console.WriteLine("Offline assertions passed: " + checks);
        return 0;
      } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
  }
}
