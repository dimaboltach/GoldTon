using System;
using System.Globalization;
using UnityEngine;

namespace GoldTon.Network
{
    /// <summary>
    /// Player-chosen appearance for co-op miners (v2.24+): skin tone, eye colour, hairstyle + hair colour, headwear,
    /// work-uniform colour and backpack colour. Stored locally in PlayerPrefs, sent to the host and broadcast to every
    /// peer so friends see the same character. All fields are palette indices sanitized against <see cref="CharacterLookCatalog"/>.
    /// </summary>
    [Serializable]
    public struct CharacterLook : IEquatable<CharacterLook>
    {
        public int SkinTone;
        public int EyeColor;
        public int HairStyle;
        public int HairColor;
        public int Headwear;
        public int UniformColor;
        public int BackpackColor;

        /// <summary>Default miner look: warm skin, brown eyes, short chestnut hair, yellow hard hat with a lamp, blue jacket, khaki backpack.</summary>
        public static CharacterLook Default => new CharacterLook
        {
            SkinTone = 1,
            EyeColor = 0,
            HairStyle = 0,
            HairColor = 1,
            Headwear = 1,
            UniformColor = 0,
            BackpackColor = 0
        };

        /// <summary>Clamps every field to its palette so bad prefs or spoofed network values can never break an avatar.</summary>
        public CharacterLook Sanitized()
        {
            CharacterLook clean = this;
            clean.SkinTone = Mathf.Clamp(clean.SkinTone, 0, CharacterLookCatalog.SkinToneCount - 1);
            clean.EyeColor = Mathf.Clamp(clean.EyeColor, 0, CharacterLookCatalog.EyeColorCount - 1);
            clean.HairStyle = Mathf.Clamp(clean.HairStyle, 0, CharacterLookCatalog.HairStyleCount - 1);
            clean.HairColor = Mathf.Clamp(clean.HairColor, 0, CharacterLookCatalog.HairColorCount - 1);
            clean.Headwear = Mathf.Clamp(clean.Headwear, 0, CharacterLookCatalog.HeadwearCount - 1);
            clean.UniformColor = Mathf.Clamp(clean.UniformColor, 0, CharacterLookCatalog.UniformColorCount - 1);
            clean.BackpackColor = Mathf.Clamp(clean.BackpackColor, 0, CharacterLookCatalog.BackpackColorCount - 1);
            return clean;
        }

        /// <summary>Seven pipe-separated palette indices (skin|eyes|hairstyle|haircolor|headwear|uniform|backpack) for prefs and network lines.</summary>
        public string ToWire()
        {
            CharacterLook clean = Sanitized();
            return string.Join("|", new[]
            {
                clean.SkinTone.ToString(CultureInfo.InvariantCulture),
                clean.EyeColor.ToString(CultureInfo.InvariantCulture),
                clean.HairStyle.ToString(CultureInfo.InvariantCulture),
                clean.HairColor.ToString(CultureInfo.InvariantCulture),
                clean.Headwear.ToString(CultureInfo.InvariantCulture),
                clean.UniformColor.ToString(CultureInfo.InvariantCulture),
                clean.BackpackColor.ToString(CultureInfo.InvariantCulture)
            });
        }

        public static bool TryParseFields(string[] parts, int startIndex, out CharacterLook look)
        {
            look = Default;
            if (parts == null || startIndex < 0 || parts.Length < startIndex + 7)
            {
                return false;
            }

            var culture = CultureInfo.InvariantCulture;
            if (!int.TryParse(parts[startIndex], NumberStyles.Integer, culture, out int skin)
                || !int.TryParse(parts[startIndex + 1], NumberStyles.Integer, culture, out int eye)
                || !int.TryParse(parts[startIndex + 2], NumberStyles.Integer, culture, out int hairStyle)
                || !int.TryParse(parts[startIndex + 3], NumberStyles.Integer, culture, out int hairColor)
                || !int.TryParse(parts[startIndex + 4], NumberStyles.Integer, culture, out int headwear)
                || !int.TryParse(parts[startIndex + 5], NumberStyles.Integer, culture, out int uniform)
                || !int.TryParse(parts[startIndex + 6], NumberStyles.Integer, culture, out int backpack))
            {
                return false;
            }

            look = new CharacterLook
            {
                SkinTone = skin,
                EyeColor = eye,
                HairStyle = hairStyle,
                HairColor = hairColor,
                Headwear = headwear,
                UniformColor = uniform,
                BackpackColor = backpack
            }.Sanitized();
            return true;
        }

        public static bool TryParseString(string raw, out CharacterLook look)
        {
            look = Default;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            return TryParseFields(raw.Split('|'), 0, out look);
        }

        public static CharacterLook ParseOrFallback(string raw)
        {
            return TryParseString(raw, out CharacterLook look) ? look : Default;
        }

        public static CharacterLook LoadPrefs()
        {
            if (!PlayerPrefs.HasKey(CharacterLookCatalog.PrefsKey))
            {
                return Default;
            }

            return ParseOrFallback(PlayerPrefs.GetString(CharacterLookCatalog.PrefsKey, string.Empty));
        }

        public void SavePrefs()
        {
            PlayerPrefs.SetString(CharacterLookCatalog.PrefsKey, ToWire());
            PlayerPrefs.Save();
        }

        public bool Equals(CharacterLook other)
        {
            return SkinTone == other.SkinTone
                && EyeColor == other.EyeColor
                && HairStyle == other.HairStyle
                && HairColor == other.HairColor
                && Headwear == other.Headwear
                && UniformColor == other.UniformColor
                && BackpackColor == other.BackpackColor;
        }

