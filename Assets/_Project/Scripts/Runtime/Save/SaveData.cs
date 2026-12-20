using System;

namespace GoldTon.Save
{
    /// <summary>One mine-ore pile resting on the ground (v2.28: dynamite overflow beyond the backpack).</summary>
    [Serializable]
    public sealed class DroppedOreSaveData
    {
        public float x;
        public float y;
        public float z;
        public int pieces;
        public long goldDg;
    }

    /// <summary>
    /// Versioned save snapshot of «Сердце горы» (v10). Plain serializable data: gold/coins in dg (long),
    /// voxel mountain as compressed RLE bytes + its generation seed, pickups, dropped ore piles and goals.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int Version = 10;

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

        // Goals
        public int goalActiveIndex;
        public bool[] goalCompleted = Array.Empty<bool>();
        public int goalBlocksBroken;
        public long goalTotalGoldDg;
        public int goalVeinVoxels;
        public int goalCavesOpened;
        public int goalArtifactsFound;
        public float goalDepthMeters;
        public int goalCrystalVoxels;
        public bool goalHeartBroken;

        // Mountain world
        public int mountainSeed;
        public byte[] mountainData = Array.Empty<byte>();
        public int mountainOpenedCaveMask;
        public bool mountainHeartBroken;
        public int mountainBlocksBroken;
        public int mountainVeinVoxels;
        public int mountainCrystalVoxels;
        public float mountainDeepestDepth;
        public int mountainDeepestMaterial = -1;
        public float announcedDepthMeters;
        public bool[] artifactCollected = Array.Empty<bool>();
        public bool[] nuggetCollected = Array.Empty<bool>();
        public bool[] toolUsed = Array.Empty<bool>();
        public int visitedStrataMask;
        public int crystalsFound;

        // Backpack with unprocessed ore (added in v5)
        public int backpackCount;
        public long backpackGoldDg;
        // Consumable dynamite charges bought per piece in the merchant shop (v8 / game v2.23).
        public int dynamiteCharges;
        // How many dynamite charges were bought in total: drives the rising price (v9 / game v2.28).
        public int dynamiteBought;
        // Ore piles lying on the ground after a blast overflowed the backpack (v9 / game v2.28).
        public DroppedOreSaveData[] droppedOre = Array.Empty<DroppedOreSaveData>();

        // Story, trucks and the finale (added in v6)
        public long shippedGoldDg;
        public bool godRestored;
        public bool finaleSeen;
        public bool introSeen;
        // Small coach-mark tips (0..4, 4 = all seen) — added in v7 together with money coins.
        public int tutorialStep;

        // Placeables (optional since v2.16; older v7 saves simply have empty arrays):
        // six floats per item — world position (x,y,z) and normal (nx,ny,nz). Ladders use the horizontal outward normal.
        public float[] placedTorches = Array.Empty<float>();
        public float[] placedLadders = Array.Empty<float>();

        // Player pose
        public float playerX;
        public float playerY;
        public float playerZ;
        public float playerYaw;
        public float cameraPitch;
    }
}
