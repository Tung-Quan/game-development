using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.UITests
{
    // GDD 1.6 screen texts and orderings that HustleUI derives from replicated state.
    public class HustleUITextTests
    {
        static ResultRow Row(ulong id, string name, int rank, int wins, bool full = false, int count = 0) =>
            new ResultRow { playerId = id, name = name, rank = rank, roundWins = wins, fullList = full, depositedCount = count };

        [Test] public void RosterLinesGiveNameAndReadyState()
        {
            var roster = HustleUI.ParseRoster("An  -  READY\nBình  -  not ready\nJean-Luc  -  READY");
            Assert.That(roster.Select(r => r.Name), Is.EqualTo(new[] { "An", "Bình", "Jean-Luc" }));
            Assert.That(roster.Select(r => r.Ready), Is.EqualTo(new[] { true, false, true }));
        }

        [Test] public void EmptyRosterHasNoPlayers()
        {
            Assert.That(HustleUI.ParseRoster(""), Is.Empty);
            Assert.That(HustleUI.ParseRoster(null), Is.Empty);
            Assert.That(HustleUI.ParseRoster("\n\n"), Is.Empty);
        }

        [Test] public void RosterLineWithoutStatusKeepsTheWholeName()
        {
            var roster = HustleUI.ParseRoster("Trúc  -  maybe");
            Assert.That(roster.Single().Name, Is.EqualTo("Trúc  -  maybe"));
            Assert.That(roster.Single().Ready, Is.False);
        }

        [Test] public void ItemListRowsShowCountTickAndValues()
        {
            Assert.That(HustleUI.ItemCount(1, 2), Is.EqualTo("1/2"));
            Assert.That(HustleUI.ItemCount(2, 2), Is.EqualTo("2/2 ✓"));
            Assert.That(HustleUI.ItemCount(0, 0), Is.EqualTo("0/0"), "an empty request is not ticked");
            Assert.That(HustleUI.ItemValues(new[] { 200, 300 }), Is.EqualTo("200 + 300"));
            Assert.That(HustleUI.ItemValues(new int[0]), Is.EqualTo("–"));
            Assert.That(HustleUI.ItemValues(new[] { 1350 }), Is.EqualTo("1,350"));
        }

        [Test] public void DepositedValuesKeepOnlyTheRequestedKind()
        {
            var deposited = new[]
            {
                new LootEntry { kind = (int)ItemKind.Raincoat, value = 200 },
                new LootEntry { kind = (int)ItemKind.Helmet, value = 550 },
                new LootEntry { kind = (int)ItemKind.Raincoat, value = 300 },
            };
            Assert.That(HustleUI.DepositedValues(deposited, ItemKind.Raincoat), Is.EqualTo(new[] { 200, 300 }));
            Assert.That(HustleUI.DepositedValues(deposited, ItemKind.Mirror), Is.Empty);
        }

        [Test] public void ResultsItemListCellIsCompleteOrCount()
        {
            Assert.That(HustleUI.ResultItemListCell(Row(1, "A", 1, 0, true, 6), 6), Is.EqualTo("Complete ✓"));
            Assert.That(HustleUI.ResultItemListCell(Row(2, "B", 2, 0, false, 4), 6), Is.EqualTo("4 / 6 ✗"));
        }

        [Test] public void SecondsAreRoundedOrADash()
        {
            Assert.That(HustleUI.FormatSeconds(96.2), Is.EqualTo("96 s"));
            Assert.That(HustleUI.FormatSeconds(-1), Is.EqualTo("–"));
        }

        [Test] public void DaiCaPraisesOnlyTheRoundWinner()
        {
            Assert.That(HustleUI.ResultsDaiCaLine(1), Is.EqualTo(HustleUI.DaiCaRoundWin));
            Assert.That(HustleUI.ResultsDaiCaLine(2), Is.EqualTo(HustleUI.DaiCaRoundLoss));
            Assert.That(HustleUI.ResultsDaiCaLine(0), Is.EqualTo(HustleUI.DaiCaRoundLoss));
            Assert.That(HustleUI.VictoryDaiCaLine(true), Is.EqualTo(HustleUI.DaiCaMatchWin));
            Assert.That(HustleUI.VictoryDaiCaLine(false), Is.EqualTo(HustleUI.DaiCaMatchLoss));
            Assert.That(HustleUI.BriefingLine(1), Is.EqualTo(HustleUI.DaiCaFirstBriefing));
            Assert.That(HustleUI.BriefingLine(3), Is.EqualTo(HustleUI.DaiCaLaterBriefing));
        }

        [Test] public void ForfeitChangesHeadingAndWinnerPrefix()
        {
            Assert.That(HustleUI.ResultsHeading(new ResultTable()), Is.EqualTo("TIME'S UP"));
            Assert.That(HustleUI.WinnerPrefix(new ResultTable()), Is.EqualTo("MATCH WINNER"));
            var forfeit = new ResultTable { matchFinished = true, wonByForfeit = true };
            Assert.That(HustleUI.ResultsHeading(forfeit), Is.EqualTo("EVERYONE ELSE LEFT"));
            Assert.That(HustleUI.WinnerPrefix(forfeit), Is.EqualTo("WINNER BY FORFEIT"));
        }

        [Test] public void PodiumSortsByWinsThenRankWithUnrankedLast()
        {
            var table = new ResultTable
            {
                matchFinished = true, matchWinnerId = 3,
                rows = new[] { Row(1, "A", 0, 1), Row(2, "B", 2, 1), Row(3, "C", 1, 3), Row(4, "D", 3, 2) },
            };
            Assert.That(HustleUI.PodiumOrder(table).Select(r => r.name), Is.EqualTo(new[] { "C", "D", "B", "A" }));
            Assert.That(HustleUI.PodiumOrder(null), Is.Empty);
        }

        [Test] public void MatchScoreCallsTheLocalPlayerYou()
        {
            var table = new ResultTable { rows = new[] { Row(1, "An", 1, 2), Row(2, "Bình", 2, 1) } };
            Assert.That(HustleUI.MatchScore(table, 2), Is.EqualTo("Match score:  An 2  ·  You 1   (first to 3 wins)"));
            Assert.That(HustleUI.MatchScore(new ResultTable(), 1), Is.Empty);
        }

        [Test] public void CharacterCardsReadTheConfig()
        {
            // Values differ from the defaults, so the cards cannot pass by repeating hard-coded numbers.
            var config = ScriptableObject.CreateInstance<HustleConfig>();
            config.runnerSprintSpeed = 5.5f; config.sprintSpeed = 4.2f; config.technicianMultiplier = .7f;
            config.standardCapacity = 9; config.carrierCapacity = 15;
            try
            {
                Assert.That(HustleUI.CharacterStats(PlayerCharacter.Runner, config), Is.EqualTo("Sprint 5.5 m/s\nInteract ×1.0\nBackpack 9"));
                Assert.That(HustleUI.CharacterStats(PlayerCharacter.Technician, config), Is.EqualTo("Sprint 4.2 m/s\nInteract ×0.7\nBackpack 9"));
                Assert.That(HustleUI.CharacterStats(PlayerCharacter.Carrier, config), Is.EqualTo("Sprint 4.2 m/s\nInteract ×1.0\nBackpack 15"));
                Assert.That(HustleUI.CharacterFlavour(PlayerCharacter.Carrier, config), Is.EqualTo("Carries 6 more"));
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test] public void GuardEyeShowsChaseFromAnyNearbyGuard()
        {
            Assert.That(HustleUI.NearestGuardAlert(new[] { (5f, GuardMode.Patrol), (18f, GuardMode.Chase) }), Is.EqualTo(HustleUI.GuardAlert.Chase));
            Assert.That(HustleUI.NearestGuardAlert(new[] { (25f, GuardMode.Chase) }), Is.EqualTo(HustleUI.GuardAlert.None));
        }

        [Test] public void GuardEyeShowsInvestigateOnlyForTheNearestGuard()
        {
            Assert.That(HustleUI.NearestGuardAlert(new[] { (12f, GuardMode.Investigate), (4f, GuardMode.Patrol) }), Is.EqualTo(HustleUI.GuardAlert.None));
            Assert.That(HustleUI.NearestGuardAlert(new[] { (4f, GuardMode.Investigate), (12f, GuardMode.Patrol) }), Is.EqualTo(HustleUI.GuardAlert.Investigate));
            Assert.That(HustleUI.NearestGuardAlert(new (float, GuardMode)[0]), Is.EqualTo(HustleUI.GuardAlert.None));
        }

        [Test] public void DifficultyNamesFollowTheRoundOrder()
        {
            Assert.That(Enumerable.Range(0, 4).Select(HustleUI.DifficultyName), Is.EqualTo(new[] { "EASY", "MEDIUM", "MEDIUM+", "HARD" }));
        }
    }
}