        public override bool Equals(object obj)
        {
            return obj is CharacterLook other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = SkinTone;
                hash = (hash * 397) ^ EyeColor;
                hash = (hash * 397) ^ HairStyle;
                hash = (hash * 397) ^ HairColor;
                hash = (hash * 397) ^ Headwear;
                hash = (hash * 397) ^ UniformColor;
                hash = (hash * 397) ^ BackpackColor;
                return hash;
            }
        }

        public static bool operator ==(CharacterLook left, CharacterLook right) => left.Equals(right);

        public static bool operator !=(CharacterLook left, CharacterLook right) => !left.Equals(right);
    }

    /// <summary>Palettes and Russian labels for the character-customization tab and remote miner builder.</summary>
    public static class CharacterLookCatalog
    {
        public const string PrefsKey = "gt_character_look";

        // 0..4 skin tones. The merchant uses a dark tone; the default miner is warm/tan and clearly distinct.
        public static readonly string[] SkinToneLabels =
        {
            "Светлая", "Тёплая", "Смуглая", "Тёмная", "Оливковая"
        };

        public static readonly Color[] SkinTones =
        {
            new Color32(242, 201, 164, 255),
            new Color32(217, 163, 115, 255),
            new Color32(183, 127, 85, 255),
            new Color32(123, 82, 56, 255),
            new Color32(201, 156, 107, 255)
        };

        // 0..5 eye colours.
        public static readonly string[] EyeColorLabels =
        {
            "Карие", "Голубые", "Зелёные", "Серые", "Янтарные", "Фиолетовые"
        };

        public static readonly Color[] EyeColors =
        {
            new Color32(106, 67, 38, 255),
            new Color32(66, 148, 212, 255),
            new Color32(78, 148, 82, 255),
            new Color32(142, 156, 166, 255),
            new Color32(226, 158, 42, 255),
            new Color32(132, 92, 198, 255)
        };

        // 0..5 hairstyles.
        public static readonly string[] HairStyleLabels =
        {
            "Короткие", "Пышные", "Хвост", "Косичка", "Ирокез", "Лысый"
        };

        // 0..5 hair colours.
        public static readonly string[] HairColorLabels =
        {
            "Чёрные", "Каштановые", "Русые", "Золотистые", "Рыжие", "Седые"
        };

        public static readonly Color[] HairColors =
        {
            new Color32(27, 21, 18, 255),
            new Color32(92, 60, 36, 255),
            new Color32(176, 138, 92, 255),
            new Color32(222, 184, 92, 255),
            new Color32(184, 82, 42, 255),
            new Color32(201, 201, 201, 255)
        };

        // 0..5 headwear.
        public static readonly string[] HeadwearLabels =
        {
            "Без убора", "Каска", "Кепка", "Панама", "Бандана", "Шляпа"
        };

        // 0..7 uniform colours. 0 is blue (default) — not the merchant's green tunic.
        public static readonly string[] UniformColorLabels =
        {
            "Синяя", "Зелёная", "Красная", "Охристая", "Фиолетовая", "Бирюзовая", "Серая", "Малиновая"
        };

        public static readonly Color[] UniformColors =
        {
            new Color32(49, 95, 143, 255),
            new Color32(63, 122, 77, 255),
            new Color32(165, 69, 54, 255),
            new Color32(192, 138, 46, 255),
            new Color32(106, 75, 148, 255),
            new Color32(47, 125, 122, 255),
            new Color32(92, 101, 112, 255),
            new Color32(166, 75, 115, 255)
        };

        // 0..7 backpack colours (default 0 is khaki canvas).
        public static readonly string[] BackpackColorLabels =
        {
            "Хаки", "Коричневый", "Синий", "Красный", "Зелёный", "Жёлтый", "Серый", "Фиолетовый"
        };

        public static readonly Color[] BackpackColors =
        {
            new Color32(106, 100, 68, 255),
            new Color32(122, 84, 50, 255),
            new Color32(50, 92, 134, 255),
            new Color32(156, 62, 52, 255),
            new Color32(63, 116, 72, 255),
            new Color32(196, 146, 48, 255),
            new Color32(90, 98, 108, 255),
            new Color32(111, 77, 146, 255)
        };

        public static int SkinToneCount => SkinToneLabels.Length;
        public static int EyeColorCount => EyeColorLabels.Length;
        public static int HairStyleCount => HairStyleLabels.Length;
        public static int HairColorCount => HairColorLabels.Length;
        public static int HeadwearCount => HeadwearLabels.Length;
        public static int UniformColorCount => UniformColorLabels.Length;
        public static int BackpackColorCount => BackpackColorLabels.Length;

        /// <summary>Lighter shade of the uniform colour for collars, cuffs, zipper, cap button and bandana.</summary>
        public static Color GetUniformAccent(Color uniformBase)
        {
            return Color.Lerp(uniformBase, Color.white, 0.32f);
        }

        /// <summary>Lighter shade of the backpack colour for its lid, front pocket and side pockets.</summary>
        public static Color GetBackpackAccent(Color backpackBase)
        {
            return Color.Lerp(backpackBase, Color.white, 0.28f);
        }

        /// <summary>Darker shade of the backpack colour for its shoulder straps.</summary>
        public static Color GetBackpackStrap(Color backpackBase)
        {
            return Color.Lerp(backpackBase, Color.black, 0.38f);
        }
    }
}
