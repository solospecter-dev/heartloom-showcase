using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelMyth.Core
{
    /// <summary>
    /// The single place that decides how hard a retry is. Current rule (visible to the player, switchable in Settings):
    /// each death on a level removes 15% of that level's non-elite spawns on the next attempt, never below 70%.
    /// Elites are never trimmed. Region HP/damage multipliers live in DifficultyTable and are applied once at spawn;
    /// everything here changes encounter COMPOSITION, not stats. All values are provisional until playtested.
    /// </summary>
    public sealed class DifficultyDirector
    {
        public const float ReliefPerDeath = 0.15f;
        public const float ReliefFloor = 0.70f;

        private readonly RunAnalytics _stats;
        private readonly Func<bool> _reliefEnabled;

        public DifficultyDirector(RunAnalytics stats, Func<bool> reliefEnabled)
        {
            _stats = stats; _reliefEnabled = reliefEnabled;
        }

        /// <summary>1 = full encounters. Lower after repeated defeats on the same level.</summary>
        public float EnemyScale(string levelId)
        {
            if (_reliefEnabled != null && !_reliefEnabled()) return 1f;
            return Mathf.Max(ReliefFloor, 1f - ReliefPerDeath * _stats.DeathsOnLevel(levelId));
        }

        /// <summary>Returns the spawns to actually use (the same list when no relief applies).</summary>
        public List<T> Trim<T>(string levelId, List<T> spawns, Func<T, bool> isElite)
        {
            float scale = EnemyScale(levelId);
            if (scale >= 0.999f) return spawns;

            int normal = 0;
            foreach (T s in spawns) if (!isElite(s)) normal++;
            int keep = Mathf.CeilToInt(normal * scale);

            var result = new List<T>(spawns.Count);
            int kept = 0;
            foreach (T s in spawns)
            {
                if (isElite(s)) { result.Add(s); continue; }
                if (kept < keep) { result.Add(s); kept++; }
            }
            return result;
        }

        public string ReliefNote(string levelId)
        {
            float scale = EnemyScale(levelId);
            return scale >= 0.999f ? "" : $"Adaptive relief: about {Mathf.RoundToInt((1f - scale) * 100f)}% fewer enemies on your next try.";
        }
    }
}
