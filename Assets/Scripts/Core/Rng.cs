using System;

namespace LevelGen.Core
{
    /// <summary>
    /// Small deterministic RNG (xorshift64*). It does not use UnityEngine.Random, so a simulation
    /// with the same seed and the same moves always gives the same result, on any thread.
    /// </summary>
    public sealed class Rng
    {
        private ulong _s;

        public Rng(ulong seed)
        {
            _s = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
            Next();
            Next();
        }

        public Rng(int seed)
            : this(unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL))
        {
        }

        public Rng Clone()
        {
            Rng r = new Rng(1UL);
            r._s = _s;
            return r;
        }

        public ulong Next()
        {
            _s ^= _s >> 12;
            _s ^= _s << 25;
            _s ^= _s >> 27;
            return _s * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Integer in [0, maxExclusive).</summary>
        public int Int(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)((Next() >> 33) % (ulong)maxExclusive);
        }

        /// <summary>Integer in [minInclusive, maxInclusive].</summary>
        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + Int(maxInclusive - minInclusive + 1);
        }

        /// <summary>Double in [0, 1).</summary>
        public double Double()
        {
            return (Next() >> 11) * (1.0 / 9007199254740992.0);
        }

        public bool Chance(double p)
        {
            return Double() < p;
        }
    }
}
