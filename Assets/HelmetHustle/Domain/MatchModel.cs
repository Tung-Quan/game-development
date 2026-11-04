using System;
using System.Collections.Generic;
using System.Linq;

namespace HelmetHustle.Domain
{
    public enum ItemKind { Helmet, Raincoat, Mirror }
    public enum RoundPhase { Waiting, Playing, Results, Aborted }

    public sealed class ObjectiveRule
    {
        public ItemKind Kind { get; }
        public int Required { get; }
        public int Points { get; }
        public ObjectiveRule(ItemKind kind, int required = 1, int points = 100)
        {
            if (required < 1 || points < 0) throw new ArgumentOutOfRangeException(nameof(required));
            Kind = kind; Required = required; Points = points;
        }
    }

    public sealed class ItemState
    {
        public int Id { get; }
        public ItemKind Kind { get; }
        public bool NeedsLocker { get; }
        public ulong? Holder { get; internal set; }
        public int Revision { get; internal set; }
        public ItemState(int id, ItemKind kind, bool needsLocker = false)
        { Id = id; Kind = kind; NeedsLocker = needsLocker; }
    }

    public sealed class PlayerState
    {
        public ulong Id { get; }
        public string Name { get; }
        public bool Connected { get; internal set; } = true;
        public double StunnedUntil { get; internal set; }
        internal PlayerState(ulong id, string name) { Id = id; Name = name; }
    }

    public sealed class RoundResult
    {
        public ulong PlayerId { get; }
        public string Name { get; }
        public int Score { get; }
        public int Rank { get; internal set; }
        internal RoundResult(ulong id, string name, int score) { PlayerId = id; Name = name; Score = score; }
    }

    // Answer and facts are derived from one host-only puzzle object. No answer/seed is replicated.
    public sealed class LockerPuzzle
    {
        public int Row { get; }
        public int Slot { get; }
        public int Hook { get; }
        public LockerPuzzle(int row, int slot, int hook)
        {
            if (row < 1 || row > 9 || slot < 1 || slot > 9 || hook < 1 || hook > 9)
                throw new ArgumentOutOfRangeException(nameof(row));
            Row = row; Slot = slot; Hook = hook;
        }
        public bool Matches(string attempt) => attempt == $"{Row}{Slot}{Hook}";
        public string TicketFact => $"Parking ticket: ROW {Row}, SLOT {Slot}.";
        public string AttendantFact => $"Attendant: the raincoat is on HOOK {Hook}.";
        public const string OrderFact = "Locker sign: code order is ROW, SLOT, HOOK.";
        public int CountSolutions()
        {
            var count = 0;
            for (var a = 0; a <= 9; a++)
                for (var b = 0; b <= 9; b++)
                    for (var c = 0; c <= 9; c++)
                        if (a == Row && b == Slot && c == Hook) count++;
            return count;
        }
    }

    /// <summary>Called serially on the host. All times are supplied from one monotonic clock.</summary>
    public sealed class MatchModel
    {
        readonly Dictionary<int, ItemState> items;
        readonly Dictionary<ulong, PlayerState> players = new Dictionary<ulong, PlayerState>();
        readonly ObjectiveRule[] objectives;
        readonly List<RoundResult> results = new List<RoundResult>();
        public string MatchId { get; } = Guid.NewGuid().ToString("N");
        public RoundPhase Phase { get; private set; } = RoundPhase.Waiting;
        public double Deadline { get; private set; }
        public int Capacity { get; }
        public bool LockerOpen { get; private set; }
        public LockerPuzzle Puzzle { get; }
        public IReadOnlyDictionary<int, ItemState> Items => items;
        public IReadOnlyDictionary<ulong, PlayerState> Players => players;
        public IReadOnlyList<ObjectiveRule> Objectives => objectives;
        public IReadOnlyList<RoundResult> Results => results;

        public MatchModel(IEnumerable<ItemState> itemDefinitions, IEnumerable<ObjectiveRule> objectiveDefinitions,
            LockerPuzzle puzzle, int capacity = 4)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            // Clone authored data so another match cannot mutate this match's items.
            items = itemDefinitions.ToDictionary(i => i.Id, i => new ItemState(i.Id, i.Kind, i.NeedsLocker));
            objectives = objectiveDefinitions.ToArray();
            if (objectives.Length == 0 || objectives.Select(o => o.Kind).Distinct().Count() != objectives.Length)
                throw new ArgumentException("Provide one objective per item category.");
            Puzzle = puzzle ?? throw new ArgumentNullException(nameof(puzzle));
            Capacity = capacity;
        }

