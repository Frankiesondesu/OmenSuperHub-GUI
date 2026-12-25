using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace OmenSuperHub.Gui {
  /// <summary>GUI 内选项的说明文字：鼠标悬停在选项上时以气泡显示。</summary>
  internal static class GuiHelp {
    private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
      // ── 性能控制 ──
      { "限制 CPU 功率", "打开后按滑块数值限制 CPU 功耗（PL1/PL2）。Intel 机型优先通过 XTU 写入，失败才回退 BIOS。" },
      { "智能功耗", "按官方规则动态收紧 CPU 功耗：整机功率−显卡功耗、游戏档上限、PCH/VR 过热回退；高功耗或高温时同时抬高风扇转速。" },
      { "PL4", "CPU 瞬时峰值功耗上限（PL4），0 表示不设置。设得过高瞬时功耗会冲得更高。" },
      { "AC Load line", "调整 CPU 供电负载线（AC Loadline）。数值越小降压越激进，可能不稳，不确定就别动。" },
      { "Core", "CPU 核心电压偏移（降压）。负值越大越凉，但过低会蓝屏；需要 XTU 或 BIOS 支持。" },
      { "Cache", "缓存/环形总线电压偏移（降压），仅 XTU 路径支持。" },
      { "IccMax", "CPU 最大电流上限。官方默认偏保守，适当拉高可减少降频但更热。" },
      { "Tgp", "显卡基础功耗上限开关，关闭会降低显卡最大功耗。" },
      { "Ppab", "动态加速开关（PPAB/DB）：CPU 功耗低于阈值时把多余功耗分给显卡。" },
      { "功耗状态", "显卡功耗状态：正常或低功耗。低功耗更省电但性能下降。" },
      { "限制 TPP", "设置 CPU+GPU 并发总功耗阈值（PPAB 增益点）。" },
      { "核心频率", "显卡核心频率偏移（超频）。" },
      { "显存频率", "显卡显存频率偏移（超频）。" },
      { "频率上限", "限制显卡最高运行频率（锁频），降低温度和噪音。" },
      { "帧率上限", "限制游戏最高帧率，省电降温。" },
      { "DB", "解锁动态加速（Dynamic Boost）功耗限制。" },
      { "显卡模式", "切换核显/独显工作模式（Optimus / Discrete / UMA / Hybrid），部分模式需要重启。" },

      // ── 风扇 ──
      { "均衡", "自动风扇使用的均衡温度-转速曲线。" },
      { "清凉", "自动风扇使用的偏降温曲线，转速更高但更凉。" },
      { "静音", "自动风扇使用的偏安静曲线，转速更低但更热。" },
      { "自定义", "使用你自己编辑的温度-转速曲线。" },
      { "风扇控制", "自动按曲线调速，或手动指定固定转速 / 最大转速。" },
      { "响应速度", "风扇对温度变化的跟随快慢，越灵敏转速变化越快。" },
      { "自动保护", "温度接近上限且风扇处于固定转速时，自动切回自动风扇并降温。" },
      { "除尘", "风扇反转除尘，运行期间风扇会高速反转。" },

      // ── 灯效 ──
      { "WMI 协议", "灯光控制协议，默认 Dojo 四分区；只有控制无效时才尝试四分区旧协议。" },
      { "亮度", "键盘灯亮度。Dojo 下亮度会随当前颜色/动画一起发送。" },
      { "静态颜色", "设置键盘静态颜色，点色块可选预设色或自定义。" },
      { "全局颜色", "一次把四个分区设成同一种颜色。" },
      { "效果", "选择动画效果（色彩循环、呼吸、波浪等）。" },
      { "速度", "动画播放速度（慢/中/快）。" },
      { "方向", "动画流动方向。" },
      { "主题", "动画配色主题，自定义主题使用上面的静态颜色。" },

      // ── 设置 ──
      { "语言", "界面显示语言。" },
      { "开机自启", "登录 Windows 后自动启动 OSH。" },
      { "托盘图标", "托盘图标样式：原始、自定义或动态。" },
      { "数据本地化", "把配置另存到程序目录的文本文件，便于备份。" },
      { "硬件监控", "开启后读取 CPU/GPU 的温度、功耗、频率。" },
      { "监控 CPU", "是否监控 CPU 温度/功耗/频率。" },
      { "监控 GPU", "是否监控显卡温度/功耗/频率。" },
      { "监控风扇", "是否监控风扇转速。" },
      { "刷新", "监控刷新间隔：高=250ms 更灵敏但更耗电，低=1000ms。" },
      { "温度显示", "平滑=防抖后的温度，原始=传感器瞬时值。" },
      { "显示项", "选择浮窗里显示哪些指标。" },
      { "悬浮窗", "开关硬件监控浮窗（任务栏上方的小条）。" },
      { "大小", "浮窗字号大小。" },
      { "位置", "浮窗靠左还是靠右显示。" },
      { "屏幕", "浮窗显示在哪一块屏幕上。" },
      { "Alt", "开启后需要按住 Alt 才能拖动浮窗，防止误触。" },
      { "Omen 键", "按 OMEN 键时执行的动作：切换浮窗、切换预设、启动程序等。" },
      { "可切换的预设", "允许用 OMEN 键或托盘滚动切换的预设。" },
      { "CPU 温度", "是否在浮窗显示 CPU 温度。" },
      { "CPU 功耗", "是否在浮窗显示 CPU 功耗。" },
      { "CPU0 频率", "是否在浮窗显示 CPU 频率。" },
      { "GPU 温度", "是否在浮窗显示显卡温度。" },
      { "GPU 功耗", "是否在浮窗显示显卡功耗。" },
      { "GPU 频率", "是否在浮窗显示显卡频率。" },

      // ── 预设 ──
      { "应用", "立即应用这个预设到硬件。" },
      { "重命名", "给自定义预设改名。" },
    };

    private static readonly List<ToolTip> Tips = new List<ToolTip>();

    public static string Lookup(string key) {
      if (string.IsNullOrWhiteSpace(key)) return null;
      string k = key.Trim();
      string v;
      if (Map.TryGetValue(k, out v)) return v;
      // 包含匹配：取最长的匹配键，避免「CPU 温度」误匹配到别的项
      string best = null;
      int bestLen = 0;
      foreach (var kv in Map) {
        if (kv.Key.Length <= bestLen) continue;
        if (k.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0 || kv.Key.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) {
          best = kv.Value;
          bestLen = kv.Key.Length;
        }
      }
      return best;
    }

    public static void Attach(Control root) {
      var tip = new ToolTip {
        AutoPopDelay = 20000,
        InitialDelay = 350,
        ReshowDelay = 100,
        ShowAlways = true,
        BackColor = Theme.Card,
        ForeColor = Theme.Text
      };
      Tips.Add(tip);
      AttachRecursive(root, tip);
    }

    private static void AttachRecursive(Control parent, ToolTip tip) {
      foreach (Control c in parent.Controls) {
        if (c is CanvasControl) {
          string text = DescribeControl(c);
          if (!string.IsNullOrEmpty(text)) tip.SetToolTip(c, text);
        }
        if (c.HasChildren) AttachRecursive(c, tip);
      }
    }

    private static bool IsInteractive(Control c) {
      return c is ToggleSwitch || c is ModernSlider || c is SegmentedControl || c is ModernButton || c is ColorSwatch;
    }

    private static string DescribeControl(Control c) {
      if (!IsInteractive(c)) return null;
      var cc = c as CanvasControl;
      if (cc != null && !string.IsNullOrEmpty(cc.Help)) return cc.Help;

      // ToggleSwitch / ModernButton 自带文字，直接用
      string own = c.Text;
      string desc = Lookup(own);
      if (desc != null) return desc;

      // 其余控件找同一父容器里最靠近的标签
      string label = FindNearestLabel(c);
      desc = Lookup(label);
      if (desc != null) return desc;

      // 兜底：用标签文字 + 控件类型给出操作提示
      if (!string.IsNullOrEmpty(label)) {
        if (c is ToggleSwitch) return label + "：点击切换开 / 关";
        if (c is ModernSlider) return label + "：拖动调整数值";
        if (c is SegmentedControl) return label + "：点击选择其中一项";
        if (c is ColorSwatch) return label + "：点击选择颜色";
        if (c is ModernButton) return label + "：点击执行";
      }
      if (c is ToggleSwitch) return "点击切换开 / 关";
      if (c is ModernSlider) return "拖动调整数值";
      if (c is SegmentedControl) return "点击选择其中一项";
      if (c is ColorSwatch) return "点击选择颜色";
      return null;
    }

    private static string FindNearestLabel(Control c) {
      Control parent = c.Parent;
      if (parent == null) return null;
      Label best = null;
      double bestDist = double.MaxValue;
      foreach (Control s in parent.Controls) {
        var lbl = s as Label;
        if (lbl == null || !lbl.Visible) continue;
        if (string.IsNullOrWhiteSpace(lbl.Text)) continue;
        if (lbl.Name != null && lbl.Name.StartsWith("lbl") && lbl.Name.ToLowerInvariant().Contains("hint")) continue;
        // 标签应位于控件左侧或上方附近
        int dx = c.Left - lbl.Right;
        int dy = c.Top - lbl.Bottom;
        double dist;
        if (Math.Abs(c.Top - lbl.Top) < 60 && dx >= -80) dist = Math.Max(0, Math.Abs(dy)) + Math.Max(0, -dx) * 0.5 + Math.Abs(c.Top - lbl.Top) * 0.5;
        else if (dy >= -10 && dy < 120) dist = dy + 30;
        else continue;
        if (dist < bestDist) { bestDist = dist; best = lbl; }
      }
      return best != null ? best.Text : null;
    }
  }
}
