using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Pauses gameplay (time scale 0) while any owner holds a request: the loot pick and the equipment, character
    /// and skills screens. Owners release when they close; the game resumes once nobody holds it.
    /// </summary>
    public static class GamePause
    {
        static readonly HashSet<object> _owners = new HashSet<object>();

        public static bool IsPaused => _owners.Count > 0;

        public static void Request(object owner)
        {
            if (owner == null || !_owners.Add(owner)) return;
            Time.timeScale = 0f;
        }

        public static void Release(object owner)
        {
            if (owner == null || !_owners.Remove(owner)) return;
            if (_owners.Count == 0) Time.timeScale = 1f;
        }

        /// <summary>Drops every request (run reset).</summary>
        public static void Clear()
        {
            if (_owners.Count == 0) return;
            _owners.Clear();
            Time.timeScale = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => _owners.Clear();
    }
}
