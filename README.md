<div align="center">
  <img src="./Resources/1.png" width="150" alt="OmenSuperHub Logo">
  <h1 align="center">OmenSuperHub-GUI</h1>
</div>

<div align="center">
  <a href="https://github.com/breadeding/OmenSuperHub/releases/latest"><img src="https://img.shields.io/github/release/breadeding/OmenSuperHub?label=upstream&logo=github&style=for-the-badge" alt="Upstream Release"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/stargazers"><img src="https://img.shields.io/github/stars/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub stars"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/forks"><img src="https://img.shields.io/github/forks/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub forks"></a>
  <div><br></div>

  **惠普暗影精灵笔记本第三方控制台 · 图形化控制中心分支**

  <a href="https://github.com/breadeding/OmenSuperHub">Forked from breadeding/OmenSuperHub</a>
  <div><br></div>

  简体中文 | [繁體中文](README.zh-TW.md) | [English](README.EN.md)
</div>

控制中心界面
=
本分支在原版 OmenSuperHub 的基础上新增了图形化控制中心：暗色主题、DPI 自适应、无边框窗口。原托盘菜单与全部原有功能保持不变，可以只用托盘菜单，也可以只用控制中心。

启动时默认打开控制中心。使用 `OmenSuperHub.exe --minimized` 可只启动托盘，再从右键菜单选择「打开控制中心」。

窗口内按 `Ctrl+1` 至 `Ctrl+7` 切换页面，`Ctrl+F1` 至 `Ctrl+F6` 应用内置预设，`Ctrl+F7` 至 `Ctrl+F12` 应用自定义预设。`Esc` 先退出最大化，再关闭窗口，程序继续驻留托盘。

* **概览**：CPU / GPU 温度、功率、频率指标卡与实时曲线，预设快捷切换，风扇转速，硬件信息

* **性能预设**：6 个内置（极致性能 / GPU优先 / 轻度使用 / 省电模式 / 均衡模式 / 性能模式）+ 6 个自定义预设，可应用、重命名，自定义预设显示参数摘要

* **风扇**：静音 / 降温 / 自定义曲线与曲线编辑，自动 / 最大 / 手动转速，响应速度，高温保护，反转除尘

* **性能控制**：CPU 功率、AC Load Line、CPU 降压、IccMax、TGP / PPAB / dState / TPP、GPU 核心与显存超频、频率限制、最大帧率、DB 版本、显卡模式

* **灯效**：键盘 / 灯条协议、亮度、分区颜色、动画效果、键盘灯效实时预览，逐键 RGB

* **设置**：语言、开机自启、托盘图标、数据本地化、硬件监控项、浮窗、Omen 键

* **关于**：设备信息、传感器读数、帮助入口

关于OmenSuperHub
=
本程序主要功能包括伪装 OGH (Omen Gaming Hub)、风扇控制、功率控制、DB 版本自动切换，Omen 键自定义以及温度/功率监控

OmenSuperHub 实现了惠普暗夜精灵（HP OMEN）系列的控制软件 OGH 的大多数有用功能，但不连接网络，且没有广告、壁纸等无用功能

* 使用前需确保已安装随附的 PawnIO 驱动，否则无法获取 CPU 数据

* 程序设计主要基于暗影精灵 9 Intel 笔记本（i9-13900HX + 4060），不保证能在所有平台正常运行

* 主要支持暗影精灵7及以后的机型，目前最新机型为 HyperX 暗影精灵 Max (2026)，不支持暗影精灵6及以前的机型

* 在不支持的机型上使用可能出现无法读取数据、蓝屏或其他后果

* 为了避免功能冲突，启动前应关闭`OmenCommandCenterBackground`进程或卸载 OGH

* 在任务栏可查看信息或右键菜单切换模式，不会因退出OGH而锁功耗

* 要长时间使用本程序替代OGH，请关闭OGH自启动并开启OSH自启

* 在右键菜单“关于OSH”中可查看更多说明

* 运行`OmenSuperHub清理脚本.bat`可清空OmenSuperHub的所有配置

链接
=
* **@GeographicCone**的 [OmenMon](https://github.com/OmenMon/OmenMon)

* **@GeographicCone**的 [OmenHwCtl](https://github.com/GeographicCone/OmenHwCtl)

这两个项目是本项目的主要灵感来源，作者不仅给出了交互命令，还给出了探索OGH交互的方法，可惜的是缺少对较新机型的支持且已经停止更新，可能无法脱离OGH运行。

本项目通过 [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 获取CPU和GPU数据。

本项目通过 [TaskScheduler](https://github.com/dahall/TaskScheduler) 创建任务计划程序实现自启功能。

从源码构建
=
1. 安装 .NET Framework 4.8 开发包（或 Visual Studio 2022）与 NuGet

2. 还原依赖：`nuget restore packages.config -PackagesDirectory packages`

3. 以 **x64** 平台编译 Release。`LibreHardwareMonitorLib` 必须使用 x64 平台，否则 CsWin32 不会生成 `SetupDi*` 绑定：

```powershell
dotnet build OmenSuperHub.csproj -c Release -p:Platform=x64
```

也可以直接用 Visual Studio 打开 `OmenSuperHub.sln`，选择 `Release|x64` 生成。`lib/System.Resources.Extensions.dll` 是 dotnet CLI 构建所需的引用，已随仓库提供。

**离线验证**：还原项目依赖后，在源码目录使用 Python 3 和 .NET SDK 运行以下命令。测试使用模拟硬件和注册表，保留现有运行版。

```powershell
python -X utf8 verify.py                    # 编译 Release x64，运行静态检查和离线测试
python -X utf8 verify.py --quick            # 只运行静态检查和离线测试，跳过主程序编译
python -X utf8 verify.py --rebuild --compare # 完整重建，与本地 Git 提交 67ed6ef 对比 GUI 性能
```

输出目录为 `Bin/x64/Release/`。对比测试测量仪表盘状态刷新和滑块提交次数。`--gui-report` 仅检查已有的同版本七页自检报告。主程序的 `--gui-selftest` 会初始化真实硬件并恢复配置，需单独在实机测试环境中运行。

同步上游更新
=
```bash
git remote add upstream https://github.com/breadeding/OmenSuperHub.git
git fetch upstream
git merge upstream/master
```

免责声明
=
本程序不属于HP或Omen，品牌名称仅供参考，本程序与硬件交互，可能具有潜在危险或破坏性，使用者自行承担使用本程序的所有后果。

<div><br></div>

<div align="center">

[![Star History Chart](https://api.star-history.com/svg?repos=breadeding/OmenSuperHub&type=Date)](https://www.star-history.com/#breadeding/OmenSuperHub&Date)

</div>
