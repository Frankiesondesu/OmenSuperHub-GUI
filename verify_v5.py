"""Verify v5: new 'balanced' fan curve (折中曲线) for 均衡预设.

Run from OmenSuperHub_src:
    python verify_v5.py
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


print("== 1. Default curve generation ==")
cfg = read("Program.Config.cs")
check("CreateDefaultFanCurveProfile has isBalanced flag", "bool isBalanced = false" in cfg)
check("balanced curve branch exists", "else if (isBalanced)" in cfg)
check("balanced cpu points 45/70/85/maxCpu", "{ 45, 70, 85, maxCpu }" in cfg)
check("balanced speeds maxRpm/4, /2, *4/5, maxRpm",
      "{ maxRpm / 4, maxRpm / 2, maxRpm * 4 / 5, maxRpm }" in cfg)
check("LoadDefaultFanConfig detects balanced", 'IndexOf("balanced"' in cfg)
check("LoadDefaultFanConfig passes balanced flag", "CreateDefaultFanCurveProfile(useSilentDefaults, useBalancedDefaults)" in cfg)

print("== 2. Balanced preset uses balanced table ==")
check("PresetBalanced sets fanTable=balanced", 'case "PresetBalanced":' in cfg and 'fanTable = "balanced"' in cfg)
check("ApplyPresetSettings loads balanced.txt",
      'fanTable.Contains("balanced")' in cfg and 'LoadFanConfig("balanced.txt")' in cfg)

print("== 3. Strings + menu ==")
s = read("Strings.cs")
check("FanBalancedMode string exists", "FanBalancedMode =>" in s)
check("FanBalancedTooltip string exists", "FanBalancedTooltip =>" in s)
check("FansNote mentions balanced.txt", "balanced.txt" in s)
menu = read("Program.Menu.cs")
check("tray fan menu has balanced item", "balancedFanItem" in menu and 'fanTable = "balanced"' in menu)
check("editor title maps balanced", 'fileKey == "balanced"' in menu)
check("editor save maps balanced", 'fanTableKey == "balanced"' in menu)
check("editor default profile passes isBalanced", "CreateDefaultFanCurveProfile(isSilent, isBalanced)" in menu)

print("== 4. GUI pages ==")
fans = read(os.path.join("Gui", "PageFans.cs"))
check("PageFans tables include balanced", '"balanced"' in fans)
check("PageFans buttons sized 4", "new ModernButton[4]" in fans)
check("PageFans RefreshData maps balanced index",
      'fanTable.Contains("balanced")' in fans and "Strings.FanBalancedMode" in fans)
check("PageFans 4-column layout", "gap * (cols - 1)) / cols" in fans)
dash = read(os.path.join("Gui", "PageDashboard.cs"))
check("Dashboard maps balanced label", 'Contains("balanced")' in dash)
pres = read(os.path.join("Gui", "PagePresets.cs"))
check("Presets summary maps balanced label", 'Contains("balanced")' in pres)

print("== 5. Build + selftest ==")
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
