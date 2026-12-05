using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Kfitsa3D.Side
{
    /// Side view with a slight perspective from a little above: smooth follow, look-ahead in the running direction,
    /// a vertical dead zone (moves up when the hero lands higher, follows falls), clamped to the level or the bonus room.
    public class SideCamera : MonoBehaviour
    {
        public Camera cam; LevelRunner run;
        public const float Fov = 30f, Dist = 26f, Pitch = 6.5f;
        float ahead, x, y, vx, vy, baseY, shake;
        public float HalfH => Dist * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad);
        public float HalfW => HalfH * cam.aspect;
        public Vector2 Center => new Vector2(x, y);

        public static SideCamera Create(LevelRunner r)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var c = go.AddComponent<Camera>();
            c.fieldOfView = Fov; c.nearClipPlane = .3f; c.farClipPlane = 1500;
            c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.62f, .8f, .95f);
            var data = go.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            go.AddComponent<AudioListener>();
            var sc = go.AddComponent<SideCamera>(); sc.cam = c; sc.run = r;
            QualityManager.ApplyCamera(c);
            sc.Snap();
            return sc;
        }

        public void Shake(float a) { shake = Mathf.Max(shake, a); }

        (float x0, float x1, float y0, float y1) Bounds()
        {
            var g = run.g; var h = run.world.hero;
            bool room = g.InRoom(h.x);
            float x0 = room ? g.RoomStart : 0, x1 = room ? g.W : g.MainW;
            return (x0, x1, -.6f, g.H + .5f);
        }

        Vector2 Want()
        {
            var h = run.world.hero;
            var (x0, x1, y0, y1) = Bounds();
            float wx = h.x + ahead;
            float hw = HalfW;
            wx = x1 - x0 < hw * 2 ? (x0 + x1) / 2 : Mathf.Clamp(wx, x0 + hw, x1 - hw);
            float target = baseY;
            float wy = Mathf.Clamp(target, y0 + HalfH, Mathf.Max(y0 + HalfH, y1 - HalfH));
            return new Vector2(wx, wy);
        }

        public void Snap()
        {
            var h = run.world.hero;
            ahead = h.facing * 2.5f; baseY = h.y + 2.4f;
            var w = Want(); x = w.x; y = w.y; vx = vy = 0;
            Place();
        }

        public void Follow(float dt)
        {
            var h = run.world.hero;
            // look ahead where the hero runs (original: 3 tiles, 2.2/s)
            float lead = h.facing * Mathf.Lerp(1.6f, 3.2f, Mathf.Abs(h.vx) / Tune.RunSpeed);
            ahead = Mathf.MoveTowards(ahead, lead, dt * 2.6f * (1 + Mathf.Abs(lead - ahead) * .3f));
            // vertical: re-centre on landing, follow when the hero leaves a window
            float centre = h.y + 2.4f;
            if (h.grounded || h.dead) baseY = Mathf.Lerp(baseY, centre, h.dead ? 0 : 1);
            else if (centre > baseY + 3.2f) baseY = centre - 3.2f;
            else if (centre < baseY - 2.4f) baseY = centre + 2.4f;
            if (h.dead) baseY = Mathf.Max(baseY, run.g.H > 0 ? baseY : 0);
            var w = Want();
            x = Mathf.SmoothDamp(x, w.x, ref vx, .14f, 60, dt);
            y = Mathf.SmoothDamp(y, w.y, ref vy, h.grounded ? .28f : .18f, 40, dt);
            shake = Mathf.MoveTowards(shake, 0, dt * 1.6f);
            Place();
        }

        void Place()
        {
            float lift = Dist * Mathf.Tan(Pitch * Mathf.Deg2Rad);
            Vector3 sh = shake > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 30, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 30) - .5f, 0) * shake * 1.2f : Vector3.zero;
            transform.position = new Vector3(x, y + lift, -Dist) + sh;
            transform.rotation = Quaternion.Euler(Pitch, 0, 0);
        }
    }

    /// The painted Gemini layers behind (and the leaves in front of) the 3D play line. Each layer is a quad in front
    /// of the camera whose texture scrolls with the camera at its own rate (horizontal parallax, seamless wrap) and
    /// slides vertically with its own factor; the sky can cross-fade to the magic sky.
    public class Backdrop : MonoBehaviour
    {
        class Layer { public Transform q; public Material m; public float d, hScale, fx, fy, screenY, anchorY; public float texAspect; public bool front; }
        readonly System.Collections.Generic.List<Layer> layers = new System.Collections.Generic.List<Layer>();
        SideCamera sc; Layer sky, mountains, forest, fore;
        public float magic; Color tintMountains = Color.white, tintForest = Color.white;

        public static Backdrop Create(SideCamera sc)
        {
            var go = new GameObject("Backdrop"); go.transform.SetParent(sc.transform, false);
            var b = go.AddComponent<Backdrop>(); b.sc = sc;
            var g = sc.GetComponent<SideCamera>();
            float ground = 2;     // rows 0-1 are the ground in world 1
            b.sky = b.Add("Layer_Sky", 1200, 1.32f, .015f, .015f, .06f, ground, 2900);
            b.sky.m.SetTexture("_AltTex", SideArt.Tex("Layer_MagicSky"));
            b.mountains = b.Add("Layer_Mountains", 1100, .82f, .05f, .07f, .02f, ground, 2901);
            b.forest = b.Add("Layer_Forest", 1000, .92f, .16f, .22f, -.12f, ground, 2902);
            b.fore = b.Add("Layer_Foreground", 9.5f, .62f, 1.35f, 1.25f, -.34f, ground - 2.6f, 3100, true);
            return b;
        }

        Layer Add(string tex, float d, float hScale, float fx, float fy, float screenY, float anchorY, int queue, bool front = false)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.name = tex; q.transform.SetParent(transform, false);
            var t = SideArt.Tex(tex);
            var m = new Material(Shader.Find("Kfitsa3D/Backdrop")) { mainTexture = t, renderQueue = queue };
            m.SetTexture("_MainTex", t);
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var l = new Layer { q = q.transform, m = m, d = d, hScale = hScale, fx = fx, fy = fy, screenY = screenY, anchorY = anchorY, texAspect = t ? t.width / (float)t.height : 2, front = front };
            layers.Add(l);
            return l;
        }

        public void SetMagic(float k, Color mountainTint, Color forestTint)
        {
            magic = k; tintMountains = mountainTint; tintForest = forestTint;
        }

        public void Follow()
        {
            var cam = sc.cam;
            float tanH = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            float viewH = sc.HalfH * 2, viewW = viewH * cam.aspect;
            Vector2 c = sc.Center;
            foreach (var l in layers)
            {
                float fh = 2 * l.d * tanH, fw = fh * cam.aspect;
                float qh = fh * l.hScale, qw = fw * 1.08f;
                // vertical: where its anchor line sits relative to the view centre, scaled by its parallax factor
                float off = l.screenY + (l.anchorY - c.y) * l.fy / viewH;
                if (l.front) off = (l.anchorY - c.y) * l.fy / viewH + l.screenY + .5f - l.hScale * .5f;
                l.q.localPosition = new Vector3(0, off * fh, l.d);
                l.q.localRotation = Quaternion.Euler(-SideCamera.Pitch, 0, 0) * Quaternion.identity;
                l.q.localRotation = Quaternion.identity;
                l.q.localScale = new Vector3(qw, qh, 1);
                float tiles = qw / (qh * l.texAspect);
                float u = c.x * l.fx / viewW * tiles;
                l.m.SetVector("_Scroll", new Vector4(u, 0, tiles, 1));
            }
            sky.m.SetFloat("_Blend", magic);
            mountains.m.SetColor("_Tint", Color.Lerp(Color.white, tintMountains, magic));
            forest.m.SetColor("_Tint", Color.Lerp(Color.white, tintForest, magic));
            fore.m.SetColor("_Tint", Color.Lerp(new Color(.92f, .95f, .9f, 1), new Color(.55f, .45f, .85f, 1), magic));
        }
    }
}
