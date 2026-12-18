using System;
using System.IO;
using System.Runtime.Serialization.Json;

namespace DoThingsBot.Filter
{
    public static class CharacterRosterStore
    {
        private static readonly string RosterPath =
            Path.Combine(
                RelogRequestStore.FolderPath,
                "Roster-" +
                RelogRequestStore.ClientKey +
                ".json");

        public static void Save(CharacterRoster roster)
        {
            Directory.CreateDirectory(
                RelogRequestStore.FolderPath);

            string tempPath = RosterPath + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                using (var stream = File.Create(tempPath))
                {
                    var serializer =
                        new DataContractJsonSerializer(
                            typeof(CharacterRoster));

                    serializer.WriteObject(stream, roster);
                }

                if (File.Exists(RosterPath))
                {
                    File.Replace(tempPath, RosterPath, null);
                }
                else
                {
                    File.Move(tempPath, RosterPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        public static CharacterRoster Load()
        {
            try
            {
                using (var stream = new FileStream(
                    RosterPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read | FileShare.Delete))
                {
                    var serializer =
                        new DataContractJsonSerializer(
                            typeof(CharacterRoster));

                    return (CharacterRoster)
                        serializer.ReadObject(stream);
                }
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        public static void Clear()
        {
            File.Delete(RosterPath);
        }
    }
}