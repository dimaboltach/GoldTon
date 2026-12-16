namespace GoldTon
{
    /// <summary>Seven permanent tools of the mountain game (slots 1-7).</summary>
    public enum ToolId
    {
        Hands = 0,
        Pick = 1,
        Shovel = 2,
        Jackhammer = 3,
        Dynamite = 4,
        Drill = 5,
        Cutter = 6
    }

    /// <summary>Base tool numbers (before upgrade cards, skills and crowns): cycle seconds, dig radius, power, heavy walk penalty.</summary>
    public static class ToolCatalog
    {
        public const int ToolCount = 7;
        public const float DynamiteFuseSeconds = 1.8f;
        public const float DynamiteBaseCooldownSeconds = 8f;
        public const float HeavySwingCycleMultiplier = 1.65f;
        public const float HeavySwingRadiusMultiplier = 1.45f;
        public const float HeavySwingPowerMultiplier = 1.3f;

        public static float BaseCycleSeconds(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 0.40f;
                case ToolId.Shovel: return 0.55f;
                case ToolId.Jackhammer: return 0.24f;
                case ToolId.Drill: return 0.14f;
                case ToolId.Cutter: return 0.20f;
                default: return 0f;
            }
        }

        public static float BaseRadius(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 0.36f;
                case ToolId.Shovel: return 0.58f;
                case ToolId.Jackhammer: return 0.42f;
                case ToolId.Dynamite: return 2.4f;
                case ToolId.Drill: return 0.34f;
                case ToolId.Cutter: return 0.62f;
                default: return 0f;
            }
        }

        public static float BasePower(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return 2.4f;
                case ToolId.Shovel: return 3.2f;
                case ToolId.Jackhammer: return 4.8f;
                case ToolId.Dynamite: return 9.0f;
                case ToolId.Drill: return 6.5f;
                case ToolId.Cutter: return 10.5f;
                default: return 0f;
            }
        }

        /// <summary>Walking multiplier while a heavy tool is selected (1 = no penalty).</summary>
        public static float HeavyWalkMultiplier(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Jackhammer: return 0.86f;
                case ToolId.Drill: return 0.82f;
                case ToolId.Cutter: return 0.78f;
                default: return 1f;
            }
        }
    }
}
