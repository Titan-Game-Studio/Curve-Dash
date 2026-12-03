using System;
using UnityEngine;

namespace STG.CurveDash
{
    [Serializable]
    public class GameSettings
    {
        public float BallInitialSpeed = 5f;
        public float BallInitialSize = 1f;
        public GameMode GameMode = GameMode.Normal;
        [Range(1, 10)] public int Level = 1;
        public bool RandomCrystals;
        
        public Color BackgroundColor1 = Color.red;
        public Color BackgroundColor2 = Color.blue;
        public float BackgroundChangeDuration = 5.0f;
        
        public float CameraLerpRate = 5.0f;
        public float TerrainLerpRate = 0.1f;
        public LayerMask PickupMask; 
        public LayerMask ObstacleMask; 
        public LayerMask EnemyMask; 

        [Header("Arena (Idle ARPG)")]
        [Tooltip("Open-ground arena: the character auto-moves to enemies and waves replace the block runner. Off = legacy runner.")]
        public bool ArenaMode = true;
        [Tooltip("World Y of the arena walking surface (terrain plane and props). 0.5 = top of the old road blocks, where character feet are.")]
        public float ArenaGroundY = 0.5f;
        [Tooltip("How far (units) the character looks for a target when idle.")]
        public float AutoMoveSearchRadius = 30f;
        [Tooltip("Waves of the arena. Empty = the built-in 10-wave Act 1 (mini boss on 5, boss on 10).")]
        public ActData Act;
    }
}