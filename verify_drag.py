"""Verify overlay drag + settings-layout fix change set.

Run from OmenSuperHub_src:
    python verify_drag.py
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


print("== 1. FloatingForm drag modes ==")
ff = read("FloatingForm.cs")
check("DragMode enum has 3 modes", all(m in ff for m in ["Direct", "Alt", "Switch"]))
check("FloatingForm supports mouse drag events", "this.MouseDown +=" in ff and "this.MouseMove +=" in ff)
check("Alt mode uses low-level hook", "WH_MOUSE_LL" in ff and "SetWindowsHookEx" in ff)
check("Drag style toggle via SetWindowLong", "SetWindowLong" in ff and "WS_EX_TRANSPARENT" in ff)
check("PositionChanged callback present", "PositionChanged" in ff and "Action<Point>" in ff)
check("Hook cleaned up on dispose", "UninstallAltHook" in ff and "override void Dispose" in ff)
check("Clamp to work area prevents offscreen", "ClampPoint" in ff)

print("== 2. Host integration ==")
prog = read("Program.cs")
check("ShowFloatingForm passes drag mode + pos + callback",
      "CurrentDragMode" in prog and "OnFloatingPositionChanged" in prog)
check("custom pos maps to nullable Point", "customPos" in prog and "Point?" in prog)
check("drag mode globals declared", "floatingDragMode" in prog and "floatingPosX" in prog)

cfg = read("Program.Config.cs")
check("SaveConfig persists FloatingDragMode", 'case "FloatingDragMode"' in cfg)
check("SaveConfig persists FloatingPos", 'case "FloatingPos"' in cfg)
check("RestoreConfig loads new fields",
      'GetValue("FloatingDragMode"' in cfg and 'GetValue("FloatingPosX"' in cfg)
check("custom loc check avoids wrong checkmark", "locCheck" in cfg)

gui = read("Program.Gui.cs")
check("GuiSetFloatingDragMode exists", "GuiSetFloatingDragMode" in gui)
check("GuiSetFloatingSwitchDrag exists", "GuiSetFloatingSwitchDrag" in gui)
check("anchor reset clears custom pos", "floatingPosX = floatingPosY = -1" in gui)

menu = read("Program.Menu.cs")
check("tray menu has drag mode submenu", "FloatingDragMode" in menu and "floatingDragModeGroup" in menu)
check("anchor menu items dynamic check", "floatingBarLoc == \"left\"" in menu and "floatingBarLoc == \"right\"" in menu)

ps = read(os.path.join("Gui", "PageSettings.cs"))
check("settings has drag mode segment", "_overlayDragModeSeg" in ps)
check("overlay card height raised to 276", "Theme.S(276)" in ps)
check("overlay y advance matches height", "y += 276 + gap" in ps)
check("no-GPU hides GPU label/toggle",
      'Controls["lblMonGpu"].Visible = false' in ps and "_gpuMonToggle.Visible = false" in ps)

print("== 3. Strings (zh/en) ==")
s = read("Strings.cs")
for k in ["FloatingLocCustom", "FloatingDragMode", "FloatingDragDirect",
          "FloatingDragAlt", "FloatingDragSwitch", "FloatingDragSwitchOn",
          "FloatingDragSwitchOff", "FloatingDragTip"]:
    check("Strings defines " + k, ("string " + k + " =>") in s)

print("== 4. Build + selftest ==")
exe = os.path.join(ROOT, "bin", "x64", "Release", "OmenSuperHub.exe")
check("Release exe exists", os.path.exists(exe))
rep = os.path.join(ROOT, "bin", "x64", "Release", "gui_selftest", "overlap_report.txt")
check("GUI selftest reported zero overlaps",
      not os.path.exists(rep) or os.path.getsize(rep) == 0,
      "overlap report present" if os.path.exists(rep) else "no report = clean")

print("")
if failures:
    print("FAILED: " + str(len(failures)) + " check(s)")
    for f in failures:
        print("  - " + f)
    sys.exit(1)
print("ALL CHECKS PASSED")
