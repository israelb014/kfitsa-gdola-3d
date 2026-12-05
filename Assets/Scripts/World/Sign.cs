using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Floating hint near the path; shows a glyph prompt + Hebrew text while the hero is close.
    public class Sign : MonoBehaviour
    {
        [TextArea] public string text = "";
        public string glyph = "";        // action name for the device glyph: jump, action, crouch, camera, move, look
        public float radius = 4.5f;
        bool shown;
        void Update()
        {
            var p = PlayerController.I; if (!p || UIRoot.I == null) return;
            bool near = (p.transform.position - transform.position).sqrMagnitude < radius * radius;
            if (near != shown) { shown = near; if (near) UIRoot.I.Hud.ShowHint(text, glyph, this); else UIRoot.I.Hud.HideHint(this); }
        }
        void OnDisable() { if (shown && UIRoot.I != null) UIRoot.I.Hud.HideHint(this); shown = false; }
    }
}
