using Decal.Adapter;
using DoThingsBot.Chat;
using DoThingsBot.Filter;
using System;
namespace DoThingsBot.Lib {
    public static class LoginManager {
        public static void RequestLogin(string characterName, int delaySeconds = 0, string jobId = null) {
            if (!FilterHeartbeat.IsAlive()) throw new InvalidOperationException("DoThingsBot Filter is not running.");
            if (string.IsNullOrWhiteSpace(characterName)) throw new ArgumentException(nameof(characterName));
            if (delaySeconds < 0 || delaySeconds > 3600) throw new ArgumentOutOfRangeException(nameof(delaySeconds));
            if (RelogRequestStore.Exists()) throw new InvalidOperationException("A login request is already pending.");
            RelogRequestStore.Save(new RelogRequest { RequestId=Guid.NewGuid().ToString(), CharacterName=characterName.Trim(), CreatedAtUtc=DateTime.UtcNow, DelaySeconds=delaySeconds, JobId=jobId });
            Util.WriteToDebugLog("[LoginManager] Scheduled " + characterName + " delay=" + delaySeconds);
        }
        public static void RequestRelog(int delaySeconds=185, string jobId=null) { RequestLogin(Globals.Core.CharacterFilter.Name, delaySeconds, jobId); }
        public static void Relog(int delaySeconds=185, string jobId=null) { RequestRelog(delaySeconds, jobId); Logout(); }
        public static void SwitchCharacter(string characterName, int delaySeconds=0, string jobId=null) { RequestLogin(characterName, delaySeconds, jobId); Logout(); }
        private static void Logout() { try { Util.WriteToDebugLog("[LoginManager] Logging out."); CoreManager.Current.Actions.Logout();} catch { CancelPendingLogin(); throw; } }
        public static void CancelPendingLogin() { RelogRequestStore.Clear(); Util.WriteToDebugLog("[LoginManager] Cancelled login request."); }
        public static bool HasPendingLogin() { return RelogRequestStore.Exists(); }
    }
}
