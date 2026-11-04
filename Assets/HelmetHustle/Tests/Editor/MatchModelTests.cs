using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    public class MatchModelTests
    {
        static MatchModel NewMatch(int capacity = 4)
        {
            var match = new MatchModel(new[] {
                new ItemState(0, ItemKind.Helmet), new ItemState(1, ItemKind.Helmet),
                new ItemState(2, ItemKind.Raincoat, true), new ItemState(3, ItemKind.Mirror)
            }, new[] { new ObjectiveRule(ItemKind.Helmet), new ObjectiveRule(ItemKind.Raincoat), new ObjectiveRule(ItemKind.Mirror) },
                new LockerPuzzle(4, 2, 7), capacity);
            match.AddPlayer(0, "A"); match.AddPlayer(1, "B"); match.Start(10, 60);
            return match;
        }

        [Test] public void ConcurrentPickupHasExactlyOneWinner()
        {
            var m = NewMatch();
            Assert.That(m.TryPickup(0, 0, 0, 11), Is.True);
            Assert.That(m.TryPickup(1, 0, 0, 11), Is.False);
            Assert.That(m.Inventory(0).Length + m.Inventory(1).Length, Is.EqualTo(1));
        }
        [Test] public void AllObjectivesEarlyDoesNotFinish()
        {
            var m = NewMatch(); m.TryUnlock(0, "427", 11);
            m.TryPickup(0, 0, 0, 12); m.TryPickup(0, 2, 0, 12); m.TryPickup(0, 3, 0, 12);
            Assert.That(m.Score(0), Is.EqualTo(300));
            Assert.That(m.Phase, Is.EqualTo(RoundPhase.Playing));
        }
        [Test] public void TransfersReverseProgressAndCannotFarmRewards()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11);
            for (int i = 1; i <= 10; i++)
                Assert.That(m.TrySteal((ulong)(i % 2), (ulong)(1 - i % 2), 0, i, 12 + i), Is.True);
            Assert.That(m.Score(0) + m.Score(1), Is.EqualTo(100));
            m.Advance(70); m.Advance(71);
            Assert.That(m.Results.Count, Is.EqualTo(2));
            Assert.That(m.Results.Sum(r => r.Score), Is.EqualTo(100));
        }
        [Test] public void DuplicatesGiveNoAdditionalObjectivePoints()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11); m.TryPickup(0, 1, 0, 11);
            Assert.That(m.Score(0), Is.EqualTo(100));
        }
        [Test] public void DepartureOnlyReturnsCurrentlyHeldItems()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11); m.TryPickup(0, 1, 0, 11);
            m.TrySteal(1, 0, 0, 1, 12); m.RemovePlayer(0, 13);
            Assert.That(m.Items[0].Holder, Is.EqualTo(1UL));
            Assert.That(m.Items[1].Holder, Is.Null);
            Assert.That(m.Phase, Is.EqualTo(RoundPhase.Playing));
            Assert.That(m.Deadline, Is.EqualTo(70));
        }
        [Test] public void ExactDeadlineRejectsTransferAndFreezesSnapshot()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11);
            Assert.That(m.TrySteal(1, 0, 0, 1, 70), Is.False);
            Assert.That(m.Results.Single(r => r.PlayerId == 0).Score, Is.EqualTo(100));
            m.RemovePlayer(0, 71);
            Assert.That(m.Results.Single(r => r.PlayerId == 0).Score, Is.EqualTo(100));
        }
        [Test] public void DepartureBeforeDeadlineExcludesPlayerFromResults()
        {
            var m = NewMatch(); m.RemovePlayer(1, 69); m.Advance(70);
            Assert.That(m.Results.Select(r => r.PlayerId), Is.EqualTo(new[] { 0UL }));
        }
        [Test] public void CaptureResetsItemsAndPreventsActionsDuringPenalty()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11);
            Assert.That(m.Capture(0, 12, 4), Is.True);
            Assert.That(m.Items[0].Holder, Is.Null);
            Assert.That(m.TryPickup(0, 0, 2, 15.99), Is.False);
            Assert.That(m.TryPickup(0, 0, 2, 16), Is.True);
        }
        [Test] public void StaleRevisionAndFullInventoryRejectWithoutMutation()
        {
            var m = NewMatch(1); m.TryPickup(0, 0, 0, 11);
            Assert.That(m.TryPickup(0, 1, 0, 12), Is.False);
            Assert.That(m.TrySteal(1, 0, 0, 0, 12), Is.False);
            Assert.That(m.Items[0].Holder, Is.EqualTo(0UL));
        }
        [Test] public void LockerNeedsCorrectCodeAndHasExactlyOneSolution()
        {
            var m = NewMatch();
            Assert.That(m.Puzzle.CountSolutions(), Is.EqualTo(1));
            Assert.That(m.TryPickup(0, 2, 0, 11), Is.False);
            Assert.That(m.TryUnlock(0, "472", 11), Is.False);
            Assert.That(m.TryUnlock(0, "427", 11), Is.True);
            Assert.That(m.TryPickup(0, 2, 0, 11), Is.True);
        }
        [Test] public void TiesHaveEqualRankAndPartialObjectivesStillReward()
        {
            var m = NewMatch(); m.TryPickup(0, 0, 0, 11); m.TryPickup(1, 3, 0, 11); m.Advance(70);
            Assert.That(m.Results.All(r => r.Score == 100 && r.Rank == 1), Is.True);
        }
        [Test] public void NoLateJoinAndNoResultForAbortedRound()
        {
            var m = NewMatch(); Assert.That(m.AddPlayer(2, "late"), Is.False);
            m.Abort(); m.Advance(90);
            Assert.That(m.Phase, Is.EqualTo(RoundPhase.Aborted)); Assert.That(m.Results, Is.Empty);
        }
    }
}
