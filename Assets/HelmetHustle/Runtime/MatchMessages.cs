using System;
using Unity.Netcode;

namespace HelmetHustle
{
    public struct WorldSlot : INetworkSerializable, IEquatable<WorldSlot>
    {
        public int id;
        public int revision;
        public int revealedKind;
        public int tier;
        public bool available;
        public bool opened;
        // Trunks: an interaction currently holds this trunk (drives the visual seat; no gameplay reads it).
        public bool busy;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref revision);
            serializer.SerializeValue(ref revealedKind);
            serializer.SerializeValue(ref tier);
            serializer.SerializeValue(ref available);
            serializer.SerializeValue(ref opened);
            serializer.SerializeValue(ref busy);
        }

        public bool Equals(WorldSlot other) => id == other.id && revision == other.revision && revealedKind == other.revealedKind && tier == other.tier && available == other.available && opened == other.opened && busy == other.busy;
    }

    [Serializable] public sealed class LootEntry
    {
        public int id;
        public int kind;
        public int tier;
        public int value;
        public int toolCost;
    }

    [Serializable] public sealed class PrivateState
    {
        public string matchId;
        public LootEntry[] items = Array.Empty<LootEntry>();
        public LootEntry[] deposited = Array.Empty<LootEntry>();
        public int cash;
        public int lockpicks;
        public int wrenches;
        public int capacity;
        public int character;
        public int score;
        public int roundWins;
        public int queuePosition;
        public bool protectedAtDeposit;
        public float stamina;
        public bool sprintLocked;
        public bool ready;
        public double completionTime;
    }

    [Serializable] public sealed class ResultRow
    {
        public ulong playerId;
        public string name;
        public int rank;
        public bool fullList;
        public int value;
        public double completionTime;
        public double lastDepositTime;
        public int depositedCount;
        public int cashReward;
        public int cashEnd;
        public int roundWins;
    }

    [Serializable] public sealed class ResultTable
    {
        public string matchId;
        public int round;
        public bool matchFinished;
        public ulong matchWinnerId;
        public bool wonByForfeit;
        public ResultRow[] rows = Array.Empty<ResultRow>();
    }
}
