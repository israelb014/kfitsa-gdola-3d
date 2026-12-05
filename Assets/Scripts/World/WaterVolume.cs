using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Animated water surface + swim volume (trigger on the Water layer). Surface = top of the box collider.
    [RequireComponent(typeof(BoxCollider))]
    public class WaterVolume : MonoBehaviour
    {
        BoxCollider box;
        public float Surface => box.bounds.max.y;
        void Awake() { box = GetComponent<BoxCollider>(); box.isTrigger = true; gameObject.layer = Layers.Water; }
    }
}
