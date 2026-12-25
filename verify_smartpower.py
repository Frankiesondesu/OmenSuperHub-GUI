"""Verify SmartPower gating: strong presets only, never raise power, slower oscillation.

Run from OmenSuperHub_src:
    python verify_smartpower.py
"""
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
failures = []


def read(rel):
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def check(label, ok, detail=""):
    print(("  PASS  " if ok else "  FAIL  ") + label + (" :: " + detail if detail else ""))
    if not ok:
        failures.append(label)


sp = read("Program.SmartPower.cs")
cfg = read("Program.Config.cs")

print("== 1. Preset gating ==")
check("IsSmartPowerAllowedPreset defined", "static bool IsSmartPowerAllowedPreset" in sp)
check("only Extreme + Performance allowed",
      'return key == "PresetExtreme" || key == "PresetPerformance";' in sp)
check("SmartPowerTick gated by preset", "IsSmartPowerAllowedPreset(currentPreset)" in sp)
check("SmartFanMinRpm gated by preset",
      "if (smartPower != \"on\" || !IsSmartPowerAllowedPreset(currentPreset)" in sp)

print("== 2. Never raise power ==")
check("minCap clamped to baseCap", "if (minCap > baseCap) minCap = baseCap;" in sp)
check("cap clamped to baseCap", "if (cap > baseCap) cap = baseCap;" in sp)

print("== 3. Anti-oscillation ==")
check("30s throttle", "TotalSeconds < 30" in sp)
check("wider gaming hysteresis 35/15", "gpuSmooth >= 35" in sp and "gpuSmooth < 15" in sp)
check("deadband 8W", "Math.Abs(cap - smartLastPl1) >= 8" in sp)

print("== 4. Preset switch resets smart state ==")
check("reset smartLastPl1 on preset switch", "smartLastPl1 = -1;" in cfg)
check("reset smartLastApply on preset switch", "smartLastApply = DateTime.MinValue;" in cfg)

print("== 5. UI hint ==")
s = read("Strings.cs")
pp = read(os.path.join("Gui", "PagePerformance.cs"))
check("PerfSmartPowerTip string exists", "PerfSmartPowerTip =>" in s)
check("tip shown next to toggle", 'Controls["lblSmartTip"]' in pp)

print("== 6. Build + selftest ==")
exe = os.path.join(ROOT, "bin", "x64", "Release", "OmenSuperHub.exe")
check("Release exe exists", os.path.exists(exe))
rep = os.path.join(ROOT, "bin", "x64", "Release", "gui_selftest", "overlap_report.txt")
check("GUI selftest zero overlaps", not os.path.exists(rep) or os.path.getsize(rep) == 0)

print("")
if failures:
    print("FAILED: " + str(len(failures)) + " check(s)")
    for f in failures:
        print("  - " + f)
    sys.exit(1)
print("ALL CHECKS PASSED")
