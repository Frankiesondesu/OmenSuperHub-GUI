using System;
using System.Threading;
using System.Threading.Tasks;
using HP.Omen.Core.Common.NVidiaApi;
using static OmenSuperHub.GpuAppManager;

namespace OmenSuperHub {
  static partial class Program {
    // The offset backends initialize and unload the same NVIDIA library. Serialize these
    // operations and discard requests superseded before they reach the driver.
    private sealed class GpuSetting {
      private static readonly object driverGate = new object();
      private readonly Action<int> write;
      private int revision;

      internal GpuSetting(Action<int> write) { this.write = write; }

      internal Task Schedule(int? value) {
        int request = Interlocked.Increment(ref revision);
        if (!value.HasValue) return Task.CompletedTask; // Unset in a preset: cancel queued work only.
        return Task.Run(() => {
          lock (driverGate) {
            if (request != Volatile.Read(ref revision)) return;
            try { write(value.Value); }
            catch (Exception ex) { Logger.Error($"GPU {write.Method.Name}({value}): {ex.Message}"); }
          }
        });
      }
    }

    static readonly GpuSetting coreOffset = new GpuSetting(SetCoreClockOffset);
    static readonly GpuSetting memoryOffset = new GpuSetting(SetMemoryClockOffset);
    static readonly GpuSetting clockLimit = new GpuSetting(mhz => {
      if (mhz == 0) SetGPUClockReset();
      else SetGPUClockLimit(mhz);
    });
    static readonly GpuSetting frameLimit = new GpuSetting(fps => NvApiWrapper.NVAPI_SetMaxFrameRate(fps));

    static void GuiSetCoreOffset(int mhz) { ApplyCoreOffset(mhz, true); }
    static void GuiSetMemoryOffset(int mhz) { ApplyMemoryOffset(mhz, true); }
    static void GuiSetGpuClock(int mhz) { ApplyClockLimit(mhz, true); }
    static void GuiSetMaxFrameRate(int fps) { ApplyFrameLimit(fps, true); }

    static void SaveGpuSetting(string key) {
      SaveConfig(key);
      AfterGuiChange(false);
    }

    static void ApplyCoreOffset(int mhz, bool manual) {
      gpuCoreOverclock = mhz < 0 || mhz > 270 ? -1 : mhz;
      coreOffset.Schedule(gpuCoreOverclock < 0 && !manual ? (int?)null : Math.Max(0, gpuCoreOverclock));
      if (gpuCoreOverclockTrackBar != null) gpuCoreOverclockTrackBar.Value = Math.Max(0, gpuCoreOverclock) / 15;
      UpdateCheckedState("gpuCoreOverclockGroup", gpuCoreOverclock < 0 ? Strings.NotSet : Strings.SetGpuCoreOverclockSlider);
      if (manual) SaveGpuSetting("GpuCoreOverclock");
    }

    static void ApplyMemoryOffset(int mhz, bool manual) {
      gpuMemoryOverclock = mhz < 0 || mhz > 1600 ? -1 : mhz;
      memoryOffset.Schedule(gpuMemoryOverclock < 0 && !manual ? (int?)null : Math.Max(0, gpuMemoryOverclock));
      if (gpuMemoryOverclockTrackBar != null) gpuMemoryOverclockTrackBar.Value = Math.Max(0, gpuMemoryOverclock) / 100;
      UpdateCheckedState("gpuMemoryOverclockGroup", gpuMemoryOverclock < 0 ? Strings.NotSet : Strings.SetGpuMemoryOverclockSlider);
      if (manual) SaveGpuSetting("GpuMemoryOverclock");
    }

    static int MaxClockTick => graphicsBoostClock > 0 ? Math.Max(21, (graphicsBoostClock + 300) / 10) : 63;

    static void ApplyClockLimit(int mhz, bool manual) {
      gpuClock = mhz < 210 ? 0 : Math.Min(mhz / 10, MaxClockTick) * 10;
      clockLimit.Schedule(gpuClock);
      if (gpuClockTrackBar != null) gpuClockTrackBar.Value = gpuClock == 0 ? Math.Min(150, MaxClockTick) : gpuClock / 10;
      UpdateCheckedState("gpuClockGroup", gpuClock == 0 ? Strings.Unlimited : Strings.SetGpuClockSlider);
      if (manual) SaveGpuSetting("GpuClock");
      else if (mhz != gpuClock) SaveConfig("GpuClock");
    }

    static void ApplyFrameLimit(int fps, bool manual) {
      if (!nvidiaApiAvailable || maxFrameRateTrackBar == null) return;
      maxFrameRate = fps < 0 || fps > 1000 ? -1 : fps;
      bool readCurrent = maxFrameRate < 0 && !manual;
      frameLimit.Schedule(readCurrent ? (int?)null : Math.Max(0, maxFrameRate));
      maxFrameRateTrackBar.Value = FrameRateToIndex(readCurrent ? NvApiWrapper.NVAPI_GetMaxFrameRate() : Math.Max(0, maxFrameRate));
      UpdateCheckedState("maxFrameRateGroup", maxFrameRate < 0 ? Strings.NotSet : Strings.SetMaxFrameRateSlider);
      if (manual) SaveGpuSetting("MaxFrameRate");
    }
  }
}
