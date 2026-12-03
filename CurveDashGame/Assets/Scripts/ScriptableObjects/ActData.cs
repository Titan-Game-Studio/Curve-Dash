using System;
using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash
{
    public enum WaveKind { Normal = 0, MiniBoss = 1, Boss = 2 }

    [Serializable]
    public class WaveDef
    {
        public WaveKind Kind = WaveKind.Normal;
        [Tooltip("Regular monsters in the wave (bosses come on top).")]
        [Min(0)] public int Count = 8;
        [Tooltip("Monsters to pick from. Empty = the whole MonsterCatalog.")]
        public List<MonsterData> Pool = new List<MonsterData>();
        [Tooltip("Seconds between regular spawns. Monsters trickle in instead of popping all at once.")]
        [Min(0f)] public float SpawnInterval = 0.35f;
        [Tooltip("Mini boss / boss monster. Empty = a random one from the pool.")]
        public MonsterData BossMonster;
        [Tooltip("Boss life = monster life × this.")]
        [Min(1f)] public float BossLifeMultiplier = 1f;
        [Tooltip("Boss model scale.")]
        [Min(0.1f)] public float BossScale = 1f;
        [Tooltip("Added to the act's monster level for this wave.")]
        public int LevelBonus;
    }

    /// <summary>
    /// One Act of the arena (GDD §6): a list of waves ending in a boss. Clearing the last wave clears the Act;
    /// the slice then loops it with higher monster levels so a run can go on.
    /// </summary>
    [CreateAssetMenu(fileName = "Act", menuName = "Curve-Dash/Act")]
    public class ActData : ScriptableObject
    {
        public string DisplayName = "Act 1";
        [Tooltip("Monster level of wave 1.")]
        [Min(1)] public int MonsterLevel = 1;
        [Tooltip("Monster levels added each time the act loops after the boss dies.")]
        [Min(0)] public int LevelsPerLoop = 3;
        [Tooltip("Pause between a cleared wave and the next one.")]
        [Min(0f)] public float WaveBreak = 2f;
        public List<WaveDef> Waves = new List<WaveDef>();

        /// <summary>The vertical-slice act: 10 waves, a mini boss on wave 5 and a boss on wave 10.</summary>
        public static ActData CreateDefault()
        {
            var act = CreateInstance<ActData>();
            act.name = "Act 1 (default)";
            act.hideFlags = HideFlags.DontSave;
            int[] counts = { 6, 8, 10, 12, 8, 12, 14, 16, 18, 8 };
            for (int i = 0; i < counts.Length; i++)
            {
                var w = new WaveDef { Count = counts[i], LevelBonus = i / 2 };
                if (i == 4) { w.Kind = WaveKind.MiniBoss; w.BossLifeMultiplier = 6f; w.BossScale = 1.35f; }
                if (i == 9) { w.Kind = WaveKind.Boss; w.BossLifeMultiplier = 15f; w.BossScale = 1.8f; w.SpawnInterval = 1.2f; }
                act.Waves.Add(w);
            }
            return act;
        }
    }
}
