
using System;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class IronGraniteAdvisor
    {
        public sealed class Analysis
        {
            public int WeaponId { get; set; }
            public string WeaponName { get; set; }

            public int CurrentTinks { get; set; }
            public bool IsImbued { get; set; }
            public bool ReserveImbue { get; set; }

            public int AvailableTinks { get; set; }

            public int SuppliedIron { get; set; }
            public int SuppliedGranite { get; set; }
            public int OtherTinks { get; set; }

            public int SuppliedDamageTinks
            {
                get
                {
                    return SuppliedIron + SuppliedGranite;
                }
            }

            public IronGraniteCalculator.Result Current
            {
                get; set;
            }

            public IronGraniteCalculator.Result Optimal
            {
                get; set;
            }

            public IronGraniteCalculator.Result Supplied
            {
                get; set;
            }

            public IronGraniteCalculator.Result OptimalForSupplied
            {
                get; set;
            }

            public double DamageLossPercent
            {
                get; set;
            }
            public int BloodDrinkerBonus { get; set; }

            public int BloodThirstBonus { get; set; }

            public int TotalDamageBonus
            {
                get
                {
                    return BloodDrinkerBonus + BloodThirstBonus;
                }
            }

            public IronGraniteCalculator.Result CurrentBuffed
            {
                get; set;
            }

            public IronGraniteCalculator.Result OptimalBuffed
            {
                get; set;
            }
        }

        public static Analysis Analyze(WorldObject target)
        {
            if (target == null ||
                !target.HasIdData ||
                target.ObjectClass != ObjectClass.MeleeWeapon)
            {
                return null;
            }

            double damage = target.Values(
                LongValueKey.MaxDamage, 0);

            double variance = target.Values(
                DoubleValueKey.Variance, -1.0);

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered, 0);

            bool isImbued = target.Values(
                LongValueKey.Imbued, 0) != 0;

            if (damage <= 0 ||
                variance < 0 ||
                variance > 1 ||
                currentTinks < 0 ||
                currentTinks > 10)
            {
                return null;
            }

            int bloodThirst =
                GetBloodThirstBonus(target);

            int bloodDrinker =
                AssumedBloodDrinker;

            double buffedDamage =
                damage + bloodDrinker + bloodThirst;

            int availableTinks =
                IronGraniteCalculator.GetAvailableTinks(
                    currentTinks,
                    isImbued);

            // Select the best ratio using buffed damage.
            var optimalBuffed =
                IronGraniteCalculator.Optimize(
                    buffedDamage,
                    variance,
                    availableTinks);

            // Calculate raw damage using that same ratio.
            var optimalRaw =
                IronGraniteCalculator.Calculate(
                    damage,
                    variance,
                    optimalBuffed.Iron,
                    optimalBuffed.Granite);

            Util.WriteToDebugLog(
                $"[IronGranite] Weapon={target.Name}, " +
                $"BaseDamage={damage}, " +
                $"Variance={variance:F6}, " +
                $"BloodDrinker={bloodDrinker}, " +
                $"BloodThirst={bloodThirst}, " +
                $"BuffedDamage={buffedDamage}, " +
                $"Optimal={optimalBuffed.GetDescription()}");

            return new Analysis
            {
                WeaponId = target.Id,
                WeaponName = target.Name,

                CurrentTinks = currentTinks,
                IsImbued = isImbued,

                ReserveImbue =
                    !isImbued && currentTinks < 10,

                AvailableTinks = availableTinks,

                BloodDrinkerBonus = bloodDrinker,
                BloodThirstBonus = bloodThirst,

                Current = IronGraniteCalculator.Calculate(
                    damage,
                    variance,
                    0,
                    0),

                CurrentBuffed =
                    IronGraniteCalculator.Calculate(
                        buffedDamage,
                        variance,
                        0,
                        0),

                Optimal = optimalRaw,
                OptimalBuffed = optimalBuffed
            };
        }

        public static Analysis Analyze(ItemBundle bundle)
        {
            if (bundle == null)
                return null;

            var target = bundle.GetTargetItem();

            if (target == null ||
                !target.HasIdData ||
                target.ObjectClass != ObjectClass.MeleeWeapon)
            {
                return null;
            }

            double damage = target.Values(
                LongValueKey.MaxDamage, 0);

            double variance = target.Values(
                DoubleValueKey.Variance, -1.0);

            int bloodThirst = GetBloodThirstBonus(target);

            int bloodDrinker = AssumedBloodDrinker;

            double buffedDamage =
                damage + bloodDrinker + bloodThirst;

            Util.WriteToDebugLog(
                $"[IronGranite] BaseDamage={damage}, " +
                $"BloodDrinker={bloodDrinker}, " +
                $"BloodThirst={bloodThirst}, " +
                $"BuffedDamage={buffedDamage}");

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered, 0);

            bool isImbued = target.Values(
                LongValueKey.Imbued, 0) != 0;

            Util.WriteToDebugLog(
                $"[IronGranite] Weapon={target.Name}, " +
                $"Damage={damage}, " +
                $"Variance={variance:F6}, " +
                $"Tinks={currentTinks}, " +
                $"Imbued={isImbued}");

            if (damage <= 0 ||
                variance < 0 ||
                variance > 1 ||
                currentTinks < 0 ||
                currentTinks > 10)
            {
                return null;
            }

            int iron = 0;
            int granite = 0;
            int otherTinks = 0;

            bool suppliedImbue = false;

            foreach (int id in bundle.PlannedTinkOrder)
            {
                var salvage =
                    CoreManager.Current.WorldFilter[id];

                if (salvage == null ||
                    !salvage.HasIdData)
                {
                    return null;
                }

                if (Salvage.IsImbueSalvage(salvage) ||
                    Salvage.IsImbueSalvageFP(salvage))
                {
                    suppliedImbue = true;
                    continue;
                }

                var material = (Material)salvage.Values(
                    LongValueKey.Material);

                switch (material)
                {
                    case Material.IRON:
                        iron++;
                        break;

                    case Material.GRANITE:
                        granite++;
                        break;

                    default:
                        otherTinks++;
                        break;
                }
            }

            bool reserveImbue =
                !isImbued;

            int availableTinks =
                IronGraniteCalculator.GetAvailableTinks(
                    currentTinks,
                    isImbued,
                    reserveImbue);

            availableTinks = Math.Max(
                0,
                availableTinks - otherTinks);

            int suppliedDamageTinks =
                iron + granite;

            if (suppliedDamageTinks > availableTinks)
            {
                Util.WriteToDebugLog(
                    "[IronGranite] Supplied salvage " +
                    "exceeds available damage tink slots.");

                return null;
            }

            if (suppliedImbue && isImbued)
                return null;

            if (availableTinks == 0)
                return null;


            var current =
                IronGraniteCalculator.Calculate(
                    damage,
                    variance,
                    0,
                    0);

            var currentBuffed =
                IronGraniteCalculator.Calculate(
                    buffedDamage,
                    variance,
                    0,
                    0);

            var optimalBuffed =
                IronGraniteCalculator.Optimize(
                    buffedDamage,
                    variance,
                    availableTinks);

            var optimal =
                IronGraniteCalculator.Calculate(
                    damage,
                    variance,
                    optimalBuffed.Iron,
                    optimalBuffed.Granite);

            var supplied =
                IronGraniteCalculator.Calculate(
                    buffedDamage,
                    variance,
                    iron,
                    granite);

            var optimalForSupplied =
                IronGraniteCalculator.Optimize(
                    buffedDamage,
                    variance,
                    suppliedDamageTinks);

            double loss =
                IronGraniteCalculator.GetDamageLossPercent(
                    supplied,
                    optimalForSupplied);

            return new Analysis
            {
                WeaponId = target.Id,
                WeaponName = target.Name,

                CurrentTinks = currentTinks,
                IsImbued = isImbued,
                ReserveImbue = reserveImbue,

                AvailableTinks = availableTinks,

                SuppliedIron = iron,
                SuppliedGranite = granite,
                OtherTinks = otherTinks,

                Current = current,
                Optimal = optimal,
                Supplied = supplied,

                OptimalForSupplied = optimalForSupplied,

                DamageLossPercent = loss,

                BloodDrinkerBonus = bloodDrinker,
                BloodThirstBonus = bloodThirst,

                CurrentBuffed = currentBuffed,
                OptimalBuffed = optimalBuffed,
            };
        }
        public const int AssumedBloodDrinker = 24;

        public static int GetBloodThirstBonus(
            WorldObject weapon)
        {
            if (weapon == null || !weapon.HasIdData)
                return 0;

            int bonus = 0;

            for (int i = 0; i < weapon.SpellCount; i++)
            {
                int spellId = weapon.Spell(i);

                string spellName =
                    Spells.GetNameFromId(spellId);

                if (string.IsNullOrEmpty(spellName))
                    continue;

                switch (spellName.ToLowerInvariant())
                {
                    case "minor blood thirst":
                        bonus = Math.Max(bonus, 2);
                        break;

                    case "major blood thirst":
                        bonus = Math.Max(bonus, 4);
                        break;

                    case "epic blood thirst":
                        bonus = Math.Max(bonus, 7);
                        break;

                    case "legendary blood thirst":
                        bonus = Math.Max(bonus, 10);
                        break;
                }
            }

            return bonus;
        }

        public static string GetBloodThirstName(int bonus)
        {
            switch (bonus)
            {
                case 2:
                    return "Minor Blood Thirst";

                case 4:
                    return "Major Blood Thirst";

                case 7:
                    return "Epic Blood Thirst";

                case 10:
                    return "Legendary Blood Thirst";

                default:
                    return "No Blood Thirst";
            }
        }
    }
}
