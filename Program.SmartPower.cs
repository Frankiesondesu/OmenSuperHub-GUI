using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using static OmenSuperHub.OmenHardware;

namespace OmenSuperHub {
  static partial class Program {
    static string smartPower = "off", pl4Power = "null";
    static Timer smartPowerTimer;
    static readonly object powerGate = new object();
    static readonly Stopwatch powerClock = Stopwatch.StartNew();
    static readonly SmartPowerPolicy powerPolicy = new SmartPowerPolicy();
    // Use the same BIOS capability as the original GUI for all PL1/PL2 paths.
    static readonly Lazy<int> cpuPowerMaximum = new Lazy<int>(() => IsTwoBytePL4Supported() ? 300 : 254);
    static int powerTransitionDepth, powerRevision, smartTickBusy;
    static volatile int thermalFanPercent;

    // Never hold the hardware lock across registry access, UI callbacks or sensor reads.
    static void ChangePowerConfiguration(Action change) {
      lock (powerGate) {
        powerTransitionDepth++;
        powerRevision++;
        powerPolicy.ResetLoad();
      }
      try { change(); }
      finally { lock (powerGate) powerTransitionDepth--; }
    }

    // All PL1 writes pass through this method under powerGate. Keep PL4 separate.
    private static bool WriteCpuPower(int watts, string source) {
      if (!isCPUPowerControlSupported || watts < 5 || watts > cpuPowerMaximum.Value) return false;
      bool ok = watts <= 254 ? SetCpuPowerLimit((byte)watts) : SetCpuPowerLimitTwoByte(watts, watts);
      if (ok) powerPolicy.Applied(powerClock.ElapsedMilliseconds, watts);
      else Logger.Error($"CPU power: {source} failed ({watts} W)");
      return ok;
    }

    static void RestoreCPUPower() {
      lock (powerGate) {
        if (!isCPUPowerControlSupported) return;
        int watts = SmartPowerPolicy.ParseWatts(cpuPower, cpuPowerMaximum.Value);
        if (watts > 0 && activeDb == null) WriteCpuPower(watts, "restore");
      }
    }

    internal static void GuiSetCpuPower(int watts) {
      bool applied;
      lock (powerGate) {
        applied = activeDb == null && WriteCpuPower(watts, "manual");
        if (applied) {
          cpuPower = watts + " W";
          powerRevision++;
        }
      }
      if (applied) SaveConfig("CpuPower");
      int current = SmartPowerPolicy.ParseWatts(cpuPower, cpuPowerMaximum.Value);
      if (current > 0 && cpuPowerTrackBar != null) cpuPowerTrackBar.Value = current;
      UpdateCheckedState("cpuPowerGroup", current > 0 ? Strings.SetCpuPowerSlider : Strings.NotSet);
      AfterGuiChange(false);
    }

    internal static void GuiClearCpuPower() {
      lock (powerGate) { cpuPower = "null"; powerRevision++; }
      SaveConfig("CpuPower");
      UpdateCheckedState("cpuPowerGroup", Strings.NotSet);
      AfterGuiChange(false);
    }

    internal static void GuiSetSmartPower(bool on) {
      lock (powerGate) {
        smartPower = on ? "on" : "off";
        powerRevision++;
        powerPolicy.ResetLoad();
      }
      lock (fanGate) fanPolicy.ResetLoad();
      SaveConfig("SmartPower");
    }

    internal static void GuiSetPl4(int watts) {
      lock (powerGate) {
        pl4Power = watts <= 0 ? "null" : Math.Min(254, watts) + " W";
        RestorePl4Power();
      }
      SaveConfig("Pl4Power");
    }

    internal static void RestorePl4Power() {
      lock (powerGate) {
        int value;
        if (isCPUPowerControlSupported && pl4Power != null && pl4Power.EndsWith(" W", StringComparison.Ordinal) &&
            int.TryParse(pl4Power.Substring(0, pl4Power.Length - 2), out value) && value >= 1 && value <= 254)
          SetCpuPowerLimit4((byte)value);
      }
    }

    private static bool SmartPowerEnabled {
      get { return smartPower == "on" && SmartPowerPolicy.Allowed(currentPreset) && platformSettings != null; }
    }

    static void SmartPowerTick() {
      if (Interlocked.Exchange(ref smartTickBusy, 1) != 0) return;
      try {
        int revision;
        bool sample;
        lock (powerGate) {
          if (powerTransitionDepth != 0 || !SmartPowerEnabled) return;
          revision = powerRevision;
          sample = powerPolicy.SampleDue(powerClock.ElapsedMilliseconds);
        }
        // Keep sampling during the PL1 cooldown. No IR read: it isn't used by this policy.
        int pch = sample ? GetSensorTemperature(2) : 0;
        int vr = sample ? GetSensorTemperature(3) : 0;
        int ambient = sample ? GetSensorTemperature(1) : 0;
        lock (powerGate) {
          if (revision != powerRevision || powerTransitionDepth != 0 || !SmartPowerEnabled) return;
          var ps = platformSettings;
          long now = powerClock.ElapsedMilliseconds;
          if (sample) {
            powerPolicy.Sample(now, pch, vr, ambient, ps.PchOverheatThreshold, ps.PchOverheatThreshold2,
              ps.VrOverheatSupport ? ps.VrOverheatThreshold : 0, ps.VrOverheatThreshold2, ps.AmbientOverheatThreshold);
            thermalFanPercent = powerPolicy.ThermalFanPercent;
          }
          if (!isCPUPowerControlSupported || activeDb != null) return;
          int baseline = SmartPowerPolicy.ParseWatts(cpuPower, cpuPowerMaximum.Value);
          int cap = powerPolicy.Target(baseline, GPUPower, ps.AdapterPeakPower, ps.GpuPowerRatio,
            ps.NbPL1UpperBoundGaming, ps.NbPL1UpperBoundDefault, ps.UnleashedModeMinPL1);
          if (powerPolicy.ShouldWrite(now, cap, ps.NbPL1UpperBoundDefault) && WriteCpuPower(cap, "smart"))
            Logger.Info($"SmartPower: PL1 -> {cap} W (base={baseline}, gpu={GPUPower:F1}W, preset={currentPreset}, thermalFan={thermalFanPercent}%)");
        }
      } catch (Exception ex) {
        Logger.Error("SmartPower: " + ex.Message);
      } finally { Interlocked.Exchange(ref smartTickBusy, 0); }
    }

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern uint PowerSetUserConfiguredACPowerMode(ref Guid powerModeGuid);
    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid powerModeGuid);

    private static readonly Guid GUID_POWER_MODE_BEST_EFFICIENCY = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid GUID_POWER_MODE_BEST_PERFORMANCE = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

    internal static void SyncWindowsPowerMode(string presetKey) {
      try {
        if (platformSettings != null && !platformSettings.Win11PowerModeSyncSupport) return;
        Guid g;
        if (presetKey == "PresetExtreme" || presetKey == "PresetGpuPriority" || presetKey == "PresetPerformance")
          g = GUID_POWER_MODE_BEST_PERFORMANCE;
        else if (presetKey == "PresetPowerSave") g = GUID_POWER_MODE_BEST_EFFICIENCY;
        else g = Guid.Empty;
        if (powerOnline) PowerSetUserConfiguredACPowerMode(ref g);
        else PowerSetUserConfiguredDCPowerMode(ref g);
      } catch (Exception ex) { Logger.Info("SyncWindowsPowerMode: " + ex.Message); }
    }
  }
}
