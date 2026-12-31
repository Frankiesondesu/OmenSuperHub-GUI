using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Win32;

namespace OmenSuperHub {
  static partial class Program {
    // The same registry names and value types are used for a snapshot and a single edit.
    static readonly Dictionary<string, Func<object>> presetFields = new Dictionary<string, Func<object>> {
      ["FanTable"] = () => fanTable,
      ["FanControl"] = () => fanControl,
      ["TempSensitivity"] = () => tempSensitivity,
      ["CpuPower"] = () => cpuPower,
      ["TgpPower"] = () => tgpPower,
      ["PpabPower"] = () => ppabPower,
      ["DState"] = () => dState,
      ["GpuCoreOverclock"] = () => gpuCoreOverclock,
      ["GpuMemoryOverclock"] = () => gpuMemoryOverclock,
      ["GpuClock"] = () => gpuClock,
      ["MaxFrameRate"] = () => maxFrameRate,
      ["TppPower"] = () => tppPower,
      ["IccMax"] = () => iccMax,
      ["AcLoadLine"] = () => acLoadline,
      ["CpuVoltageCoreOffset"] = () => cpuVoltageCore,
      ["CpuVoltageCacheOffset"] = () => cpuVoltageCache,
      ["MonitorCPU"] = () => monitorCPU,
      ["MonitorGPU"] = () => monitorGPU,
      ["MonitorFan"] = () => monitorFan,
      ["MonitorRefreshRate"] = () => monitorRefreshRate,
      ["TempDisplayMode"] = () => tempDisplayMode,
      ["ShowCPUTemp"] = () => showCPUTemp,
      ["ShowCPUPower"] = () => showCPUPower,
      ["ShowCPUFrequency"] = () => showCPUFrequency,
      ["ShowGPUTemp"] = () => showGPUTemp,
      ["ShowGPUPower"] = () => showGPUPower,
      ["ShowGPUFrequency"] = () => showGPUFrequency
    };

    static void WritePresetFields(RegistryKey key, bool builtIn) {
      foreach (var field in presetFields) {
        if (!hasNVIDIAGpu && (field.Key == "MonitorGPU" ||
            (builtIn && (field.Key.StartsWith("Gpu", StringComparison.Ordinal) || field.Key == "MaxFrameRate")))) continue;
        key.SetValue(field.Key, field.Value());
      }
    }

    static void SavePresetField(string name) {
      string preset = currentPreset;
      bool custom = !IsBuiltInPreset(preset);
      // Preserve the legacy global mirror, except for the six per-preset display flags.
      if (!custom || !name.StartsWith("Show", StringComparison.Ordinal)) {
        using (var key = Registry.CurrentUser.CreateSubKey(@"Software\OmenSuperHub"))
          key?.SetValue(name, presetFields[name]());
      }
      if (custom) SavePresetToRegistry(preset, name);
    }

    static void SavePresetToRegistry(string presetKey, string changed = null) {
      int index = Array.IndexOf(PresetOrder, presetKey);
      if (index < 0 || IsBuiltInPreset(presetKey)) return;
      using (var key = Registry.CurrentUser.CreateSubKey($@"Software\OmenSuperHub\{presetKey}")) {
        if (key == null) return;
        // The first edit also fills in missing fields on new and legacy profiles.
        if (changed == null || Volatile.Read(ref presetRevisions[index]) == 0) WritePresetFields(key, false);
        else key.SetValue(changed, presetFields[changed]());
        Interlocked.Increment(ref presetRevisions[index]);
      }
    }
  }
}
