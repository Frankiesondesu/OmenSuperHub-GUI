using System;

namespace OmenSuperHub {
  static partial class Program {
    static readonly object monitorGate = new object();
    static long lastSampleMs = -1;
    static float rawPowerGPU, displayCPUTemp, displayGPUTemp;

    // A manual preset can turn both sensors off. Auto mode needs at least one usable source.
    static bool EnsureFanMonitor() {
      if (fanControl != "auto" || monitorCPU || (monitorGPU && hasNVIDIAGpu)) return false;
      monitorCPU = true;
      return true;
    }

    static void ResetReadings(bool cpu, bool gpu) {
      lock (monitorGate) {
        if (cpu) {
          cpuTempReady = false;
          CPUPower = CPUFrequency = 0;
        }
        if (gpu) {
          gpuTempReady = false;
          rawPowerGPU = GPUPower = GPUFrequency = 0;
        }
        tempReady = cpuTempReady || gpuTempReady;
        if (cpu && gpu) lastSampleMs = -1;
      }
    }

    static void ExpireReadings(long now) {
      lock (monitorGate) {
        if (lastSampleMs >= 0 && now - lastSampleMs >= 5000) ResetReadings(true, true);
      }
    }

    // Consume each frame just once. The display timer may tick before or after the monitor process.
    // Caller holds monitorGate so a late frame cannot undo a stop or restart.
    static bool ApplyMonitorReading(MonitorReading sample, long now) {
      bool wasReady = tempReady;
      float alpha = (float)Math.Max(0.05, Math.Min(1, (now - lastSampleMs) / 5000.0));
      lastSampleMs = now;
      CPUPower = monitorCPU ? sample.CpuPower : 0;
      CPUFrequency = monitorCPU ? sample.CpuClock : 0;
      rawPowerGPU = monitorGPU ? sample.GpuPower : 0;
      GPUPower = monitorGPU && sample.HasGpuPower ? rawPowerGPU : 0;
      GPUFrequency = monitorGPU ? sample.GpuClock : 0;
      cpuTempReady = UpdateTemperature(monitorCPU, sample.CpuTemperature, cpuTempReady, alpha,
        ref smoothedCPUTemp, ref displayCPUTemp, ref CPUTemp);
      gpuTempReady = UpdateTemperature(monitorGPU, sample.GpuTemperature, gpuTempReady, alpha,
        ref smoothedGPUTemp, ref displayGPUTemp, ref GPUTemp);
      tempReady = cpuTempReady || gpuTempReady;
      return !wasReady && tempReady;
    }

    static bool UpdateTemperature(bool enabled, float value, bool ready, float alpha,
                                  ref float fan, ref float display, ref float current) {
      if (!enabled || value <= 1) return false;
      if (!ready) fan = display = value;
      else {
        fan += (value - fan) * (value >= fan ? respondSpeed : respondSpeedDown);
        display += (value - display) * alpha;
      }
      current = tempDisplayMode == "raw" ? value : display;
      return true;
    }
  }
}
