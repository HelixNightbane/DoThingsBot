using System.Collections.Generic;

namespace DoThingsBot.Lib
{
    public sealed class TinkeringRare
    {
        public string SpellName { get; private set; }

        public int SkillBonus { get; private set; }

        public TinkeringRare(
            string spellName,
            int skillBonus)
        {
            SpellName = spellName;
            SkillBonus = skillBonus;
        }
    }

    public static class TinkeringRareCatalog
    {
        public static List<TinkeringRare> GetRelevantRares(
            TinkerType type)
        {
            var rares = new List<TinkeringRare>();

            switch (type)
            {
                case TinkerType.Armor:

                    rares.Add(new TinkeringRare(
                        "Prodigal Armor Expertise", 250));

                    rares.Add(new TinkeringRare(
                        "Prodigal Focus", 125));

                    rares.Add(new TinkeringRare(
                        "Prodigal Endurance", 125));

                    break;

                case TinkerType.Weapon:

                    rares.Add(new TinkeringRare(
                        "Prodigal Weapon Expertise", 250));

                    rares.Add(new TinkeringRare(
                        "Prodigal Focus", 125));

                    rares.Add(new TinkeringRare(
                        "Prodigal Strength", 125));

                    break;

                case TinkerType.Item:

                    rares.Add(new TinkeringRare(
                        "Prodigal Item Expertise", 250));

                    rares.Add(new TinkeringRare(
                        "Prodigal Focus", 125));

                    rares.Add(new TinkeringRare(
                        "Prodigal Coordination", 125));

                    break;

                case TinkerType.MagicItem:

                    rares.Add(new TinkeringRare(
                        "Prodigal Magic Item Expertise", 250));

                    rares.Add(new TinkeringRare(
                        "Prodigal Focus", 250));

                    break;
            }

            return rares;
        }

        public static List<TinkeringRare> GetMissingRares(
            TinkeringSkillSnapshot snapshot)
        {
            var missing = new List<TinkeringRare>();

            foreach (var rare in
                GetRelevantRares(snapshot.SkillType))
            {
                if (!snapshot.HasEnchantment(rare.SpellName))
                {
                    missing.Add(rare);
                }
            }

            return missing;
        }
    }
}