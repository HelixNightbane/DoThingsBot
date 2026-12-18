using System;
using System.Collections.Generic;

namespace DoThingsBot.Accounts
{
    public class CharacterSkillSnapshot
    {
        public DateTime CapturedAtUtc { get; set; }

        public int? CraftsmanRanks { get; set; }

        public bool? HasCharmedSmith { get; set; }

        public List<CharacterSkillEntry> Skills { get; set; }
            = new List<CharacterSkillEntry>();
    }

    public class CharacterSkillEntry
    {
        public string SkillKey { get; set; }

        public string Name { get; set; }

        public string Training { get; set; }

        public int BaseSkill { get; set; }

        public int EffectiveSkill { get; set; }

        public bool Known { get; set; }
    }
}