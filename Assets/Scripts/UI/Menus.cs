using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kfitsa3D
{
    /// Main menu, pause menu, settings (controls / sound / graphics), confirm and update dialogs. Hebrew, RTL.
    public class Menus : MonoBehaviour
    {
        GameObject main, pause, settings, dialog;
        GameObject tabControls, tabSound, tabGraphics;
        MenuButton continueBtn, firstMain, firstPause, firstSettingsTab;
        TextMeshProUGUI dialogText, version, qualityNote;
        MenuButton dialogYes, dialogNo; System.Action dialogAction;
        readonly List<GameObject> stack = new List<GameObject>();
        readonly List<(Image img, string action)> layoutGlyphs = new List<(Image, string)>();
        MenuButton[] qualityBtns = new MenuButton[3];
        bool inMenuScene;
        public bool AnyOpen => stack.Count > 0;

        void Awake()
        {
            BuildMain(); BuildPause(); BuildSettings(); BuildDialog();
            main.SetActive(false); pause.SetActive(false); settings.SetActive(false); dialog.SetActive(false);
            GameInput.DeviceChanged += OnDevice;
        }
        void OnDestroy() { GameInput.DeviceChanged -= OnDevice; }
        void OnDevice(DeviceKind k) { foreach (var (img, a) in layoutGlyphs) { var s = Glyphs.For(a, k); img.sprite = s; img.enabled = s; } }

        // ------------------------------------------------------------------ building
        GameObject Screen(string name, float dim)
        {
            var go = UIB.Node(transform, name); UIB.Stretch(go);
            if (dim > 0) { var bg = go.AddComponent<Image>(); bg.color = new Color(.04f, .06f, .12f, dim); bg.raycastTarget = true; }
            return go;
        }

        RectTransform Column(Transform parent, Vector2 anchor, Vector2 size, float spacing = 22)
        {
            var col = UIB.Node(parent, "Column"); var r = UIB.Place(col, anchor, new Vector2(.5f, .5f), Vector2.zero, size);
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = spacing; v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return r;
        }

        void BuildMain()
        {
            main = Screen("Main", 0);
            var title = UIB.Text(main.transform, "Title", "קפיצה גדולה", 150, Color.white);
            UIB.Place(title.gameObject, new Vector2(.72f, .8f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1100, 200)); UIB.Outline(title, .2f); UIB.Shadow(title);
            var t3 = UIB.Text(main.transform, "3D", "3D", 120, UIB.Gold, TextAlignmentOptions.Center, false);
            UIB.Place(t3.gameObject, new Vector2(.72f, .66f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(400, 150)); UIB.Outline(t3, .2f); UIB.Shadow(t3);
            t3.gameObject.AddComponent<Wobble>();
            var col = Column(main.transform, new Vector2(.72f, .33f), new Vector2(560, 470));
            continueBtn = UIB.Button(col, "המשך", () => { Close(main); Game.Load(Game.Save.scene, Game.Save.checkpoint); });
            var ng = UIB.Button(col, "משחק חדש", NewGame);
            UIB.Button(col, "הגדרות", () => Open(settings));
#if !UNITY_WEBGL
            UIB.Button(col, "יציאה", () => Confirm("לצאת מהמשחק?", Application.Quit));
#endif
            firstMain = continueBtn;
            version = UIB.Text(main.transform, "Version", "v" + Application.version, 34, new Color(1, 1, 1, .8f), TextAlignmentOptions.BottomLeft, false);
            UIB.Place(version.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 24), new Vector2(500, 50));
        }

        void NewGame()
        {
            void Start() { Game.Save.ResetProgress(); Game.Save.started = true; Game.Save.Write(); Close(main); Game.Load(Game.HubScene); }
            if (Game.Save.started && (Game.Save.stars.Count > 0 || Game.Save.coins > 0)) Confirm("להתחיל משחק חדש? ההתקדמות תימחק.", Start);
            else Start();
        }

        void BuildPause()
        {
            pause = Screen("Pause", .55f);
            var panel = UIB.Box(pause.transform, "Panel", UIB.Panel, 48); UIB.Place(panel.gameObject, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(720, 760));
            var t = UIB.Text(panel.transform, "Title", "הפסקה", 84, UIB.Ink); UIB.Place(t.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(700, 110));
            var col = Column(panel.transform, new Vector2(.5f, .43f), new Vector2(560, 520));
            firstPause = UIB.Button(col, "המשך לשחק", Resume);
            UIB.Button(col, "הגדרות", () => Open(settings));
            UIB.Button(col, "חזרה לבסיס", () => { Resume(); Game.Load(Game.HubScene); });
            UIB.Button(col, "תפריט ראשי", () => { Resume(); Game.Save.Write(); Game.Load(Game.MenuScene); });
        }

        void BuildSettings()
        {
            settings = Screen("Settings", .6f);
            var panel = UIB.Box(settings.transform, "Panel", UIB.Panel, 48); UIB.Place(panel.gameObject, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1500, 900));
            var t = UIB.Text(panel.transform, "Title", "הגדרות", 76, UIB.Ink); UIB.Place(t.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -30), new Vector2(800, 100));
            var tabs = UIB.Node(panel.transform, "Tabs"); UIB.Place(tabs, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(1200, 96));
            var h = tabs.AddComponent<HorizontalLayoutGroup>(); h.spacing = 24; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.reverseArrangement = true;
            tabControls = Tab(panel.transform); tabSound = Tab(panel.transform); tabGraphics = Tab(panel.transform);
            firstSettingsTab = UIB.Button(tabs.transform, "שליטה", () => ShowTab(tabControls), 360, 90);
            UIB.Button(tabs.transform, "צליל", () => ShowTab(tabSound), 360, 90);
            UIB.Button(tabs.transform, "גרפיקה", () => ShowTab(tabGraphics), 360, 90);

            var s = Game.Save.settings;
            // controls
            var cc = Column(tabControls.transform, new Vector2(.75f, .5f), new Vector2(640, 560), 16);
            MenuSlider.Create(cc, "רגישות מצלמה", .3f, 2.5f, s.camSensitivity, v => { s.camSensitivity = v; });
            MenuToggle.Create(cc, "היפוך מצלמה אופקי", s.invertX, v => s.invertX = v);
            MenuToggle.Create(cc, "היפוך מצלמה אנכי", s.invertY, v => s.invertY = v);
            MenuToggle.Create(cc, "רטט", s.vibration, v => { s.vibration = v; if (v) Haptics.Medium(); });
            MenuToggle.Create(cc, "כפתורי מגע תמיד", s.touchAlways, v => s.touchAlways = v);
            var lay = UIB.Node(tabControls.transform, "Layout"); UIB.Place(lay, new Vector2(.27f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(640, 560));
            var lv = lay.AddComponent<VerticalLayoutGroup>(); lv.spacing = 6; lv.childControlHeight = lv.childControlWidth = true; lv.childForceExpandHeight = false;
            Row(lay.transform, "קפיצה (לחיצה ארוכה = גבוה יותר)", "jump");
            Row(lay.transform, "פעולה: אגרוף / צלילה באוויר", "action");
            Row(lay.transform, "כריעה / הלמות קרקע באוויר", "crouch");
            Row(lay.transform, "איפוס מצלמה מאחור", "camera");
            Row(lay.transform, "תנועה", "move");
            Row(lay.transform, "סיבוב מצלמה", "look");
            Row(lay.transform, "הפסקה", "pause");
            // sound
            var sc = Column(tabSound.transform, new Vector2(.5f, .55f), new Vector2(760, 300), 30);
            MenuSlider.Create(sc, "מוזיקה", 0, 1, s.music, v => s.music = v);
            MenuSlider.Create(sc, "אפקטים", 0, 1, s.sfx, v => { s.sfx = v; }, () => AudioManager.Play("coin", .6f));
            // graphics
            var gc = Column(tabGraphics.transform, new Vector2(.5f, .55f), new Vector2(760, 470), 22);
            for (int i = 2; i >= 0; i--)
            {
                int lvl = i;
                qualityBtns[i] = UIB.Button(gc, "איכות " + QualityManager.Names[i], () => SetQuality(lvl), 600, 92);
            }
            UIB.Button(gc, "זיהוי אוטומטי", () => SetQuality(QualityManager.Detect()), 600, 92);
            qualityNote = UIB.Text(tabGraphics.transform, "Note", "", 40, UIB.Ink); UIB.Place(qualityNote.gameObject, new Vector2(.5f, .1f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1200, 70));

            var back = UIB.Button(panel.transform, "חזרה", Back, 320, 90);
            UIB.Place(back.gameObject, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 34), new Vector2(320, 90));
            ShowTab(tabControls);
        }

        GameObject Tab(Transform panel)
        {
            var g = UIB.Node(panel, "Tab"); var r = (RectTransform)g.transform;
            r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 1); r.offsetMin = new Vector2(40, 140); r.offsetMax = new Vector2(-40, -250);
            return g;
        }

        void Row(Transform parent, string label, string action)
        {
            var row = UIB.Node(parent, "Row"); row.AddComponent<LayoutElement>().preferredHeight = 70;
            var img = UIB.Image(row.transform, "Glyph", Glyphs.For(action), Color.white); img.preserveAspect = true;
            UIB.Place(img.gameObject, new Vector2(1, .5f), new Vector2(1, .5f), Vector2.zero, new Vector2(66, 66));
            img.enabled = img.sprite;
            layoutGlyphs.Add((img, action));
            var t = UIB.Text(row.transform, "Label", label, 36, UIB.Ink, TextAlignmentOptions.Right);
            var r = (RectTransform)t.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = new Vector2(-84, 0);
        }

        void ShowTab(GameObject tab)
        {
            tabControls.SetActive(tab == tabControls); tabSound.SetActive(tab == tabSound); tabGraphics.SetActive(tab == tabGraphics);
            RefreshQuality();
        }

        void SetQuality(int lvl)
        {
            Game.Save.settings.quality = lvl; QualityManager.Apply(lvl); Game.Save.Write(); RefreshQuality();
        }

        void RefreshQuality()
        {
            int q = Game.Save.settings.quality;
            for (int i = 0; i < 3; i++) if (qualityBtns[i]) UIB.SetText(qualityBtns[i].Label, "איכות " + QualityManager.Names[i] + (i == q ? " (נבחרה)" : ""));
            if (qualityNote) UIB.SetText(qualityNote, "מומלץ למכשיר הזה: " + QualityManager.Names[QualityManager.Detect()]);
        }

        void BuildDialog()
        {
            dialog = Screen("Dialog", .6f);
            var panel = UIB.Box(dialog.transform, "Panel", UIB.Panel, 48); UIB.Place(panel.gameObject, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1100, 520));
            dialogText = UIB.Text(panel.transform, "Text", "", 54, UIB.Ink); UIB.Place(dialogText.gameObject, new Vector2(.5f, .66f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1000, 260));
            var row = UIB.Node(panel.transform, "Row"); UIB.Place(row, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 50), new Vector2(900, 100));
            var h = row.AddComponent<HorizontalLayoutGroup>(); h.spacing = 40; h.childControlWidth = h.childControlHeight = true; h.reverseArrangement = true;
            dialogYes = UIB.Button(row.transform, "כן", () => { var a = dialogAction; Close(dialog); a?.Invoke(); }, 420, 96);
            dialogNo = UIB.Button(row.transform, "לא", () => Close(dialog), 420, 96);
        }

        public void Confirm(string text, System.Action yes, string yesLabel = "כן", string noLabel = "לא")
        {
            UIB.SetText(dialogText, text); UIB.SetText(dialogYes.Label, yesLabel); UIB.SetText(dialogNo.Label, noLabel);
            dialogAction = yes; Open(dialog);
        }

        // ------------------------------------------------------------------ flow
        public void OnScene(bool menuScene)
        {
            inMenuScene = menuScene;
            foreach (var s in stack.ToArray()) s.SetActive(false);
            stack.Clear();
            if (menuScene) Open(main);
        }

        void Open(GameObject screen)
        {
            if (stack.Count > 0) stack[stack.Count - 1].SetActive(false);
            stack.Add(screen); screen.SetActive(true);
            if (screen == main) { continueBtn.gameObject.SetActive(Game.Save.started); version.text = "v" + Application.version; }
            if (screen == settings) ShowTab(tabControls);
            Select(screen == main ? (Game.Save.started ? continueBtn : null) : screen == pause ? firstPause : screen == settings ? firstSettingsTab : screen == dialog ? dialogNo : null, screen);
            if (screen != main) AudioManager.Play("pause_open", .5f);
            if (!Application.isMobilePlatform) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void Select(Selectable s, GameObject screen)
        {
            if (!s) s = screen.GetComponentInChildren<Selectable>();
            if (s && EventSystem.current) { EventSystem.current.SetSelectedGameObject(null); EventSystem.current.SetSelectedGameObject(s.gameObject); }
        }

        void Close(GameObject screen)
        {
            int i = stack.IndexOf(screen); if (i < 0) return;
            stack.RemoveAt(i); screen.SetActive(false);
            if (screen == settings) Game.Save.Write();
            if (stack.Count > 0) { var top = stack[stack.Count - 1]; top.SetActive(true); Select(top == main ? (Game.Save.started ? continueBtn : null) : top == pause ? firstPause : null, top); }
            else if (!inMenuScene && !Application.isMobilePlatform) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void Back()
        {
            if (stack.Count == 0) return;
            var top = stack[stack.Count - 1];
            if (top == main) return;
            AudioManager.Play("ui_back", .6f);
            if (top == pause) { Resume(); return; }
            Close(top);
        }

        void Resume()
        {
            Close(pause);
            Game.SetPaused(false);
            AudioManager.Play("pause_close", .5f);
        }

        void Update()
        {
            var gi = GameInput.I; if (!gi) return;
            if (!inMenuScene && stack.Count == 0 && gi.PauseDown && !Game.Busy && SceneManager.GetActiveScene().name != Game.MenuScene)
            { Game.SetPaused(true); Open(pause); return; }
            if (stack.Count > 0 && (gi.UICancel() || (gi.PauseDown && stack[stack.Count - 1] == pause))) Back();
            // keep something selected for controller navigation
            if (stack.Count > 0 && EventSystem.current && (EventSystem.current.currentSelectedGameObject == null || !EventSystem.current.currentSelectedGameObject.activeInHierarchy)
                && gi.Kind != DeviceKind.Touch && gi.Kind != DeviceKind.Keyboard)
                Select(null, stack[stack.Count - 1]);
            // mouse click on the game re-locks the cursor
            if (!inMenuScene && stack.Count == 0 && !Application.isMobilePlatform && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        public void ShowUpdate(string version, string url)
        {
            Confirm($"גרסה חדשה זמינה: {version}\nלהוריד עכשיו?", () => Application.OpenURL(url), "להורדה", "אחר כך");
            AudioManager.Play("update_available", .8f);
        }
    }

    /// Horizontal slider for menus: left/right on stick or keys, drag with mouse/touch.
    public class MenuSlider : Selectable, IDragHandler, IPointerDownHandler
    {
        float min, max, value; System.Action<float> onChange; System.Action onRelease;
        RectTransform track; Image fill, knob, bg; bool sel; TextMeshProUGUI valueText;

        public static MenuSlider Create(Transform parent, string label, float min, float max, float value, System.Action<float> onChange, System.Action onRelease = null)
        {
            var bg = UIB.Box(parent, "Slider_" + label, Color.white, 30); bg.raycastTarget = true;
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 100;
            var s = bg.gameObject.AddComponent<MenuSlider>();
            s.bg = bg; s.min = min; s.max = max; s.value = value; s.onChange = onChange; s.onRelease = onRelease; s.targetGraphic = bg; s.transition = Transition.None;
            var t = UIB.Text(bg.transform, "Label", label, 40, UIB.Ink, TextAlignmentOptions.Right);
            var tr = (RectTransform)t.transform; tr.anchorMin = new Vector2(.55f, 0); tr.anchorMax = new Vector2(1, 1); tr.offsetMin = Vector2.zero; tr.offsetMax = new Vector2(-28, 0);
            var trackImg = UIB.Box(bg.transform, "Track", new Color(.85f, .88f, .92f), 14);
            s.track = trackImg.rectTransform; s.track.anchorMin = new Vector2(.06f, .5f); s.track.anchorMax = new Vector2(.5f, .5f); s.track.sizeDelta = new Vector2(0, 26); s.track.anchoredPosition = Vector2.zero;
            s.fill = UIB.Box(s.track, "Fill", UIB.Accent2, 12); var fr = s.fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0, 1); fr.offsetMin = fr.offsetMax = Vector2.zero;
            s.knob = UIB.Image(s.track, "Knob", UIB.Icon("circle"), Color.white); s.knob.rectTransform.sizeDelta = new Vector2(52, 52);
            var ko = s.knob.gameObject.AddComponent<Shadow>(); ko.effectColor = new Color(0, 0, 0, .3f); ko.effectDistance = new Vector2(0, -3);
            s.Refresh();
            return s;
        }

        void Refresh()
        {
            float k = Mathf.InverseLerp(min, max, value);
            fill.rectTransform.anchorMax = new Vector2(k, 1);
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(k, .5f);
            knob.rectTransform.anchoredPosition = Vector2.zero;
        }

        void Set(float v)
        {
            v = Mathf.Clamp(v, min, max);
            if (Mathf.Approximately(v, value)) return;
            value = v; onChange?.Invoke(v); Refresh();
        }

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left || e.moveDir == MoveDirection.Right)
            {
                // RTL layout: the track still fills left→right, so right = more
                Set(value + (e.moveDir == MoveDirection.Right ? 1 : -1) * (max - min) * .05f);
                AudioManager.Play("ui_slider", .5f); onRelease?.Invoke();
                return;
            }
            base.OnMove(e);
        }

        public void OnDrag(PointerEventData e) => FromPointer(e);
        public override void OnPointerDown(PointerEventData e) { base.OnPointerDown(e); FromPointer(e); }
        public override void OnPointerUp(PointerEventData e) { base.OnPointerUp(e); onRelease?.Invoke(); }
        void FromPointer(PointerEventData e)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, e.pressEventCamera, out var lp))
                Set(Mathf.Lerp(min, max, Mathf.InverseLerp(track.rect.xMin, track.rect.xMax, lp.x)));
        }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); if (!sel) AudioManager.Play("ui_move", .5f); sel = true; }
        public override void OnDeselect(BaseEventData e) { base.OnDeselect(e); sel = false; }
        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); Select(); }
        void Update() { if (bg) bg.color = Color.Lerp(bg.color, sel ? new Color(.86f, .97f, .9f) : Color.white, Time.unscaledDeltaTime * 14); }
    }

    /// On/off row for menus.
    public static class MenuToggle
    {
        public static MenuButton Create(Transform parent, string label, bool value, System.Action<bool> onChange)
        {
            bool v = value; MenuButton b = null;
            string Text() => label + ": " + (v ? "פועל" : "כבוי");
            b = UIB.Button(parent, Text(), () => { v = !v; onChange(v); UIB.SetText(b.Label, Text()); }, 640, 90);
            b.Label.fontSize = 40;
            return b;
        }
    }

    /// Gentle bounce for titles.
    public class Wobble : MonoBehaviour
    {
        void Update() { transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 2.2f) * 5); transform.localScale = Vector3.one * (1 + Mathf.Sin(Time.unscaledTime * 3.1f) * .04f); }
    }
}
