using System;
using System.Collections.Generic;
using System.Linq;

namespace HelmetHustle.Domain
{
    public enum LootTier : byte { Common, Uncommon, Rare, Epic }
    public enum PlayerCharacter : byte { Runner, Technician, Carrier }
    public enum MissionDifficulty : byte { Easy, Medium, MediumPlus, Hard }
    public enum LootLocation : byte { World, Carried, Deposited, Destroyed }

    public sealed class HeistBikeDefinition
    {
        public readonly int BikeId;
        public readonly int Cluster;
        public readonly int TrunkStationId;
        public readonly int[] MirrorStationIds;
        public readonly int RaincoatStationId;

        public HeistBikeDefinition(int bikeId, int cluster, int trunkStationId, IEnumerable<int> mirrorStationIds, int raincoatStationId)
        {
            BikeId = bikeId;
            Cluster = cluster;
            TrunkStationId = trunkStationId;
            MirrorStationIds = mirrorStationIds == null ? Array.Empty<int>() : mirrorStationIds.ToArray();
            RaincoatStationId = raincoatStationId;
        }
    }

    public sealed class HeistBikeState
    {
        public int BikeId { get; }
        public int Cluster { get; }
        public int TrunkStationId { get; }
        public int TrunkItemId { get; internal set; } = -1;
        public bool TrunkOpen { get; set; }
        public bool AlarmAssigned { get; internal set; }
        public bool AlarmTriggered { get; set; }
        public bool ImpactAssigned { get; internal set; }
        public bool ImpactTriggered { get; set; }
        public int[] MirrorStationIds { get; }
        public int RaincoatStationId { get; }

        internal HeistBikeState(HeistBikeDefinition definition)
        {
            BikeId = definition.BikeId;
            Cluster = definition.Cluster;
            TrunkStationId = definition.TrunkStationId;
            MirrorStationIds = definition.MirrorStationIds;
            RaincoatStationId = definition.RaincoatStationId;
        }
    }

    public sealed class HeistItemState
    {
        public int Id { get; }
        public int BikeId { get; }
        public int HomeStationId { get; }
        public ItemKind Kind { get; }
        public LootTier Tier { get; internal set; }
        public int Value { get; internal set; }
        public int ToolCost { get; internal set; }
        public ulong? ToolPayer { get; internal set; }
        public ulong? Holder { get; internal set; }
        public ulong? DepositedOwner { get; internal set; }
        public LootLocation Location { get; internal set; } = LootLocation.World;
        public bool MetalClangAssigned { get; }
        public bool MetalClangTriggered { get; internal set; }

        internal HeistItemState(int id, int bikeId, int homeStationId, ItemKind kind, LootTier tier, int value, bool metalClangAssigned)
        {
            Id = id; BikeId = bikeId; HomeStationId = homeStationId; Kind = kind; Tier = tier; Value = value;
            MetalClangAssigned = metalClangAssigned;
        }
    }

    public sealed class HeistPlayerState
    {
        readonly List<int> inventory = new List<int>();
        readonly List<int> deposited = new List<int>();
        public ulong Id { get; }
        public string Name { get; }
        public bool Connected { get; internal set; } = true;
        public bool Ready { get; internal set; }
        public PlayerCharacter Character { get; internal set; } = PlayerCharacter.Runner;
        public int Cash { get; internal set; } = 160;
        public int CashSpent { get; internal set; }
        public int Lockpicks { get; internal set; }
        public int Wrenches { get; internal set; }
        public float Stamina { get; internal set; } = 100;
        public bool SprintLocked { get; internal set; }
        public double StunnedUntil { get; internal set; }
        public double LastDepositTime { get; internal set; } = -1;
        public double CompletionTime { get; internal set; } = -1;
        public int RoundWins { get; internal set; }
        public bool Queued { get; internal set; }
        // Items the player chose to hand in at the Deposit, or null for every item that fits the Item List.
        public IReadOnlyCollection<int> DepositPicks => depositPicks;
        internal HashSet<int> depositPicks;
        public IReadOnlyList<int> Inventory => inventory;
        public IReadOnlyList<int> Deposited => deposited;
        internal List<int> MutableInventory => inventory;
        internal List<int> MutableDeposited => deposited;

        internal HeistPlayerState(ulong id, string name)
        {
            Id = id;
            Name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim().Substring(0, Math.Min(name.Trim().Length, 24));
        }
    }

