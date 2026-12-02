using System.Collections.Generic;
using System.IO;
using System.Text;
using STG.CurveDash.StatEngine;
using UnityEditor;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// One-shot migration of authored data onto the stat engine:
    /// affix tiers get <see cref="AffixTier.Mods"/> from their legacy Stat/ExtraStats bands, and legacy
    /// abilities become <see cref="SkillGemData"/> / <see cref="SupportGemData"/> assets. Both are idempotent:
    /// tiers that already have mods and gems that already exist are skipped.
    /// </summary>
    public static class StatEngineMigrationTool
    {
        const string Menu = "Curve-Dash/Stat Engine/";
        public const string SkillGemFolder = "Assets/Data/Gems/Skills";
        public const string SupportGemFolder = "Assets/Data/Gems/Supports";

        // ------------------------------------------------------------------ affixes

        [MenuItem(Menu + "Migrate Affix Tiers")]
        public static void MigrateAffixesMenu()
        {
            var report = MigrateAffixes(dryRun: false);
            Debug.Log(report);
        }

        [MenuItem(Menu + "Preview Affix Migration (dry run)")]
        public static void PreviewAffixesMenu() => Debug.Log(MigrateAffixes(dryRun: true));

        public static string MigrateAffixes(bool dryRun)
        {
            var sb = new StringBuilder();
            int changedAssets = 0, filledTiers = 0, skippedTiers = 0;
            sb.AppendLine(dryRun ? "[StatEngine] Affix migration preview" : "[StatEngine] Affix migration");

            foreach (var affix in LoadAll<AffixData>())
            {
                bool changed = false;
                var unmapped = new List<StatType>();
                if (!StatTypeBridge.IsMapped(affix.Stat)) unmapped.Add(affix.Stat);
                if (affix.ExtraStats != null)
                    foreach (var s in affix.ExtraStats)
                        if (!StatTypeBridge.IsMapped(s)) unmapped.Add(s);

                if (!dryRun) Undo.RecordObject(affix, "Migrate affix tiers");

                // Affixes without tiers get their legacy range promoted to a real tier first.
                var tiers = affix.Tiers;
                if (tiers == null || tiers.Count == 0)
                {
                    tiers = new List<AffixTier>
                    {
                        new AffixTier { TierName = "T1", RequiredItemLevel = 0, MinValue = affix.MinValue, MaxValue = affix.MaxValue, Weight = 1000 },
                    };
                    if (!dryRun) affix.Tiers = tiers;
                    changed = true;
                    sb.AppendLine($"  {affix.name}: promoted legacy range {affix.MinValue}-{affix.MaxValue} to tier T1");
                }

                for (int i = 0; i < tiers.Count; i++)
                {
                    var tier = tiers[i];
                    if (tier == null) continue;
                    if (tier.HasStructuredMods) { skippedTiers++; continue; }

                    var templates = affix.BuildLegacyTemplates(tier);
                    sb.AppendLine($"  {affix.name} tier {i} ({tier.TierName}): {string.Join(", ", templates)}");
                    if (!dryRun) tier.Mods = templates;
                    filledTiers++;
                    changed = true;
                }

                if (unmapped.Count > 0)
                    sb.AppendLine($"  WARNING {affix.name}: no engine stat for {string.Join(", ", unmapped)}");

                if (changed)
                {
                    changedAssets++;
                    if (!dryRun) EditorUtility.SetDirty(affix);
                }
            }

            if (!dryRun) AssetDatabase.SaveAssets();
            sb.Insert(0, $"[StatEngine] affixes changed={changedAssets} tiersFilled={filledTiers} tiersAlreadyMigrated={skippedTiers}\n");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ gems

        [MenuItem(Menu + "Convert Abilities to Gems")]
        public static void ConvertAbilitiesMenu() => Debug.Log(ConvertAbilities());

        public static string ConvertAbilities()
        {
            var sb = new StringBuilder();
            int skills = 0, supports = 0, skipped = 0;
            EnsureFolder(SkillGemFolder);
            EnsureFolder(SupportGemFolder);

            foreach (var ability in LoadAll<PoEAbility>())
            {
                string path = $"{SkillGemFolder}/{ability.name}.asset";
                if (AssetDatabase.LoadAssetAtPath<SkillGemData>(path) != null) { skipped++; continue; }

                var gem = ScriptableObject.CreateInstance<SkillGemData>();
                gem.Definition = LegacyGemConverter.ToSkill(ability);
                gem.Executor = LegacyGemConverter.ExecutorFor(ability.SkillType, ability.ProjectileCount);
                gem.Range = ability.AttackRange;
                gem.ProjectileSpeed = ability.Speed;
                gem.AnimationTriggerName = ability.AnimationTriggerName;
                gem.Icon = ability.Icon;
                gem.Description = ability.SkillDescription;
                gem.CastVFX = ability.CastVFX;
                gem.ImpactVFX = ability.ImpactVFX;
                gem.LegacyAbility = ability;
                AssetDatabase.CreateAsset(gem, path);
                skills++;
                sb.AppendLine($"  skill {ability.name}: tags={gem.Definition.Tags} executor={gem.Executor}");
            }

            foreach (var support in LoadAll<SupportAbilityData>())
            {
                string path = $"{SupportGemFolder}/{support.name}.asset";
                if (AssetDatabase.LoadAssetAtPath<SupportGemData>(path) != null) { skipped++; continue; }

                var gem = ScriptableObject.CreateInstance<SupportGemData>();
                gem.Definition = LegacyGemConverter.ToSupport(support);
                gem.Icon = support.Icon;
                gem.Description = support.SupportDescription;
                gem.ExtraCastVFX = support.ExtraCastVFX;
                gem.ExtraImpactVFX = support.ExtraImpactVFX;
                gem.LegacyAbility = support;
                AssetDatabase.CreateAsset(gem, path);
                supports++;
                var mods = gem.Definition.Levels.Count > 0 ? gem.Definition.Levels[0].Mods : new List<ModTemplate>();
                sb.AppendLine($"  support {support.name}: requireAny={gem.Definition.RequireAny} also={gem.Definition.AlsoRequireAny} mods=[{string.Join(", ", mods)}]");
            }

            AssetDatabase.SaveAssets();
            sb.Insert(0, $"[StatEngine] gems created: skills={skills} supports={supports} alreadyExisting={skipped}\n");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ helpers

        static IEnumerable<T> LoadAll<T>() where T : Object
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) yield return asset;
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
