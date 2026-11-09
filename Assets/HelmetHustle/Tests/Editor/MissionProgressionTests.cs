using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    // GDD 1.4 C and G: the Item List gets harder by round number and stays Hard from round 4.
    public class MissionProgressionTests
    {
        const double RoundSeconds = 200;

        [Test] public void ItemListFollowsRoundNumber()
        {
            var expected = new[]
            {
                (Difficulty: MissionDifficulty.Easy, Helmets: 2, Raincoats: 2, Mirrors: 2),
                (Difficulty: MissionDifficulty.Medium, Helmets: 3, Raincoats: 2, Mirrors: 2),
                (Difficulty: MissionDifficulty.MediumPlus, Helmets: 2, Raincoats: 3, Mirrors: 3),
                (Difficulty: MissionDifficulty.Hard, Helmets: 3, Raincoats: 3, Mirrors: 3),
                (Difficulty: MissionDifficulty.Hard, Helmets: 3, Raincoats: 3, Mirrors: 3),
            };
            var model = new Gdd33RoundModel(Bikes(), 1234);
            Assert.That(model.AddPlayer(1, "Runner"), Is.True);

            double now = 0;
            for (var round = 1; round <= expected.Length; round++)
            {
                var want = expected[round - 1];
                Assert.That(model.StartNextRound(now, RoundSeconds, 0), Is.True, $"round {round} should start");
                Assert.That(model.RoundNumber, Is.EqualTo(round));
                Assert.That(model.Difficulty, Is.EqualTo(want.Difficulty), $"round {round} difficulty");
                Assert.That(model.RequiredHelmets, Is.EqualTo(want.Helmets), $"round {round} helmets");
                Assert.That(model.RequiredRaincoats, Is.EqualTo(want.Raincoats), $"round {round} raincoats");
                Assert.That(model.RequiredMirrors, Is.EqualTo(want.Mirrors), $"round {round} mirrors");

                // Nobody deposits, so the round has no winner and the match keeps going.
                now += RoundSeconds;
                Assert.That(model.Advance(now), Is.True, $"round {round} should end");
            }
        }

        // The smallest bike list the model accepts: 4 clusters of 24, mirrors 29/48/19, 35 outside raincoats.
        internal static IEnumerable<HeistBikeDefinition> Bikes()
        {
            var nextStation = 0;
            return Enumerable.Range(0, 96).Select(id =>
            {
                var mirrorCount = id < 29 ? 0 : id < 77 ? 1 : 2;
                var trunk = nextStation++;
                var mirrors = Enumerable.Range(0, mirrorCount).Select(_ => nextStation++).ToArray();
                var raincoat = id < 35 ? nextStation++ : -1;
                return new HeistBikeDefinition(id, id % 4, trunk, mirrors, raincoat);
            }).ToArray();
        }
    }
}
