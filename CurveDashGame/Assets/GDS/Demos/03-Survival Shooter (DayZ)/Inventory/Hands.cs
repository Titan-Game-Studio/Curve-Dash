using System.Collections;
using System.Collections.Generic;
using GDS.Core;
using UnityEngine;

namespace GDS.Demos.Dayz {

    public class Hands : SetBag {
        public Hands() { Size = 1; }
        public SetSlot Slot => Slots[0];
    }

}