    public sealed class HeistResult
    {
        public ulong PlayerId { get; internal set; }
        public string Name { get; internal set; }
        public int Rank { get; internal set; }
        public bool FullList { get; internal set; }
        public int TotalValue { get; internal set; }
        public double CompletionTime { get; internal set; }
        public double LastDepositTime { get; internal set; }
        public int DepositedCount { get; internal set; }
        public int CashReward { get; internal set; }
        public int CashEnd { get; internal set; }
        public int RoundWins { get; internal set; }
    }

    /// <summary>Host-owned round and match rules for the unified GDD v3.3 game loop.</summary>
    public sealed class Gdd33RoundModel
    {
        const int LockpickPrice = 14;
        const int WrenchPrice = 12;
        const int WinnerBonus = 8;
        const int LoseBonus = 5;
        // Tamper risk, raised from the GDD's 3 per cluster / 8% / 12% so alarms and noises happen more often.
        public const int AlarmBikesPerCluster = 6;
        public const double TrunkImpactChance = .15;
        public const double MirrorClangChance = .20;
        readonly Dictionary<int, HeistBikeState> bikes = new Dictionary<int, HeistBikeState>();
        readonly Dictionary<int, HeistItemState> items = new Dictionary<int, HeistItemState>();
        readonly Dictionary<ulong, HeistPlayerState> players = new Dictionary<ulong, HeistPlayerState>();
        readonly List<ulong> depositQueue = new List<ulong>();
        readonly Random random;
        readonly HeistBikeDefinition[] definitions;
        readonly List<HeistResult> results = new List<HeistResult>();
        int nextItemId;
        int nextDepositSequence;

        public string MatchId { get; } = Guid.NewGuid().ToString("N");
        public RoundPhase Phase { get; private set; } = RoundPhase.Waiting;
        public int RoundNumber { get; private set; }
        public int Weather { get; private set; }
        public MissionDifficulty Difficulty { get; private set; }
        public int RequiredHelmets { get; private set; }
        public int RequiredRaincoats { get; private set; }
        public int RequiredMirrors { get; private set; }
        public double RoundStartTime { get; private set; }
        public double Deadline { get; private set; }
        public bool MatchFinished { get; private set; }
        public IReadOnlyDictionary<int, HeistBikeState> Bikes => bikes;
        public IReadOnlyDictionary<int, HeistItemState> Items => items;
        public IReadOnlyDictionary<ulong, HeistPlayerState> Players => players;
        public IReadOnlyList<HeistResult> Results => results;
        public IReadOnlyList<ulong> DepositQueue => depositQueue;
        public int RequiredItems => RequiredHelmets + RequiredRaincoats + RequiredMirrors;
        public int TotalLootSpawned => items.Count;
        public ulong? RoundWinner { get; private set; }
        public ulong? MatchWinner { get; private set; }
        public bool WonByForfeit { get; private set; }
        // Goes up every time Results changes, so the network layer knows when to send them again.
        public int ResultsVersion { get; private set; }

        public Gdd33RoundModel(IEnumerable<HeistBikeDefinition> bikeDefinitions, int seed)
        {
            definitions = (bikeDefinitions ?? throw new ArgumentNullException(nameof(bikeDefinitions))).OrderBy(b => b.BikeId).ToArray();
            if (definitions.Length != 96 || definitions.Select(b => b.BikeId).Distinct().Count() != 96 || definitions.Any(b => b.MirrorStationIds.Length > 2))
                throw new ArgumentException("GDD v3.3 requires 96 unique bikes and no more than two mirror slots per bike.");
            if (definitions.Sum(b => b.MirrorStationIds.Length) != 86 || definitions.Count(b => b.MirrorStationIds.Length == 0) != 29 ||
                definitions.Count(b => b.MirrorStationIds.Length == 1) != 48 || definitions.Count(b => b.MirrorStationIds.Length == 2) != 19)
                throw new ArgumentException("Mirror distribution must be 29 bikes with none, 48 with one, and 19 with two.");
            if (definitions.Count(b => b.RaincoatStationId >= 0) != 35)
                throw new ArgumentException("The map must author exactly 35 outside common raincoats.");
            if (definitions.GroupBy(b => b.Cluster).Count() != 4 || definitions.Any(g => definitions.Count(b => b.Cluster == g.Cluster) != 24))
                throw new ArgumentException("The map must contain four clusters of 24 bikes each.");
            random = new Random(seed);
            foreach (var definition in definitions) bikes.Add(definition.BikeId, new HeistBikeState(definition));
        }

