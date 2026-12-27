namespace JiaHu.Core.Common;

/// <summary>
/// Pure deterministic seed derivation helper using fixed-constant FNV-1a and SplitMix32 mixing.
/// Never uses <see cref="HashCode.Combine"/>, which is randomized per process in .NET.
/// </summary>
public static class DeterministicSeed
{
    private const uint FnvOffsetBasis = 2166136261u;
    private const uint FnvPrime = 16777619u;

    public static int Derive(int baseSeed, string streamKey, int a = 0, int b = 0, int c = 0)
    {
        unchecked
        {
            uint hash = FnvOffsetBasis;
            hash = MixUInt(hash, (uint)baseSeed);

            if (!string.IsNullOrEmpty(streamKey))
            {
                foreach (var ch in streamKey)
                {
                    hash ^= ch;
                    hash *= FnvPrime;
                }
            }

            hash = MixUInt(hash, (uint)a);
            hash = MixUInt(hash, (uint)b);
            hash = MixUInt(hash, (uint)c);

            // SplitMix32 final avalanche
            hash ^= hash >> 16;
            hash *= 0x85EBCA6Bu;
            hash ^= hash >> 13;
            hash *= 0xC2B2AE35u;
            hash ^= hash >> 16;

            return (int)(hash & 0x7FFFFFFFu);
        }
    }

    public static Random CreateRng(int baseSeed, string streamKey, int a = 0, int b = 0, int c = 0)
        => new(Derive(baseSeed, streamKey, a, b, c));

    private static uint MixUInt(uint hash, uint value)
    {
        unchecked
        {
            hash ^= value & 0xFFu;
            hash *= FnvPrime;
            hash ^= (value >> 8) & 0xFFu;
            hash *= FnvPrime;
            hash ^= (value >> 16) & 0xFFu;
            hash *= FnvPrime;
            hash ^= (value >> 24) & 0xFFu;
            hash *= FnvPrime;
            return hash;
        }
    }
}
