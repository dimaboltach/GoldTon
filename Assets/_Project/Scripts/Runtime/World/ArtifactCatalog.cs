namespace GoldTon.World
{
    /// <summary>
    /// The 8 unique findings of the mountain (v2.23): each one has its own name, pedestal on the camp stand and a
    /// permanent passive boost applied through <see cref="GoldTon.Progression.PlayerProgression.SetArtifactMask"/>.
    /// </summary>
    public static class ArtifactCatalog
    {
        public const int Count = 8;

        private static readonly string[] Names =
        {
            "Золотая кирка",
            "Компас старателя",
            "Фонарь-кристалл",
            "Золотые весы",
            "Подкова удачи",
            "Перо ветра",
            "Буровой талисман",
            "Слиток мудрости"
        };

        private static readonly string[] BoostTexts =
        {
            "+8 % к силе кирки",
            "+15 % к радиусу подбора",
            "+15 % к радиусу чутья",
            "+6 % к золоту из породы",
            "+5 % к скорости ходьбы",
            "+8 % к высоте прыжка",
            "+6 % к скорости инструментов",
            "+10 % к получаемому опыту"
        };

        public static string Name(int index)
        {
            return index >= 0 && index < Names.Length ? Names[index] : "Находка";
        }

        public static string BoostText(int index)
        {
            return index < 0 || index >= BoostTexts.Length ? string.Empty : BoostTexts[index];
        }

        /// <summary>Short collect toast body: «Компас старателя · +15 % к радиусу подбора».</summary>
        public static string CollectToast(int index, int xp)
        {
            string boost = BoostText(index);
            string tail = string.IsNullOrEmpty(boost) ? string.Empty : " · " + boost;
            return $"{Name(index)}{tail} · +{xp} XP";
        }
    }
}