        public bool AddPlayer(ulong id, string name)
        {
            if (Phase != RoundPhase.Waiting || players.ContainsKey(id) || players.Values.Count(p => p.Connected) >= 4) return false;
            players.Add(id, new HeistPlayerState(id, name));
            return true;
        }

        // GDD 1.7: players mark themselves ready in the lobby, and can change their mind until the match starts.
        public bool SetReady(ulong id, bool ready)
        {
            if (Phase != RoundPhase.Waiting || !players.TryGetValue(id, out var player) || !player.Connected) return false;
            player.Ready = ready;
            return true;
        }

        public int ReadyCount => players.Values.Count(p => p.Connected && p.Ready);

        // Only the first round is gated on ready players; later rounds follow straight from the results.
        public bool CanStartRound(int minReadyPlayers) => Phase != RoundPhase.Waiting || ReadyCount >= minReadyPlayers;

        public bool SelectCharacter(ulong id, PlayerCharacter character)
        {
            if (Phase != RoundPhase.Waiting || !players.TryGetValue(id, out var player) || !player.Connected || !Enum.IsDefined(typeof(PlayerCharacter), character)) return false;
            player.Character = character;
            return true;
        }

        public bool StartNextRound(double now, double seconds, float rainChance, int minReadyPlayers = 0)
        {
            if ((Phase != RoundPhase.Waiting && Phase != RoundPhase.Results) || MatchFinished || !players.Values.Any(p => p.Connected) || seconds <= 0) return false;
            if (!CanStartRound(minReadyPlayers)) return false;
            RoundNumber++;
            results.Clear();
            RoundWinner = null;
            depositQueue.Clear();
            nextDepositSequence = 0;
            foreach (var bike in bikes.Values) { bike.TrunkItemId = -1; bike.TrunkOpen = false; bike.AlarmAssigned = false; bike.AlarmTriggered = false; bike.ImpactAssigned = false; bike.ImpactTriggered = false; }
            items.Clear(); nextItemId = 0;
            foreach (var player in players.Values)
            {
                player.MutableInventory.Clear(); player.MutableDeposited.Clear(); player.Lockpicks = 0; player.Wrenches = 0;
                player.CashSpent = 0; player.Stamina = 100; player.SprintLocked = false; player.LastDepositTime = -1;
                player.CompletionTime = -1; player.StunnedUntil = 0; player.Queued = false; player.depositPicks = null;
                if (RoundNumber > 1 && player.Connected) player.Cash += 30;
                if (RoundNumber == 1) player.Cash = 160;
            }
            GenerateLoot();
            SetMissionForRound();
            Weather = random.NextDouble() < Math.Max(0, Math.Min(1, rainChance)) ? 1 : 0;
            Deadline = now + seconds;
            RoundStartTime = now;
            Phase = RoundPhase.Playing;
            return true;
        }

        public bool CanAct(ulong id, double now)
        {
            return Phase == RoundPhase.Playing && now < Deadline && players.TryGetValue(id, out var player) && player.Connected && now >= player.StunnedUntil;
        }

        public HeistPlayerState Player(ulong id) => players.TryGetValue(id, out var player) ? player : null;
        public HeistItemState Item(int id) => items.TryGetValue(id, out var item) ? item : null;
        public HeistBikeState BikeForStation(int stationId) => bikes.Values.FirstOrDefault(b => b.TrunkStationId == stationId || b.MirrorStationIds.Contains(stationId) || b.RaincoatStationId == stationId);
        public int Capacity(ulong id) => players.TryGetValue(id, out var player) ? player.Character == PlayerCharacter.Carrier ? 13 : 10 : 0;
        public int SlotsUsed(ulong id) => players.TryGetValue(id, out var player) ? player.Inventory.Count + player.Lockpicks + player.Wrenches : 0;
        public float InteractionMultiplier(ulong id) => players.TryGetValue(id, out var p) && p.Character == PlayerCharacter.Technician ? .8f : 1f;
        public float SprintSpeed(ulong id) => players.TryGetValue(id, out var p) && p.Character == PlayerCharacter.Runner ? 5f : 4.5f;
        public float LoadSpeedMultiplier(ulong id) => 1f - .02f * (players.TryGetValue(id, out var p) ? p.Inventory.Count : 0);
        public int QueuePosition(ulong id) => depositQueue.IndexOf(id) + 1;
        public bool IsQueueProtected(ulong id) => depositQueue.Contains(id);

        public int Required(ItemKind kind) => kind == ItemKind.Helmet ? RequiredHelmets : kind == ItemKind.Raincoat ? RequiredRaincoats : RequiredMirrors;

