using GoldTon.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    /// <summary>
    /// Live front-view blocky preview of the player's co-op miner for the «Персонаж» tab (v2.24): mirrors the 3D
    /// remote-avatar builder (visible arms/legs, jacket + belt instead of the merchant's apron/turban, hair styles and
    /// headwear, eye / hair / uniform colours). Rebuilt whenever the look changes; pure UI Toolkit, no camera needed.
    /// </summary>
    public sealed class CharacterPreviewView : VisualElement
    {
        private const float Scale = 128f;
        private const float CenterX = 134f;
        private const float GroundY = 338f;
        public const float PreviewWidth = 268f;
        public const float PreviewHeight = 356f;

        private static readonly Color Trousers = new Color(0.25f, 0.27f, 0.27f);
        private static readonly Color Pocket = new Color(0.31f, 0.33f, 0.32f);
        private static readonly Color Boots = new Color(0.16f, 0.13f, 0.10f);
        private static readonly Color Belt = new Color(0.22f, 0.16f, 0.11f);
        private static readonly Color Buckle = new Color(0.93f, 0.77f, 0.32f);
        private static readonly Color EyeWhite = new Color(0.96f, 0.94f, 0.90f);
        private static readonly Color Pupil = new Color(0.07f, 0.06f, 0.06f);
        private static readonly Color Mouth = new Color(0.58f, 0.22f, 0.20f);
        private static readonly Color HardHat = new Color(0.96f, 0.72f, 0.16f);
        private static readonly Color LampBody = new Color(0.16f, 0.15f, 0.14f);
        private static readonly Color LampLens = new Color(1.0f, 0.94f, 0.66f);
        private static readonly Color Sand = new Color(0.80f, 0.69f, 0.48f);
        private static readonly Color HatBrown = new Color(0.29f, 0.20f, 0.14f);
        private static readonly Color GoldBand = new Color(0.93f, 0.77f, 0.30f);
        private static readonly Color VisorDark = new Color(0.12f, 0.11f, 0.10f);

        public CharacterPreviewView()
        {
            name = "character-preview";
            AddToClassList("char-preview");
            pickingMode = PickingMode.Ignore;
            style.width = PreviewWidth;
            style.height = PreviewHeight;
            SetLook(CharacterLook.Default);
        }

        public void SetLook(CharacterLook look)
        {
            look = look.Sanitized();
            Clear();

            Color skin = CharacterLookCatalog.SkinTones[look.SkinTone];
            Color uniform = CharacterLookCatalog.UniformColors[look.UniformColor];
            Color accent = CharacterLookCatalog.GetUniformAccent(uniform);
            Color hair = CharacterLookCatalog.HairColors[look.HairColor];
            Color eyes = CharacterLookCatalog.EyeColors[look.EyeColor];
            Color backpack = CharacterLookCatalog.BackpackColors[look.BackpackColor];
            Color backpackAccent = CharacterLookCatalog.GetBackpackAccent(backpack);
            Color backpackStrap = CharacterLookCatalog.GetBackpackStrap(backpack);
            Color nose = Color.Lerp(skin, Color.black, 0.12f);

            // Soft ground shadow.
            Box(this, 0f, 0.01f, 0.74f, 0.08f, new Color(0f, 0f, 0f, 0.42f), 30f);

            // Legs, cargo pockets and boots (clear visible limbs, unlike the broken v2.23 pivot scale).
            Box(this, -0.11f, 0.42f, 0.15f, 0.84f, Trousers, 4f);
            Box(this, 0.11f, 0.42f, 0.15f, 0.84f, Trousers, 4f);
            Box(this, -0.17f, 0.48f, 0.035f, 0.18f, Pocket, 2f);
            Box(this, 0.17f, 0.48f, 0.035f, 0.18f, Pocket, 2f);
            Box(this, -0.11f, 0.055f, 0.18f, 0.11f, Boots, 3f);
            Box(this, 0.11f, 0.055f, 0.18f, 0.11f, Boots, 3f);

            // Backpack lid and top handle peek out behind the shoulders (front view of a real 3D pack on the back).
            Box(this, 0f, 1.412f, 0.46f, 0.11f, backpackAccent, 5f);
            Box(this, 0f, 1.482f, 0.13f, 0.035f, backpackStrap, 2f);

            // Work jacket (uniform colour), hem, collar, zipper, belt and buckle — no merchant apron or necklace.
            Box(this, 0f, 1.08f, 0.50f, 0.62f, uniform, 7f);
            Box(this, 0f, 0.785f, 0.515f, 0.055f, accent, 2f);
            Box(this, 0f, 1.382f, 0.34f, 0.055f, accent, 3f);
            Box(this, 0f, 1.10f, 0.045f, 0.50f, accent, 2f);
            Box(this, 0f, 0.875f, 0.53f, 0.08f, Belt, 2f);
            Box(this, 0f, 0.875f, 0.11f, 0.06f, Buckle, 2f);

            // Backpack shoulder straps + buckles over the jacket (colour follows the backpack palette).
            Box(this, -0.135f, 1.24f, 0.06f, 0.32f, backpackStrap, 2f);
            Box(this, 0.135f, 1.24f, 0.06f, 0.32f, backpackStrap, 2f);
            Box(this, -0.135f, 1.16f, 0.075f, 0.05f, Buckle, 2f);
            Box(this, 0.135f, 1.16f, 0.075f, 0.05f, Buckle, 2f);

            // Long uniform sleeves, cuffs and skin hands.
            Box(this, -0.33f, 1.16f, 0.15f, 0.38f, uniform, 5f);
            Box(this, 0.33f, 1.16f, 0.15f, 0.38f, uniform, 5f);
            Box(this, -0.33f, 0.965f, 0.16f, 0.045f, accent, 2f);
            Box(this, 0.33f, 0.965f, 0.16f, 0.045f, accent, 2f);
            Box(this, -0.36f, 0.86f, 0.12f, 0.13f, skin, 4f);
            Box(this, 0.36f, 0.86f, 0.12f, 0.13f, skin, 4f);

            // Neck, ears and head.
            Box(this, 0f, 1.435f, 0.16f, 0.15f, skin, 3f);
            Box(this, -0.195f, 1.66f, 0.055f, 0.11f, skin, 2f);
            Box(this, 0.195f, 1.66f, 0.055f, 0.11f, skin, 2f);
            Box(this, 0f, 1.66f, 0.36f, 0.38f, skin, 8f);

            // Hair behind/above the face, then face details, then headwear on top.
            AddHair(look.HairStyle, hair, accent);
            AddFace(eyes, hair, skin, nose);
            AddHeadwear(look.Headwear, uniform, accent);
        }

        private void AddFace(Color eyes, Color hair, Color skin, Color nose)
        {
            Box(this, -0.085f, 1.69f, 0.095f, 0.072f, EyeWhite, 2f);
            Box(this, 0.085f, 1.69f, 0.095f, 0.072f, EyeWhite, 2f);
            Box(this, -0.083f, 1.69f, 0.058f, 0.066f, eyes, 3f);
            Box(this, 0.083f, 1.69f, 0.058f, 0.066f, eyes, 3f);
            Box(this, -0.079f, 1.69f, 0.027f, 0.045f, Pupil, 2f);
            Box(this, 0.079f, 1.69f, 0.027f, 0.045f, Pupil, 2f);
            Box(this, -0.085f, 1.752f, 0.10f, 0.026f, hair, 1f);
            Box(this, 0.085f, 1.752f, 0.10f, 0.026f, hair, 1f);
            Box(this, 0f, 1.635f, 0.07f, 0.085f, nose, 2f);
            Box(this, 0f, 1.545f, 0.16f, 0.04f, Mouth, 2f);
        }

        private void AddHair(int style, Color hair, Color accent)
        {
            switch (style)
            {
                case 0: // Короткие
                    Box(this, 0f, 1.86f, 0.385f, 0.085f, hair, 5f);
                    Box(this, -0.182f, 1.75f, 0.035f, 0.14f, hair, 2f);
                    Box(this, 0.182f, 1.75f, 0.035f, 0.14f, hair, 2f);
                    Box(this, 0f, 1.815f, 0.36f, 0.042f, hair, 2f);
                    break;
                case 1: // Пышные
                    Box(this, 0f, 1.89f, 0.42f, 0.14f, hair, 9f);
                    Box(this, -0.11f, 1.972f, 0.18f, 0.07f, hair, 6f);
                    Box(this, 0.12f, 1.963f, 0.15f, 0.06f, hair, 6f);
                    Box(this, -0.2f, 1.79f, 0.06f, 0.19f, hair, 4f);
                    Box(this, 0.2f, 1.79f, 0.06f, 0.19f, hair, 4f);
                    Box(this, 0f, 1.807f, 0.36f, 0.06f, hair, 3f);
                    break;
                case 2: // Хвост
                    Box(this, 0f, 1.86f, 0.385f, 0.085f, hair, 5f);
                    Box(this, -0.182f, 1.75f, 0.035f, 0.14f, hair, 2f);
                    Box(this, 0f, 1.815f, 0.36f, 0.042f, hair, 2f);
                    Box(this, 0.248f, 1.675f, 0.10f, 0.22f, hair, 6f);
                    Box(this, 0.22f, 1.79f, 0.13f, 0.045f, accent, 2f);
                    break;
                case 3: // Косичка
                    Box(this, 0f, 1.86f, 0.385f, 0.085f, hair, 5f);
                    Box(this, -0.182f, 1.75f, 0.035f, 0.14f, hair, 2f);
                    Box(this, 0f, 1.815f, 0.36f, 0.042f, hair, 2f);
                    Box(this, 0.248f, 1.69f, 0.105f, 0.14f, hair, 5f);
                    Box(this, 0.248f, 1.56f, 0.092f, 0.135f, hair, 5f);
                    Box(this, 0.248f, 1.44f, 0.078f, 0.12f, hair, 4f);
                    Box(this, 0.248f, 1.365f, 0.092f, 0.04f, accent, 2f);
                    break;
                case 4: // Ирокез
                    Box(this, 0f, 1.945f, 0.11f, 0.145f, hair, 4f);
                    Box(this, 0f, 1.885f, 0.38f, 0.045f, hair, 2f);
                    break;
                default: // Лысый
                    break;
            }
        }

        private void AddHeadwear(int headwear, Color uniform, Color accent)
        {
            switch (headwear)
            {
                case 1: // Каска
                    Box(this, 0f, 1.905f, 0.43f, 0.15f, HardHat, 8f);
                    Box(this, 0f, 1.835f, 0.46f, 0.045f, HardHat, 3f);
                    Box(this, 0f, 1.984f, 0.10f, 0.034f, HardHat, 2f);
                    Box(this, 0f, 1.915f, 0.14f, 0.095f, LampBody, 2f);
                    Box(this, 0f, 1.915f, 0.08f, 0.06f, LampLens, 2f);
                    break;
                case 2: // Кепка
                    Box(this, 0f, 1.905f, 0.40f, 0.125f, uniform, 6f);
                    Box(this, 0f, 1.825f, 0.35f, 0.045f, VisorDark, 2f);
                    Box(this, 0f, 1.974f, 0.055f, 0.03f, accent, 2f);
                    break;
                case 3: // Панама
                    Box(this, 0f, 1.83f, 0.58f, 0.045f, Sand, 3f);
                    Box(this, 0f, 1.93f, 0.33f, 0.125f, Sand, 5f);
                    Box(this, 0f, 1.855f, 0.36f, 0.045f, Belt, 1f);
                    break;
                case 4: // Бандана
                    Box(this, 0f, 1.775f, 0.39f, 0.075f, accent, 3f);
                    Box(this, 0.225f, 1.765f, 0.085f, 0.085f, accent, 6f);
                    Box(this, 0.255f, 1.69f, 0.06f, 0.13f, accent, 3f);
                    break;
                case 5: // Шляпа
                    Box(this, 0f, 1.825f, 0.60f, 0.04f, HatBrown, 3f);
                    Box(this, 0f, 1.915f, 0.32f, 0.17f, HatBrown, 5f);
                    Box(this, 0f, 1.86f, 0.35f, 0.04f, GoldBand, 1f);
                    break;
            }
        }

        private static void Box(VisualElement parent, float centerX, float centerY, float widthMeters, float heightMeters, Color color, float radiusPx)
        {
            float width = widthMeters * Scale;
            float height = heightMeters * Scale;
            float radius = Mathf.Min(radiusPx, Mathf.Min(width, height) * 0.5f);
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.style.position = Position.Absolute;
            element.style.left = (CenterX + (centerX * Scale)) - (width * 0.5f);
            element.style.top = (GroundY - (centerY * Scale)) - (height * 0.5f);
            element.style.width = width;
            element.style.height = height;
            element.style.backgroundColor = color;
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
            parent.Add(element);
        }
    }
}
