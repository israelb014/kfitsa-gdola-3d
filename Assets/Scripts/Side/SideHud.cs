using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kfitsa3D.Side
{
    /// Top-left HUD in the reference style (dark rounded pills: coins, the 3 special coins, lives), banners, toasts,
    /// floating score numbers in the world, the magic timer and the end-of-level results.
    public class SideHud : MonoBehaviour
    {
        LevelRunner run; RectTransform root;
        TextMeshProUGUI coinText, livesText, scoreText, banner, toast; RectTransform coinIcon, coinPill; CanvasGroup bannerG, toastG;
        Image[] slots = new Image[3]; Sprite specialOn, specialOff; RectTransform magicBar; Image magicFill; CanvasGroup magicG;
        int shownCoins = -1, shownLives = -1, shownScore = -1; float coinPulse, bannerT, toastT; float[] slotPop = new float[3];
        GameObject results; bool magicShown;
        readonly List<(TextMeshPro t, float age, Vector3 p)> popups = new List<(TextMeshPro, float, Vector3)>();

        public static Sprite Sprite(string tex)
        {
            var t = SideArt.Tex(tex); if (!t) return null;
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
        }

        public static SideHud Create(LevelRunner r)
        {
            var go = new GameObject("SideHud");
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 5;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            var h = go.AddComponent<SideHud>(); h.run = r; h.root = (RectTransform)go.transform;
            h.Build();
            return h;
        }

        static readonly Color PillColor = new Color(.13f, .16f, .24f, .62f);

        RectTransform Pill(string name, Vector2 pos, float width)
        {
            var b = UIB.Box(root, name, PillColor, 40);
            return UIB.Place(b.gameObject, new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(width, 78));
        }

        Image Icon(Transform parent, string tex, string fallback, Color fb, Vector2 pos, float size)
        {
            var sp = Sprite(tex);
            var img = UIB.Image(parent, tex, sp ? sp : UIB.Icon(fallback), sp ? Color.white : fb);
            img.preserveAspect = true;
            UIB.Place(img.gameObject, new Vector2(0, .5f), new Vector2(.5f, .5f), pos, new Vector2(size, size));
            return img;
        }

        TextMeshProUGUI Number(Transform parent, float x, float size = 56)
        {
            var t = UIB.Text(parent, "N", "0", size, Color.white, TextAlignmentOptions.Left, false);
            var r = (RectTransform)t.transform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 1); r.offsetMin = new Vector2(x, 0); r.offsetMax = new Vector2(-10, 0);
            t.fontStyle = FontStyles.Bold; UIB.Outline(t, .12f, new Color(.08f, .1f, .16f));
            return t;
        }

        void Build()
        {
            float m = 34;
            coinPill = Pill("Coins", new Vector2(m, -m), 230);
            coinIcon = (RectTransform)Icon(coinPill, "UI_Coin", "coin", UIB.Gold, new Vector2(40, 0), 84).transform;
            coinText = Number(coinPill, 92);
            specialOn = Sprite("UI_Special"); specialOff = Sprite("UI_SpecialEmpty");
            for (int i = 0; i < 3; i++)
            {
                var img = UIB.Image(root, "Special" + i, specialOff ? specialOff : UIB.Icon("star"), specialOff ? Color.white : new Color(.5f, .5f, .55f));
                img.preserveAspect = true;
                UIB.Place(img.gameObject, new Vector2(0, 1), new Vector2(.5f, .5f), new Vector2(m + 230 + 60 + i * 92, -m - 39), new Vector2(86, 86));
                slots[i] = img;
            }
            var lives = Pill("Lives", new Vector2(m, -m - 92), 170);
            Icon(lives, "UI_Heart", "heart", new Color(.95f, .25f, .3f), new Vector2(40, 0), 64);
            livesText = Number(lives, 86);
            // score, top right
            scoreText = UIB.Text(root, "Score", "0", 48, Color.white, TextAlignmentOptions.Right, false);
            UIB.Place(scoreText.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-170, -40), new Vector2(420, 70));
            scoreText.fontStyle = FontStyles.Bold; UIB.Outline(scoreText, .14f, new Color(.08f, .1f, .16f));
            // banner and toast
            banner = UIB.Text(root, "Banner", "", 110, Color.white);
            UIB.Place(banner.gameObject, new Vector2(.5f, .62f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1600, 180)); UIB.Outline(banner, .2f); UIB.Shadow(banner);
            bannerG = banner.gameObject.AddComponent<CanvasGroup>(); bannerG.alpha = 0;
            toast = UIB.Text(root, "Toast", "", 64, UIB.Gold);
            UIB.Place(toast.gameObject, new Vector2(.5f, .8f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1400, 110)); UIB.Outline(toast, .2f); UIB.Shadow(toast);
            toastG = toast.gameObject.AddComponent<CanvasGroup>(); toastG.alpha = 0;
            // magic timer: a glowing bar under the top centre
            var bar = UIB.Box(root, "MagicBar", new Color(.15f, .08f, .3f, .7f), 20);
            magicBar = UIB.Place(bar.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -48), new Vector2(560, 34));
            magicFill = UIB.Box(bar.transform, "Fill", new Color(.75f, .45f, 1f), 16);
            var fr = magicFill.rectTransform; fr.anchorMin = new Vector2(0, 0); fr.anchorMax = new Vector2(1, 1); fr.offsetMin = new Vector2(5, 5); fr.offsetMax = new Vector2(-5, -5);
            magicFill.type = Image.Type.Sliced;
            magicG = bar.gameObject.AddComponent<CanvasGroup>(); magicG.alpha = 0;
            Sync();
        }

        public void Sync()
        {
            var w = run.world;
            if (w.coins != shownCoins) { shownCoins = w.coins; coinText.text = w.coins.ToString(); }
            if (w.lives != shownLives) { shownLives = w.lives; livesText.text = w.lives.ToString(); }
            if (w.score != shownScore) { shownScore = w.score; scoreText.text = w.score.ToString("N0"); }
            for (int i = 0; i < 3; i++)
            {
                bool got = i < w.specialTaken.Length && (w.specialTaken[i] || SideGame.HasSpecial(SideGame.Current, i));
                bool live = i < w.specialTaken.Length && w.specialTaken[i];
                var sp = got ? specialOn : specialOff;
                if (sp) slots[i].sprite = sp; else slots[i].color = got ? UIB.Gold : new Color(.5f, .5f, .55f);
                slots[i].color = got && !live && sp ? new Color(1, 1, 1, .55f) : sp ? Color.white : slots[i].color;
                slots[i].gameObject.SetActive(i < run.g.Specials.Count);
                if (slotPop[i] > 0) slotPop[i] -= Time.unscaledDeltaTime;
                slots[i].rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, slotPop[i]) * 1.4f);
            }
            float dt = Time.unscaledDeltaTime;
            coinPulse = Mathf.MoveTowards(coinPulse, 0, dt * 5);
            coinIcon.localScale = Vector3.one * (1 + coinPulse * .35f);
            coinIcon.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 2) * 20 + coinPulse * 360, 0);
            bannerT -= dt; bannerG.alpha = Mathf.Clamp01(bannerT * 3); banner.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, bannerT - 1.6f) * .5f);
            toastT -= dt; toastG.alpha = Mathf.Clamp01(toastT * 3);
            magicG.alpha = Mathf.MoveTowards(magicG.alpha, magicShown ? 1 : 0, dt * 3);
            magicFill.color = Color.Lerp(new Color(.4f, .95f, 1f), new Color(.85f, .45f, 1f), .5f + Mathf.Sin(Time.time * 4) * .5f);
            // world popups
            var cam = run.cam ? run.cam.cam : Camera.main;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var (t, age, p) = popups[i];
                age += Time.deltaTime;
                if (!t || age > 1) { if (t) Destroy(t.gameObject); popups.RemoveAt(i); continue; }
                t.transform.position = p + Vector3.up * (1 - Mathf.Pow(1 - age, 3)) * 1.4f;
                t.alpha = 1 - Mathf.Clamp01((age - .65f) / .35f);
                t.transform.localScale = Vector3.one * (age < .1f ? age * 10 : 1);
                popups[i] = (t, age, p);
            }
        }

        public void CoinPulse() { coinPulse = 1; }
        public void SpecialGot(int i) { if (i < 3) slotPop[i] = .35f; }
        public void Banner(string s, float time) { UIB.SetText(banner, s); bannerT = time; }
        public void Toast(string s) { UIB.SetText(toast, s); toastT = 2.2f; }
        public void MagicTimer(bool on) { magicShown = on; }
        public void MagicFill(float k) { magicFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1); }

        /// A score number popping up from a point in the world, facing the camera.
        public void Popup(Vector3 at, string text, bool big = false)
        {
            var go = new GameObject("Popup");
            var t = go.AddComponent<TextMeshPro>();
            t.font = UIB.Font; t.text = text; t.fontSize = big ? 7 : 5; t.alignment = TextAlignmentOptions.Center;
            t.color = big ? UIB.Gold : Color.white; t.fontStyle = FontStyles.Bold;
            t.fontMaterial.EnableKeyword("OUTLINE_ON"); t.outlineWidth = .25f; t.outlineColor = new Color32(30, 36, 60, 255);
            t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, .3f);
            t.rectTransform.sizeDelta = new Vector2(6, 2);
            at.z = -1.2f;
            go.transform.position = at;
            popups.Add((t, 0, at));
        }

        /// End-of-level card: coins, special coins found, magic star, score.
        public void Results(World w, LevelGrid g, LevelDef def)
        {
            if (results) Destroy(results);
            var panel = UIB.Box(root, "Results", new Color(1, 1, 1, .93f), 48);
            results = panel.gameObject;
            UIB.Place(results, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -40), new Vector2(940, 560));
            var t = UIB.Text(panel.transform, "T", "השלב הושלם!", 86, UIB.Accent); UIB.Place(t.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -30), new Vector2(900, 120)); UIB.Outline(t, .18f, UIB.Ink);
            int got = 0; for (int i = 0; i < w.specialTaken.Length; i++) if (w.specialTaken[i] || SideGame.HasSpecial(SideGame.Current, i)) got++;
            string[] lines =
            {
                $"מטבעות מיוחדים: {got} / {g.Specials.Count}",
                w.magicStarTaken || SideGame.HasMagic(SideGame.Current) ? "כוכב הקסם: נמצא!" : "כוכב הקסם: עוד לא",
                w.roomFound ? "חדר סודי: נמצא!" : "חדר סודי: עוד לא",
                $"ניקוד: {w.score:N0}",
            };
            for (int i = 0; i < lines.Length; i++)
            {
                var l = UIB.Text(panel.transform, "L" + i, lines[i], 52, UIB.Ink);
                UIB.Place(l.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -170 - i * 86), new Vector2(880, 80));
            }
            StartCoroutine(PopIn(panel.rectTransform));
        }

        IEnumerator PopIn(RectTransform r)
        {
            float t = 0;
            while (t < .35f) { t += Time.unscaledDeltaTime; float k = t / .35f; r.localScale = Vector3.one * (1 + Mathf.Sin(k * Mathf.PI) * .12f) * Mathf.Min(1, k * 2.5f); yield return null; }
            r.localScale = Vector3.one;
        }

        void Update() { if (run && run.world != null && !run.isActiveAndEnabled) Sync(); }
    }
}
