using System;
using System.Collections.Generic;
using System.Threading;
using static OmenSuperHub.OmenHardware;

namespace OmenSuperHub {
  static partial class Program {
    static readonly object fanGate = new object();
    static volatile FanCurves fanCurves;
    static FanPolicy fanPolicy = new FanPolicy();
    static bool fanTimerActive;

    static void LoadFanConfigFromLists(List<int> cpuTemp, List<int> cpuSpeed, List<int> gpuTemp, List<int> gpuSpeed) {
      fanCurves = new FanCurves(new FanCurve(cpuTemp, cpuSpeed), new FanCurve(gpuTemp, gpuSpeed));
    }

    static int GetFanSpeedForTemperature() {
      var curves = fanCurves;
      if (curves == null) return -1;
      int target = -1;
      if (tempReady && monitorCPU && cpuTempReady) target = curves.Cpu.At(smoothedCPUTemp);
      if (tempReady && monitorGPU && gpuTempReady) target = Math.Max(target, curves.Gpu.At(smoothedGPUTemp));
      if (monitorCPU && !monitorGPU && CPUPower == 0 && isAmbientSensorSupported) {
        float fallback = GetFittingTemperature();
        if (fallback > 1) target = Math.Max(target, curves.Cpu.At(fallback));
      }
      if (SmartPowerEnabled) {
        int max = platformMaxFanSpeed.GetValueOrDefault();
        int floor = fanPolicy.MinimumRpm(CPUPower + GPUPower, thermalFanPercent, max > 0 ? max : 5400);
        if (floor > 0) target = Math.Max(target, floor);
      }
      return target; // No usable temperature or safety floor: leave EC control untouched.
    }

    static void StartFanAutoTimer() {
      lock (fanGate) {
        fanPolicy = new FanPolicy();
        fanTimerActive = true;
        fanControlTimer.Change(0, 1000);
      }
    }

    static void StopFanAutoTimer() {
      lock (fanGate) {
        fanTimerActive = false;
        fanControlTimer.Change(Timeout.Infinite, Timeout.Infinite);
      }
    }

    static void FanAutoTick() {
      if (!Monitor.TryEnter(fanGate)) return;
      try {
        if (!fanTimerActive || fanControl != "auto") return;
        int target = GetFanSpeedForTemperature();
        var speeds = fanSpeedNow;
        int actual;
        lock (speeds) actual = Math.Max(speeds[0], speeds[1]) * 100;
        bool nearLimit = (monitorCPU && cpuTempReady && smoothedCPUTemp >= (maxCPUTemp ?? 97) - 8) ||
                         (monitorGPU && gpuTempReady && smoothedGPUTemp >= (maxGPUTemp ?? 90) - 8);
        int? next = fanPolicy.NextRpm(target, actual, monitorFan, nearLimit);
        if (!next.HasValue) return;
        int level = next.Value / 100;
        if (!SetFanLevel(level, level, Is3FanNb)) return;
        fanPolicy.Applied(next.Value);
        if (!monitorFan) lock (speeds) speeds[0] = speeds[1] = level;
      } catch (Exception ex) {
        Logger.Error("FanAutoTick: " + ex.Message);
      } finally { Monitor.Exit(fanGate); }
    }

    static void RestoreFanControl() {
      if (fanControl == "auto") {
        SetMaxFanSpeedOff();
        StartFanAutoTimer();
        UpdateCheckedState("fanControlGroup", Strings.FanAuto);
      } else if (fanControl.Contains("max")) {
        StopFanAutoTimer();
        SetMaxFanSpeedOn();
        UpdateCheckedState("fanControlGroup", Strings.FanMax);
      } else if (fanControl.Contains(" RPM")) {
        int rpm;
        if (!int.TryParse(fanControl.Replace(" RPM", ""), out rpm) || rpm < 0 || rpm > 25500) return;
        StopFanAutoTimer();
        SetMaxFanSpeedOff();
        SetFanLevel(rpm / 100, rpm / 100, Is3FanNb);
        if (fanTrackBar != null) fanTrackBar.Value = rpm / 100;
        UpdateCheckedState("fanControlGroup", Strings.SetFanSpeedSlider);
      }
    }
  }
}
