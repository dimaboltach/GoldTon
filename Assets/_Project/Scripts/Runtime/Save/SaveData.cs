using System;

namespace GoldTon.Save
{
    /// <summary>
    /// Versioned save snapshot (GDD 14.3). Plain serializable data only: no Unity object references,
    /// all gold/coins are integer tenths of a gram (long dg).
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = SaveStore.CurrentVersion;
        public string savedAtUtc = string.Empty;
        public float playTimeSeconds;

        // Economy and progression
        public long totalGoldDg;
        public long coins;
        public int xp;
        public int level = 1;
        public int earnedPoints;
        public int spentPoints;
        public int goldXpApplied;
        public int[] upgradeLevels = Array.Empty<int>();
        public int[] skillRanks = Array.Empty<int>();

        // Goals (GDD 11.3)
        public int goalActiveIndex;
        public bool[] goalCompleted = Array.Empty<bool>();
        public long goalPanGoldDg;
        public int goalWashedLoads;
        public int goalNuggetsCollected;
        public bool goalRichTaken;
        public bool goalSluiceInstalled;
        public int goalPurchases;
        public int goalSkillPointsSpent;
        public long goalTotalGoldDg;
        public bool goalSoftenRegistered;
        // v3: Gold Mountain depth goal progress (strata taken, 0..MountainDepthLayers).
        public int goalDeepestDepthLayers;
        public bool fishCaught;

        // World
        public DepositSave[] deposits = Array.Empty<DepositSave>();
        public bool[] nuggetsCollected = Array.Empty<bool>();
        public DynamicNuggetSave[] dynamicNuggets = Array.Empty<DynamicNuggetSave>();
        public HeapSave[] heaps = Array.Empty<HeapSave>();
        public SluiceSave sluice = new SluiceSave();

        // First-use XP flags and one-time rewards
        public bool panUsed;
        public bool shovelUsed;
        public bool sluiceUsed;
        public bool closingBonusGranted;
        public bool bottomBonusGranted;
        public bool porogBonusGranted;
        public bool richNestOpened;

        // Golden fish
        public int fishStage;
        public float fishTimeRemaining;
        public float fishReturnDelaySeconds = -1f;

        // Player pose
        public float playerX;
        public float playerY;
        public float playerZ;
        public float playerYaw;
        public float cameraPitch;
    }

    [Serializable]
    public sealed class DepositSave
    {
        public int[] portionsRemaining = Array.Empty<int>();

        // v2: which hard rock cells were already softened.
        public bool[] softened = Array.Empty<bool>();

        // v3: full slot state of layered / slumping deposits (cells move between slots, material travels with the rock).
        public int[] portionGoldDg = Array.Empty<int>();
        public int[] initialPortions = Array.Empty<int>();
        public int[] materials = Array.Empty<int>();
        public int[] depths = Array.Empty<int>();
        public int[] columnHeights = Array.Empty<int>();
        public int deepestDepthTaken;
    }

    [Serializable]
    public sealed class DynamicNuggetSave
    {
        public float x;
        public float y;
        public float z;
        public long goldDg;
        public bool collected;
    }

    [Serializable]
    public sealed class HeapSave
    {
        public float x;
        public float y;
        public float z;
        public int[] portionGoldDg = Array.Empty<int>();
    }

    [Serializable]
    public sealed class SluiceSave
    {
        public bool installed;
        public int padIndex = -1;
        public long[] loadGoldDg = Array.Empty<long>();
        public float[] loadRemainingSeconds = Array.Empty<float>();
        public bool[] loadWashed = Array.Empty<bool>();
        public int washedLoadsCount;
    }
}
