using System;
using System.Windows.Media;
using Microsoft.Win32;
using static OmenSuperHub.OmenLighting;

namespace OmenSuperHub {
  static partial class Program {
    // Display fallback only. Starting the app must not change the physical lights.
    static int lightKbMode, lightKbSpeed = 1, lightKbDir, lightKbTheme;
    static byte lightKbBrightness = 100, lightKbEffect;
    static string lightKbColors = "";

    internal static void SaveLightingState() { SaveConfig("Lighting"); }

    private static void LoadLightingState(RegistryKey key) {
      lightKbMode = (int)key.GetValue("LightKbMode", 0);
      lightKbBrightness = (byte)Math.Max(0, Math.Min(100, (int)key.GetValue("LightKbBrightness", 100)));
      lightKbEffect = (byte)Math.Max(0, Math.Min(255, (int)key.GetValue("LightKbEffect", 0)));
      lightKbSpeed = (int)key.GetValue("LightKbSpeed", 1);
      lightKbDir = (int)key.GetValue("LightKbDir", 0);
      lightKbTheme = (int)key.GetValue("LightKbTheme", 0);
      lightKbColors = (string)key.GetValue("LightKbColors", "");
    }

    internal static Color[] ParseLightingColors(string raw) {
      if (string.IsNullOrEmpty(raw)) return DefaultStaticColors();
      string[] parts = raw.Split(';');
      if (parts.Length != 4) return DefaultStaticColors();
      var colors = new Color[4];
      for (int i = 0; i < colors.Length; i++) {
        string[] c = parts[i].Split(',');
        byte r, g, b;
        if (c.Length != 3 || !byte.TryParse(c[0], out r) || !byte.TryParse(c[1], out g) || !byte.TryParse(c[2], out b))
          return DefaultStaticColors();
        colors[i] = Color.FromRgb(r, g, b);
      }
      return colors;
    }

    internal static string FormatLightingColors(Color[] cols) {
      return string.Join(";", Array.ConvertAll(cols, c => $"{c.R},{c.G},{c.B}"));
    }
  }
}