        public bool CanBuy(ulong id, int lockpicks, int wrenches, double now, out int cost)
        {
            cost = Math.Max(0, lockpicks) * LockpickPrice + Math.Max(0, wrenches) * WrenchPrice;
            return CanAct(id, now) && (lockpicks > 0 || wrenches > 0) &&
                players.TryGetValue(id, out var player) && cost <= player.Cash && SlotsUsed(id) + lockpicks + wrenches <= Capacity(id);
        }

        public bool BuyTools(ulong id, int lockpicks, int wrenches)
        {
            if (!players.TryGetValue(id, out var player) || lockpicks < 0 || wrenches < 0 || (lockpicks == 0 && wrenches == 0)) return false;
            var cost = lockpicks * LockpickPrice + wrenches * WrenchPrice;
            if (cost > player.Cash || SlotsUsed(id) + lockpicks + wrenches > Capacity(id)) return false;
            player.Cash -= cost; player.CashSpent += cost; player.Lockpicks += lockpicks; player.Wrenches += wrenches;
            return true;
        }

        public bool ConsumeLockpick(ulong id)
        {
            if (!players.TryGetValue(id, out var player) || player.Lockpicks <= 0) return false;
            player.Lockpicks--; return true;
        }

        public bool ConsumeWrench(ulong id)
        {
            if (!players.TryGetValue(id, out var player) || player.Wrenches <= 0) return false;
            player.Wrenches--; return true;
        }

        public bool CanCarry(ulong id) => players.TryGetValue(id, out var player) && SlotsUsed(id) < Capacity(id);

        public bool TakeWorldItem(ulong actor, int itemId, int toolCost = 0)
        {
            if (!players.TryGetValue(actor, out var player) || !player.Connected || !CanCarry(actor) || !items.TryGetValue(itemId, out var item) || item.Location != LootLocation.World) return false;
            item.Location = LootLocation.Carried; item.Holder = actor; item.DepositedOwner = null;
            item.ToolCost = Math.Max(0, toolCost); item.ToolPayer = toolCost > 0 ? actor : (ulong?)null;
            player.MutableInventory.Add(itemId);
            return true;
        }

        public bool TrySteal(ulong thief, ulong victim, int itemId)
        {
            if (thief == victim || !players.TryGetValue(thief, out var a) || !players.TryGetValue(victim, out var b) || !a.Connected || !b.Connected ||
                a.Queued || b.Queued || !CanCarry(thief) || !b.MutableInventory.Contains(itemId) || !items.TryGetValue(itemId, out var item) || item.Location != LootLocation.Carried || item.Holder != victim) return false;
            b.MutableInventory.Remove(itemId); a.MutableInventory.Add(itemId); item.Holder = thief;
            return true;
        }

        public bool CanDeposit(ulong id)
        {
            if (!players.TryGetValue(id, out var player) || !player.Connected) return false;
            return player.Inventory.Select(Item).Any(item => item != null && CanInsert(player, item));
        }

        public bool CanReplaceDeposit(ulong id)
        {
            if (!players.TryGetValue(id, out var player) || !player.Connected) return false;
            foreach (var item in player.Inventory.Select(Item).Where(item => item != null))
            {
                var quota = Required(item.Kind);
                var current = player.Deposited.Select(Item).Where(existing => existing != null && existing.Kind == item.Kind).ToArray();
                if (quota > 0 && current.Length >= quota && current.Min(existing => existing.Value) < item.Value) return true;
            }
            return false;
        }

        // picks: the carried items the player chose to hand in (null = every item that fits the Item List).
        // Picks that are not in the backpack are ignored; at least one pick must fit the list.
        public bool JoinDepositQueue(ulong id, IEnumerable<int> picks = null)
        {
            if (!players.TryGetValue(id, out var player) || player.Queued || !CanDeposit(id)) return false;
            HashSet<int> chosen = null;
            if (picks != null)
            {
                chosen = new HashSet<int>(picks.Where(player.Inventory.Contains));
                if (!chosen.Select(Item).Any(item => item != null && CanInsert(player, item))) return false;
            }
            player.depositPicks = chosen;
            player.Queued = true; depositQueue.Add(id); return true;
        }

        public bool LeaveDepositQueue(ulong id)
        {
            if (!players.TryGetValue(id, out var player) || !player.Queued) return false;
            player.Queued = false; player.depositPicks = null; depositQueue.Remove(id); return true;
        }

