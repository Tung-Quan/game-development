using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;

namespace HelmetHustle.UITests
{
    // Font licensing and coverage contract: nothing may reference the old unlicensed Arial font,
    // and the OFL replacements (FONTS.md) must cover every character the game renders.
    public class FontLicenceTests
    {
        const string Root = "Assets/HelmetHustle";
        const string Fonts = Root + "/Fonts";
        const string ScenePath = Root + "/Scenes/CampusLevel1.unity";
        const string UssPath = Root + "/UI/Hustle.uss";
        const string SignagePath = Fonts + "/BKSignage-SDF.asset";
        static readonly string[] BannedGuids = { "37353b1ab929dea489f9e40dbbaf92da", "2e35bba7ce677e640a76b7142a345135" };
        static readonly string[] ScannedExtensions = { ".unity", ".prefab", ".asset", ".mat", ".uss", ".uxml" };

        // Matches the charset BkParkingArt.MakeFont populates the signage font with.
        const string Vietnamese =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /–.-:|" +
            "ĐđẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặĂăÂâÊêÔôƠơƯưÀàÁáÃãÈèÉéẺẻẼẽẸẹẾếỀềỂểỄễỆệ" +
            "ÌìÍíỈỉĨĩỊịÒòÓóỎỏÕõỌọỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợÙùÚúỦủŨũỤụỨứỪừỬửỮữỰựỲỳÝýỶỷỸỹỴỵ";

        [Test] public void NoAssetReferencesTheOldArialFont()
        {
            var files = Directory.GetFiles(Root, "*.*", SearchOption.AllDirectories)
                .Where(f => ScannedExtensions.Contains(Path.GetExtension(f))).ToList();
            Assert.That(files, Is.Not.Empty);
            foreach (var file in files)
                foreach (var guid in BannedGuids)
                    Assert.That(File.ReadAllText(file), Does.Not.Contain(guid), file + " still references the retired Arial font");
            Assert.That(Directory.GetFiles(Root, "Arial.ttf", SearchOption.AllDirectories), Is.Empty, "Arial.ttf must not ship in Assets");
        }

        [TestCase("BeVietnamPro-Regular-UI.asset")]
        [TestCase("BeVietnamPro-Bold-UI.asset")]
        public void UiFontAssetCoversVietnamese(string file)
        {
            var font = AssetDatabase.LoadAssetAtPath<FontAsset>(Fonts + "/" + file);
            Assert.That(font, Is.Not.Null, file);
            Assert.That(font.HasCharacters(Vietnamese, out uint[] missing, searchFallbacks: true, tryAddCharacter: true), Is.True,
                file + " missing: " + Missing(missing));
        }

        [Test]
        public void PaytoneOneCoversVietnameseLetters()
        {
            var font = AssetDatabase.LoadAssetAtPath<FontAsset>(Fonts + "/PaytoneOne-UI.asset");
            Assert.That(font, Is.Not.Null);
            string letters = new string(Vietnamese.Where(char.IsLetter).ToArray());
            Assert.That(font.HasCharacters(letters, out uint[] missing, searchFallbacks: true, tryAddCharacter: true), Is.True,
                "Paytone One missing letters: " + Missing(missing));
        }

        [Test]
        public void UiFallbackCoversStatusSymbols()
        {
            // Ready/lobby status strings use check and cross marks that only the fallback carries.
            var font = AssetDatabase.LoadAssetAtPath<FontAsset>(Fonts + "/BeVietnamPro-Regular-UI.asset");
            Assert.That(font.HasCharacters("✓✗", out uint[] missing, searchFallbacks: true, tryAddCharacter: true), Is.True,
                "status symbols missing: " + Missing(missing));
        }

        [Test]
        public void EverySceneTextUsesSignageFontWithFullCoverage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save or discard open scene changes before running font tests.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                var signage = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SignagePath);
                Assert.That(signage, Is.Not.Null, SignagePath);
                var texts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);
                Assert.That(texts, Is.Not.Empty);
                foreach (var t in texts)
                {
                    Assert.That(t.font, Is.SameAs(signage), t.name + " uses " + (t.font == null ? "no font" : t.font.name));
                    Assert.That(signage.HasCharacters(t.text, out uint[] missing, searchFallbacks: true, tryAddCharacter: true), Is.True,
                        t.name + " missing: " + Missing(missing));
                }
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void UssFontDefinitionsResolve()
        {
            var uss = File.ReadAllText(UssPath);
            var refs = Regex.Matches(uss, "-unity-font-definition:\\s*url\\(\"project://database/([^\"]+)\"\\)")
                .Select(m => m.Groups[1].Value).ToList();
            Assert.That(refs, Is.Not.Empty, "Hustle.uss should pin its fonts via -unity-font-definition");
            foreach (var path in refs)
                Assert.That(AssetDatabase.LoadAssetAtPath<FontAsset>(path), Is.Not.Null, path + " referenced by Hustle.uss does not load");
            foreach (var cls in new[] { "screen", "game-title", "screen-heading", "window-header" })
                Assert.That(uss, Does.Match($"\\.{cls}\\s*\\{{[^}}]*-unity-font-definition"), "." + cls + " has no font definition");
        }

        static string Missing(uint[] missing) => missing == null ? "" : string.Join(" ", missing.Select(c => $"U+{c:X4}"));
    }
}
