using System;
using System.Runtime.InteropServices;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.OmenLighting;

namespace OmenSuperHub {
  static partial class Program {
    // ── 智能功耗 / 智能风扇 / Windows 电源模式联动（参考官方 OGH 的 AdaptivePowerControl 与 PowerManagementHelper）──
    static string smartPower = "off", pl4Power = "null";
    static System.Threading.Timer smartPowerTimer;

    // ── 键盘灯效状态（与官方 OGH 一致：自己保存状态并回写硬件，不依赖从硬件回读颜色/亮度）──
    static int lightKbMode = 0;            // 0 静态 / 1 动画
    static byte lightKbBrightness = 100;   // 0~100
    static byte lightKbEffect = 0;         // 0 静态；2..11 动画效果 ID
    static int lightKbSpeed = 1, lightKbDir = 0, lightKbTheme = 0;
    static string lightKbColors = "";      // "r,g,b;r,g,b;r,g,b;r,g,b"

    internal static void SaveLightingState() {
      SaveConfig("Lighting");
    }

    /// <summary>解析保存的 4 区颜色；无效时返回 OGH 默认色板。</summary>
    internal static System.Windows.Media.Color[] ParseLightingColors(string raw) {
      var def = DefaultStaticColors();
      if (string.IsNullOrEmpty(raw)) return def;
      try {
        string[] parts = raw.Split(';');
        if (parts.Length != 4) return def;
        var res = new System.Windows.Media.Color[4];
        for (int i = 0; i < 4; i++) {
          string[] c = parts[i].Split(',');
          if (c.Length != 3) return def;
          res[i] = System.Windows.Media.Color.FromRgb(byte.Parse(c[0]), byte.Parse(c[1]), byte.Parse(c[2]));
        }
        return res;
      } catch { return def; }
    }

    internal static string FormatLightingColors(System.Windows.Media.Color[] cols) {
      var sb = new System.Text.StringBuilder();
      for (int i = 0; i < 4; i++) {
        if (i > 0) sb.Append(';');
        sb.Append(cols[i].R).Append(',').Append(cols[i].G).Append(',').Append(cols[i].B);
      }
      return sb.ToString();
    }

    /// <summary>启动时把保存的键盘灯效重新下发给硬件（对应 OGH 的 ResetLightingAsync）。</summary>
    internal static void ApplySavedLighting() {
      try {
        if (kbType < 0) return;
        LightingControlInterface iface = kbControlInterface;
        if (lightKbMode == 1 && lightKbEffect >= 2) {
          var custom = lightKbTheme == 4 ? new System.Collections.Generic.List<System.Windows.Media.Color>(ParseLightingColors(lightKbColors)) : null;
          SetZoneAnimation(LightingDevice.Keyboard, lightKbEffect, (byte)Math.Max(0, Math.Min(2, lightKbSpeed)),
              (byte)Math.Max(0, Math.Min(1, lightKbDir)), (byte)Math.Max(0, Math.Min(4, lightKbTheme)), custom,
              (byte)Math.Max(0, Math.Min(100, (int)lightKbBrightness)), iface);
        } else {
          var cols = new System.Collections.Generic.List<System.Windows.Media.Color>(ParseLightingColors(lightKbColors));
          SetZoneStaticColor(LightingDevice.Keyboard, cols, (byte)Math.Max(0, Math.Min(100, (int)lightKbBrightness)), iface);
        }
      } catch (Exception ex) {
        Logger.Error("ApplySavedLighting: " + ex.Message);
      }
    }
    static DateTime smartLastApply = DateTime.MinValue;
    static int smartLastPl1 = -1;
    static bool smartPchHot = false, smartVrHot = false;
    static int smartPchTemp = 0, smartVrTemp = 0, smartIrTemp = 0, smartAmbientTemp = 0;
    static DateTime smartLastSensor = DateTime.MinValue;
    // 以下状态用于抑制来回抖动：GPU 功耗平滑、游戏档/温度告警/风扇下限均带滞回
    static bool smartGaming = false;
    static float smartGpuPowerEma = 0f;
    static bool smartPchWarn = false, smartVrWarn = false, smartAmbientHot = false;
    static int smartFanFloorPct = 0;
    static float smartTotalPowerEma = 0f;

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern uint PowerSetUserConfiguredACPowerMode(ref Guid powerModeGuid);

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid powerModeGuid);

    private static readonly Guid GUID_POWER_MODE_BEST_EFFICIENCY = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid GUID_POWER_MODE_BEST_PERFORMANCE = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

    internal static void GuiSetSmartPower(bool on) {
      smartPower = on ? "on" : "off";
      if (on) {
        smartLastPl1 = -1;
        smartLastApply = DateTime.MinValue;
      } else {
        smartLastPl1 = -1;
        smartGaming = false;
        smartGpuPowerEma = 0f;
        smartPchWarn = smartVrWarn = smartAmbientHot = false;
        smartFanFloorPct = 0;
        smartTotalPowerEma = 0f;
      }
      SaveConfig("SmartPower");
    }

