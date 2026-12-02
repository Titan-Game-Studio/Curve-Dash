using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>How a modifier combines. Final = (ΣBase) × (1 + ΣInc/100) × Π(1 + More/100), unless an Override exists.</summary>
    public enum ModOp : byte
    {
        Base = 0,
        Inc = 1,
        More = 2,
        Flag = 3,
        Override = 4,
    }

    /// <summary>
    /// Where a modifier applies. A query must contain ALL bits of the modifier's scope.
    /// A modifier with <see cref="None"/> is global.
    /// </summary>
    [Flags]
    public enum ModScope : uint
    {
        None = 0,
        Attack = 1u << 0,
        Spell = 1u << 1,
        Hit = 1u << 2,
        Dot = 1u << 3,
        Melee = 1u << 8,
        Area = 1u << 9,
        Projectile = 1u << 10,
        Ailment = 1u << 11,
        Sword = 1u << 16,
        Axe = 1u << 17,
        Bow = 1u << 18,
        Staff = 1u << 19,
        Wand = 1u << 20,
        Dagger = 1u << 21,
        Mace = 1u << 22,
        Unarmed = 1u << 23,
        OneHand = 1u << 28,
        TwoHand = 1u << 29,
    }

    /// <summary>
    /// Skill keywords. A modifier with tags applies when the skill has ANY of them,
    /// or ALL of them when <see cref="MatchAll"/> is set. <see cref="None"/> applies to every skill.
    /// </summary>
    [Flags]
    public enum SkillTag : uint
    {
        None = 0,
        Attack = 1u << 0,
        Spell = 1u << 1,
        Melee = 1u << 2,
        Projectile = 1u << 3,
        Area = 1u << 4,
        Duration = 1u << 5,
        Physical = 1u << 6,
        Lightning = 1u << 7,
        Cold = 1u << 8,
        Fire = 1u << 9,
        Chaos = 1u << 10,
        Aura = 1u << 11,
        Buff = 1u << 12,
        Movement = 1u << 13,
        Guard = 1u << 14,
        Trigger = 1u << 15,
        Ultimate = 1u << 16,
        MatchAll = 1u << 31,
    }

    /// <summary>Runtime facts about an actor (and its current target) that conditional modifiers can test.</summary>
    [Flags]
    public enum ActorFlag : ulong
    {
        None = 0,
        LowLife = 1ul << 0,
        FullLife = 1ul << 1,
        LowMana = 1ul << 2,
        KilledRecently = 1ul << 3,
        CritRecently = 1ul << 4,
        HitRecently = 1ul << 5,
        BeenHitRecently = 1ul << 6,
        Moving = 1ul << 7,
        Stationary = 1ul << 8,
        UsedMovementSkillRecently = 1ul << 9,
        EnemyIgnited = 1ul << 20,
        EnemyChilled = 1ul << 21,
        EnemyFrozen = 1ul << 22,
        EnemyShocked = 1ul << 23,
        EnemyBleeding = 1ul << 24,
        EnemyPoisoned = 1ul << 25,
        EnemyIsElite = 1ul << 26,
        EnemyIsBoss = 1ul << 27,
        EnemyLowLife = 1ul << 28,
    }

    public enum ConditionKind : byte
    {
        /// <summary>Applies only while <see cref="ModCondition.Flag"/> is set.</summary>
        Flag = 0,
        /// <summary>Applies only while <see cref="ModCondition.Flag"/> is NOT set.</summary>
        NotFlag = 1,
        /// <summary>Value is multiplied by floor(stat / Amount), e.g. "per 10 Strength".</summary>
        PerAmount = 2,
        /// <summary>Applies only while stat ≥ Amount.</summary>
        StatAtLeast = 3,
    }

    [Serializable]
    public struct ModCondition
    {
        public ConditionKind Kind;
        public ActorFlag Flag;
        public StatId Stat;
        public float Amount;

        public static ModCondition When(ActorFlag flag) => new ModCondition { Kind = ConditionKind.Flag, Flag = flag };
        public static ModCondition Unless(ActorFlag flag) => new ModCondition { Kind = ConditionKind.NotFlag, Flag = flag };
        public static ModCondition Per(StatId stat, float amount) => new ModCondition { Kind = ConditionKind.PerAmount, Stat = stat, Amount = amount };
        public static ModCondition AtLeast(StatId stat, float amount) => new ModCondition { Kind = ConditionKind.StatAtLeast, Stat = stat, Amount = amount };
    }

    /// <summary>
    /// One structured modifier. Values for Inc/More are percentages (20 = 20%).
    /// <see cref="Source"/> identifies the owner (item, node, gem, buff) so it can be removed as a group.
    /// </summary>
    [Serializable]
    public struct Modifier
    {
        public StatId Stat;
        public ModOp Op;
        public float Value;
        public ModScope Scope;
        public SkillTag Tags;
        public ModCondition[] Conditions;

        [NonSerialized] public object Source;

        public Modifier(StatId stat, ModOp op, float value, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None, params ModCondition[] conditions)
        {
            Stat = stat;
            Op = op;
            Value = value;
            Scope = scope;
            Tags = tags;
            Conditions = conditions != null && conditions.Length > 0 ? conditions : null;
            Source = null;
        }

        public static Modifier Base(StatId stat, float value, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None) => new Modifier(stat, ModOp.Base, value, scope, tags);
        public static Modifier Inc(StatId stat, float percent, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None) => new Modifier(stat, ModOp.Inc, percent, scope, tags);
        public static Modifier More(StatId stat, float percent, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None) => new Modifier(stat, ModOp.More, percent, scope, tags);
        public static Modifier Flag(StatId stat, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None) => new Modifier(stat, ModOp.Flag, 1f, scope, tags);
        public static Modifier Override(StatId stat, float value, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None) => new Modifier(stat, ModOp.Override, value, scope, tags);

        public Modifier WithConditions(params ModCondition[] conditions)
        {
            var copy = this;
            copy.Conditions = conditions != null && conditions.Length > 0 ? conditions : null;
            return copy;
        }

        public Modifier WithSource(object source)
        {
            var copy = this;
            copy.Source = source;
            return copy;
        }

        public override string ToString() => $"{Stat} {Op} {Value} scope={Scope} tags={Tags}";
    }
}
