using System;
using System.Globalization;
using System.Threading;

namespace OmenSuperHub {
  static partial class Program {
    static bool exiting, dbTimerEnabled;
    static string autoStart = "on", dbWarning, dbProgress;
    static float respondSpeed = 0.25f, respondSpeedDown = 0.1f;
    static void SetDbTimerEnabled(bool enabled) { dbTimerEnabled = enabled; }
    static void SyncDbMenu() { dbProgress = DbProgressText(); }
    static void ShowDbWarning(string text) { dbWarning = text; }

    static void MonitorTests() {
      MonitorReading sample;
      foreach (string line in new[] { null, "", "CRASH: stopped", "1;2;3;4", "1;2;3;4;5;6" })
        Check(!MonitorReading.TryParse(line, out sample), "ignore incomplete monitor line");
      var previous = CultureInfo.CurrentCulture;
      try {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        Check(MonitorReading.TryParse("71.25;32.50;52.75;12.50;1;4200.25;1275.50", out sample) &&
              sample.CpuTemperature == 71.25f && sample.CpuPower == 32.5f && sample.CpuClock == 4200.25f &&
              sample.GpuTemperature == 52.75f && sample.HasGpuPower && sample.GpuPower == 12.5f &&
              sample.GpuClock == 1275.5f, "invariant seven-field monitor frame");
      } finally { CultureInfo.CurrentCulture = previous; }
      Check(MonitorReading.TryParse("64;46;55;0;1", out sample) && sample.HasGpuPower && sample.GpuPower == 0 &&
            sample.CpuClock == 0 && sample.GpuClock == 0, "legacy five-field frame and idle GPU");
      foreach (var bad in new[] { "", "NaN", "Infinity", "-Infinity", "-1", "1e32", "bad" }) {
        Check(MonitorReading.TryParse($"{bad};{bad};65;{bad};1;{bad};2000", out sample) &&
              sample.CpuTemperature == 0 && sample.CpuPower == 0 && sample.CpuClock == 0 &&
              sample.GpuTemperature == 65 && sample.GpuPower == -1 && !sample.HasGpuPower && sample.GpuClock == 0,
              "isolate invalid readings: " + bad);
      }
      Check(MonitorReading.TryParse("1;10;255;590.01;1;3500;800", out sample) && sample.CpuTemperature == 0 &&
            sample.GpuTemperature == 0 && sample.GpuPower == 0 && sample.GpuClock == 800, "sensor sentinel values");
      Check(MonitorReading.TryParse("0;0;48;32;0;0;1234", out sample) && !sample.HasGpuPower && sample.GpuClock == 0,
            "GPU availability flag wins over stale clock");

      bool Frame(long now, string line) {
        if (!MonitorReading.TryParse(line, out var frame)) throw new InvalidOperationException(line);
        lock (monitorGate) return ApplyMonitorReading(frame, now);
      }
      ResetReadings(true, true);
      Check(!Frame(0, "0;0;0;-1;0") && !tempReady, "no synthetic initial temperature");
      Check(Frame(1000, "60;50;70;40;1;4200;1500") && CPUTemp == 60 && GPUTemp == 70 && GPUPower == 40 &&
            CPUFrequency == 4200 && GPUFrequency == 1500, "first frame initializes both sensors");
      Check(!Frame(2000, "80;60;50;35;1") && smoothedCPUTemp == 65 && smoothedGPUTemp == 68 &&
            CPUTemp == 64 && GPUTemp == 66, "fan and display smoothing remain independent");
      ExpireReadings(2250);
      Check(smoothedCPUTemp == 65 && smoothedGPUTemp == 68, "display tick does not process a sample twice");
      tempDisplayMode = "raw";
      Frame(3000, "75;70;NaN;-1;0");
      Check(cpuTempReady && CPUTemp == 75 && !gpuTempReady && GPUPower == 0 && GPUFrequency == 0,
            "invalid GPU reading resets only GPU");
      monitorCPU = false;
      Frame(4000, "80;50;42;18;1;3000;900");
      Check(!cpuTempReady && CPUPower == 0 && CPUFrequency == 0 && gpuTempReady && smoothedGPUTemp == 42,
            "disabled CPU ignores late readings and returning GPU reseeds smoothing");
      ExpireReadings(8999);
      Check(tempReady && GPUPower == 18, "readings remain current before timeout");
      ExpireReadings(9000);
      Check(!tempReady && !gpuTempReady && GPUPower == 0 && GPUFrequency == 0, "stalled monitor cannot supply stale readings");
      monitorCPU = true;
      tempDisplayMode = "smoothed";
      Check(Frame(9100, "51;30;0;-1;0") && smoothedCPUTemp == 51 && CPUTemp == 51, "recovery starts with fresh sample");
      ResetReadings(true, true);
      monitorCPU = monitorGPU = false;
      fanControl = "2000 RPM";
      Check(!EnsureFanMonitor() && !monitorCPU, "manual mode preserves disabled sensors");
      fanControl = "auto";
      Check(EnsureFanMonitor() && monitorCPU, "auto fan restores a disabled temperature source");
      monitorCPU = false; monitorGPU = true;
      Check(!EnsureFanMonitor() && !monitorCPU, "GPU-only profile preserved");
      hasNVIDIAGpu = false;
      Check(EnsureFanMonitor() && monitorCPU, "UMA fallback restores CPU monitoring");
      hasNVIDIAGpu = true;
    }

