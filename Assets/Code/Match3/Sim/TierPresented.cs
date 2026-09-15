using Match3.Core;

namespace Match3.Sim
{
    // Emitted the moment a tier's pops start playing. The step list is choreography, so this is
    // where the Unity layer hangs clear effects, score staging and audio - all of which have to
    // land with the tier the player is watching rather than with the move that caused it.
    public readonly struct TierPresented
    {
        public readonly int ChainId;
        public readonly int TierIndex;
        public readonly ResolveStep Step;

        public TierPresented(int chainId, int tierIndex, ResolveStep step)
        {
            ChainId = chainId;
            TierIndex = tierIndex;
            Step = step;
        }

        public override string ToString() => $"chain {ChainId} tier {TierIndex}";
    }
}
