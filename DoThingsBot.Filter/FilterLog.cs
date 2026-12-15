using System;
using System.IO;
namespace DoThingsBot.Filter {
    internal static class FilterLog {
        private static readonly object Sync = new object();
        public static void Write(string message) {
            try { lock(Sync) { Directory.CreateDirectory(RelogRequestStore.FolderPath); File.AppendAllText(Path.Combine(RelogRequestStore.FolderPath, "Filter-" + RelogRequestStore.ClientKey + ".log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine); } } catch { }
        }
    }
}
