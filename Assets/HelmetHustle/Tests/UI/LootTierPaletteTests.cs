using System.Collections.Generic;
using HelmetHustle.Domain;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace HelmetHustle.Tests
{
    // GDD 1.6 tier palette: the four tier colours, property-block tinting of named parts only,
    // the Epic emissive material swap, and full restore of the authored look at tier -1.
    public class LootTierPaletteTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown] public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        T Track<T>(T o) where T : Object { created.Add(o); return o; }

        static Color Expected(string hex)
        {
            Assert.That(ColorUtility.TryParseHtmlString(hex, out var color), Is.True);
            return color;
        }

        [Test] public void ColorOfReturnsTheFourGddColours()
        {
            Assert.That(LootTierPalette.ColorOf(LootTier.Common), Is.EqualTo(Expected("#B8BEC6")));
            Assert.That(LootTierPalette.ColorOf(LootTier.Uncommon), Is.EqualTo(Expected("#5BB85B")));
            Assert.That(LootTierPalette.ColorOf(LootTier.Rare), Is.EqualTo(Expected("#3F7FD6")));
            Assert.That(LootTierPalette.ColorOf(LootTier.Epic), Is.EqualTo(Expected("#E6B422")));
        }

        GameObject Mirror(out MeshRenderer rim, out MeshRenderer face, out TMP_Text label, out Material rimMaterial)
        {
            var root = Track(new GameObject("Mirror test root"));
            rim = Track(new GameObject("Mirror rim")).AddComponent<MeshRenderer>();
            rim.transform.SetParent(root.transform, false);
            rimMaterial = Track(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            rim.sharedMaterial = rimMaterial;
            face = Track(new GameObject("Mirror silver face")).AddComponent<MeshRenderer>();
            face.transform.SetParent(root.transform, false);
            label = Track(new GameObject("Mirror label")).AddComponent<TextMeshPro>();
            label.transform.SetParent(root.transform, false);
            label.color = new Color(0.2f, 0.4f, 0.6f);
            return root;
        }

        [Test] public void RareTintsOnlyNamedPartsAndTheLabel()
        {
            var root = Mirror(out var rim, out var face, out var label, out _);
            LootTierPalette.Apply(root, (int)LootTier.Rare);
            var block = new MaterialPropertyBlock();
            rim.GetPropertyBlock(block);
            Assert.That(rim.HasPropertyBlock(), Is.True);
            Assert.That(block.GetColor("_BaseColor"), Is.EqualTo(LootTierPalette.ColorOf(LootTier.Rare)).Using(ColorEqualityComparer.Instance));
            Assert.That(face.HasPropertyBlock(), Is.False, "Silver face must keep its authored look");
            Assert.That(label.color, Is.EqualTo(LootTierPalette.ColorOf(LootTier.Rare)).Using(ColorEqualityComparer.Instance));
        }

        [Test] public void EpicSwapsInAnEmissiveCloneAndRestores()
        {
            var root = Mirror(out var rim, out _, out _, out var original);
            LootTierPalette.Apply(root, (int)LootTier.Epic);
            Assert.That(rim.sharedMaterial, Is.Not.SameAs(original));
            Assert.That(rim.sharedMaterial.IsKeywordEnabled("_EMISSION"), Is.True);
            LootTierPalette.Apply(root, (int)LootTier.Common);
            Assert.That(rim.sharedMaterial, Is.SameAs(original), "Leaving Epic must restore the authored material");
        }

        [Test] public void NegativeTierRestoresTheAuthoredLook()
        {
            var root = Mirror(out var rim, out _, out var label, out var original);
            var authored = label.color;
            LootTierPalette.Apply(root, (int)LootTier.Epic);
            LootTierPalette.Apply(root, -1);
            Assert.That(rim.HasPropertyBlock(), Is.False);
            Assert.That(rim.sharedMaterial, Is.SameAs(original));
            Assert.That(label.color, Is.EqualTo(authored).Using(ColorEqualityComparer.Instance));
        }

        [Test] public void WorldSlotEqualsIsFalseWhenOnlyTierDiffers()
        {
            var a = new WorldSlot { id = 7, revision = 3, revealedKind = 1, tier = 0, available = true, opened = true };
            var b = a; b.tier = 2;
            Assert.That(a.Equals(b), Is.False);
        }
    }
}
