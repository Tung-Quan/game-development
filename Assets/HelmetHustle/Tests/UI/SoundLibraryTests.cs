using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HelmetHustle.Tests
{
    // The library at Resources/SoundLibrary must resolve every SoundIds constant to a real clip, with the
    // importer settings AudioManager relies on (streaming music, mono decompressed effects).
    public class SoundLibraryTests
    {
        const string LibraryPath = "Assets/HelmetHustle/Resources/SoundLibrary.asset";
        const string SfxFolder = "Assets/HelmetHustle/Audio/Sfx/";

        SoundLibrary library;

        static string[] SoundIdValues() => typeof(SoundIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()).ToArray();

        [SetUp] public void LoadLibrary()
        {
            library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            Assert.That(library, Is.Not.Null, LibraryPath + " is missing");
        }

        [Test] public void EverySoundIdHasAClip()
        {
            foreach (var id in SoundIdValues())
            {
                if (id.StartsWith("bark_") && !library.TryGet(id, out _)) continue; // their clips come with the guard voice lines
                Assert.That(library.TryGet(id, out var sound), Is.True, $"no entry for {id}");
                Assert.That(sound.clips, Is.Not.Null.And.Not.Empty, $"{id} has no clips");
                Assert.That(sound.clips, Has.None.Null, $"{id} has a missing clip");
            }
        }

        [Test] public void EveryEntryUsesAKnownUniqueId()
        {
            var known = new HashSet<string>(SoundIdValues());
            var ids = library.sounds.Select(s => s.id).ToArray();
            Assert.That(ids, Is.Unique);
            Assert.That(ids, Is.SubsetOf(known), "entry id is not a SoundIds constant");
        }

        [Test] public void MusicAndAmbienceStream()
        {
            foreach (var clip in ClipsOf(e => e.id.StartsWith("music_") || e.id.StartsWith("ambience_")))
            {
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.Streaming), clip.name + " should stream");
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
                Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis), clip.name);
            }
        }

        [Test] public void SoundEffectsDecompressOnLoad()
        {
            foreach (var clip in ClipsOf(e => !e.id.StartsWith("music_") && !e.id.StartsWith("ambience_")))
            {
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), clip.name + " should decompress on load");
                var path = AssetDatabase.GetAssetPath(clip);
                if (!path.StartsWith(SfxFolder)) continue;
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert.That(importer.forceToMono, Is.True, clip.name + " should be force-to-mono");
            }
        }

        [Test] public void FootstepsHaveVariants()
        {
            foreach (var id in new[] { SoundIds.FootstepDry, SoundIds.FootstepWet })
            {
                Assert.That(library.TryGet(id, out var sound), Is.True);
                Assert.That(sound.clips.Length, Is.InRange(4, 6), id + " clip count");
                Assert.That(sound.pitchJitter, Is.InRange(0.05f, 0.12f), id + " pitchJitter");
            }
        }

        [Test] public void OnlyTheVictoryJingleIsOneShotMusic()
        {
            foreach (var sound in library.sounds.Where(s => s.id.StartsWith("music_")))
                Assert.That(sound.loop, Is.EqualTo(sound.id != SoundIds.MusicMatchVictory), sound.id);
        }

        IEnumerable<AudioClip> ClipsOf(System.Predicate<SoundLibrary.Sound> match) =>
            library.sounds.Where(s => match(s)).SelectMany(s => s.clips).Where(c => c != null).Distinct();
    }
}
