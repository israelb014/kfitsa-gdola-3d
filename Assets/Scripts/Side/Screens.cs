using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kfitsa3D.Side
{
    /// Shared bits for the title and the map: a camera, a painted backdrop that covers the screen, a 2D canvas.
    public static class ScreenKit
    {
        public static Camera Camera(float fov = 30)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var c = go.AddComponent<Camera>(); c.fieldOfView = fov; c.nearClipPlane = .3f; c.farClipPlane = 500;
            c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.6f, .8f, .95f);
            var d = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderPostProcessing = true;
            d.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
            go.AddComponent<AudioListener>();
            QualityManager.ApplyCamera(c);
            return c;
        }

        /// A quad at distance d in front of the camera, sized so the picture covers the whole view (plus a margin).
        public static Transform Backdrop(Camera cam, string tex, float d, float margin, out Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>());
            q.name = tex; q.transform.SetParent(cam.transform, false);
            var t = SideArt.Tex(tex);
            mat = new Material(Shader.Find("Kfitsa3D/Backdrop")) { renderQueue = 2900 };
            mat.SetTexture("_MainTex", t); mat.SetVector("_Scroll", new Vector4(0, 0, 1, 1));
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Fit(cam, q.transform, t ? t.width / (float)t.height : 1.78f, d, margin);
            return q.transform;
        }

        public static void Fit(Camera cam, Transform q, float texAspect, float d, float margin)
        {
            float h = 2 * d * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), w = h * cam.aspect;
            float qw = Mathf.Max(w, h * texAspect) * margin, qh = qw / texAspect;
            q.localPosition = new Vector3(0, 0, d); q.localRotation = Quaternion.identity; q.localScale = new Vector3(qw, qh, 1);
        }

        public static RectTransform Canvas(string name)
        {
            var go = new GameObject(name);
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 5;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        /// The chunky orange button with a green rim from the title reference.
        public static BigButton Big(Transform parent, string label, System.Action click, Vector2 anchor, Vector2 size, float font = 96)
        {
            var rim = UIB.Box(parent, "Btn_" + label, new Color(.16f, .62f, .26f), 60);
            var rt = UIB.Place(rim.gameObject, anchor, new Vector2(.5f, .5f), Vector2.zero, size);
            var shadow = UIB.Box(rim.transform, "Shade", new Color(.75f, .2f, .08f), 48);
            var sr = shadow.rectTransform; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = new Vector2(12, 10); sr.offsetMax = new Vector2(-12, -12);
            var face = UIB.Box(rim.transform, "Face", new Color(1f, .42f, .16f), 48);
            var fr = face.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = new Vector2(12, 20); fr.offsetMax = new Vector2(-12, -12);
            var shine = UIB.Box(face.transform, "Shine", new Color(1f, .7f, .35f, .55f), 30);
            var hr = shine.rectTransform; hr.anchorMin = new Vector2(0, .55f); hr.anchorMax = new Vector2(1, 1); hr.offsetMin = new Vector2(18, 0); hr.offsetMax = new Vector2(-18, -8);
            var t = UIB.Text(face.transform, "Label", label, font, Color.white);
            UIB.Stretch(t.gameObject); t.fontStyle = FontStyles.Bold; UIB.Outline(t, .22f, new Color(.45f, .12f, .05f)); UIB.Shadow(t);
            var b = rim.gameObject.AddComponent<BigButton>(); b.onClick = click; b.label = t; rim.raycastTarget = true;
            return b;
        }

        public static BigButton Small(Transform parent, string label, System.Action click, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var bg = UIB.Box(parent, "Btn_" + label, new Color(.13f, .16f, .24f, .62f), 40);
            UIB.Place(bg.gameObject, anchor, new Vector2(.5f, .5f), pos, size);
            var t = UIB.Text(bg.transform, "Label", label, 44, Color.white); UIB.Stretch(t.gameObject, 6);
            var b = bg.gameObject.AddComponent<BigButton>(); b.onClick = click; b.label = t; bg.raycastTarget = true;
            return b;
        }
    }

    /// A selectable that bounces when selected and pressed (mouse, touch, keyboard or controller).
    public class BigButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public System.Action onClick; public TextMeshProUGUI label; bool sel; float press;
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); if (!sel) AudioManager.Play("ui_move", .4f); sel = true; }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); sel = false; }
        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); if (interactable) Select(); }
        public void OnPointerClick(PointerEventData e) { if (interactable) Press(); }
        public void OnSubmit(BaseEventData e) { if (interactable) Press(); }
        public void Press() { press = 1; AudioManager.Play("ui_select", .7f); onClick?.Invoke(); }
        void Update()
        {
            press = Mathf.MoveTowards(press, 0, Time.unscaledDeltaTime * 4);
            float pulse = sel ? 1.06f + Mathf.Sin(Time.unscaledTime * 5) * .025f : 1;
            transform.localScale = Vector3.one * pulse * (1 - Mathf.Sin(press * Mathf.PI) * .1f);
        }
    }

    /// Title: the painted meadow, the 3D logo, the hero hopping in the middle, and the "התחל" button. The camera sways
    /// a little so the near 3D pieces drift against the far painting (light parallax).
    public class TitleScreen : MonoBehaviour
    {
        Camera cam; Transform logo, hero, heroModel; Animator anim; BigButton start; float hopT; Vector3 heroBase; string animState;
        RectTransform ui;

        void Start()
        {
            cam = ScreenKit.Camera(30);
            ScreenKit.Backdrop(cam, "BG_Title", 80, 1.05f, out _);
            // the logo mesh's origin isn't its middle: centre it under a pivot that sways
            logo = new GameObject("LogoPivot").transform; logo.position = new Vector3(0, 2.45f, 15);
            var l = SideArt.Spawn("Logo", logo, logo.position, 2.3f);
            var rs = l.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); l.transform.position += new Vector3(logo.position.x - b.center.x, logo.position.y - b.center.y, 0); }
            hero = new GameObject("TitleHero").transform;
            heroBase = new Vector3(.4f, -1.25f, 13.5f); hero.position = heroBase;
            var m = SideArt.Spawn("Hero", hero, heroBase, 1.6f, 0); heroModel = m.transform;
            heroModel.localRotation = Quaternion.Euler(0, 160, 0);
            anim = m.GetComponentInChildren<Animator>();
            var blob = SideArt.Spawn("Blob", null, heroBase + new Vector3(0, .02f, .3f), 1.8f);
            blobT = blob ? blob.transform : null;
            ui = ScreenKit.Canvas("TitleUI");
            start = ScreenKit.Big(ui, "התחל", () => { enabled = false; Game.Load(Game.MapScene); }, new Vector2(.5f, .16f), new Vector2(560, 180));
            ScreenKit.Small(ui, "הגדרות", () => UIRoot.I.Menus.OpenSettings(), new Vector2(1, 0), new Vector2(-170, 70), new Vector2(280, 90));
            if (Game.Save.cleared.Count > 0 || Game.Save.stars.Count > 0)
                ScreenKit.Small(ui, "משחק חדש", () => UIRoot.I.Menus.Confirm("להתחיל משחק חדש? ההתקדמות תימחק.", () => { Game.Save.ResetProgress(); Game.Save.Write(); Game.Load(Game.MapScene); }), new Vector2(1, 0), new Vector2(-470, 70), new Vector2(280, 90));
