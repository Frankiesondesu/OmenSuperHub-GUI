using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Hp.Bridge.Client.SDKs.PerformanceControl.DataStructure;
using HP.Omen.Core.Common.NVidiaApi;
using HP.Omen.Core.Model.Device.Enums;
using HP.Omen.Core.Model.Device.Models;
using Microsoft.Win32;
using OmenSuperHub.CpuVoltage;
using OmenSuperHub.IccMax;
using NvAPIWrapper.GPU;
using NvAPIWrapper.Native;
using NvAPIWrapper.Native.GPU;
using NvAPIWrapper.Native.GPU.Structures;
using static HP.Omen.Core.Model.Device.Models.GraphicsSwitcherHelper;
using static OmenSuperHub.GpuAppManager;
using static OmenSuperHub.OmenHardware;
using static OmenSuperHub.OmenLighting;
using LibreComputer = LibreHardwareMonitor.Hardware.Computer;
using LibreHardwareType = LibreHardwareMonitor.Hardware.HardwareType;
using LibreIHardware = LibreHardwareMonitor.Hardware.IHardware;
using LibreISensor = LibreHardwareMonitor.Hardware.ISensor;
using LibreSensorType = LibreHardwareMonitor.Hardware.SensorType;

namespace OmenSuperHub {
  static partial class Program {
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    // ── Raw Input（用于托盘图标滚轮切换预设）─────────────────────────────
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] rawInputDevices, uint deviceCount, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint GetRawInputData(IntPtr rawInput, uint command, byte[] data, ref uint size, uint headerSize);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool PostMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE {
      public ushort usUsagePage;
      public ushort usUsage;
      public uint dwFlags;
      public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER {
      public uint dwType;
      public uint dwSize;
      public IntPtr hDevice;
      public IntPtr wParam;
    }

    // Shell_NotifyIconGetRect：获取托盘图标的屏幕矩形
    [StructLayout(LayoutKind.Sequential)]
    struct NOTIFYICONIDENTIFIER {
      public uint cbSize;
      public IntPtr hWnd;
      public uint uID;
      public Guid guidItem;
    }

    [DllImport("shell32.dll", SetLastError = true)]
    static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out RECT iconRect);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int left, top, right, bottom; }

    const int WM_INPUT = 0x00FF;
    const int WM_CLOSE = 0x0010;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_REMOVE = 0x00000001;
    const uint RIDEV_INPUTSINK = 0x00000100;
    const ushort RI_MOUSE_WHEEL = 0x0400;
    const int WheelDelta = 120;

    static Thread _trayRawInputThread;
    static volatile TrayRawInputWindow _trayRawInputWindow;
    static volatile bool _trayRawInputStopRequested;
    static Control _trayScrollInvokeTarget;
    static int _trayWheelDelta;
    static byte[] _trayRawInputBuffer = new byte[256];

    static byte currentAnimSpeed = 1, currentAnimDirection = 0, currentAnimTheme = 0, currentAnimEffect = 2;
    // 单键RGB当前选中状态（用于菜单勾选，null/-1 表示未选择）
    static string perKeyStaticColorSel = null;
    static string perKeyAnimationSel = null;
    static int perKeyBrightnessSel = -1;
    // 四分区/灯条颜色选择状态（key = device tag, value = 颜色名称；null 表示自定义或未选）
    static string zoneGlobalColorSel_Keyboard = null;
    static string zoneGlobalColorSel_LightBar = null;
    static string[] zoneColorSel_Keyboard = new string[4];
    static string[] zoneColorSel_LightBar = new string[4];
    // 四分区/灯条 WMI 协议选择（默认 BasicFourZone；用户可在菜单中切换并持久化）
    static LightingControlInterface kbControlInterface = LightingControlInterface.BasicFourZone;
    static LightingControlInterface lbControlInterface = LightingControlInterface.Dojo;
    static ToolStripMenuItem performanceControlMenu;
    static int textSize = 40;
    // 浮窗拖动：仅 Alt 拖动，需在设置里开启；以及自定义坐标
    static bool floatingAltDrag = false;
    static int floatingPosX = -1, floatingPosY = -1; // -1 表示未设置自定义坐标，走锚点
    static int resumeRevision, gpuClock = 0, gpuCoreOverclock = -1, gpuMemoryOverclock = -1, maxFrameRate = -1, graphicsBoostClock = 0;
    static int alreadyRead = 0, alreadyReadCode = 1000;
    static readonly string[] PresetOrder = { "PresetExtreme", "PresetGpuPriority", "PresetLightUse", "PresetPowerSave", "PresetBalanced", "PresetPerformance", "PresetCustom1", "PresetCustom2", "PresetCustom3", "PresetCustom4", "PresetCustom5", "PresetCustom6" };
    static readonly int[] presetRevisions = new int[PresetOrder.Length];
    static int presetNamesRevision;
    static string currentPreset = "PresetCustom1", presetCustom1Name = Strings.PresetCustom1, presetCustom2Name = Strings.PresetCustom2, presetCustom3Name = Strings.PresetCustom3,
      presetCustom4Name = Strings.PresetCustom4, presetCustom5Name = Strings.PresetCustom5, presetCustom6Name = Strings.PresetCustom6;
    static string fanTable = "cool", fanControl = "auto", tempSensitivity = "high", tppPower = "null", iccMax = "null", acLoadline = "null", cpuPower = "null", tgpPower = "on", ppabPower = "on", dState = "normal", autoStart = "off", customIcon = "original", floatingBar = "off", floatingBarLoc = "left", floatingBarScreen = "", omenKey = OmenKeyActions.Default, omenKeyAppPath = "", omenKeyAppName = "", omenKeyShortcut = "", omenKeyPresetCandidates = "", dataLocalize = "off", appLanguage = "zh-CN", autoFanProtect = "on";
    static volatile bool monitorFan = false;
    static bool showCPUTemp = true, showCPUPower = true, showCPUFrequency = false, showGPUTemp = true, showGPUPower = true, showGPUFrequency = false;
    static bool powerOnline = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
    static volatile bool monitorCPU = true, monitorGPU = true;
    static bool omenKeyTriggered;
    static bool hasNVIDIAGpu; // 启动时一次性检测，硬件状态不会改变
    static bool nvidiaApiAvailable = false; // HP NvidiaApi.dll 可用性，与 NVIDIA 硬件是否存在相互独立
    static string monitorRefreshRate = "low"; // 刷新频率：low=1s, high=0.25s
    static readonly List<int> fanSpeedNow = new List<int> { 0, 0, 0 };
    static float respondSpeed = 0.25f;
    static float respondSpeedDown = 0.10f; // 降温方向的平滑系数（比升温慢），避免温度一掉风扇立刻降档

    static int? maxCPUTemp = null;
    static int? maxGPUTemp = null;
    static float CPUTemp = 50, GPUTemp = 40;
    static float CPUPower, GPUPower, CPUFrequency, GPUFrequency;
    static volatile bool tempReady = false;   // 子进程首次输出有效温度后置 true
    static volatile bool cpuTempReady = false; // CPU 温度已初始化给平滑值，允许参与风扇控制
    static volatile bool gpuTempReady = false; // GPU 温度已初始化给平滑值，允许参与风扇控制
    static volatile Process hwMonitorProcess;
    static StreamWriter hwMonitorIn;

    // Cache last written values to avoid unnecessary disk reads/writes
    static string lastCpuText = null, lastGpuText = null, lastFanText = null, pawnIOState = "";
    static string tempDisplayMode = "smoothed"; // 温度显示方式：smoothed=平滑值, raw=原始值
    static int? platformMaxFanSpeed = null; // 平台最大转速（RPM），由LoadDefaultFanConfig获取后缓存
    static System.Threading.Timer fanControlTimer;
    static System.Timers.Timer tooltipUpdateTimer; // Timer for updating tooltip
    static System.Windows.Forms.Timer checkFloatingTimer, optimiseTimer;
    static NotifyIcon trayIcon;
    static FloatingForm floatingForm;
    static ToolStripMenuItem irSensorMenu;
    static ToolStripMenuItem ambientSensorMenu;
    static ToolStripMenuItem pchSensorMenu;
    static ToolStripMenuItem vrSensorMenu;
    static ToolStripTrackBar fanTrackBar, cpuPowerTrackBar, tppTrackBar, gpuCoreOverclockTrackBar, gpuMemoryOverclockTrackBar, gpuClockTrackBar, maxFrameRateTrackBar, textSizeTrackBar;
    static ToolStripMenuItem fanValueLabel, cpuPowerValueLabel, tppValueLabel, gpuCoreOverclockValueLabel, gpuMemoryOverclockValueLabel, gpuClockValueLabel, maxFrameRateValueLabel, textSizeLabel;

    static bool Is3FanNb = false, isFanCleanSupported = false, isFanLegacyCleanSupported = false;
    static volatile bool isSysInfoMenuOpen;
    static string systemSSID, sku, biosVersion;
    static bool supportAni = false, supportDojo = false, supportLightbar = false, supportHotSwitch = false;
    static bool isCPUPowerControlSupported = false, isAmbientSensorSupported = false;
    static DeviceEnums.DeviceType deviceType;
    static string deviceDisplayName;
    static int cycleNumber;
    static PlatformSettings platformSettings;
    static GraphicsSwitcherMode NvGraphicsMode;
    static NbKeyboardLightingType kbType;
    static SynchronizationContext uiContext;
    //static Stopwatch sw = Stopwatch.StartNew();

    [STAThread]
    static void Main(string[] args) {
      //Console.WriteLine($"0.1: {sw.ElapsedMilliseconds}ms");
      if (args.Length > 0 && args[0] == "--hwmonitor") {
        RunHardwareMonitor();
        return;
      }

      // ── 静默重启模式：由任务计划登录触发器调用
      if (args.Length > 0 && args[0] == "--relaunch") {
        // 终止其他已有实例
        var currentId = Process.GetCurrentProcess().Id;
        foreach (var proc in Process.GetProcessesByName("OmenSuperHub")) {
          if (proc.Id == currentId) continue;
          try { proc.Kill(); proc.WaitForExit(3000); } catch { }
        }
        // 启动新实例（不带参数，走正常流程）
        Process.Start(new ProcessStartInfo {
          FileName = Application.ExecutablePath,
          UseShellExecute = true
        });
        return; // 本实例立即退出，不做任何初始化
      }

      bool isNewInstance;
      bool selfTest = args != null && Array.IndexOf(args, "--gui-selftest") >= 0;
      using (Mutex mutex = new Mutex(true, selfTest ? "MyUniqueAppMutex_gui_selftest" : "MyUniqueAppMutex", out isNewInstance)) {
        if (!isNewInstance) {
          return;
        }

        if (Environment.OSVersion.Version.Major >= 6) {
          SetProcessDPIAware();
        }

        AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);
        Application.ThreadException += new ThreadExceptionEventHandler(Application_ThreadException);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedAssembly;

        Version version = Assembly.GetExecutingAssembly().GetName().Version;
        string versionString = version.ToString().Replace(".", "");
        alreadyReadCode = new Random(int.Parse(versionString)).Next(1000, 10000);

        // 读取 deviceDisplayName / cycleNumber / deviceType / supportDojo / systemSSID / alreadyRead
        LoadDeviceInfoFromRegistry();
        //Console.WriteLine($"0.2: {sw.ElapsedMilliseconds}ms");
        // 每版本仅显示一次
        if (alreadyRead != alreadyReadCode) {
          string validationResult = Validation(deviceDisplayName);
          if (validationResult == Strings.ValidationUnsupported) {
            var result = MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.ProductUnsupported, Strings.Warning, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (result != DialogResult.OK)
              return; // 退出程序
          } else if (validationResult == Strings.ValidationUnsupportedHPProduct) {
            var result = MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.ProductUnsupportedHP, Strings.Warning, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (result != DialogResult.OK)
              return; // 退出程序
          } else if (validationResult == Strings.ValidationOldOmenProduct) {
            var result = MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.ProductOldOmen, Strings.Warning, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (result != DialogResult.OK)
              return; // 退出程序
          }
        }

        var t1 = Task.Run(() => {
          //Console.WriteLine($"1.1: {sw.ElapsedMilliseconds}ms");
          platformSettings = PerformanceControlHelper.GetPlatformSettings(deviceType.ToString(), sku);
          //Console.WriteLine($"1.2: {sw.ElapsedMilliseconds}ms");

          if (platformSettings != null) {
            currentPreset = "PresetExtreme";
            isCPUPowerControlSupported = true;
          }
          //isCPUPowerControlSupported = IsPowerControlSupported(deviceType); // 似乎不准确
          InitPlatformMaxFanSpeed();
          InitMaxTemp();
        });
        var t2 = Task.Run(() => {
          biosVersion = GetBiosVersion();
        });
        var t3 = Task.Run(InitializeNvidiaCapabilities);
        var t4 = Task.Run(() => kbType = GetKeyboardType());
        var t5 = Task.Run(() => NvGraphicsMode = GetGfxMode());
        var t6 = Task.Run(() => {
          SetUnleashMode(); // 固定为释放全部性能模式
          Is3FanNb = IsThreeFanSupported();
        });
        var t7 = Task.Run(() => {
          isFanCleanSupported = IsCleanCreekSupported();
          isFanLegacyCleanSupported = IsLegacyCleanCreekSupported();
        });
        var t8 = Task.Run(() => {
          getOmenKeyTask();
          if (supportDojo && IsLightBarPlatform())
            supportLightbar = true;
        });
        var t9 = Task.Run(() => {
          SetBrowserEmulationForWebBrowser();
          int irTemp = GetSensorTemperature(0);
          int ambientTemp = GetSensorTemperature(1);
          isAmbientSensorSupported = ambientTemp > 1 && irTemp != ambientTemp;
        });
        //var t10 = Task.Run(() => isTwoBytePL4 = IsTwoBytePL4Supported());

        //Console.WriteLine($"1: {sw.ElapsedMilliseconds}ms");
        Task.WaitAll(t1, t2, t3, t4, t5, t6, t7, t8, t9);
        monitorGPU = hasNVIDIAGpu;
        //Console.WriteLine($"2: {sw.ElapsedMilliseconds}ms");
        UpdateStartupHardwareInfoLog();

        if (FourZoneSupportHelper.IsAnimationSupported(kbType, deviceType, cycleNumber)) {
          supportAni = true;
        }

        LoadLanguageSetting();  // 必须在 InitTrayIcon 之前，使菜单使用正确语言
        InitTrayIcon();
        uiContext = SynchronizationContext.Current;
        //Console.WriteLine($"3: {sw.ElapsedMilliseconds}ms");

        optimiseTimer = new System.Windows.Forms.Timer();
        optimiseTimer.Interval = 30000;
        optimiseTimer.Tick += (s, e) => optimiseSchedule();
        optimiseTimer.Start();

        // 立即执行一次
        optimiseSchedule();

        fanControlTimer = new System.Threading.Timer(e => FanAutoTick(), null, Timeout.Infinite, Timeout.Infinite);

        checkFloatingTimer = new System.Windows.Forms.Timer();
        checkFloatingTimer.Interval = 100;
        checkFloatingTimer.Tick += (s, e) => HandleOmenKeyAction();
        checkFloatingTimer.Start();

        RestoreConfig();
        smartPowerTimer = new System.Threading.Timer(e => SmartPowerTick(), null, 5000, 2000);
        RefreshCpuVoltageUi();
        if (IccMaxService.IsIntelPlatform())
          StartIccMaxProbe();
        //Console.WriteLine($"4: {sw.ElapsedMilliseconds}ms");

        if (alreadyRead != alreadyReadCode) {
          HelpForm.Instance.Show();
          alreadyRead = alreadyReadCode;
          SaveConfig("AlreadyRead");
        }

        SystemEvents.PowerModeChanged += new PowerModeChangedEventHandler(OnPowerChange);
        //PrintSystemDesignData();

        //MessageBox.Show($"消息测试", Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);

        //trayIcon.BalloonTipTitle = "消息测试";
        //trayIcon.BalloonTipText = $"消息测试";
        //trayIcon.BalloonTipIcon = ToolTipIcon.Warning;
        //trayIcon.ShowBalloonTip(3000);

        //Stopwatch sw = Stopwatch.StartNew();
        //Console.WriteLine($"1: {sw.ElapsedMilliseconds}ms");
        //Console.Error.WriteLine("CRASH: " + $"1: {sw.ElapsedMilliseconds}ms");

        //Platform omenPlatform = DeviceModel.OmenPlatform;
        //Console.WriteLine($"Platform Name: {omenPlatform.Name}");
        //Console.WriteLine($"Display Name: {omenPlatform.DisplayName}");
        //Console.WriteLine($"Features: {string.Join(", ", omenPlatform.Feature ?? new List<string>())}");
        //Console.WriteLine($"IsNVdGPU: {OmenHsaClient.IsNVdGPU}");
        //Console.WriteLine($"IsIntelGPU: {OmenHsaClient.IsIntelGPU}");
        //Console.WriteLine($"IsGpuSupport: {OmenHsaClient.IsGpuSupport}");
        //Console.WriteLine($"IsIntelGraphics: {OmenHsaClient.IsIntelGraphics()}");

        Logger.Info($"version: {version}");
        if (args != null && Array.IndexOf(args, "--gui-selftest") >= 0) {
          try { RunGuiSelfTest(); }
          finally { Exit(); }
          return;
        }
        // 启动默认打开 GUI；传入 --minimized 可只驻留托盘
        if (args == null || Array.IndexOf(args, "--minimized") < 0) {
          ShowMainWindow();
        }
        Application.Run();
      }
    }

    private static void SetBrowserEmulationForWebBrowser() {
      string appName = Process.GetCurrentProcess().ProcessName + ".exe";
      using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION", true)) {
        if (key == null) {
          // 如果键不存在则创建
          Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION");
          using (var newKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION", true)) {
            newKey?.SetValue(appName, 11001, RegistryValueKind.DWord);
          }
        } else {
          key.SetValue(appName, 11001, RegistryValueKind.DWord);
        }
      }
    }

    static string GetBiosVersion() {
      using (var searcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS"))
      using (var collection = searcher.Get())
        foreach (ManagementObject obj in collection)
          return obj["SMBIOSBIOSVersion"]?.ToString() ?? "未知";
      return "未知";
    }

    static string GetCpuModel() {
      using (var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
      using (var collection = searcher.Get())
        foreach (ManagementObject obj in collection)
          return obj["Name"]?.ToString()?.Trim() ?? "未知";
      return "未知";
    }

    private static void UpdateStartupHardwareInfoLog() {
      try {
        string cpuModel;
        try {
          cpuModel = GetCpuModel();
        } catch (Exception ex) {
          cpuModel = "未知";
          Debug.WriteLine($"GetCpuModel for startup log failed: {ex}");
        }

        var gpuNames = GetAllGpuNamesList();
        var entries = new List<KeyValuePair<string, string>> {
          new KeyValuePair<string, string>("Model", deviceDisplayName),
          new KeyValuePair<string, string>("DeviceType", deviceType.ToString()),
          new KeyValuePair<string, string>("SystemSSID", systemSSID),
          new KeyValuePair<string, string>("SKU", sku),
          new KeyValuePair<string, string>("BIOS", biosVersion),
          new KeyValuePair<string, string>("CPU", cpuModel),
          new KeyValuePair<string, string>("GPU", string.Join("; ", gpuNames)),
          new KeyValuePair<string, string>("RAM", GetTotalPhysicalMemoryText()),
          new KeyValuePair<string, string>("OS", $"{Environment.OSVersion.VersionString} {(Environment.Is64BitOperatingSystem ? "x64" : "x86")}")
        };
        Logger.UpdateStartupHeader(entries);
      } catch (Exception ex) {
        // 硬件信息仅用于诊断，不应影响主程序初始化。
        Debug.WriteLine($"UpdateStartupHardwareInfoLog failed: {ex}");
      }
    }

    private static string GetTotalPhysicalMemoryText() {
      try {
        using (var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
        using (var collection = searcher.Get()) {
          foreach (ManagementObject obj in collection) {
            ulong bytes = Convert.ToUInt64(obj["TotalPhysicalMemory"]);
            double gib = bytes / 1073741824.0;
            return $"{gib.ToString("F1", CultureInfo.InvariantCulture)} GiB";
          }
        }
      } catch (Exception ex) {
        Debug.WriteLine($"GetTotalPhysicalMemory for startup log failed: {ex}");
      }
      return "未知";
    }

    public static bool HasIntelCpu() {
      try {
        using (var searcher = new ManagementObjectSearcher(
            "root\\CIMV2", "SELECT Manufacturer, Name FROM Win32_Processor")) {
          foreach (var obj in searcher.Get()) {
            string manufacturer = obj["Manufacturer"]?.ToString() ?? "";
            string name = obj["Name"]?.ToString() ?? "";

            // GenuineIntel 是 Intel CPU 的标准制造商字符串
            if (manufacturer.IndexOf("GenuineIntel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0) {
              return true;
            }
          }
        }
      } catch { }
      return false;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr LoadLibrary(string lpFileName);

    private static void InitializeNvidiaCapabilities() {
      try {
        hasNVIDIAGpu = HasNvidiaGpu();
        if (!hasNVIDIAGpu)
          return;

        // NvAPIWrapper 直接访问显卡驱动，不依赖 HP 的 NvidiaApi.dll，独立初始化。
        try {
          graphicsBoostClock = GetGraphicsBoostClock();
        } catch (Exception ex) {
          graphicsBoostClock = 0;
          Logger.Error($"NVIDIA Boost Clock 初始化失败，将使用安全滑块范围：{ex}");
        }

        nvidiaApiAvailable = ExtractAndPreloadNativeDll("NvidiaApi.dll");
        supportHotSwitch = nvidiaApiAvailable;
        if (!nvidiaApiAvailable) {
          maxFrameRate = -1;
          Logger.Error("HP NvidiaApi.dll 不可用，已禁用最大帧率和热切换功能；其他 NVIDIA 监控与超频功能保持独立。");
          return;
        }

        try {
          maxFrameRate = NvApiWrapper.NVAPI_GetMaxFrameRate();
        } catch (Exception ex) {
          maxFrameRate = -1;
          nvidiaApiAvailable = false;
          supportHotSwitch = false;
          Logger.Error($"NVIDIA 增强功能初始化失败，已降级禁用最大帧率和热切换：{ex}");
        }
      } catch (Exception ex) {
        // t3 由 Task.WaitAll 等待：任何 NVIDIA 增强功能异常都不能中断主程序启动。
        nvidiaApiAvailable = false;
        supportHotSwitch = false;
        maxFrameRate = -1;
        Logger.Error($"NVIDIA 初始化异常已隔离，主程序将继续启动：{ex}");
      }
    }

    private static bool ExtractAndPreloadNativeDll(string dllName) {
      string outputPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dllName));
      long? fileSize = null;
      string fileHash = null;
      int? win32Error = null;

      try {
        var currentAssembly = Assembly.GetExecutingAssembly();

        // 在嵌入资源中查找（资源名通常是 "命名空间.文件名"）
        var resourceName = currentAssembly
            .GetManifestResourceNames()
            .FirstOrDefault(r => r.EndsWith(dllName, StringComparison.OrdinalIgnoreCase));

        if (resourceName == null)
          throw new FileNotFoundException($"嵌入资源中找不到 {dllName}", dllName);

        if (!File.Exists(outputPath)) {
          using (var stream = currentAssembly.GetManifestResourceStream(resourceName)) {
            if (stream == null)
              throw new FileNotFoundException($"无法读取嵌入资源 {resourceName}", resourceName);

            using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None)) {
              stream.CopyTo(fs);
            }
          }
        }

        var fileInfo = new FileInfo(outputPath);
        fileSize = fileInfo.Length;
        using (var stream = new FileStream(outputPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var sha256 = SHA256.Create()) {
          fileHash = BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "");
        }

        // 提前加载，之后 DllImport 会自动复用。
        IntPtr handle = LoadLibrary(outputPath);
        win32Error = handle == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
        string diagnostics = $"Path={outputPath}; Size={fileSize.Value} bytes; SHA256={fileHash}; Win32Error={win32Error.Value}";

        if (handle == IntPtr.Zero) {
          Logger.Error($"LoadLibrary 加载 {dllName} 失败。{diagnostics}");
          return false;
        }

        Debug.WriteLine($"LoadLibrary 加载 {dllName} 成功。{diagnostics}");
        return true;
      } catch (Exception ex) {
        string diagnostics = $"Path={outputPath}; Size={(fileSize.HasValue ? fileSize.Value + " bytes" : "N/A")}; SHA256={fileHash ?? "N/A"}; Win32Error={(win32Error.HasValue ? win32Error.Value.ToString() : "N/A")}";
        Logger.Error($"释放或加载 {dllName} 失败。{diagnostics}; Exception={ex}");
        return false;
      }
    }

    private static Assembly ResolveEmbeddedAssembly(object sender, ResolveEventArgs args) {
      var assemblyName = new AssemblyName(args.Name).Name + ".dll";

      var currentAssembly = Assembly.GetExecutingAssembly();

      var resourceName = currentAssembly
          .GetManifestResourceNames()
          .FirstOrDefault(r => r.EndsWith(assemblyName, StringComparison.OrdinalIgnoreCase));

      if (resourceName == null)
        return null;

      using (var stream = currentAssembly.GetManifestResourceStream(resourceName)) {
        if (stream == null)
          return null;

        var buffer = new byte[stream.Length];
        stream.Read(buffer, 0, buffer.Length);

        return Assembly.Load(buffer);
      }
    }

    [HandleProcessCorruptedStateExceptions]
    static void RunHardwareMonitor() {
      bool isEnabled = false;
      //Console.Error.WriteLine("CRASH: " + $"1: {sw.ElapsedMilliseconds}ms");
      var computer = new LibreComputer() { };
      //Console.Error.WriteLine("CRASH: " + $"2: {sw.ElapsedMilliseconds}ms");
      try {
        computer.Open();
      } catch (Exception ex) {
        Console.Error.WriteLine("CRASH: Open failed - " + ex.Message);
        Environment.Exit(1);
      }
      //Console.Error.WriteLine("CRASH: " + $"3: {sw.ElapsedMilliseconds}ms");
      int sleepMs = 1000;

      var readThread = new Thread(() => {
        while (true) {
          string line = Console.ReadLine();
          if (line == null) Environment.Exit(0);
          if (line == "GPU:ON") {
            isEnabled = false;
            computer.IsGpuEnabled = true;
            isEnabled = true;
          }
          if (line == "GPU:OFF") {
            computer.IsGpuEnabled = false;
          }
          if (line == "CPU:ON") {
            isEnabled = false;
            computer.IsCpuEnabled = true;
            isEnabled = true;
          }
          if (line == "CPU:OFF") {
            computer.IsCpuEnabled = false;
          }
          if (line.StartsWith("INTERVAL:") && int.TryParse(line.Substring(9), out int ms) && ms > 0)
            sleepMs = ms;
        }
      });
      readThread.IsBackground = true;
      readThread.Start();

      while (!isEnabled) {
        Thread.Sleep(1);
      }
      // 等待可能的第二个监控打开
      Thread.Sleep(1);
      while (!isEnabled) {
        Thread.Sleep(1);
      }
      //Console.Error.WriteLine("CRASH: " + $"4: {sw.ElapsedMilliseconds}ms");
      while (true) {
        // A sensor missing this cycle must not look like a valid initial temperature.
        float tCpu = 0, pCpu = 0, tGpu = 0, pGpu = 0;
        bool gGpu = false;
        bool exactCpuClockFound = false;
        float fCpu = 0, fGpu = 0;
        try {
          foreach (LibreIHardware hw in computer.Hardware) {
            if (hw.HardwareType != LibreHardwareType.Cpu && hw.HardwareType != LibreHardwareType.GpuNvidia && hw.HardwareType != LibreHardwareType.GpuAmd) continue;

            // 如果底层驱动对象因为驱动更新导致句柄无效，Update会抛出异常。
            // 此时我们直接让子进程退出，父进程会重新启动一个新的子进程来进行初始化。
            try {
              hw.Update();
            } catch (Exception ex) {
              Console.Error.WriteLine("CRASH: Update failed - " + ex.Message);
              Environment.Exit(1);
            }
            //Console.Error.WriteLine("CRASH: " + $"5: {sw.ElapsedMilliseconds}ms");
            foreach (LibreISensor sensor in hw.Sensors) {
              try {
                if (hw.HardwareType == LibreHardwareType.Cpu) {
                  if (sensor.SensorType == LibreSensorType.Temperature && (sensor.Name.Contains("Package") || sensor.Name.Contains("Tctl/Tdie")))
                    tCpu = sensor.Value.GetValueOrDefault();
                  if (sensor.SensorType == LibreSensorType.Power && sensor.Name.Contains("Package"))
                    pCpu = sensor.Value.GetValueOrDefault();
                  if (sensor.SensorType == LibreSensorType.Clock && sensor.Value.HasValue) {
                    if (sensor.Name == "CPU Core" || sensor.Name == "CPU Core #1") {
                      fCpu = sensor.Value.GetValueOrDefault();
                      exactCpuClockFound = true;
                    } else if (!exactCpuClockFound && fCpu <= 0 && sensor.Name != "Bus Speed") {
                      fCpu = sensor.Value.GetValueOrDefault();
                    }
                  }
                } else if (hw.HardwareType == LibreHardwareType.GpuNvidia || hw.HardwareType == LibreHardwareType.GpuAmd) {
                  if (sensor.SensorType == LibreSensorType.Temperature && sensor.Name == "GPU Core")
                    tGpu = sensor.Value.GetValueOrDefault();
                  if (sensor.SensorType == LibreSensorType.Power && sensor.Name == "GPU Package") {
                    if (sensor.Value.HasValue) {
                      pGpu = sensor.Value.GetValueOrDefault();
                      gGpu = true;
                    } else {
                      pGpu = -1;
                      gGpu = false;
                    }
                  }
                  if (sensor.SensorType == LibreSensorType.Clock && sensor.Name == "GPU Core" && sensor.Value.HasValue)
                    fGpu = sensor.Value.GetValueOrDefault();
                }
              } catch { }
            }
          }
          Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F2};{1:F2};{2:F2};{3:F2};{4};{5:F2};{6:F2}", tCpu, pCpu, tGpu, pGpu, gGpu ? 1 : 0, fCpu, fGpu));
        } catch (Exception ex) {
          Console.Error.WriteLine("CRASH: " + ex.Message);
          Environment.Exit(1);
        }
        Thread.Sleep(sleepMs);
      }
    }

    static void StartHardwareMonitor() {
      if (exiting || (!monitorCPU && !monitorGPU)) return;
      if (hwMonitorProcess != null) return;

      var process = new Process {
        StartInfo = new ProcessStartInfo {
          FileName = Application.ExecutablePath,
          Arguments = "--hwmonitor",
          UseShellExecute = false,
          RedirectStandardInput = true,
          RedirectStandardOutput = true,
          RedirectStandardError = true,
          CreateNoWindow = true,
          WindowStyle = ProcessWindowStyle.Hidden
        }
      };

      process.OutputDataReceived += (s, e) => {
        if (exiting || !MonitorReading.TryParse(e.Data, out var sample)) return;
        bool first;
        lock (monitorGate) {
          if (!ReferenceEquals(s, hwMonitorProcess)) return;
          first = ApplyMonitorReading(sample, powerClock.ElapsedMilliseconds);
        }
        CheckManualFanProtection();
        if (first) QueueMonitorDisplay();
      };

      process.ErrorDataReceived += (s, e) => {
        if (string.IsNullOrEmpty(e.Data)) return;
        Logger.Error("HardwareMonitor [HWMonitor ERR] " + e.Data);
      };

      process.EnableRaisingEvents = true;
      process.Exited += (s, e) => {
        if (exiting || !ReferenceEquals(s, hwMonitorProcess)) return;
        uiContext.Post(async _ => {
          if (exiting || !ReferenceEquals(s, hwMonitorProcess)) return;
          StopHardwareMonitor();
          await Task.Delay(3000);
          StartHardwareMonitor();
        }, null);
      };

      hwMonitorProcess = process;
      try {
        process.Start();
        hwMonitorIn = process.StandardInput;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine(); // 必须读取错误流避免死锁
        SetGpuMonitorState(monitorGPU);
        SetCpuMonitorState(monitorCPU);
        SetMonitorInterval(monitorRefreshRate == "high" ? 250 : 1000);
      } catch (Exception ex) {
        Logger.Error("Monitor startup: " + ex.Message);
        StopHardwareMonitor();
      }
    }

    static void SetGpuMonitorState(bool enable) => SendMonitorCommand(enable ? "GPU:ON" : "GPU:OFF");
    static void SetCpuMonitorState(bool enable) => SendMonitorCommand(enable ? "CPU:ON" : "CPU:OFF");
    static void SetMonitorInterval(int ms) => SendMonitorCommand($"INTERVAL:{ms}");

    static void SendMonitorCommand(string command) {
      try { hwMonitorIn?.WriteLine(command); }
      catch (IOException) { } // A process that just exited will receive the settings on restart.
      catch (ObjectDisposedException) { }
    }

    static void StopHardwareMonitor() {
      var process = hwMonitorProcess;
      hwMonitorProcess = null;
      ResetReadings(true, true);
      if (process == null) return;
      try {
        if (!process.HasExited) process.Kill();
      } catch (InvalidOperationException) {
        // Startup may have failed before a process handle was assigned.
      } catch (Exception ex) { Logger.Error("Monitor stop: " + ex.Message); }
      finally {
        hwMonitorIn = null;
        process.Dispose();
      }
    }

    static int flagStart = 0;
    static void optimiseSchedule() {
      // 延时等待风扇恢复响应
      if (flagStart < 5) {
        flagStart++;
        if (fanControl != "auto") RestoreFanControl();
      }

      //定时通信避免功耗锁定
      if (GetFanCount(out bool ocp, out bool otp)) {
        if (ocp || otp) {
          Logger.Info($"BIOS 保护状态 - 过流: {ocp}, 过温: {otp}");
        }
      } else {
        Logger.Error("无法读取 BIOS 保护状态");
      }
    }

    static void OnPowerChange(object s, PowerModeChangedEventArgs e) {
      if (exiting) return;
      if (e.Mode == PowerModes.Suspend) Interlocked.Increment(ref resumeRevision);
      // 休眠重新启动
      if (e.Mode == PowerModes.Resume) {
        Logger.Info("系统已恢复启动。");
        GetFanCount(out bool ocp, out bool otp);

        tooltipUpdateTimer.Start();
        int revision = Interlocked.Increment(ref resumeRevision);
        // Restore once after three seconds, independently of the 250/1000 ms display setting.
        Task.Delay(3000).ContinueWith(_ => uiContext.Post(state => {
          if (!exiting && revision == resumeRevision) RestoreConfig();
        }, null));
      }

      // 检查电源模式是否发生变化
      if (e.Mode == PowerModes.StatusChange) {
        // 获取当前电源连接状态
        var powerLineStatus = SystemInformation.PowerStatus.PowerLineStatus;
        if (powerOnline != (powerLineStatus == PowerLineStatus.Online)) {
          powerOnline = powerLineStatus == PowerLineStatus.Online;
          if (powerOnline) {
            Logger.Info("笔记本已连接到电源。");
            RestorePowerConfig();
          } else {
            Logger.Info("笔记本已断开电源。");
            var db = activeDb;
            if (db != null) uiContext.Post(_ => FinishDb(db, false, Strings.PleaseConnectAC), null);
          }
        }
      }
    }

    // ── 托盘图标 Raw Input 滚轮监听 ───────────────────────────────────────
    sealed class TrayRawInputWindow : NativeWindow {
      bool _registered;

      public TrayRawInputWindow() {
        // HWND_MESSAGE：仅接收消息，不创建可见窗口。
        CreateHandle(new CreateParams {
          Caption = "OmenSuperHub Tray Raw Input",
          Parent = new IntPtr(-3)
        });
      }

      public bool Register() {
        var devices = new[] {
          new RAWINPUTDEVICE {
            usUsagePage = 0x01,
            usUsage = 0x02,
            dwFlags = RIDEV_INPUTSINK,
            hwndTarget = Handle
          }
        };
        _registered = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        return _registered;
      }

      public void Unregister() {
        if (!_registered) return;
        var devices = new[] {
          new RAWINPUTDEVICE {
            usUsagePage = 0x01,
            usUsage = 0x02,
            dwFlags = RIDEV_REMOVE,
            hwndTarget = IntPtr.Zero
          }
        };
        if (!RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)))) {
          Logger.Error($"注销托盘 Raw Input 失败，Win32 错误码：{Marshal.GetLastWin32Error()}");
        }
        _registered = false;
      }

      protected override void WndProc(ref Message message) {
        if (message.Msg == WM_INPUT) {
          try {
            ProcessTrayRawInput(message.LParam);
          } catch (Exception ex) {
            Logger.Error($"处理托盘 Raw Input 失败: {ex}");
          }
        } else if (message.Msg == WM_CLOSE) {
          Application.ExitThread();
          return;
        }
        base.WndProc(ref message);
      }
    }

    static void StartTrayRawInputListener() {
      if (_trayRawInputThread != null) return;

      // 在 UI 线程创建 marshal 控件，Raw Input 线程仅通过 BeginInvoke 回投。
      _trayScrollInvokeTarget = new Control();
      _trayScrollInvokeTarget.CreateControl();
      _trayWheelDelta = 0;
      _trayRawInputStopRequested = false;

      _trayRawInputThread = new Thread(TrayRawInputThreadMain) {
        IsBackground = true,
        Name = "TrayRawInput"
      };
      _trayRawInputThread.SetApartmentState(ApartmentState.STA);
      _trayRawInputThread.Start();
    }

    static void TrayRawInputThreadMain() {
      TrayRawInputWindow window = null;
      try {
        window = new TrayRawInputWindow();
        if (!window.Register()) {
          Logger.Error($"注册托盘 Raw Input 失败，Win32 错误码：{Marshal.GetLastWin32Error()}");
          return;
        }
        _trayRawInputWindow = window;
        if (!_trayRawInputStopRequested) {
          Application.Run();
        }
      } catch (Exception ex) {
        Logger.Error($"托盘 Raw Input 监听线程异常: {ex}");
      } finally {
        window?.Unregister();
        window?.DestroyHandle();
        _trayRawInputWindow = null;
        _trayRawInputThread = null;
      }
    }

    static void StopTrayRawInputListener() {
      _trayRawInputStopRequested = true;
      var window = _trayRawInputWindow;
      if (window != null && !PostMessage(window.Handle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) {
        Logger.Error($"停止托盘 Raw Input 消息循环失败，Win32 错误码：{Marshal.GetLastWin32Error()}");
      }

      var thread = _trayRawInputThread;
      bool stopped = thread == null || thread == Thread.CurrentThread || thread.Join(2000);
      if (!stopped) {
        Logger.Error("等待托盘 Raw Input 监听线程退出超时。");
        return;
      }

      _trayScrollInvokeTarget?.Dispose();
      _trayScrollInvokeTarget = null;
    }

    // 获取托盘图标屏幕矩形；失败时返回 Rectangle.Empty
    static Rectangle GetTrayIconRect() {
      try {
        // NotifyIcon 内部 hWnd 通过反射取得
        var windowField = typeof(NotifyIcon).GetField("window",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (windowField == null) return Rectangle.Empty;
        var nativeWindow = windowField.GetValue(trayIcon) as System.Windows.Forms.NativeWindow;
        if (nativeWindow == null) return Rectangle.Empty;
        IntPtr hWnd = nativeWindow.Handle;

        var idField = typeof(NotifyIcon).GetField("id",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        uint id = idField != null ? (uint)(int)idField.GetValue(trayIcon) : 1u;

        var nid = new NOTIFYICONIDENTIFIER {
          cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONIDENTIFIER)),
          hWnd = hWnd,
          uID = id
        };
        RECT rc;
        if (Shell_NotifyIconGetRect(ref nid, out rc) == 0) {
          return Rectangle.FromLTRB(rc.left, rc.top, rc.right, rc.bottom);
        }
      } catch { }
      return Rectangle.Empty;
    }

    static void ProcessTrayRawInput(IntPtr rawInput) {
      uint headerSize = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));
      uint dataSize = 0;
      if (GetRawInputData(rawInput, RID_INPUT, null, ref dataSize, headerSize) != 0 ||
          dataSize < headerSize + 8) {
        return;
      }

      if (_trayRawInputBuffer.Length < dataSize) {
        _trayRawInputBuffer = new byte[(int)dataSize];
      }
      var data = _trayRawInputBuffer;
      if (GetRawInputData(rawInput, RID_INPUT, data, ref dataSize, headerSize) != dataSize) {
        return;
      }
      if (Marshal.ReadInt32(data, 0) != 0) return; // RIM_TYPEMOUSE

      // RAWMOUSE.usButtonFlags/usButtonData 位于鼠标数据偏移 4/6，兼容 x86/x64。
      int buttonFlagsOffset = (int)headerSize + 4;
      ushort buttonFlags = (ushort)Marshal.ReadInt16(data, buttonFlagsOffset);
      if ((buttonFlags & RI_MOUSE_WHEEL) == 0) return;

      short delta = Marshal.ReadInt16(data, buttonFlagsOffset + 2);
      if (delta != 0) {
        HandleTrayRawMouseWheel(delta);
      }
    }

    static void HandleTrayRawMouseWheel(short delta) {
      if (!GetCursorPos(out Point cursorPosition)) return;
      Rectangle iconRect = GetTrayIconRect();
      if (iconRect.IsEmpty || !iconRect.Contains(cursorPosition)) {
        _trayWheelDelta = 0;
        return;
      }

      // 高精度滚轮可能每次仅报告小于 120 的增量，累计后再切换预设。
      _trayWheelDelta += delta;
      int steps = _trayWheelDelta / WheelDelta;
      if (steps == 0) return;
      _trayWheelDelta -= steps * WheelDelta;

      bool scrollUp = steps > 0;
      int stepCount = Math.Abs(steps);
      for (int i = 0; i < stepCount; i++) {
        _trayScrollInvokeTarget?.BeginInvoke(new Action(() => CyclePresetByScroll(scrollUp)));
      }
    }

    // scrollUp=true 向上滚（候选列表向前）；false 向下滚（向后）
    static void CyclePresetByScroll(bool scrollUp) {
      // 右键菜单打开时不切换，避免误操作
      if (trayIcon?.ContextMenuStrip != null && trayIcon.ContextMenuStrip.Visible) return;

      var candidates = GetOmenKeyPresetCandidateKeys();
      if (candidates.Count == 0) return;

      int idx = candidates.IndexOf(currentPreset);
      if (idx < 0) idx = 0;
      int next = scrollUp
          ? (idx - 1 + candidates.Count) % candidates.Count
          : (idx + 1) % candidates.Count;
      string targetPreset = candidates[next];
      if (targetPreset != currentPreset) {
        applyPresetLogic(targetPreset);
      } else {
        UpdateTrayIconText();
      }
    }

    static void TrayIcon_MouseClick(object sender, MouseEventArgs e) {
      if (e.Button == MouseButtons.Left) {
        ToggleFloatingBar();
      }
    }

    static bool CheckCustomIcon() {
      string currentPath = AppDomain.CurrentDomain.BaseDirectory;
      string iconPath = Path.Combine(currentPath, "custom.ico");
      // 检查图标文件是否存在
      if (File.Exists(iconPath)) {
        return true;
      } else {
        MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.NoCustomIcon, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
      }
    }

    static void SetCustomIcon() {
      string currentPath = AppDomain.CurrentDomain.BaseDirectory;
      string iconPath = Path.Combine(currentPath, "custom.ico");
      // 检查图标文件是否存在
      if (File.Exists(iconPath)) {
        trayIcon.Icon = new Icon(iconPath);
      } else {
        MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.NoCustomIcon, Strings.Hint, MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }
    }

    // 根据当前监控状态决定动态图标显示内容：
    // CPU监控开 → CPU温度；CPU关GPU开 → GPU温度；均关 → 原版图标（不改 customIcon 设置）
    static Icon dynamicIcon;
    static int dynamicTemperature;
    static void UpdateDynamicIcon() {
      if (customIcon != "dynamic") return;
      if (trayIcon?.ContextMenuStrip != null && trayIcon.ContextMenuStrip.Visible) return;
      if (monitorCPU && cpuTempReady) {
        GenerateDynamicIcon((int)CPUTemp);
      } else if (monitorGPU && gpuTempReady) {
        GenerateDynamicIcon((int)GPUTemp);
      } else {
        trayIcon.Icon = Properties.Resources.smallfan;
      }
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    extern static bool DestroyIcon(IntPtr handle);
    static void GenerateDynamicIcon(int number) {
      if (number == dynamicTemperature && dynamicIcon != null && ReferenceEquals(trayIcon.Icon, dynamicIcon)) return;
      // 获取系统推荐的图标尺寸（已适配 DPI）
      Size iconSize = SystemInformation.IconSize;
      int width = iconSize.Width * 2;
      int height = iconSize.Height * 2;

      using (Bitmap bitmap = new Bitmap(width, height)) {
        using (Graphics graphics = Graphics.FromImage(bitmap)) {
          graphics.Clear(Color.Transparent);
          graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

          string text = number.ToString("00");

          using (Font font = new Font("Arial", 45.5f, FontStyle.Bold)) {
            // 测量文本大小
            SizeF textSize = graphics.MeasureString(text, font);

            // 计算居中位置
            float x = (width - textSize.Width) / 2;
            float y = (height - textSize.Height) / 8;

            // 绘制文本
            graphics.DrawString(text, font, Brushes.Tan, x, y);
          }

          // 转换为图标
          IntPtr hIcon = bitmap.GetHicon();
          // FromHandle borrows the native handle. The tray must own a valid copy.
          try {
            using (var borrowed = Icon.FromHandle(hIcon)) {
              var previous = dynamicIcon;
              trayIcon.Icon = dynamicIcon = (Icon)borrowed.Clone();
              dynamicTemperature = number;
              previous?.Dispose();
            }
          } finally { DestroyIcon(hIcon); }
        }
      }
    }


    // 状态栏定时更新任务与硬件查询
    static int updatingTooltip;
    static int displayPending;
    static volatile bool exiting;

    // A busy UI needs only the latest readings, even with 250 ms monitoring enabled.
    static void QueueMonitorDisplay() {
      if (exiting || uiContext == null || Interlocked.Exchange(ref displayPending, 1) != 0) return;
      uiContext.Post(_ => {
        try {
          if (exiting) return;
          UpdateTrayIconText();
          UpdateFloatingText();
          UpdateDynamicIcon();
        } catch (Exception ex) { Logger.Error("Monitor display: " + ex.Message); }
        finally { Interlocked.Exchange(ref displayPending, 0); }
      }, null);
    }

    static void UpdateTooltip() {
      if (exiting || uiContext == null || Interlocked.Exchange(ref updatingTooltip, 1) != 0) return;
      try { UpdateTooltipCore(); }
      finally { Interlocked.Exchange(ref updatingTooltip, 0); }
    }

    static void UpdateTooltipCore() {
      ExpireReadings(powerClock.ElapsedMilliseconds);

      if (monitorFan) {
        var readings = GetFanLevel();
        lock (fanSpeedNow) {
          for (int i = 0; i < fanSpeedNow.Count; i++) fanSpeedNow[i] = readings[i];
        }
      }

      QueueMonitorDisplay();
      SyncDataToTxt();
      if (isSysInfoMenuOpen) {
        int irTemp = GetSensorTemperature(0);
        int ambientTemp = GetSensorTemperature(1);
        int pchTemp = GetSensorTemperature(2);
        int vrTemp = GetSensorTemperature(3);
        uiContext.Post(_ => {
          if (exiting || !isSysInfoMenuOpen) return;
          if (irSensorMenu != null) irSensorMenu.Text = $"{Strings.SysIRSensor}: {FormatSensorTemperature(irTemp)}";
          if (ambientSensorMenu != null) ambientSensorMenu.Text = $"{Strings.SysAmbient}: {FormatSensorTemperature(ambientTemp)}";
          if (pchSensorMenu != null) pchSensorMenu.Text = $"{Strings.SysPCH}: {FormatSensorTemperature(pchTemp)}";
          if (vrSensorMenu != null) vrSensorMenu.Text = $"{Strings.SysVR}: {FormatSensorTemperature(vrTemp)}";
        }, null);
      }
    }

    static void SyncDataToTxt() {
      if (dataLocalize != "on") return;
      System.Threading.Tasks.Task.Run(() => {
        try {
          // 获取程序根目录
          string basePath = AppDomain.CurrentDomain.BaseDirectory;

          // 将浮点数转换为整数并转换为文本
          string cpuText = ((int)Math.Round(CPUTemp)).ToString();
          string gpuText = ((int)Math.Round(GPUTemp)).ToString();
          string fanText;
          // brief lock to avoid potential race on the list
          lock (fanSpeedNow) {
            fanText = ((fanSpeedNow[0] + fanSpeedNow[1]) * 50).ToString();
          }

          // 仅当与上次内存中保存的值不同时才写入磁盘，避免不必要的 I/O
          try {
            if (lastCpuText == null || lastCpuText != cpuText) {
              File.WriteAllText(Path.Combine(basePath, "cpu_temp.txt"), cpuText);
              lastCpuText = cpuText;
            }
          } catch (Exception ex) {
            Logger.Error($"Sync error when writing cpu_temp.txt: {ex.Message}");
          }

          try {
            if (lastGpuText == null || lastGpuText != gpuText) {
              File.WriteAllText(Path.Combine(basePath, "gpu_temp.txt"), gpuText);
              lastGpuText = gpuText;
            }
          } catch (Exception ex) {
            Logger.Error($"Sync error when writing gpu_temp.txt: {ex.Message}");
          }

          try {
            if (lastFanText == null || lastFanText != fanText) {
              File.WriteAllText(Path.Combine(basePath, "fan_rpm.txt"), fanText);
              lastFanText = fanText;
            }
          } catch (Exception ex) {
            Logger.Error($"Sync error when writing fan_rpm.txt: {ex.Message}");
          }

        } catch (Exception ex) {
          // 忽略文件被占用的偶发错误，或者在这里记录日志
          Logger.Error("Sync error: " + ex.Message);
        }
      });
    }

    // 用于风扇查表的平滑温度（受高中低档影响）
    static float smoothedCPUTemp = 50f;
    static float smoothedGPUTemp = 40f;

    /// <summary>按“风扇响应速度”设置升温/降温平滑系数（降温始终比升温慢）。</summary>
    static void SetFanResponseCoeffs(string sensitivity) {
      switch (sensitivity) {
        case "realtime": respondSpeed = 0.5f; respondSpeedDown = 0.15f; break;
        case "high": respondSpeed = 0.25f; respondSpeedDown = 0.10f; break;
        case "medium": respondSpeed = 0.10f; respondSpeedDown = 0.06f; break;
        default: respondSpeed = 0.05f; respondSpeedDown = 0.04f; break;
      }
    }

    // 根据 floatingBarScreen 获取目标显示器，找不到时回退主屏幕
    static Screen GetFloatingScreen() {
      if (!string.IsNullOrEmpty(floatingBarScreen)) {
        foreach (var s in Screen.AllScreens) {
          if (s.DeviceName == floatingBarScreen) return s;
        }
      }
      return Screen.PrimaryScreen;
    }

    static readonly object _floatingLock = new object();

    // 显示浮窗
    static void ShowFloatingForm() {
      lock (_floatingLock) {
        if (floatingForm == null || floatingForm.IsDisposed) {
          Point? customPos = (floatingBarLoc == "custom" && floatingPosX >= 0 && floatingPosY >= 0)
            ? new Point(floatingPosX, floatingPosY) : (Point?)null;
          floatingForm = new FloatingForm(monitorText(), textSize, floatingBarLoc,
            GetFloatingScreen(), floatingAltDrag, customPos, OnFloatingPositionChanged);
          floatingForm.Show();
        } else {
          floatingForm.BringToFront();
        }
      }
    }

    // 浮窗拖动结束：记录自定义坐标并持久化，同时把位置状态切到 custom
    static void OnFloatingPositionChanged(Point pos) {
      floatingPosX = pos.X;
      floatingPosY = pos.Y;
      floatingBarLoc = "custom";
      SaveConfig("FloatingPos");
      // 同步菜单勾选（自定义不属于 left/right，两个锚点都不勾选）；不重建菜单以免打断拖动
      try { UpdateCheckedState("floatingBarLocGroup", null); } catch { }
    }

    // 关闭浮窗
    static void CloseFloatingForm() {
      lock (_floatingLock) {
        if (floatingForm != null && !floatingForm.IsDisposed) {
          floatingForm.Close();
          floatingForm.Dispose();
          floatingForm = null;
        }
      }
    }

    // 更新浮窗的文字内容
    static void UpdateFloatingText() {
      lock (_floatingLock) {
        if (floatingForm == null || floatingForm.IsDisposed) return;
        if (!floatingForm.TopMost) floatingForm.TopMost = true;
        floatingForm.SetText(monitorText(), textSize, floatingBarLoc, GetFloatingScreen());
      }
    }

    //生成监控信息
    static string monitorText() {
      string str = "";
      if (monitorCPU && (showCPUTemp || showCPUPower || showCPUFrequency)) {
        if (cpuTempReady || CPUPower > 0 || CPUFrequency > 0) {
          var cpuParts = new List<string>();
          if (showCPUTemp && cpuTempReady) cpuParts.Add($"{CPUTemp:F1}°C");
          if (showCPUPower && CPUPower > 0) cpuParts.Add($"{CPUPower:F1}W");
          if (showCPUFrequency && CPUFrequency > 0) cpuParts.Add($"{CPUFrequency / 1000f:F1}GHz");
          if (cpuParts.Count > 0) str += $"CPU: {string.Join(", ", cpuParts)}";
          else if (pawnIOState == "RUNNING") str += $"CPU: {Strings.MonitorPrepareLabel}";
        } else {
          if (pawnIOState == "RUNNING")
            str += $"CPU: {Strings.MonitorPrepareLabel}";
          else if (pawnIOState.Length > 0)
            str += $"CPU: PawnIO {pawnIOState}";
        }
      }
      if (monitorGPU && (showGPUTemp || showGPUPower || showGPUFrequency)) {
        if (str.Length > 0) str += "\n";
        if (pawnIOState == "RUNNING" && !gpuTempReady) {
          if (rawPowerGPU < 0)
            str += $"GPU: {Strings.GpuPoweredOff}";
          else
            str += $"GPU: {Strings.MonitorPrepareLabel}";
        }
        else if (pawnIOState.Length > 0)
        {
          var gpuParts = new List<string>();
          if (showGPUTemp && gpuTempReady) gpuParts.Add($"{GPUTemp:F1}°C");
          if (showGPUPower) gpuParts.Add($"{GPUPower:F1}W");
          if (showGPUFrequency && GPUFrequency > 0) gpuParts.Add($"{GPUFrequency:F0}MHz");
          if (gpuParts.Count > 0) str += $"GPU: {string.Join(", ", gpuParts)}";
          else if (pawnIOState == "RUNNING") str += $"GPU: {Strings.MonitorPrepareLabel}";
        }
      }
      if (monitorFan) {
        if (str.Length > 0) str += "\n";
        if (Is3FanNb)
          str += $"Fan:  {fanSpeedNow[0] * 100}, {fanSpeedNow[1] * 100}, {fanSpeedNow[2] * 100}";
        else
          str += $"Fan:  {fanSpeedNow[0] * 100}, {fanSpeedNow[1] * 100}";
      }
      if (str.Length == 0) str = Strings.MonitorClosed;
      return str;
    }

    static void RefreshMonitorDisplay() {
      UpdateTrayIconText();
      if (floatingForm != null) {
        floatingForm.SetText(monitorText(), textSize, floatingBarLoc, GetFloatingScreen());
      }
    }

    static string GetPresetDisplayName(string presetKey) {
      switch (presetKey) {
        case "PresetExtreme": return Strings.PresetExtreme;
        case "PresetGpuPriority": return Strings.PresetGpuPriority;
        case "PresetLightUse": return Strings.PresetLightUse;
        case "PresetPowerSave": return Strings.PresetPowerSave;
        case "PresetBalanced": return Strings.PresetBalanced;
        case "PresetPerformance": return Strings.PresetPerformance;
        case "PresetCustom1": return presetCustom1Name;
        case "PresetCustom2": return presetCustom2Name;
        case "PresetCustom3": return presetCustom3Name;
        case "PresetCustom4": return presetCustom4Name;
        case "PresetCustom5": return presetCustom5Name;
        case "PresetCustom6": return presetCustom6Name;
        default: return presetKey;
      }
    }

    /// <summary>
    /// 内置预设的提示文案，集中映射，供托盘菜单与 GUI 页面共用。
    /// </summary>
    static string GetPresetTooltip(string presetKey) {
      switch (presetKey) {
        case "PresetExtreme": return Strings.PresetExtremeTooltip;
        case "PresetGpuPriority": return Strings.PresetGpuPriorityTooltip;
        case "PresetLightUse": return Strings.PresetLightUseTooltip;
        case "PresetPowerSave": return Strings.PresetPowerSaveTooltip;
        case "PresetBalanced": return Strings.PresetBalancedTooltip;
        case "PresetPerformance": return Strings.PresetPerformanceTooltip;
        default: return "";
      }
    }

    static string GetCurrentPresetDisplayName() {
      return GetPresetDisplayName(currentPreset);
    }

    const int NotifyIconTextLimit = 63;

    static List<string> BuildTrayMonitorLines() {
      var lines = new List<string>();

      if (monitorCPU && (showCPUTemp || showCPUPower || showCPUFrequency)) {
        if (cpuTempReady || CPUPower > 0 || CPUFrequency > 0) {
          var cpuParts = new List<string>();
          if (showCPUTemp && cpuTempReady) cpuParts.Add($"{CPUTemp:F0}°C");
          if (showCPUPower && CPUPower > 0) cpuParts.Add($"{CPUPower:F0}W");
          if (showCPUFrequency && CPUFrequency > 0) cpuParts.Add($"{CPUFrequency / 1000f:F1}G");
          if (cpuParts.Count > 0) lines.Add($"CPU {string.Join(" ", cpuParts)}");
          else if (pawnIOState == "RUNNING") lines.Add($"CPU {Strings.MonitorPrepareLabel}");
        } else if (pawnIOState == "RUNNING") {
          lines.Add($"CPU {Strings.MonitorPrepareLabel}");
        } else if (pawnIOState.Length > 0) {
          lines.Add($"CPU PawnIO {pawnIOState}");
        }
      }

      if (monitorGPU && (showGPUTemp || showGPUPower || showGPUFrequency)) {
        if (pawnIOState == "RUNNING" && !gpuTempReady) {
          lines.Add(rawPowerGPU < 0
            ? $"GPU {Strings.GpuPoweredOff}"
            : $"GPU {Strings.MonitorPrepareLabel}");
        } else if (pawnIOState.Length > 0) {
          var gpuParts = new List<string>();
          if (showGPUTemp && gpuTempReady) gpuParts.Add($"{GPUTemp:F0}°C");
          if (showGPUPower) gpuParts.Add($"{GPUPower:F0}W");
          if (showGPUFrequency && GPUFrequency > 0) gpuParts.Add($"{GPUFrequency / 1000f:F1}G");
          if (gpuParts.Count > 0) lines.Add($"GPU {string.Join(" ", gpuParts)}");
          else if (pawnIOState == "RUNNING") lines.Add($"GPU {Strings.MonitorPrepareLabel}");
        }
      }

      if (monitorFan) {
        int fanCount = Is3FanNb ? 3 : 2;
        var fanParts = new List<string>();
        for (int i = 0; i < fanCount; i++)
          fanParts.Add((fanSpeedNow[i] * 100).ToString(CultureInfo.CurrentCulture));
        lines.Add($"Fan {string.Join(" ", fanParts)}");
      }

      if (lines.Count == 0) lines.Add(Strings.MonitorClosed);
      return lines;
    }

    static string EllipsizeUnicode(string value, int maxLength) {
      if (string.IsNullOrEmpty(value) || value.Length <= maxLength) return value ?? "";
      if (maxLength <= 0) return "";
      if (maxLength == 1) return "…";

      int safeEnd = 0;
      int[] elementIndexes = StringInfo.ParseCombiningCharacters(value);
      for (int i = 0; i < elementIndexes.Length; i++) {
        int elementEnd = i + 1 < elementIndexes.Length ? elementIndexes[i + 1] : value.Length;
        if (elementEnd > maxLength - 1) break;
        safeEnd = elementEnd;
      }
      return value.Substring(0, safeEnd) + "…";
    }

    static string FormatTrayIconText(string activePresetLabel, string presetName,
        IList<string> monitorLines, int maxLength) {
      string monitor = string.Join("\n", monitorLines ?? new List<string>());
      if (monitor.Length > maxLength)
        return EllipsizeUnicode(monitor, maxLength);

      string presetLabel = activePresetLabel ?? "";
      string name = presetName ?? "";
      int firstLineMaxLength = maxLength - monitor.Length - 1;

      // 至少需要容纳标签和省略号；否则整行预设信息都省略。
      if (firstLineMaxLength < presetLabel.Length + 1)
        return monitor;

      string fullPresetLine = presetLabel + name;
      if (fullPresetLine.Length <= firstLineMaxLength)
        return fullPresetLine + "\n" + monitor;

      int availableNameLength = firstLineMaxLength - presetLabel.Length;
      string shortenedName = EllipsizeUnicode(name, availableNameLength);
      return presetLabel + shortenedName + "\n" + monitor;
    }

    static void UpdateTrayIconText() {
      if (trayIcon == null) return;

      string presetName = GetCurrentPresetDisplayName();
      string text = FormatTrayIconText(
        Strings.ActivePreset, presetName, BuildTrayMonitorLines(), NotifyIconTextLimit);

      // 最终防线：即使未来格式化逻辑发生变化，也不允许 NotifyIcon.Text 超限。
      text = EllipsizeUnicode(text, NotifyIconTextLimit);
      if (trayIcon.Text != text) trayIcon.Text = text;
    }

    static void Exit() {
      if (exiting) return;
      exiting = true;
      SystemEvents.PowerModeChanged -= OnPowerChange;
      tooltipUpdateTimer.Stop();
      smartPowerTimer?.Dispose();
      lock (powerGate) { powerTransitionDepth++; powerRevision++; }
      FinishDb(activeDb, false);
      StopFanAutoTimer();
      fanControlTimer.Dispose();
      _pipeCts?.Cancel();
      // 只释放 XTU WCF 连接，不再管理任何宿主进程。
      CpuVoltageService.Shutdown();
      if (OmenKeyActions.UsesPipe(omenKey)) {
        OmenKeyOff();
      }
      StopTrayRawInputListener(); // 注销 Raw Input 并停止监听线程

      //openComputer.Close();
      StopHardwareMonitor();
      trayIcon.Dispose();
      dynamicIcon?.Dispose();
      Application.Exit();
    }

    static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e) {
      Logger.Error($"CurrentDomain_UnhandledException: {e.ExceptionObject}");
      MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.CrashMessage);
    }

    static void Application_ThreadException(object sender, ThreadExceptionEventArgs e) {
      Logger.Error($"Application_ThreadException: {e.Exception}");
      MessageBox.Show(Application.OpenForms.OfType<HelpForm>().FirstOrDefault(), Strings.CrashMessage);
    }
  }
}
