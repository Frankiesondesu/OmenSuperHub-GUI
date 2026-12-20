"""Verify v3: scrollbar drag + Alt-only overlay drag with settings toggle + shortcuts.

Run from OmenSuperHub_src:
    python verify_v3.py
"""
import os
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
PARENT = os.path.dirname(ROOT)
failures = []


def read(rel):
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def check(label, ok, detail=""):
    print(("  PASS  " if ok else "  FAIL  ") + label + (" :: " + detail if detail else ""))
    if not ok:
        failures.append(label)


print("== 1. Scrollbar drag (GuiTheme.ScrollPage) ==")
gt = read(os.path.join("Gui", "GuiTheme.cs"))
check("mouse down handler wired", "MouseDown += OnScrollbarMouseDown" in gt)
check("mouse move handler wired", "MouseMove += OnScrollbarMouseMove" in gt)
check("mouse up handler wired", "MouseUp += OnScrollbarMouseUp" in gt)
check("thumb drag state tracked", "_thumbDragging" in gt and "_dragStartThumbTop" in gt)
check("scrollbar hit test", "IsInScrollbar" in gt)
check("track click jumps a page", "dir * (int)Math.Max(1, ViewH - thumbH)" in gt)
check("capture mouse while dragging", "Capture = true" in gt and "Capture = false" in gt)
check("thumb geometry shared by paint + hit", "ThumbTop" in gt and "ThumbHeight" in gt)
check("drag highlights thumb", "_thumbDragging ? Color.FromArgb" in gt)

print("== 2. Alt-only overlay drag with settings toggle ==")
ff = read("FloatingForm.cs")
check("no DragMode enum (old 3 modes removed)", "enum DragMode" not in ff)
check("alt drag enabled flag", "_altDragEnabled" in ff)
check("toggle method SetAltDragEnabled", "public void SetAltDragEnabled(bool enabled)" in ff)
check("window always transparent", "WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT" in ff)
check("hook gated by toggle in AltHookProc", "_altDragEnabled && IsHandleCreated" in ff)
check("hook installed on handle create when enabled", "if (_altDragEnabled) InstallAltHook" in ff)
check("old mouse drag events removed", "WireDragEvents" not in ff)
check("old P/Invoke removed", "GetWindowLong" not in ff and "SetWindowLong" not in ff)
check("hook cleanup on dispose", "UninstallAltHook" in ff and "override void Dispose" in ff)

prog = read("Program.cs")
check("global is bool floatingAltDrag", "static bool floatingAltDrag" in prog)
check("ShowFloatingForm passes bool", "GetFloatingScreen(), floatingAltDrag, customPos" in prog)
check("old CurrentDragMode removed", "CurrentDragMode" not in prog)

gui = read("Program.Gui.cs")
check("GuiSetFloatingAltDrag exists", "GuiSetFloatingAltDrag" in gui)
check("old mode setters removed", "GuiSetFloatingDragMode" not in gui and "GuiSetFloatingSwitchDrag" not in gui)

cfg = read("Program.Config.cs")
check("persists FloatingAltDrag", 'case "FloatingAltDrag"' in cfg and 'SetValue("FloatingAltDrag"' in cfg)
check("loads FloatingAltDrag", 'GetValue("FloatingAltDrag"' in cfg)
check("old FloatingDragMode config removed", "FloatingDragMode" not in cfg)

menu = read("Program.Menu.cs")
check("tray has single Alt drag toggle", "altDragItem" in menu and "GuiSetFloatingAltDrag(!floatingAltDrag)" in menu)
check("old drag mode submenu removed", "floatingDragModeGroup" not in menu)

ps = read(os.path.join("Gui", "PageSettings.cs"))
check("settings has Alt drag toggle", "_altDragToggle" in ps and "GuiSetFloatingAltDrag(_altDragToggle.Checked)" in ps)
check("old drag mode segment removed", "_overlayDragModeSeg" not in ps)
check("no-GPU label still hidden", 'Controls["lblMonGpu"].Visible = false' in ps)

s = read("Strings.cs")
check("Strings has Alt drag label", "string FloatingDragAlt =>" in s)
check("old mode strings removed",
      "FloatingDragDirect" not in s and "FloatingDragSwitch" not in s and "FloatingDragMode =>" not in s)

print("== 3. Shortcuts ==")
desktop = os.path.join(os.path.expanduser("~"), "Desktop", "OmenSuperHub.lnk")
root_lnk = os.path.join(PARENT, "OmenSuperHub.lnk")
check("desktop shortcut exists", os.path.exists(desktop), desktop)
check("project-root shortcut exists", os.path.exists(root_lnk), root_lnk)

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
