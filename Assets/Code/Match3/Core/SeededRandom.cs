using System;

namespace Match3.Core
{
    public sealed class SeededRandom : IRandomSource
    {
        private uint _state;
        public const int ShuffleSeedXor = unchecked((int)0xA5A5A5A5);

        public SeededRandom(int seed)
        {
            _state = seed == 0 ? 0x9E3779B9u : unchecked((uint)seed);
        }

        public static SeededRandom ForShuffle(int masterSeed) => new SeededRandom(masterSeed ^ ShuffleSeedXor);

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Upper bound must be positive.");
            }

            return (int)(NextUInt() % (uint)maxExclusive);
        }

        private uint NextUInt()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }
    }
}
