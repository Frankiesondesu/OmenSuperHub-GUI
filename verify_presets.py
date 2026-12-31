"""Verify the 12-preset (6 built-in + 6 custom) change set.

Run from the OmenSuperHub_src directory:
    python verify_presets.py
"""
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
BUILT_IN = [
    "PresetExtreme", "PresetGpuPriority", "PresetLightUse",
    "PresetPowerSave", "PresetBalanced", "PresetPerformance",
]
ALL_KEYS = BUILT_IN + ["PresetCustom" + str(i) for i in range(1, 7)]

failures = []


def read(rel):
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def check(label, ok, detail=""):
    print(("  PASS  " if ok else "  FAIL  ") + label + (" :: " + detail if detail else ""))
    if not ok:
        failures.append(label)


print("== 1. PresetOrder ==")
program = read("Program.cs")
order_line = next((l for l in program.splitlines() if "PresetOrder =" in l), "")
for key in ALL_KEYS:
    check("PresetOrder contains " + key, key in order_line)
check("PresetOrder has exactly 12 keys", order_line.count('"Preset') == 12, order_line.strip()[:120])

print("== 2. Built-in key set ==")
config = read("Program.Config.cs")
keys_block = config[config.find("BuiltInPresetKeys"):config.find("static bool IsBuiltInPreset")]
for key in BUILT_IN:
    check("BuiltInPresetKeys contains " + key, key in keys_block)

print("== 3. Default parameter switch covers all 6 built-ins ==")
defaults = config[config.find("static void ApplyBuiltInPresetDefaults"):]
defaults = defaults[:defaults.find("\n    }")]
for key in BUILT_IN:
    check("ApplyBuiltInPresetDefaults has case " + key, 'case "' + key + '":' in defaults)

print("== 4. Scattered built-in checks removed ==")
for rel in ["Program.Config.cs", "Program.Menu.cs", "Program.OmenKey.cs"]:
    text = read(rel)
    leftovers = text.count('"PresetExtreme" || currentPreset == "PresetGpuPriority"')
    leftovers += text.count('"PresetExtreme" || targetPreset == "PresetGpuPriority"')
    leftovers += text.count('"PresetExtreme" || presetKey == "PresetGpuPriority"')
    check(rel + " has no old 3-way hardcode", leftovers == 0, "found " + str(leftovers))
check("Config uses IsBuiltInPreset in applyPresetLogic", "IsBuiltInPreset(targetPreset)" in config)

print("== 5. Strings (zh/en) ==")
strings = read("Strings.cs")
for name in ["PresetPowerSave", "PresetBalanced", "PresetPerformance",
             "PresetPowerSaveTooltip", "PresetBalancedTooltip", "PresetPerformanceTooltip"]:
    check("Strings defines " + name, ("string " + name + " =>") in strings)

print("== 6. Display name + tooltip mapping ==")
check("GetPresetDisplayName maps 3 new presets",
      all(("case \"" + k + "\": return Strings." + k + ";") in program for k in BUILT_IN[3:]))
check("GetPresetTooltip maps 3 new presets",
      all(("case \"" + k + "\": return Strings." + k + "Tooltip;") in program for k in BUILT_IN[3:]))

print("== 7. GUI toast/consumers use shared tooltip ==")
pages = read(os.path.join("Gui", "PagePresets.cs")) + read(os.path.join("Gui", "PageDashboard.cs"))
check("GUI pages call GetPresetTooltip", pages.count("GetPresetTooltip(") >= 2)

print("== 8. Readme counts ==")
for rel in ["README.md", "README.zh-TW.md", "README.EN.md"]:
    text = read(rel)
    line = next((l for l in text.splitlines() if "性能预设" in l or "效能預設" in l or "**Presets**" in l), "")
    check(rel + " says 6 built-in", "6 " in line, line.strip()[:60])

print("== 9. Shared shortcuts and saved state ==")
main = read(os.path.join("Gui", "MainForm.cs"))
check("Ctrl+F1..F12 uses the preset order", "PresetOrder[e.KeyCode - Keys.F1]" in main and "Keys.F12" in main)
check("Ctrl+1..7 preserved", "Keys.D1" in main and "Keys.D7" in main)
check("summary invalidation on save", "Interlocked.Increment(ref presetRevisions[index])" in read('Program.PresetFields.cs'))

print("")
if failures:
    print("FAILED: " + str(len(failures)) + " check(s)")
    for f in failures:
        print("  - " + f)
    sys.exit(1)
print("ALL CHECKS PASSED")
