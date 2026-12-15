using System.Collections.Generic;

namespace DoThingsBot.Lib
{
    public sealed class TinkeringScenario
    {
        public bool UseBrilliance { get; set; }

        public bool UsePerfectWorkmanship { get; set; }

        public int ProjectedSkill { get; set; }

        public int ReplacementBags { get; set; }

        public double OverallChance { get; set; }

        public int SafestFinalTink { get; set; }

        public List<TinkeringRare> Rares { get; private set; }

        public Dictionary<int, double> TinkChances
        { get; private set; }

        public TinkeringScenario()
        {
            Rares = new List<TinkeringRare>();

            TinkChances =
                new Dictionary<int, double>();
        }

        public string GetDescription()
        {
            var parts = new List<string>();

            if (UseBrilliance)
                parts.Add("Brilliance");

            foreach (var rare in Rares)
                parts.Add(rare.SpellName);

            if (ReplacementBags > 0)
            {
                parts.Add(
                    $"W10 salvage ({ReplacementBags} bags)");
            }

            return parts.Count > 0
                ? string.Join(" + ", parts)
                : "Current buffs and salvage";
        }
    }
}