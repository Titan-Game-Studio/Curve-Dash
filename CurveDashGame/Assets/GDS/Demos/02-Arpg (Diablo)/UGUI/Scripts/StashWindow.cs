using GDS.Core;
using GDS.Core.UGUI;
using UnityEngine;

namespace GDS.Demos.Arpg.UGUI {

    public class StashWindow : MonoBehaviour {
        [SerializeField] WindowView windowView;
        [SerializeField] GridBagView gridBagView;

        public StashWindow Init(Stash bag) {
            windowView.Init(bag);
            gridBagView.Init(bag.Current);
            return this;
        }
    }
}
