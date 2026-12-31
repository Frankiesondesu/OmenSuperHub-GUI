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

print("== Controller wiring (policy behavior is tested by tests/OfflineTests.cs) ==")
fans = read('Program.Fans.cs')
menu = read('Program.Menu.cs')
check("shared preset gate", "SmartPowerPolicy.Allowed(currentPreset)" in sp and "if (SmartPowerEnabled)" in fans)
check("preset change invalidates samples", "ChangePowerConfiguration(() => ApplyPresetCore(targetPreset))" in cfg)
check("config restore invalidates samples", "ChangePowerConfiguration(RestoreConfigCore)" in cfg)
check("global config before preset branch", cfg.index('LoadLightingState(key)') < cfg.index('ApplyBuiltInPresetDefaults(currentPreset)'))
check("no lighting write at startup", "ApplySavedLighting(" not in cfg + read('Program.cs'))
check("shared CPU maximum", all('cpuPowerMaximum.Value' in s for s in (sp, cfg, menu)))
check("no separate PL1 writes in config, tray or GUI", all('SetCpuPowerLimit(' not in s for s in (cfg, menu, read('Program.Gui.cs'))))
check("tray commits on release", all(i + '.BindCommit(' in menu for i in ['fanTrackBar', 'cpuPowerTrackBar', 'tppTrackBar']))
check("stale TPP skipped", "if (revision == tppRevision) RestoreTpp();" in cfg)

print("== GUI controls ==")
s = read("Strings.cs")
pp = read(os.path.join("Gui", "PagePerformance.cs"))
check("PerfSmartPowerTip string exists", "PerfSmartPowerTip =>" in s)
check("tip shown next to toggle", 'Controls["lblSmartTip"]' in pp)
check("wheel over performance sliders scrolls the page", "override bool ScrollOverSliders => true;" in pp)

for slider in ['_cpuPowerSlider', '_tppSlider', '_pl4Slider', '_rpmSlider']:
    pages = pp + read(os.path.join('Gui', 'PageFans.cs'))
    check(slider + " commits on release", slider + '.DragCompleted +=' in pages and slider + '.ValueChanged +=' not in pages)

print("")
if failures:
    print("FAILED: " + str(len(failures)) + " check(s)")
    for f in failures:
        print("  - " + f)
    sys.exit(1)
print("ALL CHECKS PASSED")
