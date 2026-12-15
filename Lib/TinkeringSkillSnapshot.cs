using Decal.Adapter;
using Decal.Adapter.Wrappers;
using System;
using System.Collections.Generic;

namespace DoThingsBot.Lib
{
    public sealed class TinkeringSkillSnapshot
    {
        public TinkerType SkillType { get; private set; }

        public int EffectiveSkill { get; private set; }

        public int CraftsmanRanks { get; private set; }

        public bool HasCharmedSmith { get; private set; }

        public Dictionary<string, double> ActiveEnchantments
        { get; private set; }

        public bool HasBrilliance
        {
            get { return HasEnchantment("Brilliance"); }
        }

        public int BrillianceBonus
        {
            get
            {
                return SkillType == TinkerType.MagicItem
                    ? 50 : 25;
            }
        }

        public bool HasEnchantment(string name)
        {
            double remaining;

            return ActiveEnchantments.TryGetValue(
                name, out remaining) && remaining > 0;
        }

        public double GetRemainingSeconds(string name)
        {
            double remaining;

            return ActiveEnchantments.TryGetValue(
                name, out remaining)
                ? remaining : 0;
        }

        public static TinkeringSkillSnapshot Capture(
            TinkerType type)
        {
            var cf = CoreManager.Current.CharacterFilter;

            var snapshot = new TinkeringSkillSnapshot
            {
                SkillType = type,

                EffectiveSkill =
                    TinkeringCalculator.GetEffectiveSkill(type),

                CraftsmanRanks = cf.GetCharProperty(
                    (int)Augmentations.AuraCraftsman),

                HasCharmedSmith = cf.GetCharProperty(
                    (int)Augmentations.CharmedSmith) == 1,

                ActiveEnchantments =
                    new Dictionary<string, double>(
                        StringComparer.OrdinalIgnoreCase)
            };

            for (int i = 0;
                 i < cf.Enchantments.Count;
                 i++)
            {
                var enchantment = cf.Enchantments[i];

                string name = Spells.GetNameFromId(
                    enchantment.SpellId);

                if (string.IsNullOrEmpty(name))
                    continue;

                double remaining =
                    (enchantment.Expires -
                     DateTime.Now).TotalSeconds;

                if (remaining <= 0)
                    continue;

                double existing;

                if (!snapshot.ActiveEnchantments.TryGetValue(
                        name, out existing) ||
                    remaining > existing)
                {
                    snapshot.ActiveEnchantments[name] =
                        remaining;
                }
            }

            return snapshot;
        }
    }
}