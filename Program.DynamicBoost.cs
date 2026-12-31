using System;
using System.Threading.Tasks;
using static OmenSuperHub.GpuAppManager;
using static OmenSuperHub.OmenHardware;

namespace OmenSuperHub {
  static partial class Program {
    const int DbSeconds = 10, DbMaxRetries = 5, DbCpuWatts = 20;
    static int DBVersion = 2;
    static volatile DbAttempt activeDb;

    // One operation owns the temporary power settings. Ignore results from a canceled operation.
    sealed class DbAttempt {
      internal readonly object DeviceGate = new object();
      internal readonly string InitialPower = cpuPower;
      internal long Deadline;
      internal int Remaining, Retries, RestoreWatts;
      internal bool Busy;

      internal void Start(long now, bool startup) {
        Remaining = DbSeconds + (startup ? 60 : 0);
        Deadline = now + Remaining * 1000;
      }
    }

    static string DbProgressText() {
      var db = activeDb;
      if (db == null) return "";
      return db.Retries == 0 ? Strings.UnavailableReasonTip(db.Remaining)
                            : Strings.UnavailableRetryTip(db.Remaining, db.Retries, DbMaxRetries);
    }

    static bool StartDbCountdown(bool startup) {
      if (activeDb != null || exiting || !powerOnline) return false;
      var db = new DbAttempt();
      lock (powerGate) {
        activeDb = db;
        powerRevision++;
      }
      try {
        if (!ChangeDBState(true)) throw new InvalidOperationException("DB controller unavailable");
        SetGpuPowerState(true, true);
        DBVersion = 1;
        db.Start(powerClock.ElapsedMilliseconds, startup);
        SetDbTimerEnabled(true);
        SyncDbMenu();
        return true;
      } catch (Exception ex) {
        Logger.Error("DB start: " + ex.Message);
        FinishDb(db, false, Strings.DbDriverChangeFailed);
        return false;
      }
    }

    // Only the WinForms timer calls this. Driver queries run off the UI thread.
    static async void QueueDbTick() {
      await AdvanceDbAsync(powerClock.ElapsedMilliseconds);
    }

    static bool ValidDbLimits(float[] limits) {
      return limits != null && limits.Length >= 2 && limits[0] > 0 && limits[1] > 0 &&
             !float.IsInfinity(limits[0]) && !float.IsInfinity(limits[1]);
    }

    static async Task AdvanceDbAsync(long now) {
      var db = activeDb;
      if (db == null || exiting || db.Busy) return;
      db.Busy = true;
      try {
        if (!powerOnline) { FinishDb(db, false, Strings.PleaseConnectAC); return; }
        // Stay at one second while the final driver readback is pending.
        int seconds = (int)Math.Max(0, (db.Deadline - now + 999) / 1000);
        if (seconds >= db.Remaining) return;
        db.Remaining = Math.Max(1, seconds);
        SyncDbMenu();

        if (seconds == 0 || (CPUPower > 0 && CPUPower < DbCpuWatts)) {
          float[] limits = await Task.Run(GetGpuPowerLimits);
          if (activeDb != db || exiting) return;
          if (!powerOnline) { FinishDb(db, false, Strings.PleaseConnectAC); return; }
          if (seconds == 0 && !ValidDbLimits(limits)) {
            FinishDb(db, false, Strings.DbPowerUnavailable);
            return;
          }
          if (seconds == 0 || (ValidDbLimits(limits) && Math.Abs(limits[1] - limits[0]) < 1f)) {
            await VerifyDbAsync(db);
            return;
          }
        }

        // Never impose a temporary limit when there is no configured limit to restore.
        if (seconds < DbSeconds && db.RestoreWatts == 0 && isCPUPowerControlSupported) {
          bool applied = true;
          lock (powerGate) {
            int watts = SmartPowerPolicy.ParseWatts(cpuPower, cpuPowerMaximum.Value);
            if (watts > DbCpuWatts) {
              db.RestoreWatts = watts;
              applied = WriteCpuPower(DbCpuWatts, "DB");
            }
          }
          if (!applied) FinishDb(db, false, Strings.DbCpuLimitFailed);
        }
      } catch (Exception ex) {
        Logger.Error("DB check: " + ex.Message);
        if (activeDb == db) FinishDb(db, false, Strings.DbDriverChangeFailed);
      } finally { db.Busy = false; }
    }

    static async Task VerifyDbAsync(DbAttempt db) {
      var limits = await Task.Run(() => {
        // A concurrent cancel must always re-enable the device *after* this command.
        lock (db.DeviceGate) {
          if (activeDb != db || exiting || !powerOnline) return null;
          if (!ChangeDBState(false)) throw new InvalidOperationException("DB state change failed");
        }
        return GetGpuPowerLimits();
      });
      if (activeDb != db || exiting) return;
      if (!powerOnline) { FinishDb(db, false, Strings.PleaseConnectAC); return; }
      if (!ValidDbLimits(limits)) { FinishDb(db, false, Strings.DbPowerUnavailable); return; }
      if (Math.Abs(limits[1] - limits[0]) <= 1f) {
        FinishDb(db, true, autoStart == "off" ? Strings.DbUnlockSuccessNoAutoStart : null);
      } else if (db.Retries >= DbMaxRetries) {
        FinishDb(db, false, CPUPower > DbCpuWatts + 10 ? Strings.DbUnlockCpuHighWarning : Strings.DbUnlockFailed(limits[0]));
      } else {
        if (!ChangeDBState(true)) throw new InvalidOperationException("DB retry failed");
        SetGpuPowerState(true, true);
        db.Retries++;
        db.Start(powerClock.ElapsedMilliseconds, false);
        SyncDbMenu();
      }
    }

    static void FinishDb(DbAttempt db, bool success, string warning = null) {
      if (db == null || db != activeDb) return;
      SetDbTimerEnabled(false);
      bool restoreFailed = false;
      lock (powerGate) {
        activeDb = null;
        powerRevision++;
        try {
          if (isCPUPowerControlSupported && (db.RestoreWatts > 0 || cpuPower != db.InitialPower)) {
            int watts = SmartPowerPolicy.ParseWatts(cpuPower, cpuPowerMaximum.Value);
            if (watts == 0) watts = db.RestoreWatts;
            if (watts > 0) restoreFailed = !WriteCpuPower(watts, "DB restore");
          }
        } catch (Exception ex) {
          Logger.Error("DB CPU restore: " + ex.Message);
          restoreFailed = true;
        }
      }
      DBVersion = success ? 1 : 2;
      if (!success) {
        try {
          lock (db.DeviceGate) {
            if (!ChangeDBState(true)) warning = Strings.DbDriverChangeFailed;
          }
        } catch (Exception ex) {
          Logger.Error("DB device restore: " + ex.Message);
          warning = Strings.DbDriverChangeFailed;
        }
      }
      try { SetGpuPowerState(tgpPower == "on", ppabPower == "on", dState == "normal" ? 1 : 2); }
      catch (Exception ex) {
        Logger.Error("DB GPU restore: " + ex.Message);
        restoreFailed = true;
      }
      if (exiting) return;
      SaveConfig("DBVersion");
      SyncDbMenu();
      AfterGuiChange(false);
      if (restoreFailed) warning = (warning == null ? "" : warning + Environment.NewLine) + Strings.DbPowerRestoreFailed;
      if (warning != null) ShowDbWarning(warning);
    }
  }
}
