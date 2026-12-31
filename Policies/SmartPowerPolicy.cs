using System;

namespace OmenSuperHub {
  // All durations are monotonic milliseconds. No registry, timers or hardware in this policy.
  internal sealed class SmartPowerPolicy {
    internal const int WriteIntervalMs = 30000;
    internal const int DeadBandWatts = 8;
    internal const int SensorIntervalMs = 5000;
    private long _nextWrite, _nextSample;
    private int _applied;
    private float _gpuAverage;
    private bool _gaming;
    private bool _pchHot, _vrHot, _ambientHot, _pchWarn, _vrWarn;

    internal static bool Allowed(string preset) {
      return preset == "PresetExtreme" || preset == "PresetPerformance";
    }

    internal static int ParseWatts(string text, int maximum, int minimum = 5) {
      if (text == "max") return Math.Min(254, maximum);
      int value;
      if (text == null || !text.EndsWith(" W", StringComparison.Ordinal) ||
          !int.TryParse(text.Substring(0, text.Length - 2), out value) || value < minimum || value > maximum) return 0;
      return value;
    }

    internal bool SampleDue(long now) { return now >= _nextSample; }

    internal void ResetLoad() {
      _gaming = false;
      _gpuAverage = 0;
      _nextSample = 0;
    }

    private static bool Alarm(bool previous, int reading, int enter, int exit) {
      if (enter <= 0) return false;
      if (reading <= 1) return previous; // A failed read must not clear a thermal alarm.
      if (exit <= 1 || exit >= enter) exit = enter - 5;
      return reading >= enter || (previous && reading > exit);
    }

    internal void Sample(long now, int pch, int vr, int ambient, int pchLimit, int pchReset,
                         int vrLimit, int vrReset, int ambientLimit) {
      _nextSample = now + SensorIntervalMs;
      _pchHot = Alarm(_pchHot, pch, pchLimit, pchReset);
      _vrHot = Alarm(_vrHot, vr, vrLimit, vrReset);
      _pchWarn = Alarm(_pchWarn, pch, pchLimit - 5, pchLimit - 12);
      _vrWarn = Alarm(_vrWarn, vr, vrLimit - 5, vrLimit - 12);
      _ambientHot = Alarm(_ambientHot, ambient, ambientLimit, ambientLimit - 5);
    }

    internal int ThermalFanPercent {
      get { return _pchHot || _vrHot || _ambientHot ? 100 : (_pchWarn || _vrWarn ? 80 : 0); }
    }

    internal int Target(int baseline, float gpuWatts, double adapter, double ratio, int gamingLimit,
                        int thermalLimit, int minimum) {
      if (baseline <= 0) return 0;
      float gpu = Math.Max(0, gpuWatts);
      _gpuAverage = _gpuAverage <= 0 ? gpu : gpu * 0.2f + _gpuAverage * 0.8f;
      if (_gpuAverage >= 35) _gaming = true;
      else if (_gpuAverage < 15) _gaming = false;

      int cap = baseline;
      if (adapter > 0 && _gpuAverage > 0) {
        double budget = adapter - _gpuAverage * (ratio > 0 ? ratio : 1.0);
        if (budget < cap) cap = (int)Math.Max(0, budget);
      }
      if (_gaming && gamingLimit > 0) cap = Math.Min(cap, gamingLimit);
      if ((_pchHot || _vrHot) && thermalLimit > 0) cap = Math.Min(cap, thermalLimit);
      return Math.Min(baseline, Math.Max(cap, minimum > 0 ? minimum : 10));
    }

    internal bool ShouldWrite(long now, int target, int thermalLimit = 0) {
      if (target <= 0 || target == _applied) return false;
      // Only crossing the thermal ceiling downwards can bypass the normal cooldown.
      if ((_pchHot || _vrHot) && thermalLimit > 0 && _applied > thermalLimit && target <= thermalLimit) return true;
      return now >= _nextWrite && (_applied == 0 || Math.Abs(target - _applied) >= DeadBandWatts);
    }

    // Record successful writes from every source, including preset changes and manual edits.
    internal void Applied(long now, int watts) {
      _applied = watts;
      _nextWrite = now + WriteIntervalMs;
    }
  }
}
