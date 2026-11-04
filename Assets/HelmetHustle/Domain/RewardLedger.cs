using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace HelmetHustle.Domain
{
    // Local prototype receipts. Atomic replacement keeps balance and receipts in the same transaction.
    // This is not a trusted online currency or account service.
    public static class RewardLedger
    {
        const string Header = "HELMET_HUSTLE_REWARDS_V1";
        public static bool Credit(string path, string matchId, string playerId, int points)
        {
            if (!Guid.TryParseExact(matchId, "N", out _) || !Guid.TryParseExact(playerId, "N", out _) || points < 0)
                throw new ArgumentException("Invalid reward receipt.");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var receipts = Read(path);
                var key = matchId + "\t" + playerId;
                if (receipts.ContainsKey(key)) return false;
                receipts.Add(key, points);
                var payload = Header + "\n" + string.Join("\n", receipts.Select(r => r.Key + "\t" + r.Value.ToString(CultureInfo.InvariantCulture))) + "\n";
                var temp = path + ".pending";
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(payload); stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, path + ".backup");
                else File.Move(temp, path);
                return true;
            }
        }
        public static int Balance(string path) => Read(path).Values.Sum();
        static Dictionary<string, int> Read(string path)
        {
            var result = new Dictionary<string, int>();
            if (!File.Exists(path)) return result;
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || lines[0] != Header) throw new InvalidDataException("Invalid reward ledger; original preserved.");
            foreach (var line in lines.Skip(1).Where(l => l.Length > 0))
            {
                var parts = line.Split('\t');
                if (parts.Length != 3 || !Guid.TryParseExact(parts[0], "N", out _) || !Guid.TryParseExact(parts[1], "N", out _) ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var points) || points < 0)
                    throw new InvalidDataException("Invalid receipt; original preserved.");
                result.Add(parts[0] + "\t" + parts[1], points);
            }
            return result;
        }
    }
}
