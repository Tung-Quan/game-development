using Unity.Netcode;

namespace HelmetHustle
{
    // Backpack (B): throwing items or tools away. Dropped things are gone for good; nothing lands in the world.
    // Part of the HustleMatch partial class. The host checks everything again; the client only asks.
    public sealed partial class HustleMatch
    {
        [Rpc(SendTo.Server)] public void DropItemRpc(int itemId, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!CanDrop(actor) || !Model.DropItem(actor, itemId)) return;
            Publish();
        }

        // tool: 0 lockpick, 1 wrench.
        [Rpc(SendTo.Server)] public void DropToolRpc(int tool, int count, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!CanDrop(actor) || tool < 0 || tool > 1 || !Model.DropTool(actor, tool == 1, count)) return;
            Publish();
        }

        // Not in the middle of a held action, a theft or a shop order, so nothing in use disappears under it.
        bool CanDrop(ulong actor) => Model != null && Model.CanAct(actor, Now) && !interactions.ContainsKey(actor) &&
            !steals.ContainsKey(actor) && !purchases.ContainsKey(actor);
    }
}
