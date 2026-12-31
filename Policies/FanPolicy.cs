using System;
using System.Collections.Generic;

namespace OmenSuperHub {
  // Publish the two curves together. The timer never observes a partially rebuilt map.
  internal sealed class FanCurves {
    internal readonly FanCurve Cpu, Gpu;
    internal FanCurves(FanCurve cpu, FanCurve gpu) { Cpu = cpu; Gpu = gpu; }
  }

  internal sealed class FanCurve {
    private readonly int[] _degrees, _rpm;

    internal FanCurve(IList<int> degrees, IList<int> rpm) {
      if (degrees.Count == 0 || degrees.Count != rpm.Count) throw new ArgumentException("Invalid fan curve");
      var sorted = new SortedList<int, int>(degrees.Count);
      for (int i = 0; i < degrees.Count; i++) sorted[degrees[i]] = rpm[i];
      _degrees = new int[sorted.Count];
      _rpm = new int[sorted.Count];
      sorted.Keys.CopyTo(_degrees, 0);
      sorted.Values.CopyTo(_rpm, 0);
    }

    internal int At(float temperature) {
      if (temperature <= 1 || float.IsNaN(temperature) || float.IsInfinity(temperature)) return -1;
      if (temperature <= _degrees[0]) return _rpm[0];
      for (int i = 1; i < _degrees.Length; i++) {
        if (temperature >= _degrees[i]) continue;
        return (int)(_rpm[i - 1] + (_rpm[i] - _rpm[i - 1]) * (temperature - _degrees[i - 1]) /
                     (_degrees[i] - _degrees[i - 1]));
      }
      return _rpm[_rpm.Length - 1];
    }
  }

  internal sealed class FanPolicy {
    private int _applied = -1, _drift, _floor;
    private float _average;

    internal void ResetLoad() { _floor = 0; _average = 0; }

    internal int MinimumRpm(float totalWatts, int thermalPercent, int maxRpm) {
      float total = Math.Max(0, totalWatts);
      _average = _average <= 0 ? total : total * 0.15f + _average * 0.85f;
      if (_average >= 150 || (_floor >= 100 && _average >= 136)) _floor = 100;
      else if (_average >= 120 || (_floor >= 80 && _average >= 108)) _floor = 80;
      else if (_average >= 90 || (_floor >= 60 && _average >= 80)) _floor = 60;
      else _floor = 0;
      return maxRpm * Math.Max(_floor, thermalPercent) / 100;
    }

    // One tick per second. A null result keeps the current EC setting unchanged.
    internal int? NextRpm(int target, int actual, bool hasFeedback, bool nearLimit) {
      if (target < 0) return null;
      target = Math.Min(25500, target / 100 * 100);
      if (_applied < 0) {
        if (!hasFeedback || actual <= 0) return target;
        _applied = actual;
      }
      int delta = target - _applied;
      if (Math.Abs(delta) < 100) {
        if (!hasFeedback || Math.Abs(actual - _applied) <= 200) _drift = 0;
        else if (++_drift >= 3) { _drift = 0; return _applied; }
        return null;
      }
      _drift = 0;
      return _applied + Math.Max(-100, Math.Min(nearLimit ? 800 : 300, delta));
    }

    internal void Applied(int rpm) { _applied = rpm; }
  }
}
