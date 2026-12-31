using System.Globalization;

namespace OmenSuperHub {
  // The monitor process sends invariant numbers. A missing sensor must not invalidate its peers.
  internal readonly struct MonitorReading {
    internal readonly float CpuTemperature, GpuTemperature, CpuPower, GpuPower, CpuClock, GpuClock;
    internal readonly bool HasGpuPower;

    private MonitorReading(string[] fields) {
      CpuTemperature = Temperature(fields[0]);
      CpuPower = Read(fields[1], 1000);
      GpuTemperature = Temperature(fields[2]);
      GpuPower = Read(fields[3], 1000, -1);
      // Some NVIDIA drivers report 590 W for an idle GPU.
      if (GpuPower >= 590 && GpuPower < 590.1f) GpuPower = 0;
      HasGpuPower = fields[4] == "1" && GpuPower >= 0;
      CpuClock = fields.Length == 7 ? Read(fields[5], 20000) : 0;
      GpuClock = fields.Length == 7 && HasGpuPower ? Read(fields[6], 20000) : 0;
    }

    private static float Read(string text, float maximum, float missing = 0) {
      float value;
      return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
             value >= 0 && value <= maximum ? value : missing;
    }

    private static float Temperature(string text) {
      float value = Read(text, 150);
      return value > 1 ? value : 0;
    }

    internal static bool TryParse(string line, out MonitorReading reading) {
      reading = default;
      if (string.IsNullOrEmpty(line)) return false;
      var fields = line.Split(';');
      if (fields.Length != 5 && fields.Length != 7) return false;
      reading = new MonitorReading(fields);
      return true;
    }
  }
}
