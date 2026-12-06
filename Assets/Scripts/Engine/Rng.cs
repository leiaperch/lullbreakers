using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace Lullbreakers.Engine
{
    /// <summary>Générateur à graine (mulberry32). Même graine, même suite que rng.js.</summary>
    public sealed class Rng
    {
        private const double Range = 4294967296.0;
        private uint _state;

        public Rng(uint seed)
        {
            _state = seed;
        }

        public double Next()
        {
            unchecked
            {
                _state += 0x6d2b79f5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / Range;
            }
        }

        public int Int(int n)
        {
            return (int)Math.Floor(Next() * n);
        }

        public T Pick<T>(IReadOnlyList<T> list)
        {
            return list[Int(list.Count)];
        }

        /// <summary>Copie mélangée (Fisher-Yates), l'entrée reste intacte.</summary>
        public List<T> Shuffle<T>(IReadOnlyList<T> list)
        {
            var copy = new List<T>(list);
            for (int i = copy.Count - 1; i > 0; i--)
            {
                int j = Int(i + 1);
                (copy[i], copy[j]) = (copy[j], copy[i]);
            }
            return copy;
        }

        public T Weighted<T>(IReadOnlyList<(T Value, int Weight)> entries)
        {
            int total = 0;
            foreach (var entry in entries) total += entry.Weight;
            double roll = Next() * total;
            foreach (var entry in entries)
            {
                roll -= entry.Weight;
                if (roll < 0) return entry.Value;
            }
            return entries[entries.Count - 1].Value;
        }

        /// <summary>Transforme une graine d'URL ("123" ou un texte) en entier non signé, comme parseSeed de rng.js.</summary>
        public static uint ParseSeed(string text)
        {
            if (IsDigits(text)) return ToUint32(text);
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    hash = (hash ^ text[i]) * 16777619u;
                    // JS itère par point de code et lit la première unité UTF-16 : on saute la seconde d'une paire.
                    if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
                }
                return hash;
            }
        }

        private static bool IsDigits(string text)
        {
            if (text.Length == 0) return false;
            foreach (char c in text)
            {
                if (c < '0' || c > '9') return false;
            }
            return true;
        }

        /// <summary>`Number(text) >>> 0` : le texte passe par un double (précision perdue au-delà de 2^53), puis modulo 2^32.</summary>
        private static uint ToUint32(string digits)
        {
            double value = double.Parse(digits, CultureInfo.InvariantCulture);
            if (double.IsInfinity(value)) return 0;
            return (uint)(new BigInteger(value) % 4294967296L);
        }
    }
}