    internal static void GuiSetPl4(int watts) {
      if (watts <= 0) {
        pl4Power = "null";
      } else {
        pl4Power = Math.Min(254, watts) + " W";
        if (isCPUPowerControlSupported) SetCpuPowerLimit4((byte)Math.Min(254, watts));
      }
      SaveConfig("Pl4Power");
    }

    internal static void RestorePl4Power() {
      if (pl4Power != null && pl4Power.Contains(" W") && isCPUPowerControlSupported) {
        int v;
        if (int.TryParse(pl4Power.Replace(" W", "").Trim(), out v) && v >= 1 && v <= 254) {
          SetCpuPowerLimit4((byte)v);
        }
      }
    }

    /// <summary>把性能预设同步到 Windows 11 的电源模式（与 OGH SyncWindowsPowerMode 一致）。</summary>
    internal static void SyncWindowsPowerMode(string presetKey) {
      try {
        if (platformSettings != null && !platformSettings.Win11PowerModeSyncSupport) return;
        Guid g;
        if (presetKey == "PresetExtreme" || presetKey == "PresetGpuPriority" || presetKey == "PresetPerformance")
          g = GUID_POWER_MODE_BEST_PERFORMANCE;
        else if (presetKey == "PresetPowerSave")
          g = GUID_POWER_MODE_BEST_EFFICIENCY;
        else
          g = Guid.Empty;
        if (powerOnline)
          PowerSetUserConfiguredACPowerMode(ref g);
        else
          PowerSetUserConfiguredDCPowerMode(ref g);
      } catch (Exception ex) {
        Logger.Info("SyncWindowsPowerMode: " + ex.Message);
      }
    }

    /// <summary>智能功耗只在强性能预设生效；省电/轻度/均衡/GPU优先完全不受干扰。</summary>
    static bool IsSmartPowerAllowedPreset(string key) {
      return key == "PresetExtreme" || key == "PresetPerformance";
    }

