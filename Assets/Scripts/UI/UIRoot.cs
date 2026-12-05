using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kfitsa3D
{
    /// The persistent UI: fade, HUD, pause & settings, main menu, dialogs, touch controls. All built in code.
    public class UIRoot : MonoBehaviour
    {
        public static UIRoot I { get; private set; }
        public Canvas Canvas { get; private set; }
        public RectTransform Root { get; private set; }
        public Hud Hud { get; private set; }
        public Menus Menus { get; private set; }
        public TouchControls Touch { get; private set; }
        Image fader; CanvasGroup faderGroup;

        public static void Create()
        {
            if (I) return;
            var go = new GameObject("UI"); DontDestroyOnLoad(go); go.AddComponent<UIRoot>();
        }

        void Awake()
        {
            I = this;
            var es = new GameObject("EventSystem"); es.transform.SetParent(transform);
            es.AddComponent<EventSystem>();
            var mod = es.AddComponent<InputSystemUIInputModule>(); mod.AssignDefaultActions();
            mod.moveRepeatDelay = .35f; mod.moveRepeatRate = .12f;

            Canvas = gameObject.AddComponent<Canvas>(); Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 10;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = Application.isMobilePlatform ? .75f : .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            Root = (RectTransform)transform;

            Touch = UIB.Child<TouchControls>(Root, "Touch"); UIB.Stretch(Touch.gameObject);
            Hud = UIB.Child<Hud>(Root, "HUD"); UIB.Stretch(Hud.gameObject);
            Menus = UIB.Child<Menus>(Root, "Menus"); UIB.Stretch(Menus.gameObject);

            var f = new GameObject("Fader", typeof(RectTransform)); f.transform.SetParent(Root, false); UIB.Stretch(f);
            fader = f.AddComponent<Image>(); fader.color = new Color(.05f, .07f, .12f); fader.raycastTarget = false;
            faderGroup = f.AddComponent<CanvasGroup>(); faderGroup.alpha = 1; faderGroup.blocksRaycasts = false;
            StartCoroutine(Fade(0, .6f));
            SceneManager.sceneLoaded += (s, m) => OnScene(s.name);
            OnScene(SceneManager.GetActiveScene().name);
        }

        void OnScene(string scene)
        {
            bool menu = scene == Game.MenuScene;
            Hud.gameObject.SetActive(!menu);
            Menus.OnScene(menu);
            Touch.SetGameplay(!menu);
            if (!Application.isMobilePlatform) { Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = menu; }
        }

        public IEnumerator Fade(float to, float time)
        {
            float from = faderGroup.alpha, t = 0;
            faderGroup.blocksRaycasts = to > .5f;
            while (t < time) { t += Time.unscaledDeltaTime; faderGroup.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / time)); yield return null; }
            faderGroup.alpha = to;
        }
    }

    /// UI building helpers: rounded sprites, Hebrew text, buttons, sliders, toggles.
    public static class UIB
    {
        static TMP_FontAsset font;
        public static TMP_FontAsset Font => font ? font : (font = Resources.Load<TMP_FontAsset>("Fonts/Rubik SDF"));
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static readonly Color Ink = new Color(.16f, .19f, .27f);
        public static readonly Color Panel = new Color(1, 1, 1, .94f);
        public static readonly Color Accent = new Color(.18f, .8f, .44f);
        public static readonly Color Accent2 = new Color(.2f, .6f, .87f);
        public static readonly Color Gold = new Color(1f, .82f, .2f);

        public static T Child<T>(Transform parent, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        public static GameObject Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return go;
        }

        public static void Stretch(GameObject go, float inset = 0)
        {
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * inset; r.offsetMax = -Vector2.one * inset;
        }

        /// Anchor at a normalised point of the parent, with pivot and size in reference pixels.
        public static RectTransform Place(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }

        /// Procedural rounded rectangle (9-sliced) — crisp at any size.
        public static Sprite Rounded(int radius = 24)
        {
            string key = "r" + radius;
            if (sprites.TryGetValue(key, out var s)) return s;
            int size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, radius, size - radius), cy = Mathf.Clamp(y + .5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + .5f) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
            sprites[key] = s; return s;
        }

        /// Procedural icons: "circle", "ring", "star", "heart", "coin", "arrow", "pause", "camera".
        public static Sprite Icon(string kind)
        {
            if (sprites.TryGetValue(kind, out var s)) return s;
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Vector2 p = new Vector2((x + .5f) / N * 2 - 1, (y + .5f) / N * 2 - 1);
                    float d = Sdf(kind, p);           // negative inside, in normalised units
                    float a = Mathf.Clamp01(.5f - d * N / 2f);
                    Color c = Color.white;
                    if (kind == "coin") { float inner = Sdf("circle", p / .72f) * .72f; c = inner < 0 ? new Color(1f, .93f, .55f) : new Color(1f, .78f, .15f); if (Mathf.Abs(p.x) < .1f && Mathf.Abs(p.y) < .42f) c = new Color(.95f, .68f, .1f); }
                    if (kind == "star") c = Color.Lerp(new Color(1f, .76f, .1f), new Color(1f, .95f, .55f), Mathf.Clamp01(p.y * .5f + .6f));
                    if (kind == "heart") c = Color.Lerp(new Color(.9f, .2f, .3f), new Color(1f, .5f, .55f), Mathf.Clamp01(p.y * .5f + .6f));
                    // dark outline
                    float edge = Mathf.Clamp01((d + .08f) * N / 2f);
                    if (kind == "coin" || kind == "star" || kind == "heart") c = Color.Lerp(c, Ink, edge);
                    px[y * N + x] = new Color(c.r, c.g, c.b, a);
                }
            tex.SetPixels32(px); tex.Apply(true);
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100);
            sprites[kind] = s; return s;
        }

        static float Sdf(string kind, Vector2 p)
        {
            switch (kind)
            {
                case "circle": case "coin": return p.magnitude - .92f;
                case "ring": return Mathf.Abs(p.magnitude - .82f) - .1f;
                case "star":
                {
                    float a = Mathf.Atan2(p.x, p.y), r = p.magnitude;
                    float seg = Mathf.PI * 2 / 5, k = Mathf.Repeat(a + seg / 2, seg) - seg / 2;
                    float outer = .95f, inner = .42f;
                    float t = Mathf.Abs(k) / (seg / 2);
                    float edge = Mathf.Lerp(outer, inner, t);
                    return (r - edge) * .8f;
                }
                case "heart":
                {
                    p = new Vector2(Mathf.Abs(p.x), p.y + .25f) * 1.15f;
                    if (p.y + p.x > 1) return (Vector2.Distance(p, new Vector2(.25f, .75f)) - Mathf.Sqrt(2) / 4) / 1.15f;
                    float d1 = Vector2.Distance(p, new Vector2(0, 1)), d2 = Vector2.Distance(p, .5f * Mathf.Max(p.x + p.y, 0) * Vector2.one);
                    return Mathf.Sqrt(Mathf.Min(d1 * d1, d2 * d2)) * Mathf.Sign(p.x - p.y) / 1.15f;
                }
                case "arrow": { Vector2 q = new Vector2(Mathf.Abs(p.x), p.y); return Mathf.Max(q.x * .9f + p.y * .55f - .45f, -p.y - .55f); }
                case "pause": return Mathf.Min(Box(p - new Vector2(-.3f, 0), new Vector2(.14f, .55f)), Box(p - new Vector2(.3f, 0), new Vector2(.14f, .55f)));
                case "camera": { float c = Mathf.Abs(p.magnitude - .55f) - .09f; float tri = Box(p - new Vector2(.55f, .2f), new Vector2(.18f, .08f)); return Mathf.Min(c, tri); }
                default: return p.magnitude - .9f;
            }
        }
        static float Box(Vector2 p, Vector2 b) { Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b; return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0); }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var img = Child<Image>(parent, name); img.sprite = sprite; img.color = color; img.raycastTarget = false;
            if (sliced) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Image Box(Transform parent, string name, Color color, int radius = 28)
        {
            var img = Image(parent, name, Rounded(radius), color, true);
            img.pixelsPerUnitMultiplier = 1;
            return img;
        }

        /// Hebrew (RTL) text. rtl:false for numbers/Latin only.
        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, bool rtl = true)
        {
            var t = Child<TextMeshProUGUI>(parent, name);
            t.font = Font; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            SetText(t, text, rtl);
            return t;
        }

        public static void SetText(TextMeshProUGUI t, string s, bool rtl = true)
        {
            t.isRightToLeftText = rtl;
            t.text = rtl ? Rtl.Fix(s) : s;
        }

        public static void Outline(TextMeshProUGUI t, float width = .22f, Color? c = null)
        {
            t.fontMaterial.EnableKeyword("OUTLINE_ON");
            t.outlineWidth = width; t.outlineColor = c ?? (Color)Ink;
        }

        /// Soft drop shadow under big titles (TMP underlay).
        public static void Shadow(TextMeshProUGUI t)
        {
            var m = t.fontMaterial;
            m.SetFloat(ShaderUtilities.ID_FaceDilate, .45f);   // Rubik's default instance is Light: thicken big titles
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(.12f, .2f, .38f, .75f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, .25f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.45f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .25f);
        }

        public static MenuButton Button(Transform parent, string label, System.Action onClick, float width = 520, float height = 96)
        {
            var bg = Box(parent, "Btn_" + label, Color.white, 30);
            bg.raycastTarget = true;
            var le = bg.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = height; le.preferredWidth = width;
            var b = bg.gameObject.AddComponent<MenuButton>();
            var txt = Text(bg.transform, "Label", label, 46, Ink);
            Stretch(txt.gameObject, 8);
            b.Init(bg, txt, onClick);
            return b;
        }
    }

    /// Big friendly menu button: grows and turns green when selected (mouse, touch, or controller).
    public class MenuButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        Image bg; TextMeshProUGUI label; System.Action onClick; bool sel; float s = 1;
        public TextMeshProUGUI Label => label;
        public void Init(Image b, TextMeshProUGUI t, System.Action click)
        {
            bg = b; label = t; onClick = click; targetGraphic = b; transition = Transition.None;
            var nav = navigation; nav.mode = Navigation.Mode.Automatic; navigation = nav;
        }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); if (!sel) AudioManager.Play("ui_move", .5f); sel = true; }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); sel = false; }
        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); if (interactable) Select(); }
        public void OnPointerClick(PointerEventData e) { if (interactable) Press(); }
        public void OnSubmit(BaseEventData e) { if (interactable) Press(); }
        void Press() { AudioManager.Play("ui_select", .7f); Haptics.Light(); s = .92f; onClick?.Invoke(); }
        void Update()
        {
            if (!bg) return;
            s = Mathf.Lerp(s, sel ? 1.06f : 1f, Time.unscaledDeltaTime * 14);
            transform.localScale = Vector3.one * s;
            bg.color = Color.Lerp(bg.color, !interactable ? new Color(1, 1, 1, .45f) : sel ? UIB.Accent : Color.white, Time.unscaledDeltaTime * 16);
            if (label) label.color = Color.Lerp(label.color, sel ? Color.white : UIB.Ink, Time.unscaledDeltaTime * 16);
        }
    }
}