        // Backpack: dropping an item or a tool throws it away for good (it is not put back in the world).
        // Not while waiting at the Deposit, so the queued hand-in cannot change under the host's timer.
        public bool DropItem(ulong id, int itemId)
        {
            if (!players.TryGetValue(id, out var player) || !player.Connected || player.Queued || !player.MutableInventory.Contains(itemId) ||
                !items.TryGetValue(itemId, out var item) || item.Location != LootLocation.Carried || item.Holder != id) return false;
            player.MutableInventory.Remove(itemId);
            item.Location = LootLocation.Destroyed; item.Holder = null; item.DepositedOwner = null;
            return true;
        }

        public bool DropTool(ulong id, bool wrench, int count = 1)
        {
            if (!players.TryGetValue(id, out var player) || !player.Connected || player.Queued || count <= 0) return false;
            if (wrench) { if (player.Wrenches < count) return false; player.Wrenches -= count; }
            else { if (player.Lockpicks < count) return false; player.Lockpicks -= count; }
            return true;
        }

        public ulong? DepositQueueHead => depositQueue.Count == 0 ? (ulong?)null : depositQueue[0];
        public int DepositCandidateCount(ulong id) => players.TryGetValue(id, out var p) ? p.Inventory.Where(i => p.depositPicks == null || p.depositPicks.Contains(i)).Select(Item).Count(i => i != null && CanInsert(p, i)) : 0;
        public float DepositDuration(ulong id) => 2.5f + .4f * DepositCandidateCount(id);

        public (int accepted, int replaced, int deposited) CompleteDeposit(ulong id, double now)
        {
            if (!players.TryGetValue(id, out var player) || !player.Queued || DepositQueueHead != id) return (0, 0, 0);
            var accepted = 0; var replaced = 0;
            foreach (var kind in Enum.GetValues(typeof(ItemKind)).Cast<ItemKind>())
            {
                var quota = Required(kind);
                if (quota <= 0) continue;
                var picks = player.depositPicks;
                var candidates = player.MutableInventory.Where(i => picks == null || picks.Contains(i)).Select(Item).Where(i => i != null && i.Kind == kind).OrderByDescending(i => i.Value).ToArray();
                foreach (var item in candidates)
                {
                    var current = player.MutableDeposited.Select(Item).Where(i => i != null && i.Kind == kind).OrderBy(i => i.Value).ToList();
                    if (current.Count < quota)
                    {
                        Accept(player, item, now); accepted++;
                    }
                    else if (current.Count > 0 && item.Value > current[0].Value)
                    {
                        var old = current[0]; player.MutableDeposited.Remove(old.Id); old.Location = LootLocation.Destroyed; old.DepositedOwner = null; old.Holder = null;
                        Accept(player, item, now); accepted++; replaced++;
                    }
                }
            }
            if (accepted > 0) player.CompletionTime = FullList(id) ? now - RoundStartTime : -1;
            LeaveDepositQueue(id);
            return (accepted, replaced, player.Deposited.Count);
        }

        public int Score(ulong id) => players.TryGetValue(id, out var player) ? player.Deposited.Select(Item).Where(i => i != null).Sum(i => i.Value) : 0;
        public bool FullList(ulong id) => players.TryGetValue(id, out var p) &&
            p.Deposited.Select(Item).Count(i => i != null && i.Kind == ItemKind.Helmet) >= RequiredHelmets &&
            p.Deposited.Select(Item).Count(i => i != null && i.Kind == ItemKind.Raincoat) >= RequiredRaincoats &&
            p.Deposited.Select(Item).Count(i => i != null && i.Kind == ItemKind.Mirror) >= RequiredMirrors;

        public bool Capture(ulong actor, double now, double duration)
        {
            if (!players.TryGetValue(actor, out var player) || !CanAct(actor, now) || player.Queued) return false;
            foreach (var id in player.MutableInventory.ToArray()) ReturnItemHome(Item(id));
            player.MutableInventory.Clear(); player.Lockpicks = 0; player.Wrenches = 0;
            player.StunnedUntil = now + Math.Max(0, duration); return true;
        }

        public bool Slip(ulong actor, double now, double duration, out int droppedItemId)
        {
            droppedItemId = -1;
            if (!players.TryGetValue(actor, out var player) || !CanAct(actor, now)) return false;
            player.StunnedUntil = Math.Max(player.StunnedUntil, now + Math.Max(0, duration));
            if (player.MutableInventory.Count > 0 && random.NextDouble() < .2)
            {
                droppedItemId = player.MutableInventory[random.Next(player.MutableInventory.Count)];
                var item = Item(droppedItemId); player.MutableInventory.Remove(droppedItemId); ReturnItemHome(item);
            }
            return true;
        }

