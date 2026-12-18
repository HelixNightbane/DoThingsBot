using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Decal.Adapter;
using Newtonsoft.Json;
using DoThingsBot.FSM;
using DoThingsBot.FSM.States;

namespace DoThingsBot.Lib
{
    public static class JobSuspensionManager
    {
        public class SuspendedJob
        {
            public string JobId;
            public string Owner;
            public string Character;
            public string Server;
            public string ResumeState;

            public int[] ItemIds;
            public int NextRareId;
            public int? RequestedFinalTink;

            public DateTime CreatedAtUtc;
            public DateTime ResumeAfterUtc;
        }

        private static string CheckpointPath
        {
            get
            {
                return Path.Combine(
                    Util.GetCharacterDataDirectory(),
                    "suspended-job.json");
            }
        }

        public static bool HasSuspendedJob()
        {
            return File.Exists(CheckpointPath);
        }

        public static bool OwnsAllItems(
            IEnumerable<int> itemIds)
        {
            var inventoryIds = new HashSet<int>();

            foreach (var item in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                inventoryIds.Add(item.Id);
            }

            return itemIds.All(id =>
                inventoryIds.Contains(id));
        }

        public static SuspendedJob Prepare(
            ItemBundle bundle,
            string resumeState,
            int delaySeconds,
            int nextRareId)
        {
            if (HasSuspendedJob())
                throw new InvalidOperationException(
                    "A suspended job already exists.");

            if (Globals.DoThingsBot.HasTradeOpen())
                throw new InvalidOperationException(
                    "Cannot suspend while trading.");

            if (LoginManager.HasPendingLogin())
                throw new InvalidOperationException(
                    "A login request is already pending.");

            if (!Filter.FilterHeartbeat.IsAlive())
                throw new InvalidOperationException(
                    "DTB Filter is not running.");

            var ids = bundle.GetItems().Distinct().ToArray();

            if (!OwnsAllItems(ids))
                throw new InvalidOperationException(
                    "Not all customer items are in inventory.");

            bundle.playerData.jobType = "tinker";

            bundle.TinkPlanApproved = false;

            bundle.SavePlayerData();

            // The active job should already be resumable.
            // Read it back rather than assuming Save succeeded.
            string path = Path.Combine(
                Util.GetResumablePlayersDataDirectory(),
                bundle.GetOwner() + ".json");

            if (!File.Exists(path))
                throw new IOException(
                    "Resumable player data was not saved.");

            var saved = JsonConvert.DeserializeObject<PlayerData>(
                File.ReadAllText(path));

            if (saved == null ||
                saved.jobType != "tinker" ||
                !new HashSet<int>(saved.itemIds).SetEquals(ids))
            {
                throw new IOException(
                    "Saved customer inventory does not match.");
            }

            var job = new SuspendedJob
            {
                JobId = Guid.NewGuid().ToString(),
                Owner = bundle.GetOwner(),
                Character = Globals.Core.CharacterFilter.Name,
                Server = Globals.Core.CharacterFilter.Server,
                ResumeState = resumeState,

                ItemIds = ids,
                NextRareId = nextRareId,
                RequestedFinalTink =
                    bundle.RequestedFinalTink,

                CreatedAtUtc = DateTime.UtcNow,
                ResumeAfterUtc =
                    DateTime.UtcNow.AddSeconds(delaySeconds)
            };

            string tempPath = CheckpointPath + ".new";

            File.WriteAllText(
                tempPath,
                JsonConvert.SerializeObject(
                    job, Formatting.Indented));

            File.Move(tempPath, CheckpointPath);

            Util.WriteToDebugLog(
                $"[JobSuspension] Saved job {job.JobId} " +
                $"for {job.Owner}. Items={ids.Length}");

            return job;
        }

        public static SuspendedJob Load()
        {
            if (!HasSuspendedJob())
                return null;

            return JsonConvert.DeserializeObject<SuspendedJob>(
                File.ReadAllText(CheckpointPath));
        }

        public static void Clear()
        {
            if (HasSuspendedJob())
                File.Delete(CheckpointPath);
        }
    }
}