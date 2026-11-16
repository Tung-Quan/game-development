using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    // GDD 1.7 "In the lobby": the host can start only when at least 2 players are ready.
    public class LobbyReadyTests
    {
        const int MinReady = 2;
        const ulong A = 1, B = 2, C = 3;

        static Gdd33RoundModel Lobby(params ulong[] ids)
        {
            var model = new Gdd33RoundModel(TestBikes.Create(), 1234);
            foreach (var id in ids) Assert.That(model.AddPlayer(id, "P" + id), Is.True);
            return model;
        }

        [Test] public void NobodyIsReadyOnJoining()
        {
            var model = Lobby(A, B);
            Assert.That(model.ReadyCount, Is.Zero);
            Assert.That(model.CanStartRound(MinReady), Is.False);
        }

        [Test] public void OneReadyPlayerIsNotEnough()
        {
            var model = Lobby(A, B, C);
            Assert.That(model.SetReady(A, true), Is.True);
            Assert.That(model.CanStartRound(MinReady), Is.False);
        }

        [Test] public void TwoReadyPlayersCanStartEvenIfOthersAreNot()
        {
            var model = Lobby(A, B, C);
            model.SetReady(A, true); model.SetReady(B, true);
            Assert.That(model.ReadyCount, Is.EqualTo(2));
            Assert.That(model.CanStartRound(MinReady), Is.True);
        }

        [Test] public void PlayerCanCancelReady()
        {
            var model = Lobby(A, B);
            model.SetReady(A, true); model.SetReady(B, true);
            Assert.That(model.SetReady(B, false), Is.True);
            Assert.That(model.CanStartRound(MinReady), Is.False);
        }

        [Test] public void ReadyPlayerWhoLeavesNoLongerCounts()
        {
            var model = Lobby(A, B);
            model.SetReady(A, true); model.SetReady(B, true);
            model.RemovePlayer(B);
            Assert.That(model.ReadyCount, Is.EqualTo(1));
            Assert.That(model.CanStartRound(MinReady), Is.False);
        }

        [Test] public void UnknownPlayerCannotSetReady()
        {
            var model = Lobby(A);
            Assert.That(model.SetReady(B, true), Is.False);
            Assert.That(model.ReadyCount, Is.Zero);
        }

        [Test] public void ReadyCannotChangeOnceTheMatchHasStarted()
        {
            var model = Lobby(A, B);
            model.SetReady(A, true); model.SetReady(B, true);
            Assert.That(model.StartNextRound(0, 200, 0), Is.True);
            Assert.That(model.SetReady(A, false), Is.False);
        }

        [Test] public void LaterRoundsDoNotNeedReadyAgain()
        {
            var model = Lobby(A, B);
            model.SetReady(A, true); model.SetReady(B, true);
            model.StartNextRound(0, 200, 0); model.Advance(200);
            Assert.That(model.Phase, Is.EqualTo(RoundPhase.Results));
            Assert.That(model.CanStartRound(MinReady), Is.True);
        }

        [Test] public void MatchCannotStartFromTheLobbyBelowTheMinimum()
        {
            var model = Lobby(A, B);
            model.SetReady(A, true);
            Assert.That(model.StartNextRound(0, 200, 0, MinReady), Is.False);
            Assert.That(model.Phase, Is.EqualTo(RoundPhase.Waiting));
            Assert.That(model.RoundNumber, Is.Zero);

            model.SetReady(B, true);
            Assert.That(model.StartNextRound(0, 200, 0, MinReady), Is.True);
        }

        [Test] public void SoloPracticeStartsWithNoReadyPlayers()
        {
            var model = Lobby(A);
            Assert.That(model.CanStartRound(0), Is.True);
            Assert.That(model.StartNextRound(0, 200, 0, 0), Is.True);
        }
    }
}
