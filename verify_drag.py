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


print("== 1. FloatingForm Alt drag ==")
ff = read("FloatingForm.cs")
check("Alt key required", "GetAsyncKeyState(VK_MENU)" in ff)
check("drag starts inside the overlay", "WM_LBUTTONDOWN && IsCursorInWindow(pos)" in ff)
check("drag saves final position on release", "WM_LBUTTONUP && _dragging" in ff and "PositionChanged?.Invoke(final)" in ff)
check("Alt mode uses low-level hook", "WH_MOUSE_LL" in ff and "SetWindowsHookEx" in ff)
check("overlay remains click-through", "WS_EX_TRANSPARENT" in ff and "SetWindowLong" not in ff)
check("PositionChanged callback present", "PositionChanged" in ff and "Action<Point>" in ff)
check("Hook cleaned up on dispose", "UninstallAltHook" in ff and "override void Dispose" in ff)
check("Clamp to work area prevents offscreen", "ClampPoint" in ff)

print("== 2. Host integration ==")
prog = read("Program.cs")
check("ShowFloatingForm passes drag toggle + pos + callback",
      "floatingAltDrag, customPos, OnFloatingPositionChanged" in prog)
check("custom pos maps to nullable Point", "customPos" in prog and "Point?" in prog)
check("drag off by default", "floatingAltDrag = false" in prog and "floatingPosX" in prog)

cfg = read("Program.Config.cs")
check("SaveConfig persists FloatingAltDrag", 'case "FloatingAltDrag"' in cfg)
check("SaveConfig persists FloatingPos", 'case "FloatingPos"' in cfg)
check("RestoreConfig loads new fields",
      'GetValue("FloatingAltDrag", false)' in cfg and 'GetValue("FloatingPosX"' in cfg)
check("custom loc check avoids wrong checkmark", "locCheck" in cfg)

gui = read("Program.Gui.cs")
check("GUI updates live form", "form.SetAltDragEnabled(enabled)" in gui)
check("anchor reset clears custom pos", "floatingPosX = floatingPosY = -1" in gui)

menu = read("Program.Menu.cs")
check("tray toggle checked on opening", "altDragItem.Checked = floatingAltDrag" in menu)
check("anchor menu items dynamic check", "floatingBarLoc == \"left\"" in menu and "floatingBarLoc == \"right\"" in menu)

ps = read(os.path.join("Gui", "PageSettings.cs"))
check("settings reflects drag state", "_altDragToggle.SetCheckedSilent(floatingAltDrag)" in ps)
check("overlay card height raised to 276", "Theme.S(276)" in ps)
check("overlay y advance matches height", "y += 276 + gap" in ps)
check("no-GPU hides GPU label/toggle",
      'Controls["lblMonGpu"].Visible = false' in ps and "_gpuMonToggle.Visible = false" in ps)

print("== 3. Strings (zh/en) ==")
s = read("Strings.cs")
for k in ["FloatingLocCustom", "FloatingDragAlt", "FloatingDragTip"]:
    check("Strings defines " + k, ("string " + k + " =>") in s)

print("")
if failures:
    print("FAILED: " + str(len(failures)) + " check(s)")
    for f in failures:
        print("  - " + f)
    sys.exit(1)
print("ALL CHECKS PASSED")
