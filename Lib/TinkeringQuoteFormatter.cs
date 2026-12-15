using System;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TinkeringQuoteFormatter
    {
        public const double HighSuccessThreshold = 99.99;

        public static List<string> BuildQuote(
             ItemBundle bundle,
             bool condensed = true,
             Dictionary<int, double> brillianceChances = null)
        {
            var messages = new List<string>();

            var target = bundle.GetTargetItem();

            if (target == null || target.Id == 0)
                return messages;

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered);

            int groupStart = 0;
            int groupEnd = 0;

            Action flushGroup = () =>
            {
                if (groupStart == 0)
                    return;

                if (groupStart == groupEnd)
                {
                    messages.Add(
                        $"T{groupStart}: >99.99%");
                }
                else
                {
                    messages.Add(
                        $"T{groupStart}-T{groupEnd}: " +
                        "All >99.99%");
                }

                groupStart = 0;
                groupEnd = 0;
            };

            for (int i = 0;
                 i < bundle.PlannedTinkOrder.Count;
                 i++)
            {
                int id = bundle.PlannedTinkOrder[i];

                int tinkNumber = currentTinks + i + 1;

                double chance;

                if (!bundle.PlannedTinkChances.TryGetValue(
                        id, out chance))
                {
                    flushGroup();

                    messages.Add(
                        $"T{tinkNumber}: Chance unavailable.");

                    continue;
                }

                var salvage =
                    CoreManager.Current.WorldFilter[id];

                if (salvage == null || salvage.Id == 0)
                {
                    flushGroup();

                    messages.Add(
                        $"T{tinkNumber}: Salvage unavailable.");

                    continue;
                }

                bool foolproof =
                    Salvage.IsSalvageFP(salvage);

                if (condensed &&
                    !foolproof &&
                    chance > HighSuccessThreshold)
                {
                    if (groupStart == 0)
                        groupStart = tinkNumber;

                    groupEnd = tinkNumber;

                    continue;
                }

                flushGroup();

                string salvageName =
                    Salvage.GetName(salvage);

                string formattedChance = foolproof
                    ? "100% (Foolproof)"
                    : TinkeringCalculator.FormatPercentage(
                        chance);

                string line =
                    $"T{tinkNumber}: {salvageName} - " +
                    formattedChance;

                double brillianceChance;

                if (!foolproof &&
                    chance <= HighSuccessThreshold &&
                    brillianceChances != null &&
                    brillianceChances.TryGetValue(
                        id, out brillianceChance) &&
                    brillianceChance > chance)
                {
                    string projected =
                        TinkeringCalculator.FormatPercentage(
                            brillianceChance);

                    if (projected != formattedChance)
                    {
                        line += " | Brill: " + projected;
                    }
                }

                messages.Add(line);
            }

            flushGroup();

            return messages;
        }

        public static int GetSafestFinalTink(
            ItemBundle bundle,
            double targetChance = HighSuccessThreshold)
        {
            var target = bundle.GetTargetItem();

            if (target == null || target.Id == 0)
                return 0;

            int tinkNumber = target.Values(
                LongValueKey.NumberTimesTinkered);

            double cumulative = 1.0;

            foreach (int id in bundle.PlannedTinkOrder)
            {
                double chance;

                if (!bundle.PlannedTinkChances.TryGetValue(
                        id, out chance))
                    break;

                cumulative *= chance / 100.0;

                if (cumulative * 100.0 < targetChance)
                    break;

                tinkNumber++;
            }

            return tinkNumber;
        }
    }
}