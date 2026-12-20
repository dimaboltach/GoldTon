using GoldTon.Progression;
using GoldTon.World;
using UnityEngine;

namespace GoldTon
{
    /// <summary>Six permanent tools of the mountain game (slots 1-6). The shovel was removed in v2.23.</summary>
    public enum ToolId
    {
        Hands = 0,
        Pick = 1,
        Jackhammer = 2,
        Dynamite = 3,
        Drill = 4,
        Cutter = 5
    }

    /// <summary>
    /// Base tool numbers (before upgrade cards, skills and crowns): cycle seconds, dig radius, power, heavy walk penalty,
    /// and how well each tool works on each rock type (effectiveness in basis points, 10000 = 100 %).
    /// Every tool has a niche: pick is the all-rounder, jackhammer breaks hard rock, drill extracts veins and crystals,
    /// cutter slices everything hard including the Heart, dynamite clears volume (single-use charges bought in the shop).
    /// </summary>
    public static class ToolCatalog
    {
        public const int ToolCount = 6;
        public const int FullEffectivenessBp = 10000;
        public const int PoorFitThresholdBp = 7000;
        /// <summary>Minimum power * effectiveness / hardness for a voxel to break at all: too hard rock needs a stronger tool.</summary>
        public const float MinPowerToBreak = 0.40f;
        public const float DynamiteFuseSeconds = 1.8f;
        public const float DynamiteBaseCooldownSeconds = 10f;
        public const float HeavySwingCycleMultiplier = 1.8f;
        public const float HeavySwingRadiusMultiplier = 1.55f;
        public const float HeavySwingPowerMultiplier = 1.45f;
        /// <summary>Pickaxe heavy swing (RMB): hold for this long until the ring is full, then release to strike.</summary>
        public const float PickChargeSeconds = 1.2f;
        /// <summary>Movement multiplier while winding up a heavy swing.</summary>
        public const float ChargeWalkMultiplier = 0.6f;
        /// <summary>Heavy swing cooldown after it lands (feedback 16.12.2026): 3 s at the start, shortened by upgrades.</summary>
        public const float HeavyCooldownBaseSeconds = 3.0f;
        /// <summary>Each pickaxe card level shortens the heavy cooldown by this many seconds.</summary>
        public const float HeavyCooldownPerPickLevel = 0.25f;
        /// <summary>Each rank of the «Крепкий замах» skill shortens the heavy cooldown by this many seconds.</summary>
        public const float HeavyCooldownPerSwingRank = 0.1f;
        public const float HeavyCooldownMinSeconds = 1.2f;
        /// <summary>One dynamite charge is consumed per placement and bought per piece in the merchant shop.
        /// v2.31: charges are 10x more expensive (300 coins base, +150 per purchased charge).</summary>
        public const int DynamiteChargePriceCoins = 300;
        /// <summary>Each purchased charge raises the next price by this many coins (v2.28 dynamic pricing, x10 in v2.31).</summary>
        public const int DynamitePriceStepCoins = 150;

        /// <summary>Current price of one dynamite charge after the given number of previous purchases.</summary>
        public static int DynamitePrice(int purchasedCount)
        {
            int bought = Mathf.Clamp(purchasedCount, 0, 9999);
            return DynamiteChargePriceCoins + (bought * DynamitePriceStepCoins);
        }

        private static readonly string[] ToolNames =
        {
            "Руки", "Кирка", "Отбойный молоток", "Динамит", "Алмазный бур", "Плазменный резак"
        };

        private static readonly string[] ToolShortNames =
        {
            "Руки", "Кирка", "Отбойник", "Динамит", "Бур", "Резак"
        };

        /// <summary>Compact weapon name for the shop weapon selector chips (v2.31).</summary>
        public static string ShortName(ToolId tool)
        {
            int index = (int)tool;
            return index >= 0 && index < ToolShortNames.Length ? ToolShortNames[index] : "Инструмент";
        }

        private static readonly string[] ToolRoles =
        {
            "Подбор находок и самородков",
            "Универсальная: камень, порода, жилы",
            "Твёрдое: сланец, гранит, базальт",
            "Взрыв: заряд покупается в лавке поштучно",
            "Жилы и кристаллы: быстро и точно",
            "Самое твёрдое: гранит, базальт и Сердце горы"
        };

        // Rows = ToolId, columns = RockMaterial (Air, Soil, Sandstone, Clay, Shale, Granite, Basalt, GoldVein, Crystal, HeartGold).
        private static readonly int[,] EffectivenessTable =
        {
            // Air     Soil   Sandst  Clay   Shale  Granit Basalt Vein   Cryst  Heart
            { 10000,  10000,  6000,  5000,  2500,  1500,  1000,  1000,  1000,  1000 }, // Hands
            { 10000,  10000, 10000, 10000, 10000, 10000, 10000, 11000, 10000,  9000 }, // Pick
            { 10000,   7000,  8500,  9500, 13000, 18500, 20000,  8500,  8500,  9500 }, // Jackhammer
            { 10000,  10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000, 10000 }, // Dynamite
            { 10000,   7000,  6500,  7000,  8500,  9500,  8000, 20500, 24000, 16500 }, // Drill
            { 10000,   5500,  7000,  8500, 12000, 15000, 17000, 14000, 14000, 25000 }  // Cutter
        };

