using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Kfitsa3D
{
    /// On-screen controls for phones: floating joystick on the left half, camera drag on the right half,
    /// jump / action / crouch / camera-reset buttons, pause. Hidden while a controller is connected.
    [DefaultExecutionOrder(-150)]
    public class TouchControls : MonoBehaviour
    {
        class Btn { public RectTransform rt; public Image img; public string id; public int finger = -1; public float press; }
        readonly List<Btn> buttons = new List<Btn>();
        RectTransform stickBase, stickKnob, area;
        CanvasGroup group;
        int stickFinger = -1, lookFinger = -1;
        Vector2 stickOrigin, lookLast;
        bool gameplay;
        public bool Visible { get; private set; }
        const float StickRadius = 130;

        void Awake()
        {
            area = (RectTransform)transform;
            group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0; group.blocksRaycasts = false; group.interactable = false;
            stickBase = UIB.Image(transform, "StickBase", UIB.Icon("ring"), new Color(1, 1, 1, .45f)).rectTransform; stickBase.sizeDelta = new Vector2(300, 300);
            stickKnob = UIB.Image(stickBase, "Knob", UIB.Icon("circle"), new Color(1, 1, 1, .7f)).rectTransform; stickKnob.sizeDelta = new Vector2(130, 130);
            SetAnchor(stickBase, new Vector2(0, 0), new Vector2(300, 280));
            AddButton("jump", new Vector2(1, 0), new Vector2(-190, 170), 220, new Color(.2f, .82f, .47f, .8f), "ק");
            AddButton("action", new Vector2(1, 0), new Vector2(-420, 120), 160, new Color(.25f, .6f, .95f, .8f), "פ");
            AddButton("crouch", new Vector2(1, 0), new Vector2(-150, 410), 150, new Color(.95f, .55f, .25f, .8f), "כ");
            AddButton("camera", new Vector2(1, 0), new Vector2(-400, 330), 110, new Color(1, 1, 1, .45f), "");
            AddButton("pause", new Vector2(.5f, 1), new Vector2(0, -70), 100, new Color(1, 1, 1, .5f), "");
            buttons[3].rt.gameObject.SetActive(false);   // side-scroller: no camera control
            buttons[3].img.sprite = UIB.Icon("circle"); var ci = UIB.Image(buttons[3].rt, "Icon", UIB.Icon("camera"), new Color(.16f, .19f, .27f, .9f)); ci.rectTransform.sizeDelta = new Vector2(64, 64);
            var pi = UIB.Image(buttons[4].rt, "Icon", UIB.Icon("pause"), new Color(.16f, .19f, .27f, .9f)); pi.rectTransform.sizeDelta = new Vector2(50, 50);
            EnhancedTouchSupport.Enable();
        }

        void AddButton(string id, Vector2 anchor, Vector2 pos, float size, Color c, string letter)
        {
            var img = UIB.Image(transform, "Btn_" + id, UIB.Icon("circle"), c);
            var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
            if (letter != "")
            {
                var t = UIB.Text(rt, "L", letter, size * .38f, Color.white); UIB.Stretch(t.gameObject); UIB.Outline(t, .2f);
            }
            buttons.Add(new Btn { rt = rt, img = img, id = id });
        }

        static void SetAnchor(RectTransform r, Vector2 anchor, Vector2 pos) { r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; }

        public void SetGameplay(bool on) { gameplay = on; }

        bool ShouldShow()
        {
            if (!gameplay || Game.Paused || UIRoot.I.Menus.AnyOpen) return false;
            var gi = GameInput.I; if (!gi) return false;
            bool touchDevice = Application.isMobilePlatform || Time.unscaledTime - gi.LastTouchTime < 30;
            if (!touchDevice) return false;
            if (gi.GamepadConnected && !(Game.Save != null && Game.Save.settings.touchAlways)) return false;
            return true;
        }

        void Update()
        {
            var gi = GameInput.I;
            if (ETouch.activeTouches.Count > 0 && gi) gi.NoteTouch();
            Visible = ShouldShow();
            group.alpha = Mathf.MoveTowards(group.alpha, Visible ? 1 : 0, Time.unscaledDeltaTime * 5);
            if (!Visible) { stickFinger = lookFinger = -1; foreach (var b in buttons) b.finger = -1; if (gi && !Game.AutoTest) { gi.touchMove = Vector2.zero; gi.touchJumpHeld = gi.touchCrouchHeld = gi.touchActionHeld = false; } return; }

            var canvas = UIRoot.I.Canvas;
            float scale = canvas.scaleFactor;
            Vector2 move = Vector2.zero; bool jumpHeld = false, crouchHeld = false, actionHeld = false;
            var seen = new HashSet<int>();
            foreach (var t in ETouch.activeTouches)
            {
                int id = t.touchId; seen.Add(id);
                Vector2 pos = t.screenPosition;
                bool began = t.phase == UnityEngine.InputSystem.TouchPhase.Began;
                if (began)
                {
                    Btn hit = null; float best = float.MaxValue;
                    foreach (var b in buttons)
                    {
                        if (!b.rt.gameObject.activeSelf) continue;
                        Vector2 c = RectTransformUtility.WorldToScreenPoint(null, b.rt.position);
                        float r = b.rt.rect.width * .5f * scale * 1.25f, d = Vector2.Distance(pos, c);
                        if (d < r && d < best) { best = d; hit = b; }
                    }
                    if (hit != null) { hit.finger = id; hit.press = 1; Press(hit.id); }
                    else if (pos.x < Screen.width * .45f && stickFinger < 0) { stickFinger = id; stickOrigin = pos; }

                }
                foreach (var b in buttons) if (b.finger == id) { if (b.id == "jump") jumpHeld = true; if (b.id == "crouch") crouchHeld = true; if (b.id == "action") actionHeld = true; }
                if (id == stickFinger)
                {
                    Vector2 d = (pos - stickOrigin) / scale;
                    if (d.magnitude > StickRadius) { stickOrigin += (d - d.normalized * StickRadius) * scale; d = d.normalized * StickRadius; }
                    move = d / StickRadius;
                    stickBase.position = stickOrigin;
                    stickKnob.anchoredPosition = d;
                }
                if (id == lookFinger)
                {
                    Vector2 d = (pos - lookLast) / scale; lookLast = pos;
                    if (gi) gi.touchLook += new Vector2(d.x * .22f, d.y * .16f);
                }
            }
            if (stickFinger >= 0 && !seen.Contains(stickFinger)) stickFinger = -1;
            if (lookFinger >= 0 && !seen.Contains(lookFinger)) lookFinger = -1;
            foreach (var b in buttons) { if (b.finger >= 0 && !seen.Contains(b.finger)) b.finger = -1; b.press = Mathf.MoveTowards(b.press, b.finger >= 0 ? 1 : 0, Time.unscaledDeltaTime * 10); b.rt.localScale = Vector3.one * (1 - b.press * .12f); }
            if (stickFinger < 0)
            {
                stickKnob.anchoredPosition = Vector2.Lerp(stickKnob.anchoredPosition, Vector2.zero, Time.unscaledDeltaTime * 20);
                stickBase.anchoredPosition = Vector2.Lerp(stickBase.anchoredPosition, new Vector2(300, 280), Time.unscaledDeltaTime * 10);
                stickBase.anchorMin = stickBase.anchorMax = Vector2.zero;
            }
            if (gi) { gi.touchMove = move; gi.touchJumpHeld = jumpHeld; gi.touchCrouchHeld = crouchHeld; gi.touchActionHeld = actionHeld; }
        }

        void Press(string id)
        {
            var gi = GameInput.I; if (!gi) return;
            Haptics.Pulse(.2f, 0, .03f);
            switch (id)
            {
                case "jump": gi.touchJump = true; break;
                case "action": gi.touchAction = true; break;
                case "crouch": gi.touchCrouch = true; break;
                case "camera": gi.touchCam = true; break;
                case "pause": gi.touchPause = true; break;
            }
        }
    }
}