        public void RemovePlayer(ulong id)
        {
            if (!players.TryGetValue(id, out var player)) return;
            player.Connected = false; player.Ready = false; LeaveDepositQueue(id);
            foreach (var itemId in player.MutableInventory.ToArray()) ReturnItemHome(Item(itemId));
            player.MutableInventory.Clear(); player.Lockpicks = 0; player.Wrenches = 0;
            RemoveFromResults(id);
            EndMatchIfOnePlayerRemains();
        }

        // GDD 1.7: a leaver is removed from the results, so the players ranked below them move up.
        void RemoveFromResults(ulong id)
        {
            // A finished match's results are final: players leaving the victory screen stay on it.
            if (MatchFinished) return;
            var row = results.FirstOrDefault(r => r.PlayerId == id);
            if (row == null) return;
            results.Remove(row); ResultsVersion++;
            if (row.Rank > 0) foreach (var other in results.Where(r => r.Rank > row.Rank)) other.Rank--;
            if (RoundWinner == id) PassRoundWinToNextPlayer();
        }

        // The round is ranked as if the leaver had not played, so the next player who deposited wins it.
        // The leaver keeps their own win count, which no longer matters once they are gone.
        void PassRoundWinToNextPlayer()
        {
            RoundWinner = null;
            var next = results.FirstOrDefault(r => r.Rank == 1 && r.DepositedCount > 0);
            if (next == null) return;
            var player = players[next.PlayerId];
            RoundWinner = player.Id;
            player.RoundWins++; player.Cash += WinnerBonus - LoseBonus;
            next.RoundWins = player.RoundWins; next.CashReward += WinnerBonus - LoseBonus; next.CashEnd = player.Cash;
            if (player.RoundWins >= 3) { MatchFinished = true; MatchWinner = player.Id; }
        }

        // GDD 1.7: once a match has started, a sole remaining player wins by forfeit at once.
        void EndMatchIfOnePlayerRemains()
        {
            var remaining = players.Values.Where(p => p.Connected).ToArray();
            if (RoundNumber == 0 || MatchFinished || remaining.Length != 1) return;
            var winner = remaining[0];
            ClearDepositQueue();
            MatchFinished = true; WonByForfeit = true; MatchWinner = winner.Id;
            Phase = RoundPhase.Results;
            // Between rounds the winner keeps the row, and the reward, already earned for that round.
            var row = results.FirstOrDefault(r => r.PlayerId == winner.Id) ?? BuildResult(winner, 1, 0);
            row.Rank = 1;
            results.Clear(); results.Add(row); ResultsVersion++;
        }

        void ClearDepositQueue()
        {
            depositQueue.Clear();
            foreach (var player in players.Values) { player.Queued = false; player.depositPicks = null; }
        }

        HeistResult BuildResult(HeistPlayerState player, int rank, int reward) => new HeistResult {
            PlayerId = player.Id, Name = player.Name, Rank = rank,
            FullList = FullList(player.Id), TotalValue = Score(player.Id),
            CompletionTime = player.CompletionTime, LastDepositTime = player.LastDepositTime,
            DepositedCount = player.Deposited.Count, CashReward = reward, CashEnd = player.Cash, RoundWins = player.RoundWins
        };

        public void SetStamina(ulong id, float value, bool sprintLocked)
        {
            if (players.TryGetValue(id, out var player)) { player.Stamina = Math.Max(0, Math.Min(100, value)); player.SprintLocked = sprintLocked; }
        }

