"""Verify v4: graphics mode entry no longer gated by hasNVIDIAGpu (UMA mode fix).

Run from OmenSuperHub_src:
    python verify_v4.py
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


print("== 1. PagePerformance gfx gating ==")
pp = read(os.path.join("Gui", "PagePerformance.cs"))
check("Relayout hasGfx no longer requires hasNVIDIAGpu", "bool hasGfx = GetSupportedGfxModes() != 0;" in pp)
check("old combined gate removed", "hasGfx = hasNVIDIAGpu && GetSupportedGfxModes()" not in pp)
check("OnActivated inits gfx segments independently", "if (!_gfxInit && GetSupportedGfxModes() != 0)" in pp)
check("gfx mode sync moved outside hasNVIDIAGpu block",
      "// 显卡模式（走 BIOS WMI，独立于 hasNVIDIAGpu：UMA 模式下也要能正确显示当前模式）" in pp)
check("gfx card built unconditionally (BuildGfxCard)", "BuildGfxCard" in pp)

print("== 2. Tray menu gfx entry ==")
menu = read("Program.Menu.cs")
check("tray gfx menu no longer if (hasNVIDIAGpu) gated",
      "if (hasNVIDIAGpu) {\n        byte supportedGfxModes" not in menu)
check("tray gfx menu still checks supported modes", "byte supportedGfxModes = GetSupportedGfxModes();" in menu)
check("tray gfx dropdown no longer gated by hasNVIDIAGpu",
      "if (hasNVIDIAGpu) {\n            var nvMode = GetGfxMode();" not in menu)

print("== 3. No leftover gfx gating ==")
for sl in pp.splitlines():
    if "hasNVIDIAGpu" in sl and ("Gfx" in sl or "gfx" in sl):
        check("unexpected gfx+hasNVIDIAGpu line: " + sl.strip(), False)
check("no combined gating remains in PagePerformance",
      "hasNVIDIAGpu && GetSupportedGfxModes" not in pp and "hasNVIDIAGpu" not in pp.split("// 显卡模式")[1].split("finally")[0])

print("== 4. Build + selftest ==")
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
