using GDS.Core;
using GDS.Core.UGUI;
using TMPro;
using UnityEngine;

namespace GDS.Demos.Arpg.UGUI {

    public class CharacterSheetWindow : MonoBehaviour {
        [SerializeField] WindowView windowView;
        [SerializeField] TextMeshProUGUI statsText;

        Observable<CharacterStats> stats;

        public CharacterSheetWindow Init(CharacterSheet charSheet) {
            stats = charSheet.Stats;
            windowView.Init(charSheet);
            Render(stats.Value);
            stats.OnChange += Render;
            return this;
        }

        void OnDestroy() {
            stats.OnChange -= Render;
        }

        void Render(CharacterStats stats) {
            var str = @$"Physical damage: {stats.PhysicalDamage}
Attack Speed: {stats.AttackSpeed}/s
DPS: {stats.Dps}/s
Block chance: {stats.BlockChance}%
Armor: {stats.Armor}
";
            statsText.text = str;
        }

    }
}
