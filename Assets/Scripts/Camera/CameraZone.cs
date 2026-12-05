using Unity.Cinemachine;
using UnityEngine;

namespace Kfitsa3D
{
    /// Box trigger that overrides camera distance/pitch (boss arena, tight corridors).
    [RequireComponent(typeof(BoxCollider))]
    public class CameraZone : MonoBehaviour, ITouchable
    {
        public float radius = 13f;
        public bool lockPitch; public float pitch = 25f;
        bool inside;
        void Awake() { GetComponent<BoxCollider>().isTrigger = true; gameObject.layer = Layers.Trigger; }
        public void OnTouch(PlayerController p) { inside = true; CameraRig.I?.SetZone(this); }
        void Update()
        {
            if (!inside || !PlayerController.I) return;
            if (!GetComponent<BoxCollider>().bounds.Contains(PlayerController.I.transform.position + Vector3.up)) { inside = false; CameraRig.I?.ClearZone(this); }
        }
    }
}