#if !UNITY_WEBGL
            ScreenKit.Small(ui, "יציאה", () => UIRoot.I.Menus.Confirm("לצאת מהמשחק?", Application.Quit), new Vector2(0, 0), new Vector2(150, 70), new Vector2(220, 90));
#endif
            var v = UIB.Text(ui, "Version", "v" + Application.version, 32, new Color(1, 1, 1, .85f), TextAlignmentOptions.TopRight, false);
            // top-right: the browser page puts its "back to downloads" button top-left
            UIB.Place(v.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -20), new Vector2(400, 50));
            AudioManager.Music("menu", 1f);
            Haptics.SetLightBar(new Color(.2f, .85f, .45f));
            Select();
        }
        Transform blobT;

        void Select() { if (EventSystem.current && start) EventSystem.current.SetSelectedGameObject(start.gameObject); }

        void Play(string s) { if (!anim || animState == s) return; int h = Animator.StringToHash(s); if (!anim.HasState(0, h)) return; anim.CrossFadeInFixedTime(h, .08f); animState = s; }

        void Update()
        {
            float t = Time.unscaledTime;
            // light parallax: the camera drifts; the far painting barely moves, the logo and hero do
            Vector2 p = Vector2.zero;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && !Application.isMobilePlatform) p = (mouse.position.ReadValue() / new Vector2(Screen.width, Screen.height) - Vector2.one * .5f) * .5f;
            cam.transform.position = new Vector3(Mathf.Sin(t * .23f) * .22f + p.x, Mathf.Sin(t * .31f) * .1f + p.y * .5f, 0);
            cam.transform.rotation = Quaternion.Euler(Mathf.Sin(t * .2f) * .3f, Mathf.Sin(t * .17f) * .5f, 0);
            logo.position = new Vector3(0, 2.45f + Mathf.Sin(t * 1.4f) * .06f, 15);
            logo.rotation = Quaternion.Euler(Mathf.Sin(t * .9f) * 3, Mathf.Sin(t * .7f) * 6, Mathf.Sin(t * 1.1f) * 1.2f);
            // the hero hops: crouch, spring up, float, land
            hopT += Time.unscaledDeltaTime;
            const float cycle = 1.5f;
            float k = hopT % cycle;
            float air = .95f, y = 0;
            if (k < air) { float u = k / air; y = 4 * u * (1 - u) * 1.9f; Play(u < .5f ? "Jump" : "Fall"); }
            else if (k < air + .18f) Play("Land");
            else Play("Idle");
            float sq = k < air ? Mathf.Lerp(.12f, -.04f, k / air * 2) : k < air + .12f ? -.18f * (1 - (k - air) / .12f) : 0;
            hero.position = heroBase + new Vector3(0, y, 0);
            hero.localScale = new Vector3(1 - sq * .5f, 1 + sq, 1 - sq * .5f);
            heroModel.localRotation = Quaternion.Euler(0, 160 + Mathf.Sin(t * .8f) * 15, 0);
            if (blobT) blobT.localScale = Vector3.one * 1.8f * (1 - y * .15f);
            if (k > air && k - Time.unscaledDeltaTime <= air) FX.Dust(heroBase + new Vector3(0, .05f, -.2f), 6);
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == null && !UIRoot.I.Menus.AnyOpen && GameInput.I.Kind != DeviceKind.Touch) Select();
            if (!Game.AutoTest && !UIRoot.I.Menus.AnyOpen && GameInput.I.JumpDown && EventSystem.current?.currentSelectedGameObject == start.gameObject) start.Press();
        }
    }

    /// World 1 on the painted island: the hero walks the glowing road between stone discs. Stars float over cleared
    /// stops (gold for each special coin found). Left/right or a tap walks; jump or the button starts the level.
    public class WorldMap : MonoBehaviour
    {
        // stone discs in the 1376x768 painting, and the road between them
        static readonly Vector2[] Stops = { new Vector2(375, 362), new Vector2(405, 430), new Vector2(525, 472), new Vector2(697, 512) };
        static readonly Vector2[][] Road =
        {
            new[] { new Vector2(375, 362), new Vector2(372, 398), new Vector2(405, 430) },
            new[] { new Vector2(405, 430), new Vector2(455, 462), new Vector2(525, 472) },
            new[] { new Vector2(525, 472), new Vector2(610, 498), new Vector2(697, 512) },
        };
        const float ImgW = 1376, ImgH = 768, Depth = 30;
        Camera cam; Transform bg, hero, heroModel, blob; Animator anim; string animState;
        int at, walkTo = -1; List<Vector3> walkPath; float walkS, walkLen; float yaw = 180;
        readonly List<GameObject> stars = new List<GameObject>(); RectTransform ui;
        TextMeshProUGUI title, info; BigButton play; TextMeshProUGUI coinText, livesText, specText;
        float inputCool;

        void Start()
        {
            cam = ScreenKit.Camera(30);
            bg = ScreenKit.Backdrop(cam, "BG_WorldMap", 80, 1.0f, out _);
            at = Mathf.Clamp(Game.Save.mapAt, 0, SideGame.Levels.Length - 1);
            if (!SideGame.Open(at)) at = 0;
            hero = new GameObject("MapHero").transform;
            var m = SideArt.Spawn("Hero", hero, Vector3.zero, 1, 0); heroModel = m.transform;
            anim = m.GetComponentInChildren<Animator>();
            var b = SideArt.Spawn("Blob", null, Vector3.zero); blob = b ? b.transform : null;
            for (int i = 0; i < SideGame.Levels.Length; i++) BuildStop(i);
            BuildUI();
            Place(World(Stops[at]));
            AudioManager.Music("hub", 1f);
            Haptics.SetLightBar(new Color(.2f, .85f, .45f));
            Show();
        }

        /// Painting pixel -> a point at the hero depth on the line of sight through it.
        Vector3 World(Vector2 px)
        {
            var s = bg.localScale;
            Vector3 local = new Vector3((px.x / ImgW - .5f) * s.x, (.5f - px.y / ImgH) * s.y, bg.localPosition.z);
            Vector3 w = cam.transform.TransformPoint(local);
            var dir = (w - cam.transform.position).normalized;
            return cam.transform.position + dir * (Depth / Vector3.Dot(dir, cam.transform.forward));
        }

        float ScaleAt(Vector3 p) => Mathf.Lerp(1.9f, 1.3f, Mathf.InverseLerp(-3.5f, 1.5f, p.y));

        void BuildStop(int i)
        {
            var p = World(Stops[i]);
            float sc = ScaleAt(p);
            if (SideGame.Cleared(i))
            {
                for (int k = 0; k < 3; k++)
                {
                    var s = SideArt.Spawn("MapStar", null, p + new Vector3((k - 1) * .4f * sc, (1.2f + (k == 1 ? .16f : 0)) * sc, 0), .32f * sc);
                    if (!s) continue;
                    if (!SideGame.HasSpecial(i, k)) { var gm = SideArt.Mat("SpecialGhost"); if (gm) foreach (var r in s.GetComponentsInChildren<Renderer>()) r.sharedMaterial = gm; }
                    stars.Add(s);
                }
                if (SideGame.HasMagic(i))
                {
                    var s = SideArt.Spawn("MapStar", null, p + new Vector3(0, 1.72f * sc, 0), .25f * sc);
                    var mm = SideArt.Mat("MagicStar"); if (s && mm) foreach (var r in s.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mm;
                    if (s) stars.Add(s);
                }
            }
            else if (SideGame.Open(i))
            {
                var g = SideArt.Spawn("StopGlow", null, p + new Vector3(0, .05f, .2f), 1.2f * sc);
                if (g) stars.Add(g);
            }
        }

        void BuildUI()
        {
            ui = ScreenKit.Canvas("MapUI");
            Color pill = new Color(.13f, .16f, .24f, .62f);
            RectTransform Pill(Vector2 pos, float w) { var bx = UIB.Box(ui, "Pill", pill, 40); return UIB.Place(bx.gameObject, new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(w, 78)); }
            TextMeshProUGUI Num(RectTransform p, float x) { var t = UIB.Text(p, "N", "", 56, Color.white, TextAlignmentOptions.Left, false); var r = (RectTransform)t.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(x, 0); r.offsetMax = Vector2.zero; t.fontStyle = FontStyles.Bold; UIB.Outline(t, .12f, new Color(.08f, .1f, .16f)); return t; }
            Image Ico(RectTransform p, string tex, string fb, Color c, float size) { var sp = SideHud.Sprite(tex); var im = UIB.Image(p, tex, sp ? sp : UIB.Icon(fb), sp ? Color.white : c); im.preserveAspect = true; UIB.Place(im.gameObject, new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(40, 0), new Vector2(size, size)); return im; }
            var cp = Pill(new Vector2(34, -34), 230); Ico(cp, "UI_Coin", "coin", UIB.Gold, 84); coinText = Num(cp, 92);
            var sp2 = Pill(new Vector2(280, -34), 250); Ico(sp2, "UI_Special", "star", UIB.Gold, 84); specText = Num(sp2, 92);
            var lp = Pill(new Vector2(34, -126), 170); Ico(lp, "UI_Heart", "heart", new Color(.95f, .25f, .3f), 64); livesText = Num(lp, 86);
            var panel = UIB.Box(ui, "Info", new Color(1, 1, 1, .9f), 44);
            UIB.Place(panel.gameObject, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(980, 190));
            title = UIB.Text(panel.transform, "Title", "", 62, UIB.Ink); UIB.Place(title.gameObject, new Vector2(.62f, .7f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 80));
            info = UIB.Text(panel.transform, "Info", "", 40, new Color(.3f, .34f, .45f)); UIB.Place(info.gameObject, new Vector2(.62f, .3f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 70)); info.enableAutoSizing = true; info.fontSizeMin = 22; info.fontSizeMax = 40; info.textWrappingMode = TextWrappingModes.NoWrap;
            play = ScreenKit.Big(panel.transform, "שחק", () => Enter(), new Vector2(.17f, .5f), new Vector2(300, 140), 72);
            ScreenKit.Small(ui, "תפריט", () => Game.Load(Game.MenuScene), new Vector2(1, 1), new Vector2(-130, -70), new Vector2(200, 84));
        }

        void Show()
        {
            var d = SideGame.Levels[at];
            UIB.SetText(title, d.Code + "  " + d.name);
            int sp = SideGame.Specials(at);
            UIB.SetText(info, (SideGame.Cleared(at) ? "הושלם  ·  " : "") + $"מטבעות מיוחדים {sp}/3" + (SideGame.HasMagic(at) ? "  ·  כוכב הקסם" : ""));
            coinText.text = Game.Save.coins.ToString(); livesText.text = Mathf.Max(1, Game.Save.lives).ToString();
            int all = 0; for (int i = 0; i < SideGame.Levels.Length; i++) all += SideGame.Specials(i);
            specText.text = all + "/" + SideGame.Levels.Length * 3;
            if (EventSystem.current && GameInput.I.Kind != DeviceKind.Touch) EventSystem.current.SetSelectedGameObject(play.gameObject);
        }

        void Enter()
        {
            if (walkTo >= 0) return;
            Game.Save.mapAt = at; Game.Save.Write();
            AudioManager.Play("jump_1", .8f);
            enabled = false;
            SideGame.Play(at);
        }

        void Place(Vector3 p)
        {
            hero.position = p; hero.localScale = Vector3.one * ScaleAt(p);
            if (blob) { blob.position = p + new Vector3(0, .03f, .1f); blob.localScale = Vector3.one * ScaleAt(p) * 1.1f; }
        }

        void PlayAnim(string s) { if (!anim || animState == s) return; int h = Animator.StringToHash(s); if (!anim.HasState(0, h)) return; anim.CrossFadeInFixedTime(h, .12f); animState = s; }

        void Walk(int to)
        {
            if (to < 0 || to >= SideGame.Levels.Length || to == at || !SideGame.Open(to)) { if (to >= SideGame.Levels.Length) UIRoot.I.Menus.Confirm("העולם הבא יגיע בקרוב!", null, "אישור", "סגור"); return; }
            walkPath = new List<Vector3>();
            int a = at, b = to, step = b > a ? 1 : -1;
            for (int i = a; i != b; i += step)
            {
                var seg = Road[Mathf.Min(i, i + step)];
                if (step > 0) for (int k = 0; k < seg.Length; k++) walkPath.Add(World(seg[k]));
                else for (int k = seg.Length - 1; k >= 0; k--) walkPath.Add(World(seg[k]));
            }
            walkLen = 0; for (int i = 1; i < walkPath.Count; i++) walkLen += Vector3.Distance(walkPath[i - 1], walkPath[i]);
            walkS = 0; walkTo = to;
            AudioManager.Play("ui_move", .5f);
        }

        Vector3 Along(float s, out Vector3 dir)
        {
            dir = Vector3.right;
            for (int i = 1; i < walkPath.Count; i++)
            {
                float l = Vector3.Distance(walkPath[i - 1], walkPath[i]);
                if (s <= l || i == walkPath.Count - 1) { dir = (walkPath[i] - walkPath[i - 1]).normalized; return Vector3.Lerp(walkPath[i - 1], walkPath[i], Mathf.Clamp01(s / l)); }
                s -= l;
            }
            return walkPath[walkPath.Count - 1];
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (walkTo >= 0)
            {
                walkS += dt * 4.2f;
                var p = Along(walkS, out var dir);
                Place(p);
                yaw = Mathf.MoveTowardsAngle(yaw, dir.x >= 0 ? 125 : 235, 720 * dt);
                PlayAnim("Run");
                if (Random.value < dt * 6) FX.Dust(p + new Vector3(0, .05f, -.1f), 1);
                if (walkS >= walkLen) { at = walkTo; walkTo = -1; Game.Save.mapAt = at; Show(); AudioManager.Play("land_soft", .5f); }
            }
            else
            {
                yaw = Mathf.MoveTowardsAngle(yaw, 180, 360 * dt);
                PlayAnim("Idle");
                if (UIRoot.I.Menus.AnyOpen || Game.Paused || Game.AutoTest) return;
                var gi = GameInput.I; var mv = gi.Move;
                inputCool -= dt;
                if (mv.magnitude > .5f && inputCool <= 0)
                {
                    inputCool = .25f;
                    Vector2 here = Stops[at];
                    int best = -1; float bestDot = .3f;
                    foreach (int n in new[] { at - 1, at + 1 })
                    {
                        if (n < 0 || n >= Stops.Length) continue;
                        var d = Stops[n] - here; d.y = -d.y;
                        float dot = Vector2.Dot(d.normalized, mv.normalized);
                        if (dot > bestDot) { bestDot = dot; best = n; }
                    }
                    if (best >= 0) Walk(best);
                }
                if (gi.JumpDown && EventSystem.current?.currentSelectedGameObject != play.gameObject) Enter();
                // tap or click a stop
                var pointer = UnityEngine.InputSystem.Pointer.current;
                if (pointer != null && pointer.press.wasPressedThisFrame && !EventSystem.current.IsPointerOverGameObject())
                {
                    Vector2 sp = pointer.position.ReadValue();
                    for (int i = 0; i < Stops.Length; i++)
                    {
                        var s = cam.WorldToScreenPoint(World(Stops[i]));
                        if (Vector2.Distance(sp, s) < Screen.height * .06f) { if (i == at) Enter(); else Walk(i); break; }
                    }
                }
            }
            heroModel.localRotation = Quaternion.Euler(0, yaw, 0);
            heroModel.localPosition = new Vector3(0, walkTo >= 0 ? Mathf.Abs(Mathf.Sin(t * 12)) * .08f : 0, 0);
            foreach (var s in stars) if (s) s.transform.rotation = Quaternion.Euler(0, t * 90, 0);
            if (Random.value < dt * 2 && stars.Count > 0) { var s = stars[Random.Range(0, stars.Count)]; if (s) FX.Twinkle(s.transform.position, new Color(1, .9f, .5f), 1); }
        }
    }
}