        public bool Advance(double now)
        {
            if (Phase != RoundPhase.Playing || now < Deadline) return false;
            ClearDepositQueue();
            var active = players.Values.Where(p => p.Connected).Select(p => new RankingEntry { Player = p, Full = FullList(p.Id), Value = Score(p.Id) }).ToList();
            active.Sort((a, b) =>
            {
                if (a.Full != b.Full) return a.Full ? -1 : 1;
                var score = b.Value.CompareTo(a.Value); if (score != 0) return score;
                var ta = a.Full ? a.Player.CompletionTime : a.Player.LastDepositTime;
                var tb = b.Full ? b.Player.CompletionTime : b.Player.LastDepositTime;
                if (ta < 0 && tb < 0) return 0;
                if (ta < 0) return 1;
                if (tb < 0) return -1;
                var time = ta.CompareTo(tb); return time != 0 ? time : a.Player.Id.CompareTo(b.Player.Id);
            });
            var anyDeposit = active.Any(x => x.Player.Deposited.Count > 0);
            if (anyDeposit) RoundWinner = active.First(x => x.Player.Deposited.Count > 0).Player.Id;
            if (RoundWinner.HasValue) players[RoundWinner.Value].RoundWins++;
            MatchFinished = players.Values.Any(p => p.RoundWins >= 3);
            MatchWinner = MatchFinished ? players.Values.First(p => p.RoundWins >= 3).Id : (ulong?)null;
            for (var rankIndex = 0; rankIndex < active.Count; rankIndex++)
            {
                var row = active[rankIndex];
                var count = row.Player.Deposited.Count;
                var recovery = items.Values.Where(i => i.Location == LootLocation.Deposited && i.ToolPayer == row.Player.Id).Sum(i => i.ToolCost);
                var progress = RequiredItems > 0 ? (int)Math.Floor(20.0 * count / RequiredItems) : 0;
                var bonus = row.Player.Id == RoundWinner ? WinnerBonus : count > 0 ? LoseBonus : 0;
                var reward = recovery + progress + bonus;
                row.Player.Cash += reward;
                results.Add(BuildResult(row.Player, anyDeposit && count > 0 ? rankIndex + 1 : 0, reward));
            }
            if (!anyDeposit) foreach (var result in results) result.Rank = 0;
            ResultsVersion++;
            Phase = RoundPhase.Results;
            return true;
        }

        public bool TryBeginNextRound(double now, double seconds, float rainChance) => StartNextRound(now, seconds, rainChance);

        public bool TryTriggerBikeAlarm(int bikeId)
        {
            if (Phase != RoundPhase.Playing || !bikes.TryGetValue(bikeId, out var bike) || !bike.AlarmAssigned || bike.AlarmTriggered) return false;
            bike.AlarmTriggered = true;
            return true;
        }

        public bool TryTriggerTrunkImpact(int bikeId)
        {
            if (Phase != RoundPhase.Playing || !bikes.TryGetValue(bikeId, out var bike) || !bike.ImpactAssigned || bike.ImpactTriggered) return false;
            bike.ImpactTriggered = true;
            return true;
        }

        public bool TryTriggerMetalClang(int itemId)
        {
            if (Phase != RoundPhase.Playing || !items.TryGetValue(itemId, out var item) || item.Kind != ItemKind.Mirror ||
                !item.MetalClangAssigned || item.MetalClangTriggered || item.Location != LootLocation.World) return false;
            item.MetalClangTriggered = true;
            return true;
        }

        void GenerateLoot()
        {
            var shuffledBikes = bikes.Values.OrderBy(_ => random.Next()).ToArray();
            var trunkContents = Enumerable.Repeat(ItemKind.Helmet, 48)
                .Concat(Enumerable.Repeat(ItemKind.Raincoat, 29))
                .Concat(Enumerable.Repeat((ItemKind)(-1), 19)).ToArray();
            Shuffle(trunkContents);
            var alarms = new HashSet<int>();
            foreach (var group in bikes.Values.GroupBy(b => b.Cluster))
                foreach (var bike in group.OrderBy(_ => random.Next()).Take(AlarmBikesPerCluster)) alarms.Add(bike.BikeId);
            for (int i = 0; i < shuffledBikes.Length; i++)
            {
                var bike = shuffledBikes[i]; var contents = trunkContents[i];
                bike.AlarmAssigned = alarms.Contains(bike.BikeId);
                bike.ImpactAssigned = random.NextDouble() < TrunkImpactChance;
                if ((int)contents >= 0)
                {
                    var tier = contents == ItemKind.Raincoat ? PremiumCoatTier() : WeightedTier();
                    var value = LootValue(contents, tier);
                    var item = NewItem(bike, bike.TrunkStationId, contents, tier, value, false);
                    bike.TrunkItemId = item.Id;
                }
                foreach (var station in bike.MirrorStationIds)
                {
                    var tier = WeightedTier();
                    NewItem(bike, station, ItemKind.Mirror, tier, LootValue(ItemKind.Mirror, tier), random.NextDouble() < MirrorClangChance);
                }
                if (bike.RaincoatStationId >= 0)
                    NewItem(bike, bike.RaincoatStationId, ItemKind.Raincoat, LootTier.Common, LootValue(ItemKind.Raincoat, LootTier.Common), false);
            }
            // Premium coat tiers are fixed by the GDD at 16 Uncommon, 10 Rare, and 3 Epic.
            // Rebuild their values after the trunk distribution has been assigned.
            var premium = items.Values.Where(i => i.Kind == ItemKind.Raincoat && i.HomeStationId >= 1000 && i.HomeStationId < 1100).OrderBy(_ => random.Next()).ToArray();
            var fixedTiers = Enumerable.Repeat(LootTier.Uncommon, 16).Concat(Enumerable.Repeat(LootTier.Rare, 10)).Concat(Enumerable.Repeat(LootTier.Epic, 3)).ToArray();
            Shuffle(fixedTiers);
            for (int i = 0; i < premium.Length && i < fixedTiers.Length; i++) ReplaceItemValue(premium[i], fixedTiers[i], LootValue(ItemKind.Raincoat, fixedTiers[i]));
        }

