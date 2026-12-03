namespace STG.CurveDash
{
    public enum EnemyRank { Normal = 0, MiniBoss = 1, Boss = 2 }

    public struct EnemyComponent
    {
        public MonsterData Data;
        public int Level;        // area level at spawn — scales HP and (future) loot item level
        public float MoveSpeed;

        public float AttackTimer;
        public float AttackCooldown;
        public bool IsChargingAttack;

        public UnityEngine.Vector3 CurrentDirection;
        public float ZigzagTimer;

        public EnemyRank Rank;   // set by WaveSystem; bosses get scaled HP and targeting priority
        public int Wave;         // arena wave that spawned it (0 = not from a wave)
    }
}

