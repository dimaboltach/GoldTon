using GoldTon.Network;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    /// <summary>Guards the v2.24 character customization data: palettes, sanitizing, wire round-trip and prefs format.</summary>
    public sealed class CharacterLookTests
    {
        [Test]
        public void Default_IsValid_AndUsesEveryPaletteSafely()
        {
            CharacterLook look = CharacterLook.Default;
            Assert.That(look, Is.EqualTo(look.Sanitized()), "The default look is already inside every palette.");
            Assert.That(look.UniformColor, Is.EqualTo(0), "The default uniform is blue, not the merchant's green tunic.");
            Assert.That(look.Headwear, Is.EqualTo(1), "The default headwear is a hard hat, not the merchant's turban.");
            Assert.That(look.SkinTone, Is.EqualTo(1));
            Assert.That(CharacterLookCatalog.SkinToneLabels.Length, Is.EqualTo(CharacterLookCatalog.SkinTones.Length));
            Assert.That(CharacterLookCatalog.EyeColorLabels.Length, Is.EqualTo(CharacterLookCatalog.EyeColors.Length));
            Assert.That(CharacterLookCatalog.HairStyleLabels.Length, Is.EqualTo(6), "Six hairstyles: short, fluffy, ponytail, braid, mohawk, bald.");
            Assert.That(CharacterLookCatalog.HairColorLabels.Length, Is.EqualTo(CharacterLookCatalog.HairColors.Length));
            Assert.That(CharacterLookCatalog.HeadwearLabels.Length, Is.EqualTo(6), "Six headwear options: none, hard hat, cap, panama, bandana, hat.");
            Assert.That(CharacterLookCatalog.UniformColorLabels.Length, Is.EqualTo(CharacterLookCatalog.UniformColors.Length));
            Assert.That(look.BackpackColor, Is.EqualTo(0), "Every miner starts with a khaki backpack.");
            Assert.That(CharacterLookCatalog.BackpackColorLabels.Length, Is.EqualTo(8), "Eight backpack colours are offered.");
            Assert.That(CharacterLookCatalog.BackpackColorLabels.Length, Is.EqualTo(CharacterLookCatalog.BackpackColors.Length));
        }

        [Test]
        public void Wire_RoundTripsEveryValidCombination()
        {
            for (int skin = 0; skin < CharacterLookCatalog.SkinToneCount; skin++)
            {
                for (int eye = 0; eye < CharacterLookCatalog.EyeColorCount; eye++)
                {
                    for (int hairStyle = 0; hairStyle < CharacterLookCatalog.HairStyleCount; hairStyle++)
                    {
                        for (int hairColor = 0; hairColor < CharacterLookCatalog.HairColorCount; hairColor++)
                        {
                            for (int headwear = 0; headwear < CharacterLookCatalog.HeadwearCount; headwear++)
                            {
                                for (int uniform = 0; uniform < CharacterLookCatalog.UniformColorCount; uniform++)
                                {
                                    for (int backpack = 0; backpack < CharacterLookCatalog.BackpackColorCount; backpack++)
                                    {
                                        var look = new CharacterLook
                                        {
                                            SkinTone = skin,
                                            EyeColor = eye,
                                            HairStyle = hairStyle,
                                            HairColor = hairColor,
                                            Headwear = headwear,
                                            UniformColor = uniform,
                                            BackpackColor = backpack
                                        };
                                        string wire = look.ToWire();
                                        Assert.That(CharacterLook.TryParseString(wire, out CharacterLook parsed), Is.True);
                                        Assert.That(parsed, Is.EqualTo(look), "Wire round-trip must preserve every palette index.");
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void Parse_ClampsOutOfRangeValues_AndFallsBackOnGarbage()
        {
            string[] fields = { "PLOOK", "7", "99", "-5", "42", "1000", "77", "12", "9" };
            Assert.That(CharacterLook.TryParseFields(fields, 1, out CharacterLook clamped), Is.True);
            Assert.That(clamped.SkinTone, Is.EqualTo(CharacterLookCatalog.SkinToneCount - 1));
            Assert.That(clamped.EyeColor, Is.EqualTo(CharacterLookCatalog.EyeColorCount - 1));
            Assert.That(clamped.HairStyle, Is.EqualTo(0));
            Assert.That(clamped.HairColor, Is.EqualTo(CharacterLookCatalog.HairColorCount - 1));
            Assert.That(clamped.Headwear, Is.EqualTo(CharacterLookCatalog.HeadwearCount - 1));
            Assert.That(clamped.UniformColor, Is.EqualTo(CharacterLookCatalog.UniformColorCount - 1));
            Assert.That(clamped.BackpackColor, Is.EqualTo(CharacterLookCatalog.BackpackColorCount - 1));

            Assert.That(CharacterLook.TryParseFields(new[] { "PLOOK", "1", "2" }, 2, out _), Is.False, "Short lines are rejected.");
            Assert.That(CharacterLook.TryParseFields(new[] { "LOOK", "1", "2", "3", "4", "5", "6" }, 1, out _), Is.False, "Old six-field LOOK lines without the backpack colour are rejected.");
            Assert.That(CharacterLook.TryParseFields(new[] { "LOOK", "a", "b", "c", "d", "e", "f", "g" }, 1, out _), Is.False, "Non-numeric values are rejected.");
            Assert.That(CharacterLook.ParseOrFallback("garbage"), Is.EqualTo(CharacterLook.Default));
            Assert.That(CharacterLook.ParseOrFallback(string.Empty), Is.EqualTo(CharacterLook.Default));
        }

        [Test]
        public void Catalog_ColorsAreOpaqueLabelsAreRussian_AndUniformAccentIsLighter()
        {
            Assert.That(CharacterLookCatalog.SkinTones, Has.All.Matches<Color>(c => c.a > 0.99f));
            Assert.That(CharacterLookCatalog.EyeColors, Has.All.Matches<Color>(c => c.a > 0.99f));
            Assert.That(CharacterLookCatalog.HairColors, Has.All.Matches<Color>(c => c.a > 0.99f));
            Assert.That(CharacterLookCatalog.UniformColors, Has.All.Matches<Color>(c => c.a > 0.99f));
            Assert.That(CharacterLookCatalog.BackpackColors, Has.All.Matches<Color>(c => c.a > 0.99f));
            Assert.That(CharacterLookCatalog.HeadwearLabels[0], Is.EqualTo("Без убора"));
            Assert.That(CharacterLookCatalog.HeadwearLabels[1], Is.EqualTo("Каска"));

            for (int i = 0; i < CharacterLookCatalog.UniformColors.Length; i++)
            {
                Color accent = CharacterLookCatalog.GetUniformAccent(CharacterLookCatalog.UniformColors[i]);
                float baseLum = CharacterLookCatalog.UniformColors[i].grayscale;
                Assert.That(accent.grayscale, Is.GreaterThan(baseLum), "The uniform accent (collar/cuffs/zipper) is a lighter shade.");
            }

            for (int i = 0; i < CharacterLookCatalog.BackpackColors.Length; i++)
            {
                Color baseColor = CharacterLookCatalog.BackpackColors[i];
                Color accent = CharacterLookCatalog.GetBackpackAccent(baseColor);
                Color strap = CharacterLookCatalog.GetBackpackStrap(baseColor);
                Assert.That(accent.grayscale, Is.GreaterThan(baseColor.grayscale), "The backpack lid/pockets are a lighter shade of the chosen colour.");
                Assert.That(strap.grayscale, Is.LessThan(baseColor.grayscale), "The backpack straps are a darker shade of the chosen colour.");
            }

            CharacterLook changed = CharacterLook.Default;
            changed.Headwear = 3;
            Assert.That(changed == CharacterLook.Default, Is.False);
            Assert.That(changed != CharacterLook.Default, Is.True);
        }
    }
}