    static void DynamicBoostTests() {
      var power = OmenHardware.Power;
      var changes = GpuAppManager.DbChanges;
      var full = new[] { 150f, 150f };
      var partial = new[] { 120f, 150f };
      void Tick(long time) { AdvanceDbAsync(time).GetAwaiter().GetResult(); }
      void Begin(bool startup = false) {
        power.Clear(); changes.Clear(); dbWarning = null;
        Check(StartDbCountdown(startup) && dbTimerEnabled && DBVersion == 1 && OmenHardware.GpuBoost,
              "DB countdown owns GPU power");
      }

      cpuPower = "120 W";
      tgpPower = "off";
      CPUPower = 40;
      GpuAppManager.ReadLimits = () => full;
      Begin();
      Check(!StartDbCountdown(false), "prevent simultaneous countdowns");
      long end = activeDb.Deadline;
      Tick(end - 9750); Tick(end - 9500); Tick(end - 9250);
      Check(activeDb.Remaining == 10 && power.Count == 0, "250 ms refresh cannot accelerate countdown");
      Tick(end - 9000); Tick(end - 8900); Tick(end - 500);
      GuiSetCpuPower(100); RestoreCPUPower();
      Check(power.Count == 1 && power[0] == 20 && cpuPower == "120 W", "one temporary CPU write, no preset overwrite");
      Tick(end);
      Check(activeDb == null && DBVersion == 1 && !dbTimerEnabled && dbProgress == "" && dbWarning == null &&
            changes.Count == 2 && !changes[1] && power.Count == 2 && power[1] == 120 && !OmenHardware.GpuBoost,
            "success releases CPU and GPU and retains selected DB mode");

      Begin(true);
      end = activeDb.Deadline;
      Check(activeDb.Remaining == 70, "startup grace period");
      Tick(end - 10000);
      Check(power.Count == 0, "no CPU limit during grace period");
      Tick(end - 8800);
      cpuPower = "85 W";
      powerOnline = false;
      Tick(end - 8000);
      Check(DBVersion == 2 && activeDb == null && changes[changes.Count - 1] && power.Count == 2 &&
            power[1] == 85 && dbWarning == Strings.PleaseConnectAC, "disconnect restores latest preset");
      Check(!StartDbCountdown(false), "no DB countdown on battery");
      powerOnline = true;

      cpuPower = "null";
      Begin();
      Tick(activeDb.Deadline - 9000);
      FinishDb(activeDb, false);
      Check(power.Count == 0 && !dbTimerEnabled && !OmenHardware.GpuBoost, "do not leave an unset profile capped");
      cpuPower = "120 W";
      Begin();
      OmenHardware.Accept = false;
      Tick(activeDb.Deadline - 9000);
      OmenHardware.Accept = true;
      Check(activeDb == null && !changes.Contains(false) && dbWarning.Contains(Strings.DbCpuLimitFailed) &&
            dbWarning.Contains(Strings.DbPowerRestoreFailed), "report failed temporary write and rollback");
      Begin();
      Tick(activeDb.Deadline - 9000);
      OmenHardware.Accept = false;
      Tick(activeDb.Deadline);
      OmenHardware.Accept = true;
      Check(activeDb == null && !dbTimerEnabled && dbWarning == Strings.DbPowerRestoreFailed,
            "successful GPU readback cannot hide a failed CPU restore");
      CPUPower = 12;
      int reads = 0;
      GpuAppManager.ReadLimits = () => ++reads == 1 ? full : new[] { -2f, -2f };
      Begin();
      Tick(activeDb.Deadline - 9000);
      Check(activeDb == null && DBVersion == 2 && dbWarning == Strings.DbPowerUnavailable && changes.Count == 3 && power.Count == 0 &&
            changes[2], "invalid final readback cannot count as success");
      foreach (float[] invalid in new[] { null, new float[0], new[] { 0f, 0f }, new[] { -2f, -2f },
                                        new[] { float.NaN, 150f }, new[] { 150f, float.PositiveInfinity } }) {
        GpuAppManager.ReadLimits = () => invalid;
        Begin();
        Tick(activeDb.Deadline);
        Check(!changes.Contains(false) && activeDb == null && DBVersion == 2 && dbWarning == Strings.DbPowerUnavailable,
              "unreadable limits never disable controller");
      }

      CPUPower = 25;
      GpuAppManager.ReadLimits = () => partial;
      Begin();
      for (int i = 1; i <= DbMaxRetries; i++) {
        Tick(activeDb.Deadline);
        Check(activeDb.Retries == i && activeDb.Remaining == 10 && dbTimerEnabled &&
              dbProgress == Strings.UnavailableRetryTip(10, i, DbMaxRetries), "bounded DB retry " + i);
      }
      Tick(activeDb.Deadline);
      Check(activeDb == null && DBVersion == 2 && !dbTimerEnabled && dbWarning == Strings.DbUnlockFailed(120) &&
            changes[changes.Count - 1], "retry exhaustion restores normal mode");
      GpuAppManager.DeviceAvailable = false;
      Check(!StartDbCountdown(false) && DBVersion == 2 && !dbTimerEnabled && activeDb == null &&
            dbWarning == Strings.DbDriverChangeFailed, "driver failure releases power ownership");
      GpuAppManager.DeviceAvailable = true;

      using (var entered = new ManualResetEventSlim())
      using (var release = new ManualResetEventSlim()) {
        GpuAppManager.ReadLimits = () => { entered.Set(); release.Wait(5000); return full; };
        Begin();
        var pending = AdvanceDbAsync(activeDb.Deadline);
        Check(entered.Wait(5000), "readback is off the caller thread");
        Check(AdvanceDbAsync(activeDb.Deadline).IsCompleted, "overlapping tick ignored");
        FinishDb(activeDb, false);
        Begin();
        var next = activeDb;
        release.Set();
        Check(pending.Wait(5000) && activeDb == next && next.Remaining == 10 && changes.Count == 1,
              "canceled readback cannot affect a new attempt");
        exiting = true;
        Tick(next.Deadline);
        FinishDb(next, false);
        Check(!dbTimerEnabled && !changes.Contains(false) && activeDb == null, "exit stops countdown and restores device");
        exiting = false;
      }
      CPUPower = 0; tgpPower = "on";
    }
  }
}
