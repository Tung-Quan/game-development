namespace HelmetHustle.Domain
{
    public enum ItemKind { Helmet, Raincoat, Mirror }
    // Values are sent over the network, so keep their order. Aborted is unused but holds its slot.
    public enum RoundPhase { Waiting, Playing, Results, Aborted }
}