    /// <summary>
    /// 智能功耗主循环：按官方 OGH 的规则动态收紧 PL1 上限
    /// 1) 整机额定功率 − GPU 平均功耗×系数；2) GPU 高负载时套用游戏档上限；
    /// 3) PCH / VR 过热时回退到默认上限（带温度回差）。
    /// 只收紧、绝不抬高，且仅在强性能档生效，避免省电档被抬高与功率来回震荡。
    /// </summary>
    static void SmartPowerTick() {
      try {
        if (smartPower != "on" || !IsSmartPowerAllowedPreset(currentPreset) ||
            !isCPUPowerControlSupported || platformSettings == null) return;
        // 至少 30 秒才评估一次，且每次调整后保持 30 秒，避免 GPU 在阈值附近抖动导致 PL1 来回切
        if ((DateTime.UtcNow - smartLastApply).TotalSeconds < 30) return;

        if ((DateTime.UtcNow - smartLastSensor).TotalSeconds >= 5) {
          smartLastSensor = DateTime.UtcNow;
          int pch = GetSensorTemperature(2);
          int vr = GetSensorTemperature(3);
          int ir = GetSensorTemperature(0);
          int amb = GetSensorTemperature(1);
          if (pch > 1) smartPchTemp = pch;
          if (vr > 1) smartVrTemp = vr;
          if (ir > 1) smartIrTemp = ir;
          if (amb > 1) smartAmbientTemp = amb;
        }

        var ps = platformSettings;
        int baseCap = 254;
        if (cpuPower != null && cpuPower.Contains(" W")) {
          int v;
          if (int.TryParse(cpuPower.Replace(" W", "").Trim(), out v) && v >= 10) baseCap = v;
        } else if (ps.NbPL1UpperBoundPerformance > 0) {
          baseCap = ps.NbPL1UpperBoundPerformance;
        }
        int cap = baseCap;

        // GPU 功耗平滑，避免瞬时功耗让 CPU 上限来回跳
        float gpuW = Math.Max(0f, GPUPower);
        smartGpuPowerEma = smartGpuPowerEma <= 0f ? gpuW : gpuW * 0.2f + smartGpuPowerEma * 0.8f;
        double gpuSmooth = smartGpuPowerEma;

        // 1) 整机功率预算 − 显卡功耗×系数
        if (ps.AdapterPeakPower > 0 && gpuSmooth > 0) {
          double ratio = ps.GpuPowerRatio > 0 ? ps.GpuPowerRatio : 1.0;
          double dyn = ps.AdapterPeakPower - gpuSmooth * ratio;
          if (dyn >= 10 && dyn < cap) cap = (int)dyn;
        }
        // 2) GPU 高负载（游戏）档（放宽滞回：≥35W 进入，<15W 退出，且 GPU 平滑更慢）
        if (!smartGaming && gpuSmooth >= 35) smartGaming = true;
        else if (smartGaming && gpuSmooth < 15) smartGaming = false;
        if (smartGaming && ps.NbPL1UpperBoundGaming > 0 && cap > ps.NbPL1UpperBoundGaming)
          cap = ps.NbPL1UpperBoundGaming;
        // 3) PCH 过热（回差）
        if (ps.PchOverheatThreshold > 0) {
          if (!smartPchHot && smartPchTemp >= ps.PchOverheatThreshold) smartPchHot = true;
          else if (smartPchHot && smartPchTemp > 0 && smartPchTemp <= ps.PchOverheatThreshold2) smartPchHot = false;
          if (!smartPchWarn && smartPchTemp >= ps.PchOverheatThreshold - 5) smartPchWarn = true;
          else if (smartPchWarn && smartPchTemp > 0 && smartPchTemp <= ps.PchOverheatThreshold - 12) smartPchWarn = false;
          if (smartPchHot && ps.NbPL1UpperBoundDefault > 0 && cap > ps.NbPL1UpperBoundDefault)
            cap = ps.NbPL1UpperBoundDefault;
        }
        // 4) VR 过热（回差）
        if (ps.VrOverheatSupport && ps.VrOverheatThreshold > 0) {
          if (!smartVrHot && smartVrTemp >= ps.VrOverheatThreshold) smartVrHot = true;
          else if (smartVrHot && smartVrTemp > 0 && smartVrTemp <= ps.VrOverheatThreshold2) smartVrHot = false;
          if (!smartVrWarn && smartVrTemp >= ps.VrOverheatThreshold - 5) smartVrWarn = true;
          else if (smartVrWarn && smartVrTemp > 0 && smartVrTemp <= ps.VrOverheatThreshold - 12) smartVrWarn = false;
          if (smartVrHot && ps.NbPL1UpperBoundDefault > 0 && cap > ps.NbPL1UpperBoundDefault)
            cap = ps.NbPL1UpperBoundDefault;
        }
        // 5) 环境温度（回差）
        if (ps.AmbientOverheatThreshold > 0) {
          if (!smartAmbientHot && smartAmbientTemp >= ps.AmbientOverheatThreshold) smartAmbientHot = true;
          else if (smartAmbientHot && smartAmbientTemp > 0 && smartAmbientTemp <= ps.AmbientOverheatThreshold - 5) smartAmbientHot = false;
        }

        int minCap = ps.UnleashedModeMinPL1 > 0 ? ps.UnleashedModeMinPL1 : 10;
        if (minCap > baseCap) minCap = baseCap; // 铁规矩：绝不把预设功率抬高（否则省电档会被抬到 35W）
        if (cap < minCap) cap = minCap;
        if (cap > baseCap) cap = baseCap;
        if (cap > 254) cap = 254;

        // 死区 8W，避免小波动反复写 PL1 造成温度/风扇来回摆动
        if (smartLastPl1 < 0 || Math.Abs(cap - smartLastPl1) >= 8) {
          smartLastPl1 = cap;
          smartLastApply = DateTime.UtcNow;
          SetCpuPowerLimit((byte)cap);
          Logger.Info("SmartPower: PL1 -> " + cap + " W (base=" + baseCap + ", gpu=" + GPUPower.ToString("F1") +
            "W, pch=" + smartPchTemp + ", vr=" + smartVrTemp + ", pchHot=" + smartPchHot + ", vrHot=" + smartVrHot + ")");
        }
      } catch (Exception ex) {
        Logger.Error("SmartPower: " + ex.Message);
      }
    }

    /// <summary>
    /// 智能风扇：高总功耗或 PCH/VR/环境温度过高时，至少给到对应档位（返回 RPM）。
    /// 功耗与温度判定都带回差，档位只在跨过回差边界时才变化，不会在阈值附近来回跳。
    /// </summary>
    static int SmartFanMinRpm() {
      if (smartPower != "on" || !IsSmartPowerAllowedPreset(currentPreset) || platformSettings == null) return 0;
      var ps = platformSettings;

      // 总功耗平滑（约 10 秒时间常数），避免瞬时功耗波动直接变成转速跳变
      double totalRaw = Math.Max(0, CPUPower + GPUPower);
      smartTotalPowerEma = smartTotalPowerEma <= 0f ? (float)totalRaw : (float)(totalRaw * 0.15 + smartTotalPowerEma * 0.85);
      double total = smartTotalPowerEma;

      // 功耗档位带滞回：升档 90/120/150W，降档需低于 80/108/136W
      int pct;
      if (total >= 150) pct = 100;
      else if (smartFanFloorPct >= 100 && total >= 136) pct = 100;
      else if (total >= 120) pct = 80;
      else if (smartFanFloorPct >= 80 && total >= 108) pct = 80;
      else if (total >= 90) pct = 60;
      else if (smartFanFloorPct >= 60 && total >= 80) pct = 60;
      else pct = 0;

      if (smartPchHot || smartVrHot || smartAmbientHot) pct = 100;
      else if (smartPchWarn || smartVrWarn) pct = Math.Max(pct, 80);
      smartFanFloorPct = pct;
      if (pct <= 0) return 0;
      int maxRpm = platformMaxFanSpeed.HasValue && platformMaxFanSpeed.Value > 0 ? platformMaxFanSpeed.Value : 5400;
      return maxRpm * pct / 100;
    }
  }
}