        public bool AddPlayer(ulong id, string name)
        {
            if (Phase != RoundPhase.Waiting || players.ContainsKey(id) || players.Values.Count(p => p.Connected) >= 4)
                return false;
            players.Add(id, new PlayerState(id, string.IsNullOrWhiteSpace(name) ? "Player" : name.Substring(0, Math.Min(name.Length, 24))));
            return true;
        }

        public bool Start(double now, double seconds)
        {
            if (Phase != RoundPhase.Waiting || !players.Values.Any(p => p.Connected) || seconds <= 0 ||
                double.IsNaN(seconds) || double.IsInfinity(seconds)) return false;
            Deadline = now + seconds;
            Phase = RoundPhase.Playing;
            return true;
        }

        public void Advance(double now)
        {
            if (Phase != RoundPhase.Playing || now < Deadline) return;
            // The final snapshot is immutable after this one transition.
            foreach (var player in players.Values.Where(p => p.Connected))
                results.Add(new RoundResult(player.Id, player.Name, Score(player.Id)));
            results.Sort((a, b) => b.Score.CompareTo(a.Score));
            foreach (var result in results) result.Rank = 1 + results.Count(r => r.Score > result.Score);
            Phase = RoundPhase.Results;
        }

        public bool CanAct(ulong actor, double now)
        {
            Advance(now);
            return Phase == RoundPhase.Playing && players.TryGetValue(actor, out var player) &&
                player.Connected && now >= player.StunnedUntil;
        }

        public ItemState[] Inventory(ulong player) => items.Values.Where(i => i.Holder == player).OrderBy(i => i.Id).ToArray();
        public int Score(ulong player) => objectives.Where(o => Inventory(player).Count(i => i.Kind == o.Kind) >= o.Required).Sum(o => o.Points);

        public bool TryPickup(ulong actor, int itemId, int revision, double now)
        {
            if (!CanAct(actor, now) || !items.TryGetValue(itemId, out var item) || item.Holder.HasValue ||
                item.Revision != revision || (item.NeedsLocker && !LockerOpen) || Inventory(actor).Length >= Capacity) return false;
            item.Holder = actor; item.Revision++;
            return true;
        }

        public bool TrySteal(ulong actor, ulong victim, int itemId, int revision, double now)
        {
            if (actor == victim || !CanAct(actor, now) || !CanAct(victim, now) || !items.TryGetValue(itemId, out var item) ||
                item.Holder != victim || item.Revision != revision || Inventory(actor).Length >= Capacity) return false;
            item.Holder = actor; item.Revision++;
            return true;
        }

        public bool TryUnlock(ulong actor, string code, double now)
        {
            if (!CanAct(actor, now) || LockerOpen || !Puzzle.Matches(code)) return false;
            LockerOpen = true; return true;
        }

        public bool Drop(ulong actor, int itemId, double now)
        {
            if (!CanAct(actor, now) || !items.TryGetValue(itemId, out var item) || item.Holder != actor) return false;
            Reset(item); return true;
        }

        public bool Capture(ulong actor, double now, double penalty)
        {
            if (!CanAct(actor, now)) return false;
            foreach (var item in Inventory(actor)) Reset(item);
            players[actor].StunnedUntil = now + Math.Max(0, penalty);
            return true;
        }

        public void RemovePlayer(ulong id, double now)
        {
            Advance(now); // At the deadline resolve before processing a late leave callback.
            if (!players.TryGetValue(id, out var player)) return;
            player.Connected = false;
            if (Phase == RoundPhase.Waiting || Phase == RoundPhase.Playing)
                foreach (var item in Inventory(id)) Reset(item);
        }

        public void Abort()
        {
            if (Phase != RoundPhase.Results) { Phase = RoundPhase.Aborted; results.Clear(); }
        }
        static void Reset(ItemState item) { item.Holder = null; item.Revision++; }
    }
}
