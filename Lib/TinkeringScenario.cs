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

        public Dictionary<int, double> TinkChances { get; private set; }
        public List<string> ReplacementSalvages { get; private set; }
        public Dictionary<int, double> ReplacementWorkmanship { get; private set; }

        public Dictionary<int, string> ReplacementNames { get; private set; }
        public double ImbueChance { get; set; } = 100.0;

        public double MaximumImbueChance { get; set; } = 100.0;

        public double NonImbueChance { get; set; } = 100.0;

        public bool HasRegularImbue { get; set; }

        public bool MeetsTarget
        {
            get
            {
                if (!HasRegularImbue)
                    return OverallChance >= 99.99;

                return NonImbueChance >= 99.99 &&
                       ImbueChance >= MaximumImbueChance - 0.005;
            }
        }
        public TinkeringScenario()
        {
            Rares = new List<TinkeringRare>();

            TinkChances = new Dictionary<int, double>();

            ReplacementSalvages = new List<string>();
            ReplacementWorkmanship = new Dictionary<int, double>();
            ReplacementNames = new Dictionary<int, string>();
        }

        public string GetDescription()
        {
            var parts = new List<string>();

            if (UseBrilliance)
                parts.Add("Brilliance");

            foreach (var rare in Rares)
                parts.Add(rare.ItemName);

            if (ReplacementBags > 0)
            {
                string bagText =
                    ReplacementBags == 1 ? "bag" : "bags";

                string workmanshipText = "W10";

                if (ReplacementWorkmanship.Count > 0)
                {
                    double min = 10.0;
                    double max = 0.0;

                    foreach (double wm in
                        ReplacementWorkmanship.Values)
                    {
                        if (wm < min)
                            min = wm;

                        if (wm > max)
                            max = wm;
                    }

                    workmanshipText =
                        System.Math.Abs(max - min) < 0.001
                            ? $"W{min:0.#}"
                            : $"W{min:0.#}-W{max:0.#}";
                }

                parts.Add(
                    $"{workmanshipText} salvage " +
                    $"({ReplacementBags} {bagText})");
            }

            return parts.Count > 0
                ? string.Join(" + ", parts)
                : "Current buffs and salvage";
        }
    }
}