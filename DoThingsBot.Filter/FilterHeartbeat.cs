using System;
using System.IO;
namespace DoThingsBot.Filter {
    public static class FilterHeartbeat {
        private static readonly string HeartbeatPath = Path.Combine(RelogRequestStore.FolderPath, "Heartbeat-" + RelogRequestStore.ClientKey + ".txt");
        public static void Write() { Directory.CreateDirectory(RelogRequestStore.FolderPath); File.WriteAllText(HeartbeatPath, DateTime.UtcNow.Ticks.ToString()); }
        public static bool IsAlive() { try { if (!File.Exists(HeartbeatPath)) return false; var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(HeartbeatPath); return age >= TimeSpan.Zero && age < TimeSpan.FromSeconds(10); } catch { return false; } }
        public static void Clear() { File.Delete(HeartbeatPath); }
    }
}
