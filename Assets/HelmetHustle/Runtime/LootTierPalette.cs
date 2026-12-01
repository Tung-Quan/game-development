using System.Collections.Generic;
using HelmetHustle.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    // Tier colours from GDD 1.6 so a mirror's tier reads at ~10 m: tinted part renderers get a
    // MaterialPropertyBlock tint (Epic also glows), and "Mirror label" TMP texts take the tier colour.
    public static class LootTierPalette
    {
        public static readonly string[] TintedParts = { "Mirror rim", "Helmet shell", "Folded raincoat bag" };
        public const string LabelPart = "Mirror label";

        static readonly Dictionary<Material, Material> emissiveClones = new Dictionary<Material, Material>();
        static readonly Dictionary<Material, Material> cloneSources = new Dictionary<Material, Material>();
        static readonly Dictionary<TMP_Text, Color> authoredLabelColors = new Dictionary<TMP_Text, Color>();

        public static Color ColorOf(LootTier tier) => tier switch
        {
            LootTier.Uncommon => Hex("#5BB85B"),
            LootTier.Rare => Hex("#3F7FD6"),
            LootTier.Epic => Hex("#E6B422"),
            _ => Hex("#B8BEC6"),
        };

        // tier < 0 restores the authored look.
        public static void Apply(GameObject root, int tier)
        {
            if (root == null) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsTintedPart(renderer.gameObject.name)) continue;
                if (tier >= 0) Tint(renderer, tier);
                else Restore(renderer);
            }
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.gameObject.name != LabelPart) continue;
                if (!authoredLabelColors.ContainsKey(label)) authoredLabelColors[label] = label.color;
                label.color = tier >= 0 ? ColorOf((LootTier)tier) : authoredLabelColors[label];
            }
        }

        static bool IsTintedPart(string partName)
        {
            foreach (var part in TintedParts) if (partName == part) return true;
            return false;
        }

        static void Tint(Renderer renderer, int tier)
        {
            var source = SourceOf(renderer.sharedMaterial);
            if (source == null) return;
            if (tier == (int)LootTier.Epic)
            {
                if (!emissiveClones.TryGetValue(source, out var clone))
                {
                    // The authored materials lack the _EMISSION keyword, so Epic swaps in a cached emissive clone.
                    clone = new Material(source) { name = source.name + " (Epic)" };
                    clone.EnableKeyword("_EMISSION");
                    clone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    emissiveClones[source] = clone; cloneSources[clone] = source;
                }
                renderer.sharedMaterial = clone;
            }
            else renderer.sharedMaterial = source;
            var block = new MaterialPropertyBlock();
            var tint = ColorOf((LootTier)tier);
            block.SetColor("_BaseColor", tint);
            block.SetColor("_EmissionColor", tier == (int)LootTier.Epic ? tint * 0.6f : Color.black);
            renderer.SetPropertyBlock(block);
        }

        static void Restore(Renderer renderer)
        {
            renderer.SetPropertyBlock(null);
            var source = SourceOf(renderer.sharedMaterial);
            if (source != null) renderer.sharedMaterial = source;
        }

        static Material SourceOf(Material material) =>
            material != null && cloneSources.TryGetValue(material, out var source) ? source : material;

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }
    }
}