        HeistItemState NewItem(HeistBikeState bike, int stationId, ItemKind kind, LootTier tier, int value, bool clang)
        {
            var item = new HeistItemState(nextItemId++, bike.BikeId, stationId, kind, tier, value, clang);
            items.Add(item.Id, item); return item;
        }

        void SetMissionForRound()
        {
            Difficulty = (MissionDifficulty)Math.Min(RoundNumber - 1, (int)MissionDifficulty.Hard);
            switch (Difficulty)
            {
                case MissionDifficulty.Easy: RequiredHelmets = 2; RequiredRaincoats = 2; RequiredMirrors = 2; break;
                case MissionDifficulty.Medium: RequiredHelmets = 3; RequiredRaincoats = 2; RequiredMirrors = 2; break;
                case MissionDifficulty.MediumPlus: RequiredHelmets = 2; RequiredRaincoats = 3; RequiredMirrors = 3; break;
                default: RequiredHelmets = 3; RequiredRaincoats = 3; RequiredMirrors = 3; break;
            }
        }

        bool CanInsert(HeistPlayerState player, HeistItemState item)
        {
            var quota = Required(item.Kind); if (quota <= 0) return false;
            var current = player.Deposited.Select(Item).Where(i => i != null && i.Kind == item.Kind).ToArray();
            return current.Length < quota || (current.Length > 0 && item.Value > current.Min(i => i.Value));
        }

        void Accept(HeistPlayerState player, HeistItemState item, double now)
        {
            player.MutableInventory.Remove(item.Id); player.MutableDeposited.Add(item.Id);
            item.Location = LootLocation.Deposited; item.Holder = null; item.DepositedOwner = player.Id;
            player.LastDepositTime = now - RoundStartTime + (++nextDepositSequence * .000001);
        }

        void ReturnItemHome(HeistItemState item)
        {
            if (item == null) return;
            item.Location = LootLocation.World; item.Holder = null; item.DepositedOwner = null; item.ToolCost = 0; item.ToolPayer = null;
        }

        sealed class RankingEntry { public HeistPlayerState Player; public bool Full; public int Value; }

        LootTier WeightedTier()
        {
            var r = random.NextDouble(); return r < .55 ? LootTier.Common : r < .80 ? LootTier.Uncommon : r < .95 ? LootTier.Rare : LootTier.Epic;
        }

        LootTier PremiumCoatTier()
        {
            var r = random.NextDouble(); return r < .55 ? LootTier.Uncommon : r < .90 ? LootTier.Rare : LootTier.Epic;
        }

        int LootValue(ItemKind kind, LootTier tier)
        {
            int min, max;
            if (kind == ItemKind.Helmet)
            {
                if (tier == LootTier.Common) { min = 380; max = 420; }
                else if (tier == LootTier.Uncommon) { min = 530; max = 570; }
                else if (tier == LootTier.Rare) { min = 680; max = 720; }
                else { min = 980; max = 1020; }
            }
            else if (kind == ItemKind.Raincoat)
            {
                if (tier == LootTier.Common) { min = 180; max = 220; }
                else if (tier == LootTier.Uncommon) { min = 280; max = 320; }
                else if (tier == LootTier.Rare) { min = 380; max = 420; }
                else { min = 580; max = 620; }
            }
            else
            {
                if (tier == LootTier.Common) { min = 280; max = 320; }
                else if (tier == LootTier.Uncommon) { min = 380; max = 420; }
                else if (tier == LootTier.Rare) { min = 480; max = 520; }
                else { min = 780; max = 820; }
            }
            return random.Next(min, max + 1);
        }

        static void ReplaceItemValue(HeistItemState item, LootTier tier, int value) { item.Tier = tier; item.Value = value; }

        void Shuffle<T>(T[] values)
        {
            for (int i = values.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (values[i], values[j]) = (values[j], values[i]); }
        }
    }
}
