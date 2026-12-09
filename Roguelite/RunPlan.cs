using System;
using System.Collections.Generic;

namespace PixelMyth.Roguelite
{
    public enum RoomKind { Combat, Elite, Rest, Treasure, Boss, Final }

    /// <summary>
    /// The seeded map of a run: pure data, no Unity objects. A run has up to 4 acts (the four regions). Each act has 5 layers and
    /// then a boss: layer 1 is one Combat room, layers 2-5 each offer TWO rooms to choose between (doors), layer 5 always offers a Rest.
    /// Act 4's boss (King Vaelor) is followed by a final room (The Stillness). The kinds of every room depend only on (seed, act),
    /// never on the path taken, so the same seed always gives the same map.
    /// Room ids: "run_a{act}l{layer}o{option}", "run_a{act}boss", "run_final".
    /// </summary>
    public sealed class RunPlan
    {
        public const int MaxActs = 4, LayersPerAct = 5, BossLayer = 6, FinalLayer = 7;
        public const string StartId = "run_a0l1o0", FinalId = "run_final";

        private static readonly string[] ActNames = { "The Shattered Wilds", "The Silent Capital", "The Deep Loom", "The Kingdom Outside Time" };

        private static readonly (RoomKind a, RoomKind b)[] Layer2 = { (RoomKind.Combat, RoomKind.Treasure), (RoomKind.Combat, RoomKind.Combat), (RoomKind.Combat, RoomKind.Rest) };
        private static readonly (RoomKind a, RoomKind b)[] Layer3 = { (RoomKind.Combat, RoomKind.Elite), (RoomKind.Elite, RoomKind.Treasure), (RoomKind.Elite, RoomKind.Rest) };
        private static readonly (RoomKind a, RoomKind b)[] Layer4 = { (RoomKind.Elite, RoomKind.Combat), (RoomKind.Combat, RoomKind.Combat), (RoomKind.Elite, RoomKind.Rest), (RoomKind.Combat, RoomKind.Treasure) };
        private static readonly (RoomKind a, RoomKind b)[] Layer5 = { (RoomKind.Rest, RoomKind.Treasure), (RoomKind.Rest, RoomKind.Combat), (RoomKind.Rest, RoomKind.Elite) };

        public readonly int Seed, Acts;
        private readonly RoomKind[][][] _kinds;       // [act][layer - 1][option]

        public RunPlan(int seed, int acts)
        {
            Seed = seed;
            Acts = Math.Max(1, Math.Min(MaxActs, acts));
            _kinds = new RoomKind[MaxActs][][];
            for (int act = 0; act < MaxActs; act++) _kinds[act] = GenerateAct(seed, act);
        }

        private static RoomKind[][] GenerateAct(int seed, int act)
        {
            var rng = new Random(unchecked(seed * 486187739 + act * 7919 + 17));
            var layers = new RoomKind[LayersPerAct][];
            layers[0] = new[] { RoomKind.Combat };

            (RoomKind a, RoomKind b) prev = (RoomKind.Boss, RoomKind.Boss);
            for (int layer = 2; layer <= LayersPerAct; layer++)
            {
                var pool = layer == 2 ? Layer2 : layer == 3 ? Layer3 : layer == 4 ? Layer4 : Layer5;
                int idx = rng.Next(pool.Length);
                for (int tries = 0; tries < 8 && pool[idx].Equals(prev); tries++) idx = rng.Next(pool.Length);   // avoid an immediate repeat
                prev = pool[idx];
                layers[layer - 1] = rng.Next(2) == 0 ? new[] { pool[idx].a, pool[idx].b } : new[] { pool[idx].b, pool[idx].a };
            }
            return layers;
        }

        // ---------------------------------------------------------------- ids

