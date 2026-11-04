using System;
using System.IO;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    public class RewardLedgerTests
    {
        string folder;
        [SetUp] public void Setup() { folder = Path.Combine(Path.GetTempPath(), "HelmetHustleTests", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); }
        [TearDown] public void Cleanup() { Directory.Delete(folder, true); }
        [Test] public void RestartAndReplayCannotCreditTwice()
        {
            var path = Path.Combine(folder, "rewards.txt"); var match = Guid.NewGuid().ToString("N"); var player = Guid.NewGuid().ToString("N");
            Assert.That(RewardLedger.Credit(path, match, player, 200), Is.True);
            Assert.That(RewardLedger.Balance(path), Is.EqualTo(200));
            Assert.That(RewardLedger.Credit(path, match, player, 200), Is.False);
            Assert.That(RewardLedger.Balance(path), Is.EqualTo(200));
            Assert.That(RewardLedger.Credit(path, Guid.NewGuid().ToString("N"), player, 100), Is.True);
            Assert.That(RewardLedger.Balance(path), Is.EqualTo(300));
        }
        [Test] public void InvalidLedgerIsPreservedInsteadOfResettingBalance()
        {
            var path = Path.Combine(folder, "rewards.txt"); File.WriteAllText(path, "damaged");
            Assert.Throws<InvalidDataException>(() => RewardLedger.Credit(path, Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), 100));
            Assert.That(File.ReadAllText(path), Is.EqualTo("damaged"));
        }
    }
}
