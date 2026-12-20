using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Newtonsoft.Json;

namespace DoThingsBot.Accounts
{
    public static class AccountProfileStore
    {
        public static string ProfileDirectory =>
            Path.Combine(
                Util.GetDataDirectory(),
                "Accounts");

        internal static T WithLock<T>(Func<T> action)
        {
            using (var mutex = new Mutex(
                false,
                @"Local\DoThingsBot.AccountProfiles.v1"))
            {
                bool acquired = false;

                try
                {
                    try
                    {
                        acquired = mutex.WaitOne(
                            TimeSpan.FromSeconds(5));
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }

                    if (!acquired)
                    {
                        throw new TimeoutException(
                            "Account profile store is busy.");
                    }

                    return action();
                }
                finally
                {
                    if (acquired)
                        mutex.ReleaseMutex();
                }
            }
        }

        internal static List<AccountProfile> LoadAll()
        {
            Directory.CreateDirectory(ProfileDirectory);

            var profiles = new List<AccountProfile>();

            foreach (string path in Directory.GetFiles(
                ProfileDirectory, "*.json"))
            {
                var profile =
                    JsonConvert.DeserializeObject<AccountProfile>(
                        File.ReadAllText(path));

                if (profile == null ||
                    profile.AccountId == Guid.Empty ||
                    string.IsNullOrWhiteSpace(profile.Server) ||
                    profile.Characters == null)
                {
                    throw new InvalidDataException(
                        "Invalid account profile: " + path);
                }

                profiles.Add(profile);
            }

            return profiles;
        }

        internal static void Save(AccountProfile profile)
        {
            Directory.CreateDirectory(ProfileDirectory);

            string path = Path.Combine(
                ProfileDirectory,
                profile.AccountId.ToString("N") + ".json");

            string tempPath = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                File.WriteAllText(
                    tempPath,
                    JsonConvert.SerializeObject(
                        profile,
                        Formatting.Indented));

                if (File.Exists(path))
                    File.Replace(tempPath, path, null);
                else
                    File.Move(tempPath, path);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
    }
}