        public static string ToolName(ToolId tool)
        {
            int index = (int)tool;
            return index >= 0 && index < ToolNames.Length ? ToolNames[index] : "Инструмент";
        }

        public static string RoleText(ToolId tool)
        {
            int index = (int)tool;
            return index >= 0 && index < ToolRoles.Length ? ToolRoles[index] : string.Empty;
        }

        public static bool IsDiggingTool(ToolId tool)
        {
            return tool == ToolId.Pick || tool == ToolId.Jackhammer || tool == ToolId.Drill || tool == ToolId.Cutter;
        }

        /// <summary>Primary (power) upgrade card of the tool. v2.31: each weapon has three cards — power, radius and speed/cooldown.</summary>
        public static int UpgradeCardIndex(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PlayerProgression.PickPowerUpgradeIndex;
                case ToolId.Jackhammer: return PlayerProgression.JackhammerPowerUpgradeIndex;
                case ToolId.Dynamite: return PlayerProgression.DynamitePowerUpgradeIndex;
                case ToolId.Drill: return PlayerProgression.DrillPowerUpgradeIndex;
                case ToolId.Cutter: return PlayerProgression.CutterPowerUpgradeIndex;
                case ToolId.Hands: return PlayerProgression.HandsUpgradeIndex;
                default: return -1;
            }
        }

        /// <summary>Tool bound to the upgrade card, or null for non-tool cards (lamp, boots, crusher, backpack, jump, run, luck, sense).</summary>
        public static ToolId? ToolForUpgradeCard(int cardIndex)
        {
            switch (cardIndex)
            {
                case 0:
                case 1:
                case 2:
                    return ToolId.Pick;
                case 3:
                case 4:
                case 5:
                    return ToolId.Jackhammer;
                case 6:
                case 7:
                case 8:
                    return ToolId.Dynamite;
                case 9:
                case 10:
                case 11:
                    return ToolId.Drill;
                case 12:
                case 13:
                case 14:
                    return ToolId.Cutter;
                case 15:
                    return ToolId.Hands;
                default:
                    return null;
            }
        }

        /// <summary>How effective the tool is on the material, in basis points (10000 = 100 %).</summary>
        public static int EffectivenessBp(ToolId tool, RockMaterial material)
        {
            int row = (int)tool;
            int column = (int)material;
            if (row < 0 || row >= ToolNames.Length || column < 0 || column >= EffectivenessTable.GetLength(1))
            {
                return FullEffectivenessBp;
            }

            return EffectivenessTable[row, column];
        }

        public static float Effectiveness(ToolId tool, RockMaterial material)
        {
            return EffectivenessBp(tool, material) / 10000f;
        }

        public static bool IsPoorFit(ToolId tool, RockMaterial material)
        {
            return EffectivenessBp(tool, material) < PoorFitThresholdBp;
        }

        /// <summary>Whether the tool can break the material at all at the given base power (tool upgrades not included).</summary>
        public static bool CanBreak(ToolId tool, RockMaterial material, float basePower)
        {
            float hardness = Mathf.Max(0.2f, RockCatalog.Get(material).Hardness);
            return basePower * Effectiveness(tool, material) / hardness >= MinPowerToBreak;
        }

        /// <summary>The tool that handles the material best (used for hints when the selected tool is a poor fit).</summary>
        public static ToolId BestToolFor(RockMaterial material)
        {
            ToolId best = ToolId.Pick;
            int bestBp = -1;
            for (int t = (int)ToolId.Pick; t <= (int)ToolId.Cutter; t++)
            {
                var tool = (ToolId)t;
                if (tool == ToolId.Dynamite)
                {
                    continue;
                }

                int bp = EffectivenessBp(tool, material);
                if (bp > bestBp)
                {
                    bestBp = bp;
                    best = tool;
                }
            }

            return best;
        }

        public static float BaseCycleSeconds(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 0.55f;
                case ToolId.Jackhammer: return 0.34f;
                case ToolId.Drill: return 0.25f;
                case ToolId.Cutter: return 0.32f;
                default: return 0f;
            }
        }

        public static float BaseRadius(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 0.30f;
                case ToolId.Jackhammer: return 0.40f;
                case ToolId.Dynamite: return 1.90f;
                case ToolId.Drill: return 0.27f;
                case ToolId.Cutter: return 0.44f;
                default: return 0f;
            }
        }

        public static float BasePower(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 2.4f;
                case ToolId.Jackhammer: return 4.9f;
                case ToolId.Dynamite: return 7.2f;
                case ToolId.Drill: return 6.1f;
                case ToolId.Cutter: return 10.5f;
                default: return 0f;
            }
        }

        /// <summary>Walking multiplier while a heavy tool is selected (1 = no penalty).</summary>
        public static float HeavyWalkMultiplier(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Jackhammer: return 0.85f;
                case ToolId.Drill: return 0.84f;
                case ToolId.Cutter: return 0.78f;
                default: return 1f;
            }
        }
    }
}
