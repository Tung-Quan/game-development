using System;
using NUnit.Framework;
using UnityEditor;

namespace HelmetHustle.Tests
{
    // Every WorldSound value must map to a real sound id that the library can resolve, so a new
    // enum member can't silently fall through to the slip default.
    public class WorldSoundTests
    {
        [Test] public void WorldSoundIdsOfMapsEveryValueToItsConstant()
        {
            Assert.That(WorldSoundIds.Of(WorldSound.BikeAlarm), Is.EqualTo(SoundIds.BikeAlarm));
            Assert.That(WorldSoundIds.Of(WorldSound.Impact), Is.EqualTo(SoundIds.ImpactClang));
            Assert.That(WorldSoundIds.Of(WorldSound.Slip), Is.EqualTo(SoundIds.Slip));
        }

        [Test] public void EveryWorldSoundIdResolvesInTheLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/HelmetHustle/Resources/SoundLibrary.asset");
            Assert.That(library, Is.Not.Null);
            foreach (WorldSound sound in Enum.GetValues(typeof(WorldSound)))
                Assert.That(library.TryGet(WorldSoundIds.Of(sound), out var entry) && entry.clips.Length > 0,
                    Is.True, WorldSoundIds.Of(sound) + " has no clip");
        }
    }
}
