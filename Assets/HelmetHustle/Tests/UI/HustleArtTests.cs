using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HelmetHustle.UITests
{
    // The icon pass: every icon--* class and icon url() must resolve to a real texture, the sheet
    // must load after Hustle.uss, and it must not touch the font rules owned by the fonts branch.
    public class HustleArtTests
    {
        const string UssPath = "Assets/HelmetHustle/UI/HustleArt.uss";
        const string UxmlPath = "Assets/HelmetHustle/UI/Hustle.uxml";
        const string IconDir = "Assets/HelmetHustle/UI/Icons";
        static readonly string[] IconNames =
        {
            "timer", "helmet", "raincoat", "mirror", "cash", "lockpick", "wrench", "stamina",
            "backpack", "carried", "secured", "deposit", "shop", "protected", "check", "sunny",
            "rainy", "runner", "technician", "carrier", "ready", "podium", "alarm", "warning",
        };

        static string Uss => File.ReadAllText(UssPath);
        static string Uxml => File.ReadAllText(UxmlPath);

        [Test] public void EveryIconUrlLoads()
        {
            var refs = Regex.Matches(Uss, @"url\(""project://database/([^""]+\.png)""\)")
                .Select(m => m.Groups[1].Value).ToList();
            Assert.That(refs, Is.Not.Empty, "HustleArt.uss should reference icon textures");
            foreach (var path in refs)
                Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(path), Is.Not.Null, path + " referenced by HustleArt.uss does not load");
        }

        [Test] public void EveryIconHasAFileAndARule()
        {
            foreach (var name in IconNames)
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconDir}/{name}.png"), Is.Not.Null, name + " has no PNG in " + IconDir);
                Assert.That(Uss, Does.Match($@"\.icon--{name}\s*\{{"), name + " has no .icon-- rule in HustleArt.uss");
            }
        }

        [Test] public void EveryIconClassInUxmlHasARule()
        {
            var classes = Regex.Matches(Uxml, @"icon--([a-z]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.That(classes, Is.Not.Empty, "Hustle.uxml should place icon elements in the HUD panels");
            foreach (var name in classes)
                Assert.That(Uss, Does.Match($@"\.icon--{name}\s*\{{"), "icon--" + name + " used in Hustle.uxml has no rule in HustleArt.uss");
        }

        [Test] public void IconsAre128SquareWithAlpha()
        {
            var pngs = Directory.GetFiles(IconDir, "*.png");
            Assert.That(pngs.Length, Is.EqualTo(IconNames.Length), IconDir + " should hold exactly the " + IconNames.Length + " icon PNGs");
            foreach (var path in pngs)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(tex, Is.Not.Null, path);
                Assert.That(tex.width, Is.EqualTo(128), path + " width");
                Assert.That(tex.height, Is.EqualTo(128), path + " height");
                Assert.That(new[] { TextureFormat.RGBA32, TextureFormat.ARGB32, TextureFormat.RGBA64, TextureFormat.Alpha8, TextureFormat.DXT5, TextureFormat.BC7 },
                    Does.Contain(tex.format), path + " has no alpha channel (" + tex.format + ")");
            }
        }

        [Test] public void ArtSheetLoadsAfterBaseSheet()
        {
            var baseIndex = Uxml.IndexOf("<Style src=\"Hustle.uss\" />", System.StringComparison.Ordinal);
            var artIndex = Uxml.IndexOf("<Style src=\"HustleArt.uss\" />", System.StringComparison.Ordinal);
            Assert.That(baseIndex, Is.GreaterThanOrEqualTo(0), "Hustle.uxml lost its base stylesheet");
            Assert.That(artIndex, Is.GreaterThan(baseIndex), "HustleArt.uss must load after Hustle.uss so its rules win on ties");
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            Assert.That(tree, Is.Not.Null);
            var sheets = tree.stylesheets.Select(s => s.name).ToList();
            Assert.That(sheets, Does.Contain("Hustle").And.Contain("HustleArt"));
        }

        [Test] public void ArtSheetLeavesFontsAlone()
        {
            Assert.That(Uss, Does.Not.Contain("-unity-font-definition"));
            Assert.That(Uss, Does.Not.Contain("-unity-font-style"));
        }
    }
}
