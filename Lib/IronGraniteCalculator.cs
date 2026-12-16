
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Lib
{
    public static class IronGraniteCalculator
    {
        public const int MaximumTinks = 10;
        public const double GraniteModifier = 0.8;

        public sealed class Result
        {
            public int Iron { get; set; }
            public int Granite { get; set; }

            public double MaximumDamage { get; set; }
            public double MinimumDamage { get; set; }
            public double AverageDamage { get; set; }
            public double Variance { get; set; }

            public int TotalTinks
            {
                get { return Iron + Granite; }
            }

            public double ImprovementPercent
            {
                get; set;
            }

            public string GetDescription()
            {
                return $"{Iron} Iron / {Granite} Granite";
            }
        }

        public static int GetAvailableTinks(
            int currentTinks,
            bool isImbued,
            bool reserveImbue = true)
        {
            if (currentTinks < 0 ||
                currentTinks > MaximumTinks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(currentTinks));
            }

            int reserved =
                reserveImbue && !isImbued ? 1 : 0;

            return Math.Max(
                0,
                MaximumTinks - currentTinks - reserved);
        }

        public static Result Calculate(
            double baseDamage,
            double baseVariance,
            int iron,
            int granite)
        {
            if (double.IsNaN(baseDamage) ||
                double.IsInfinity(baseDamage) ||
                baseDamage <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(baseDamage));
            }

            if (double.IsNaN(baseVariance) ||
                double.IsInfinity(baseVariance) ||
                baseVariance < 0 ||
                baseVariance > 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(baseVariance));
            }

            if (iron < 0 ||
                granite < 0 ||
                iron + granite > MaximumTinks)
            {
                throw new ArgumentException(
                    "Invalid tinkering distribution.");
            }

            double maximumDamage =
                baseDamage + iron;

            double variance =
                baseVariance *
                Math.Pow(GraniteModifier, granite);

            double minimumDamage =
                maximumDamage * (1.0 - variance);

            double averageDamage =
                (maximumDamage + minimumDamage) / 2.0;

            double originalAverage =
                baseDamage * (1.0 - baseVariance / 2.0);

            double improvement =
                ((averageDamage / originalAverage) - 1.0)
                * 100.0;

            return new Result
            {
                Iron = iron,
                Granite = granite,

                MaximumDamage = maximumDamage,
                MinimumDamage = minimumDamage,
                AverageDamage = averageDamage,
                Variance = variance,

                ImprovementPercent = improvement
            };
        }

        public static List<Result> Evaluate(
            double baseDamage,
            double baseVariance,
            int availableTinks)
        {
            if (availableTinks < 0 ||
                availableTinks > MaximumTinks)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(availableTinks));
            }

            var results = new List<Result>();

            for (int iron = 0;
                 iron <= availableTinks;
                 iron++)
            {
                int granite = availableTinks - iron;

                results.Add(
                    Calculate(
                        baseDamage,
                        baseVariance,
                        iron,
                        granite));
            }

            return results
                .OrderByDescending(r => r.AverageDamage)
                .ThenByDescending(r => r.MaximumDamage)
                .ToList();
        }

        public static Result Optimize(
            double baseDamage,
            double baseVariance,
            int availableTinks)
        {
            return Evaluate(
                baseDamage,
                baseVariance,
                availableTinks)
                .First();
        }

        public static double GetDamageLossPercent(
            Result supplied,
            Result optimal)
        {
            if (supplied == null ||
                optimal == null ||
                optimal.AverageDamage <= 0)
            {
                return 0;
            }

            return Math.Max(
                0,
                (1.0 -
                    supplied.AverageDamage /
                    optimal.AverageDamage) * 100.0);
        }
    }
}
