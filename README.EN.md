<div align="center">
  <img src="./Resources/1.png" width="150" alt="OmenSuperHub Logo">
  <h1 align="center">OmenSuperHub-GUI</h1>
</div>

<div align="center">
  <a href="https://github.com/breadeding/OmenSuperHub/releases/latest"><img src="https://img.shields.io/github/release/breadeding/OmenSuperHub?label=upstream&logo=github&style=for-the-badge" alt="Upstream Release"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/stargazers"><img src="https://img.shields.io/github/stars/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub stars"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/forks"><img src="https://img.shields.io/github/forks/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub forks"></a>
  <div><br></div>

  **HP OMEN / HyperX Laptop Third-Party Control Console · GUI Branch**

  <a href="https://github.com/breadeding/OmenSuperHub">Forked from breadeding/OmenSuperHub</a>
  <div><br></div>

  [简体中文](README.md) | [繁體中文](README.zh-TW.md) | English
</div>

Control Center GUI
=
This branch adds a graphical control center on top of the original OmenSuperHub: dark theme, DPI-aware, borderless window. The original tray menu and all existing features are unchanged — you can keep using the tray only, or the control center only.

The Control Center opens by default. Use `OmenSuperHub.exe --minimized` to start in the tray, then select **Open Control Center** from the tray menu.

In the window, use `Ctrl+1` through `Ctrl+7` to switch pages, `Ctrl+F1` through `Ctrl+F6` to apply built-in presets, and `Ctrl+F7` through `Ctrl+F12` to apply custom presets. `Esc` restores a maximized window or closes a normal window. The app stays in the tray.

* **Overview**: CPU / GPU temperature, power and frequency cards with live charts, quick preset switching, fan speeds, hardware info

* **Presets**: 6 built-in (Extreme Performance / GPU Priority / Light Use / Power Saver / Balanced / Performance) + 6 custom presets; apply, rename, custom presets show a parameter summary

* **Fans**: silent / cool / custom curves with curve editor, auto / max / manual speed, response speed, high-temp protection, reverse dust cleaning

* **Performance**: CPU power, AC Load Line, CPU undervolt, IccMax, TGP / PPAB / dState / TPP, GPU core and memory overclock, clock limit, max frame rate, DB version, graphics mode

* **Lighting**: keyboard / light bar protocol, brightness, zone colors, animation effects, live keyboard preview, per-key RGB

* **Settings**: language, autostart, tray icon, data localize, monitoring metrics, overlay, Omen key

* **About**: device info, sensor readings, help entry

About OmenSuperHub
=
OmenSuperHub is a utility that emulates OGH (Omen Gaming Hub) functionalities, including fan control, power management, automatic DB version switching, Omen key customization, and temperature/power monitoring.

It implements most of the useful features of HP OMEN's official OGH software, **without** network connection, advertisements, wallpapers, or other unnecessary bloatware.

- Ensure the included PawnIO driver is installed before use; otherwise, CPU data cannot be retrieved.
- The program is primarily designed and tested on **HP OMEN 16 2023 Intel** (i9‑13900HX + RTX 4060). It may not work on all platforms.
- Primarily supports the OMEN 16 (2021) and subsequent models; the latest model currently supported is the HyperX OMEN Max (2026). It does not support the OMEN 15 (2020) or earlier models.
- Using the program on unsupported models may lead to reading failures, blue screens, or other consequences.
- To avoid conflicts, please close the `OmenCommandCenterBackground` process or uninstall OGH before launching OmenSuperHub.
- Information can be viewed via the tray icon – right‑click the icon to change modes. Power will not be locked after exiting OGH.
- If you intend to use OmenSuperHub as a permanent OGH replacement, disable OGH autostart and enable OmenSuperHub autostart.
- More detailed instructions are available in the "About OSH" right‑click menu.
- Run `OmenSuperHub清理脚本.bat` to clear all OmenSuperHub configuration.

Links
=
- [OmenMon](https://github.com/OmenMon/OmenMon) by **@GeographicCone**
- [OmenHwCtl](https://github.com/GeographicCone/OmenHwCtl) by **@GeographicCone**

These two projects were the primary inspiration for this work. The authors not only provided interactive commands but also explored methods to interact with OGH. Unfortunately, support for newer models is missing and development has ceased; they may not work without OGH.

This project retrieves CPU and GPU data using [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor).

This project implements the auto-start function by creating a scheduled task using [TaskScheduler](https://github.com/dahall/TaskScheduler).

Build from Source
=
1. Install the .NET Framework 4.8 Developer Pack (or Visual Studio 2022) and NuGet

2. Restore dependencies: `nuget restore packages.config -PackagesDirectory packages`

3. Build Release for **x64**. `LibreHardwareMonitorLib` must be built for x64, otherwise CsWin32 will not generate the `SetupDi*` bindings:

```powershell
dotnet build OmenSuperHub.csproj -c Release -p:Platform=x64
```

You can also open `OmenSuperHub.sln` in Visual Studio and build `Release|x64`. `lib/System.Resources.Extensions.dll` is the reference required by the dotnet CLI build and is included in the repository.

**Offline verification:** After restoring dependencies, run `python -X utf8 verify.py` from the source directory with Python 3 and the .NET SDK installed. This builds Release x64 and runs source checks and tests with simulated hardware and registry access. `--quick` skips the application build. `--rebuild --compare` forces a rebuild and compares dashboard updates and slider callbacks with local Git commit `67ed6ef`.

Build output goes to `Bin/x64/Release/`. `--gui-report` checks an existing seven-page report for the same build. Run the application's `--gui-selftest` separately on a test machine: it initializes real hardware and restores settings.

Syncing with Upstream
=
```bash
git remote add upstream https://github.com/breadeding/OmenSuperHub.git
git fetch upstream
git merge upstream/master
```

## Disclaimer

This program is **not** affiliated with or endorsed by HP or OMEN. The brand name is used for reference only. This program interacts directly with hardware and may be potentially dangerous or destructive. The user assumes all responsibility and risk for using this software.

<div><br></div>

<div align="center">

[![Star History Chart](https://api.star-history.com/svg?repos=breadeding/OmenSuperHub&type=Date)](https://www.star-history.com/#breadeding/OmenSuperHub&Date)

</div>
