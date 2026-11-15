using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    // GDD 1.7 Disconnect Handling, plus the "command after the deadline" row.
    public class DisconnectRulesTests
    {
        const double RoundSeconds = 200;
        const ulong A = 1, B = 2, C = 3;

        static Gdd33RoundModel StartedRound(params ulong[] ids)
        {
            var model = new Gdd33RoundModel(TestBikes.Create(), 1234);
            foreach (var id in ids) Assert.That(model.AddPlayer(id, "P" + id), Is.True);
            Assert.That(model.StartNextRound(0, RoundSeconds, 0), Is.True);
            return model;
        }

        static int WorldItem(Gdd33RoundModel model, ItemKind kind)
        {
            for (var id = 0; model.Item(id) != null; id++)
                if (model.Item(id).Kind == kind && model.Item(id).Location == LootLocation.World) return id;
            Assert.Fail("No " + kind + " left in the world.");
            return -1;
        }

        static int TakeHelmet(Gdd33RoundModel model, ulong player)
        {
            var item = WorldItem(model, ItemKind.Helmet);
            Assert.That(model.TakeWorldItem(player, item), Is.True);
            return item;
        }

        static int DepositHelmet(Gdd33RoundModel model, ulong player, double now)
        {
            var item = TakeHelmet(model, player);
            Assert.That(model.JoinDepositQueue(player), Is.True);
            Assert.That(model.CompleteDeposit(player, now).accepted, Is.EqualTo(1));
            return item;
        }

        [Test] public void LeaverCarriedLootReturnsToTheWorld()
        {
            var model = StartedRound(A, B, C);
            var item = TakeHelmet(model, A);

            model.RemovePlayer(A);

            Assert.That(model.Item(item).Location, Is.EqualTo(LootLocation.World));
            Assert.That(model.Item(item).Holder, Is.Null);
            Assert.That(model.Player(A).Inventory, Is.Empty);
        }

        [Test] public void LeaverIsRemovedFromTheDepositQueue()
        {
            var model = StartedRound(A, B, C);
            TakeHelmet(model, A);
            Assert.That(model.JoinDepositQueue(A), Is.True);

            model.RemovePlayer(A);

            Assert.That(model.IsQueueProtected(A), Is.False);
            Assert.That(model.DepositQueueHead, Is.Null);
        }

        [Test] public void LootAlreadyStolenFromLeaverStaysWithTheThief()
        {
            var model = StartedRound(A, B, C);
            var item = TakeHelmet(model, A);
            Assert.That(model.TrySteal(B, A, item), Is.True);

            model.RemovePlayer(A);

            Assert.That(model.Item(item).Holder, Is.EqualTo(B));
            Assert.That(model.Player(B).Inventory, Does.Contain(item));
        }

        [Test] public void LeaverDepositStaysButCountsForNoOne()
        {
            var model = StartedRound(A, B, C);
            var deposited = DepositHelmet(model, A, 10);
            DepositHelmet(model, B, 20);

            model.RemovePlayer(A);
            model.Advance(RoundSeconds);

            Assert.That(model.Item(deposited).Location, Is.EqualTo(LootLocation.Deposited));
            Assert.That(model.Results.Select(r => r.PlayerId), Has.No.Member(A));
            Assert.That(model.RoundWinner, Is.EqualTo(B));
        }

        [Test] public void RoundHasNoWinnerWhenOnlyTheLeaverDeposited()
        {
            var model = StartedRound(A, B, C);
            DepositHelmet(model, A, 10);

            model.RemovePlayer(A);
            model.Advance(RoundSeconds);

            Assert.That(model.RoundWinner, Is.Null);
        }

        [Test] public void ActionsAreRefusedOnceTheDeadlinePasses()
        {
            var model = StartedRound(A, B);
            Assert.That(model.CanAct(A, RoundSeconds - .01), Is.True);
            Assert.That(model.CanAct(A, RoundSeconds), Is.False);
            Assert.That(model.CanBuy(A, 1, 0, RoundSeconds, out _), Is.False);
        }

        [Test] public void RoundResultIsFrozenAfterItEnds()
        {
            var model = StartedRound(A, B);
            DepositHelmet(model, A, 10);

            Assert.That(model.Advance(RoundSeconds), Is.True);
            var cash = model.Player(A).Cash;
            var wins = model.Player(A).RoundWins;

            Assert.That(model.Advance(RoundSeconds + 1), Is.False);
            Assert.That(model.Player(A).Cash, Is.EqualTo(cash));
            Assert.That(model.Player(A).RoundWins, Is.EqualTo(wins));
            Assert.That(model.Results.Count, Is.EqualTo(2));
        }

        [Test] public void LeavingDoesNotChangeTheRoundTimer()
        {
            var model = StartedRound(A, B, C);
            var deadline = model.Deadline;

            model.RemovePlayer(C);

            Assert.That(model.Deadline, Is.EqualTo(deadline));
            Assert.That(model.Phase, Is.EqualTo(RoundPhase.Playing));
        }

        [Test] public void MatchContinuesWhileTwoPlayersRemain()
        {
            var model = StartedRound(A, B, C);

            model.RemovePlayer(C);

            Assert.That(model.MatchFinished, Is.False);
            Assert.That(model.MatchWinner, Is.Null);
        }

        [Test] public void LeavingTheLobbyIsNotAForfeit()
        {
            var model = new Gdd33RoundModel(TestBikes.Create(), 1234);
            model.AddPlayer(A, "A"); model.AddPlayer(B, "B");

            model.RemovePlayer(B);

            Assert.That(model.MatchFinished, Is.False);
            Assert.That(model.Phase, Is.EqualTo(RoundPhase.Waiting));
        }

        [Test] public void LeaverToolsAreLost()
        {
            var model = StartedRound(A, B, C);
            Assert.That(model.BuyTools(A, 1, 1), Is.True);

            model.RemovePlayer(A);

            Assert.That(model.Player(A).Lockpicks, Is.Zero);
            Assert.That(model.Player(A).Wrenches, Is.Zero);
        }

        [Test] public void LeaverBetweenRoundsIsRemovedFromResultsAndRanksClose()
        {
            var model = StartedRound(A, B, C);
            DepositHelmet(model, A, 10); DepositHelmet(model, B, 20); DepositHelmet(model, C, 30);
            model.Advance(RoundSeconds);
            var roundWinner = model.RoundWinner.Value;
            var version = model.ResultsVersion;

            model.RemovePlayer(roundWinner);

            Assert.That(model.Results.Select(r => r.PlayerId), Has.No.Member(roundWinner));
            Assert.That(model.Results.Select(r => r.Rank).OrderBy(r => r), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(model.ResultsVersion, Is.GreaterThan(version), "results changed, so they must be sent again");
            Assert.That(model.MatchFinished, Is.False);
        }

        [Test] public void RoundWinPassesToTheNextPlayerWhenTheWinnerLeavesBetweenRounds()
        {
            var model = StartedRound(A, B, C);
            DepositHelmet(model, A, 10); DepositHelmet(model, B, 20); DepositHelmet(model, C, 30);
            model.Advance(RoundSeconds);
            var first = model.RoundWinner.Value;
            var second = model.Results.Single(r => r.Rank == 2);
            var secondId = second.PlayerId;
            var cash = model.Player(secondId).Cash; var reward = second.CashReward;

            model.RemovePlayer(first);

            var row = model.Results.Single(r => r.PlayerId == secondId);
            Assert.That(model.RoundWinner, Is.EqualTo(secondId));
            Assert.That(model.Player(secondId).RoundWins, Is.EqualTo(1));
            Assert.That(row.Rank, Is.EqualTo(1));
            Assert.That(row.RoundWins, Is.EqualTo(1));
            // The lose bonus (5) already paid is topped up to the winner bonus (8).
            Assert.That(model.Player(secondId).Cash, Is.EqualTo(cash + 3));
            Assert.That(row.CashReward, Is.EqualTo(reward + 3));
            Assert.That(row.CashEnd, Is.EqualTo(cash + 3));
        }

        [Test] public void RoundWinDoesNotPassToAPlayerWhoDepositedNothing()
        {
            var model = StartedRound(A, B, C);
            DepositHelmet(model, A, 10);
            model.Advance(RoundSeconds);

            model.RemovePlayer(A);

            Assert.That(model.RoundWinner, Is.Null);
            Assert.That(model.Player(B).RoundWins, Is.Zero);
            Assert.That(model.Player(C).RoundWins, Is.Zero);
        }

        [Test] public void NonWinnerLeavingBetweenRoundsChangesNoWins()
        {
            var model = StartedRound(A, B, C);
            DepositHelmet(model, A, 10); DepositHelmet(model, B, 20); DepositHelmet(model, C, 30);
            model.Advance(RoundSeconds);
            var first = model.RoundWinner.Value;
            var last = model.Results.Single(r => r.Rank == 3).PlayerId;

            model.RemovePlayer(last);

            Assert.That(model.RoundWinner, Is.EqualTo(first));
            Assert.That(model.Players.Values.Sum(p => p.RoundWins), Is.EqualTo(1));
        }

        [Test] public void PassedRoundWinCanFinishTheMatch()
        {
            var model = StartedRound(A, B, C);
            double now = 0;
            for (var round = 1; round <= 2; round++)
            {
                if (round > 1) Assert.That(model.StartNextRound(now, RoundSeconds, 0), Is.True);
                DepositHelmet(model, B, now + 10); now += RoundSeconds; Assert.That(model.Advance(now), Is.True);
            }
            Assert.That(model.StartNextRound(now, RoundSeconds, 0), Is.True);
            // Round 3: A deposits two helmets and wins it; B deposits one and is second, with two wins already.
            DepositHelmet(model, A, now + 10); DepositHelmet(model, A, now + 20); DepositHelmet(model, B, now + 30);
            now += RoundSeconds; Assert.That(model.Advance(now), Is.True);
            Assert.That(model.RoundWinner, Is.EqualTo(A));
            Assert.That(model.MatchFinished, Is.False);

            model.RemovePlayer(A);

            Assert.That(model.Player(B).RoundWins, Is.EqualTo(3));
            Assert.That(model.MatchFinished, Is.True);
            Assert.That(model.MatchWinner, Is.EqualTo(B));
            Assert.That(model.WonByForfeit, Is.False);
            Assert.That(model.Results.Select(r => r.PlayerId), Is.EquivalentTo(new[] { B, C }));
        }

        [Test] public void LeaverRoundWinsDoNotCount()
        {
            var model = StartedRound(A, B, C);
            double now = 0;
            DepositHelmet(model, A, now + 10); now += RoundSeconds; model.Advance(now);
            model.StartNextRound(now, RoundSeconds, 0);
            DepositHelmet(model, A, now + 10); now += RoundSeconds; model.Advance(now);
            Assert.That(model.Player(A).RoundWins, Is.EqualTo(2));

            model.RemovePlayer(A);

            for (var bWins = 1; bWins <= 3; bWins++)
            {
                Assert.That(model.MatchFinished, Is.False, $"before B's win {bWins}");
                Assert.That(model.StartNextRound(now, RoundSeconds, 0), Is.True);
                DepositHelmet(model, B, now + 10); now += RoundSeconds; Assert.That(model.Advance(now), Is.True);
            }
            Assert.That(model.MatchWinner, Is.EqualTo(B));
        }

        [Test] public void PlayersLeavingOneByOneEndInAForfeit()
        {
            var model = StartedRound(A, B, C);

            model.RemovePlayer(C);
            Assert.That(model.MatchFinished, Is.False);

            model.RemovePlayer(B);
            Assert.That(model.MatchFinished, Is.True);
            Assert.That(model.MatchWinner, Is.EqualTo(A));
        }

        [Test] public void ForfeitBetweenRoundsKeepsTheRewardAlreadyEarned()
        {
            var model = StartedRound(A, B);
            DepositHelmet(model, A, 10);
            model.Advance(RoundSeconds);
            var reward = model.Results.Single(r => r.PlayerId == A).CashReward;
            Assert.That(reward, Is.GreaterThan(0));

            model.RemovePlayer(B);

            Assert.That(model.Results.Single().CashReward, Is.EqualTo(reward));
            Assert.That(model.Results.Single().Rank, Is.EqualTo(1));
            Assert.That(model.RoundWinner, Is.EqualTo(A));
        }

        [Test] public void LeavingAfterAFinishedMatchKeepsTheFinalResults()
        {
            var model = StartedRound(A, B, C);
            double now = 0;
            for (var round = 1; round <= 3; round++)
            {
                if (round > 1) Assert.That(model.StartNextRound(now, RoundSeconds, 0), Is.True);
                DepositHelmet(model, B, now + 10); now += RoundSeconds; model.Advance(now);
            }
            Assert.That(model.MatchWinner, Is.EqualTo(B));

            var version = model.ResultsVersion;
            model.RemovePlayer(B);
            model.RemovePlayer(C);

            Assert.That(model.ResultsVersion, Is.EqualTo(version), "final results are not sent again");
            Assert.That(model.MatchWinner, Is.EqualTo(B));
            Assert.That(model.WonByForfeit, Is.False);
            Assert.That(model.Results.Select(r => r.PlayerId), Is.EquivalentTo(new[] { A, B, C }));
        }

        [Test] public void LastPlayerWinsByForfeitDuringARound()
        {
            var model = StartedRound(A, B);
            TakeHelmet(model, A);
            Assert.That(model.JoinDepositQueue(A), Is.True);

            model.RemovePlayer(B);

            Assert.That(model.MatchFinished, Is.True);
            Assert.That(model.WonByForfeit, Is.True);
            Assert.That(model.MatchWinner, Is.EqualTo(A));
            Assert.That(model.Phase, Is.EqualTo(RoundPhase.Results));
            Assert.That(model.IsQueueProtected(A), Is.False);
            Assert.That(model.CanAct(A, 50), Is.False);
            Assert.That(model.Results.Select(r => r.PlayerId), Is.EqualTo(new[] { A }));
        }

        [Test] public void LastPlayerWinsByForfeitBetweenRounds()
        {
            var model = StartedRound(A, B);
            model.Advance(RoundSeconds);

            model.RemovePlayer(B);

            Assert.That(model.MatchFinished, Is.True);
            Assert.That(model.WonByForfeit, Is.True);
            Assert.That(model.MatchWinner, Is.EqualTo(A));
            Assert.That(model.Results.Select(r => r.PlayerId), Is.EqualTo(new[] { A }));
            Assert.That(model.StartNextRound(RoundSeconds + 1, RoundSeconds, 0), Is.False);
        }
    }
}
