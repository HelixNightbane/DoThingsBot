using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.Serialization.Json;
namespace DoThingsBot.Filter {
    public static class RelogRequestStore {
        public static readonly string FolderPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DoThingsBot", "Filter");
        // Include process start time so PID reuse cannot pick up old requests.
        public static readonly string ClientKey = Process.GetCurrentProcess().Id + "-" + Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
        private static readonly string RequestPath = Path.Combine(FolderPath, "Relog-" + ClientKey + ".json");
        public static void Save(RelogRequest request) {
            Directory.CreateDirectory(FolderPath);
            string temp = RequestPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var stream = File.Create(temp)) new DataContractJsonSerializer(typeof(RelogRequest)).WriteObject(stream, request);
                // Do not overwrite another pending request.
                File.Move(temp, RequestPath);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static RelogRequest Load() {
            try { using (var stream = File.OpenRead(RequestPath)) return (RelogRequest)new DataContractJsonSerializer(typeof(RelogRequest)).ReadObject(stream); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
        public static bool Exists() { return File.Exists(RequestPath); }
        public static void Clear() { File.Delete(RequestPath); }
    }
}
