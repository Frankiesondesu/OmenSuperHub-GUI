"""Build and run offline tests on Windows. Never launch the hardware application."""
import argparse
import concurrent.futures
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from time import perf_counter


ROOT = Path(__file__).resolve().parent
RELEASE = ROOT / 'bin/x64/Release'
BASELINE = '67ed6ef'


def run(*args):
    subprocess.run(args, cwd=ROOT, check=True)


def references():
    candidates = [os.environ.get('FrameworkPathOverride'),
                  ROOT.parent / '_build_tools/net48ref/build/.NETFramework/v4.8',
                  Path(os.environ['ProgramFiles(x86)']) / 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8']
    for path in candidates:
        if path and (Path(path) / 'mscorlib.dll').exists():
            return Path(path).resolve()
    raise SystemExit('Install the .NET Framework 4.8 targeting pack or set FrameworkPathOverride.')


def build(ref, rebuild):
    options = ['-t:Rebuild'] if rebuild else []
    # Keep the monitor library on net472. A global override forces it to use the app's net48 references.
    frameworks = Path(os.environ['ProgramFiles(x86)']) / 'Reference Assemblies/Microsoft/Framework/.NETFramework'
    if (ref / 'RedistList/FrameworkList.xml').is_file() and (frameworks / 'v4.7.2/mscorlib.dll').is_file():
        options.append('-p:TargetFrameworkFallbackSearchPaths=' + str(ref.parent.parent))
    else:
        options.append('-p:FrameworkPathOverride=' + str(ref))
    for name in ('ProgramFiles', 'ProgramFiles(x86)'):
        vs = Path(os.environ[name]) / 'Microsoft Visual Studio'
        rules = sorted(vs.glob('*/*/Team Tools/Static Analysis Tools/Rule Sets/AllRules.ruleset'))
        if rules:
            options.append('-p:CodeAnalysisRuleSetDirectories=' + str(rules[-1].parent))
            break
    run('dotnet', 'build', 'OmenSuperHub.csproj', '-c', 'Release', '--no-restore', '-p:Platform=x64',
        *options, '-v:q', '--nologo')
    if not (RELEASE / 'OmenSuperHub.exe').is_file():
        raise SystemExit('Release x64 executable missing')


def offline(ref, compare):
    sdks = subprocess.check_output(['dotnet', '--list-sdks'], text=True, cwd=ROOT).splitlines()
    version, folder = sdks[-1].rstrip(']').split(' [')
    compiler = Path(folder) / version / 'Roslyn/bincore/csc.dll'
    libs = ['mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms']
    # Compare the controls with the same labels and simulated backends in both runs.
    sources = ['Strings.cs', 'Program.Fans.cs', 'Program.SmartPower.cs', 'Program.GpuTuning.cs', 'Gui/TraySlider.cs', 'Gui/TrayMenuState.cs',
               'Policies/FanPolicy.cs', 'Policies/SmartPowerPolicy.cs', 'Program.PresetFields.cs',
               'Policies/MonitorReading.cs', 'Program.Monitor.cs', 'Program.DynamicBoost.cs',
               'tests/OfflineTests.cs', 'tests/MonitorAndDbTests.cs', 'tests/WindowTests.cs']
    gui = ['Gui/MainForm.cs', 'Gui/GuiTheme.cs', 'Gui/GuiHelp.cs', 'Gui/PageDashboard.cs', 'Gui/PagePresets.cs']
    temp = Path(tempfile.gettempdir()) / 'opencode'
    with tempfile.TemporaryDirectory(prefix='osh-tests-', dir=temp if temp.exists() else None) as name:
        for baseline in ([True, False] if compare else [False]):
            variant = BASELINE if baseline else 'current'
            print('Offline tests:', variant, flush=True)
            binary = Path(name) / (variant + '.exe')
            inputs = []
            for file in gui:
                if baseline:
                    dst = Path(name) / Path(file).name
                    dst.write_bytes(subprocess.check_output(['git', 'show', BASELINE + ':' + file], cwd=ROOT))
                    inputs.append(dst)
                else:
                    inputs.append(file)
            run('dotnet', compiler, '/nologo', '/noconfig', '/nostdlib', '/optimize+', '/platform:x64', '/langversion:7.3',
                '/utf8output', '/nowarn:0169,0219,0649',
                '/out:' + str(binary), '/define:' + ('BASELINE' if baseline else 'CURRENT'),
                *['/r:' + str(ref / (lib + '.dll')) for lib in libs], *sources, *inputs)
            run(binary)


def static_checks():
    for script in sorted(ROOT.glob('verify_*.py')):
        result = subprocess.run([sys.executable, '-X', 'utf8', script], cwd=ROOT, encoding='utf8', stdout=subprocess.PIPE)
        if result.returncode:
            print(result.stdout)
            result.check_returncode()
        print(script.name, result.stdout.count('  PASS  '), 'passed', flush=True)


def gui_report():
    # Read metadata only. A report must belong to this build and include every page.
    directory = RELEASE / 'gui_selftest'
    required = ['completed.txt', 'overlap_report.txt'] + [f'state_page{i}.txt' for i in range(7)]
    missing = [file for file in required if not (directory / file).is_file()]
    if missing:
        raise SystemExit('Missing or incomplete GUI report in %s: %s' % (directory, ', '.join(missing)))
    module = subprocess.check_output(['powershell.exe', '-NoProfile', '-NonInteractive', '-Command',
        "[Reflection.Assembly]::ReflectionOnlyLoadFrom((Resolve-Path 'bin/x64/Release/OmenSuperHub.exe').Path).ManifestModule.ModuleVersionId.ToString()"], cwd=ROOT, text=True).strip()
    if not module or (directory / 'completed.txt').read_text(encoding='utf-8-sig').strip() != module:
        raise SystemExit('GUI report is for a different build')
    for index in range(7):
        state = (directory / f'state_page{index}.txt').read_text(encoding='utf-8-sig')
        if not state.startswith(f'cur={index} ') or f'p{index}=V(' not in state:
            raise SystemExit(f'GUI page {index} was not visible')
    if (directory / 'overlap_report.txt').stat().st_size:
        raise SystemExit('GUI overlap report contains errors')
    print('GUI report: all 7 pages passed')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--quick', action='store_true', help='run offline tests and source checks without building the app')
    parser.add_argument('--rebuild', action='store_true', help='force a full Release x64 rebuild')
    parser.add_argument('--compare', action='store_true', help='also benchmark the GUI at ' + BASELINE)
    parser.add_argument('--gui-report', action='store_true', help='require an existing matching hardware GUI report')
    args = parser.parse_args()
    if args.quick and (args.gui_report or args.rebuild):
        parser.error('--gui-report and --rebuild require a build')
    if args.quick:
        print('Quick checks only: full application compilation is SKIPPED', flush=True)
    start = perf_counter()
    ref = references()
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        tasks = [pool.submit(static_checks)]
        if not args.compare:
            tasks.append(pool.submit(offline, ref, False))
        if not args.quick:
            tasks.append(pool.submit(build, ref, args.rebuild))
        for task in tasks:
            task.result()
    # Don't benchmark the baseline while the compiler is busy rebuilding the main app.
    if args.compare:
        offline(ref, True)
    if args.gui_report:
        gui_report()
    else:
        print('Full hardware GUI report: SKIPPED')
    label = 'Quick checks' if args.quick else 'Verification'
    print(f'{label} passed in {perf_counter() - start:.2f} s')


if __name__ == '__main__':
    try:
        main()
    except subprocess.CalledProcessError as error:
        raise SystemExit(f'Verification failed: {error.cmd[0]} exited with {error.returncode}') from None
