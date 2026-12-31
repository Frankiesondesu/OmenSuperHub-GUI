<div align="center">
  <img src="./Resources/1.png" width="150" alt="OmenSuperHub Logo">
  <h1 align="center">OmenSuperHub-GUI</h1>
</div>

<div align="center">
  <a href="https://github.com/breadeding/OmenSuperHub/releases/latest"><img src="https://img.shields.io/github/release/breadeding/OmenSuperHub?label=upstream&logo=github&style=for-the-badge" alt="Upstream Release"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/stargazers"><img src="https://img.shields.io/github/stars/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub stars"></a>
  <a href="https://github.com/Frankiesondesu/OmenSuperHub-GUI/forks"><img src="https://img.shields.io/github/forks/Frankiesondesu/OmenSuperHub-GUI.svg?logo=github&style=for-the-badge" alt="GitHub forks"></a>
  <div><br></div>

  **惠普暗影精靈筆記型電腦第三方控制台 · 圖形化控制中心分支**

  <a href="https://github.com/breadeding/OmenSuperHub">Forked from breadeding/OmenSuperHub</a>
  <div><br></div>

  [简体中文](README.md) | 繁體中文 | [English](README.EN.md)
</div>

控制中心介面
=
本分支在原版 OmenSuperHub 的基礎上新增了圖形化控制中心：暗色主題、DPI 自適應、無邊框視窗。原系統匣選單與全部原有功能保持不變，可以只用系統匣選單，也可以只用控制中心。

啟動時預設開啟控制中心。使用 `OmenSuperHub.exe --minimized` 可只啟動系統匣，再從右鍵選單選擇「開啟控制中心」。

視窗內按 `Ctrl+1` 至 `Ctrl+7` 切換頁面，`Ctrl+F1` 至 `Ctrl+F6` 套用內建預設，`Ctrl+F7` 至 `Ctrl+F12` 套用自訂預設。`Esc` 先退出最大化，再關閉視窗，程式繼續駐留系統匣。

* **概覽**：CPU / GPU 溫度、功率、頻率指標卡與即時曲線，預設快速切換，風扇轉速，硬體資訊

* **效能預設**：6 個內建（極致性能 / GPU優先 / 輕度使用 / 省電模式 / 均衡模式 / 效能模式）+ 6 個自訂預設，可套用、重新命名，自訂預設顯示參數摘要

* **風扇**：安靜 / 降溫 / 自訂曲線與曲線編輯，自動 / 最大 / 手動轉速，響應速度，高溫保護，反轉除塵

* **效能控制**：CPU 功率、AC Load Line、CPU 降電壓、IccMax、TGP / PPAB / dState / TPP、GPU 核心與顯存超頻、頻率限制、最大幀率、DB 版本、顯示卡模式

* **燈效**：鍵盤 / 燈條協定、亮度、分區顏色、動畫效果、鍵盤燈效即時預覽，單鍵 RGB

* **設定**：語言、開機自啟、系統匣圖示、資料本地化、硬體監控項、浮窗、Omen 鍵

* **關於**：裝置資訊、感測器讀數、說明入口

關於 OmenSuperHub
=
本程式主要功能包括偽裝 OGH (Omen Gaming Hub)、風扇控制、功率控制、DB 版本自動切換、Omen 鍵自訂以及溫度/功率監控

OmenSuperHub 實作了惠普暗影精靈（HP OMEN）系列控制軟體 OGH 的大多數實用功能，但不連接網路，且沒有廣告、桌布等無用功能

* 使用前需確保已安裝隨附的 PawnIO 驅動，否則無法取得 CPU 數據

* 程式設計主要基於暗影精靈 9 Intel 筆記型電腦（i9-13900HX + 4060），不保證能在所有平台上正常運作

* 主要支援暗影精靈7及以後的機型，目前最新機型為 HyperX 暗影精靈 Max (2026)，不支援暗影精靈6及以前的機型

* 在不支援的機型上使用可能會出現無法讀取資料、藍屏或其他後果

* 為避免功能衝突，啟動前應關閉 `OmenCommandCenterBackground` 程序，或直接解除安裝 OGH

* 在系統匣可查看資訊或透過右鍵選單切換模式，不會因退出 OGH 而鎖住功耗

* 若要長期使用本程式取代 OGH，請關閉 OGH 自動啟動，並開啟 OSH 自動啟動

* 在右鍵選單的「關於 OSH」中可查看更多說明

* 執行`OmenSuperHub清理腳本.bat`可清空 OmenSuperHub 的所有設定

相關連結
=
* **@GeographicCone** 的 [OmenMon](https://github.com/OmenMon/OmenMon)

* **@GeographicCone** 的 [OmenHwCtl](https://github.com/GeographicCone/OmenHwCtl)

這兩個專案是本專案的主要靈感來源。作者不僅提供了互動指令，也展示了探索 OGH 互動的方法。可惜的是，它們缺乏對較新機型的支援且已停止更新，可能無法在沒有 OGH 的環境下執行。

本專案透過 [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 取得CPU和GPU資料。

本專案透過 [TaskScheduler](https://github.com/dahall/TaskScheduler) 建立任務規劃程式實現自啟動功能。

從原始碼建置
=
1. 安裝 .NET Framework 4.8 開發套件（或 Visual Studio 2022）與 NuGet

2. 還原相依套件：`nuget restore packages.config -PackagesDirectory packages`

3. 以 **x64** 平台編譯 Release。`LibreHardwareMonitorLib` 必須使用 x64 平台，否則 CsWin32 不會產生 `SetupDi*` 繫結：

```powershell
dotnet build OmenSuperHub.csproj -c Release -p:Platform=x64
```

也可以直接用 Visual Studio 開啟 `OmenSuperHub.sln`，選擇 `Release|x64` 建置。`lib/System.Resources.Extensions.dll` 是 dotnet CLI 建置所需的參照，已隨倉庫提供。

**離線驗證**：還原相依套件後，在原始碼目錄使用 Python 3 和 .NET SDK 執行 `python -X utf8 verify.py`。此命令會建置 Release x64，再以模擬硬體和登錄檔執行測試。`--quick` 略過主程式編譯，`--rebuild --compare` 完整重建並與本機 Git 提交 `67ed6ef` 比較儀表板更新及滑桿提交次數。

輸出目錄為 `Bin/x64/Release/`。`--gui-report` 僅檢查已有的同版本七頁自我測試報告。主程式的 `--gui-selftest` 會初始化真實硬體並還原設定，請在實機測試環境中另外執行。

同步上游更新
=
```bash
git remote add upstream https://github.com/breadeding/OmenSuperHub.git
git fetch upstream
git merge upstream/master
```

## 免責聲明

本程式不屬於 HP 或 Omen，品牌名稱僅供參考。本程式會與硬體直接互動，可能具有潛在危險或破壞性，使用者須自行承擔使用本程式的所有後果。

<div><br></div>

<div align="center">

[![Star History Chart](https://api.star-history.com/svg?repos=breadeding/OmenSuperHub&type=Date)](https://www.star-history.com/#breadeding/OmenSuperHub&Date)

</div>
