using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    /// <summary>Runtime state read by conditional modifiers: flags plus already-computed stat values (e.g. attributes).</summary>
    public sealed class ActorState
    {
        readonly Dictionary<StatId, float> _stats = new Dictionary<StatId, float>();

        public ActorFlag Flags;

        public bool Has(ActorFlag flag) => (Flags & flag) == flag;
        public float GetStat(StatId stat) => _stats.TryGetValue(stat, out var v) ? v : 0f;
        public void SetStat(StatId stat, float value) => _stats[stat] = value;
        public void ClearStats() => _stats.Clear();
    }

    /// <summary>What is being asked: the scope bits of the action, the skill's tags, and the actor state for conditions.</summary>
    public readonly struct CalcQuery
    {
        public readonly ModScope Scope;
        public readonly SkillTag Tags;
        public readonly ActorState Actor;

        public CalcQuery(ModScope scope, SkillTag tags = SkillTag.None, ActorState actor = null)
        {
            Scope = scope;
            Tags = tags;
            Actor = actor;
        }

        public CalcQuery With(ModScope addScope, SkillTag addTags = SkillTag.None) => new CalcQuery(Scope | addScope, Tags | addTags, Actor);
    }
}