        /// <summary>Stable string hash (FNV-1a) for seeding per-room randomness the same way on every machine.</summary>
        public static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (s != null) foreach (char c in s) { h ^= c; h *= 16777619u; }
                return (int)h;
            }
        }

        public static int OptionCount(int layer) => layer == 1 ? 1 : (layer >= 2 && layer <= LayersPerAct) ? 2 : 1;
        public static string IdFor(int act, int layer, int option) => $"run_a{act}l{layer}o{option}";
        public static string BossId(int act) => $"run_a{act}boss";
        public static string ActName(int act) => ActNames[Math.Max(0, Math.Min(MaxActs - 1, act))];

        public static string KindLabel(RoomKind k)
        {
            switch (k)
            {
                case RoomKind.Elite: return "Elite";
                case RoomKind.Rest: return "Rest";
                case RoomKind.Treasure: return "Treasure";
                case RoomKind.Boss: return "Boss";
                case RoomKind.Final: return "Final Boss";
                default: return "Combat";
            }
        }

        /// <summary>Syntax check only (no seed needed). layer 6 = boss, 7 = the final room.</summary>
        public static bool TryParseId(string id, out int act, out int layer, out int option)
        {
            act = layer = option = 0;
            if (string.IsNullOrEmpty(id)) return false;
            if (id == FinalId) { act = MaxActs - 1; layer = FinalLayer; return true; }
            if (!id.StartsWith("run_a") || id.Length < 7 || !char.IsDigit(id[5])) return false;

            act = id[5] - '0';
            if (act < 0 || act >= MaxActs) return false;
            string rest = id.Substring(6);
            if (rest == "boss") { layer = BossLayer; return true; }
            if (rest.Length == 4 && rest[0] == 'l' && rest[2] == 'o' && char.IsDigit(rest[1]) && char.IsDigit(rest[3]))
            {
                layer = rest[1] - '0'; option = rest[3] - '0';
                return layer >= 1 && layer <= LayersPerAct && option >= 0 && option < OptionCount(layer);
            }
            return false;
        }

        // ---------------------------------------------------------------- queries

        public bool IsInPlan(string id)
        {
            if (!TryParseId(id, out int act, out int layer, out _)) return false;
            if (layer == FinalLayer) return Acts == MaxActs;
            return act < Acts;
        }

        public RoomKind KindOf(string id)
        {
            if (!TryParseId(id, out int act, out int layer, out int opt)) throw new ArgumentException("Not a run room id: " + id);
            if (layer == FinalLayer) return RoomKind.Final;
            if (layer == BossLayer) return RoomKind.Boss;
            return _kinds[act][layer - 1][opt];
        }

        /// <summary>What the doors of this room lead to. Empty for the last room of the run.</summary>
        public List<string> NextIds(string id)
        {
            var next = new List<string>();
            if (!TryParseId(id, out int act, out int layer, out _)) return next;

            if (layer == FinalLayer) return next;
            if (layer == BossLayer) { string a = NextAfterBoss(act); if (a != null) next.Add(a); return next; }
            if (layer == LayersPerAct) { next.Add(BossId(act)); return next; }
            for (int o = 0; o < OptionCount(layer + 1); o++) next.Add(IdFor(act, layer + 1, o));
            return next;
        }

        /// <summary>The room after an act's boss: the next act, the final room after act 4, or null when the run ends there.</summary>
        public string NextAfterBoss(int act)
        {
            if (act >= Acts - 1) return Acts == MaxActs && act == MaxActs - 1 ? FinalId : null;
            return IdFor(act + 1, 1, 0);
        }

        /// <summary>1-based position of a room along the run (layer 1 of act 0 = 1; the boss closes each act).</summary>
        public int Ordinal(string id)
        {
            if (!TryParseId(id, out int act, out int layer, out _)) return 0;
            if (layer == FinalLayer) return MaxActs * (LayersPerAct + 1) + 1;
            return act * (LayersPerAct + 1) + layer;
        }

        public int TotalRooms => Acts * (LayersPerAct + 1) + (Acts == MaxActs ? 1 : 0);

        public IEnumerable<string> AllIds()
        {
            for (int act = 0; act < Acts; act++)
            {
                for (int layer = 1; layer <= LayersPerAct; layer++)
                    for (int o = 0; o < OptionCount(layer); o++) yield return IdFor(act, layer, o);
                yield return BossId(act);
            }
            if (Acts == MaxActs) yield return FinalId;
        }
    }
}
