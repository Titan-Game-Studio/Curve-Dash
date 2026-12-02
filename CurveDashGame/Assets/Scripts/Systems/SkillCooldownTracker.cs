using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Live per-skill cast cooldowns published by <see cref="CombatSystem"/>. Now that each offensive skill
    /// fires on its OWN staggered timer (survivors-style), the Actionbar UI can no longer share a single
    /// attack-cadence sweep — every socketed skill needs its own radial. This tracker holds, per skill, how
    /// long until its next cast and the full length of its current cooldown. Exposed statically so the
    /// (non-injected) action-bar overlay can read it without going through Zenject.
    /// </summary>
    public static class SkillCooldownTracker
    {
        public struct Entry
        {
            public float Remaining; // seconds left until the next cast (0 = ready)
            public float Total;      // full cooldown length of the current cycle
        }

        // Keyed by the skill's AbilityName. The Actionbar item name contains this as a substring
        // (the skill bar passes AbilityName directly), matched tolerantly via TryGetByItemName.
        private static readonly Dictionary<string, Entry> _byName =
            new Dictionary<string, Entry>(System.StringComparer.OrdinalIgnoreCase);

        /// <summary>Drop all entries — called each frame before re-reporting, and on world freeze.</summary>
        public static void Clear() => _byName.Clear();

        public static void Report(string skillName, float remaining, float total)
        {
            if (string.IsNullOrEmpty(skillName)) return;
            _byName[skillName] = new Entry
            {
                Remaining = remaining > 0f ? remaining : 0f,
                Total = total > 0f ? total : 0f
            };
        }

        /// <summary>
        /// Resolves a skill's live cooldown from an Actionbar item's name. The item name contains the
        /// ability name as a substring, so we match in both directions to stay robust to either form.
        /// <paramref name="fraction"/> is 1 = just cast, 0 = ready (drives the radial fill).
        /// </summary>
        public static bool TryGetByItemName(string itemName, out float fraction, out float remaining)
        {
            fraction = 0f;
            remaining = 0f;
            if (string.IsNullOrEmpty(itemName)) return false;

            foreach (var kvp in _byName)
            {
                string skill = kvp.Key;
                if (itemName.IndexOf(skill, System.StringComparison.OrdinalIgnoreCase) >= 0
                    || skill.IndexOf(itemName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Entry e = kvp.Value;
                    fraction = (e.Total > 0.0001f && e.Remaining > 0f) ? Mathf.Clamp01(e.Remaining / e.Total) : 0f;
                    remaining = e.Remaining;
                    return true;
                }
            }
            return false;
        }
    }
}
