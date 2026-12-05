using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kfitsa3D
{
    /// In-game HUD: coins, big stars, hearts, toasts, star banner, hints with device glyphs, boss bar.
    public class Hud : MonoBehaviour
    {
        TextMeshProUGUI coins, stars, toast, bannerTitle, bannerSub, hintText, bossName;
        RectTransform coinIcon, starRow, bannerRt, hintRt, bossRt;
        Image[] hearts = new Image[3];
        Image hintGlyph, bossFill;
        CanvasGroup toastGroup, bannerGroup, hintGroup, bossGroup;
        Object hintOwner; string hintGlyphName, hintRaw;
        float coinBump, toastT, shownCoins;
        int lastHealth = 3;

        void Awake()
        {
            var t = transform;
            // coins & stars, top right
            var stats = UIB.Box(t, "Stats", new Color(0, 0, 0, .28f), 36);
            UIB.Place(stats.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -30), new Vector2(330, 170));
            coinIcon = UIB.Image(stats.transform, "Coin", UIB.Icon("coin"), Color.white).rectTransform;
            UIB.Place(coinIcon.gameObject, new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(-56, -46), new Vector2(68, 68));
            coins = UIB.Text(stats.transform, "Coins", "0", 62, Color.white, TextAlignmentOptions.Right, false);
            UIB.Place(coins.gameObject, new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-104, -46), new Vector2(200, 70)); UIB.Outline(coins);
            var si = UIB.Image(stats.transform, "Star", UIB.Icon("star"), Color.white);
            UIB.Place(si.gameObject, new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(-56, -122), new Vector2(72, 72));
            starRow = si.rectTransform;
            stars = UIB.Text(stats.transform, "Stars", "0/5", 56, Color.white, TextAlignmentOptions.Right, false);
            UIB.Place(stars.gameObject, new Vector2(1, 1), new Vector2(1, .5f), new Vector2(-104, -122), new Vector2(200, 70)); UIB.Outline(stars);

            // hearts, top left
            for (int i = 0; i < 3; i++)
            {
                hearts[i] = UIB.Image(t, "Heart" + i, UIB.Icon("heart"), Color.white);
                UIB.Place(hearts[i].gameObject, new Vector2(0, 1), new Vector2(.5f, .5f), new Vector2(80 + i * 92, -78), new Vector2(84, 84));
            }

            // toast
            var tg = UIB.Box(t, "Toast", new Color(0, 0, 0, .45f), 34);
            UIB.Place(tg.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(760, 96));
            toastGroup = tg.gameObject.AddComponent<CanvasGroup>(); toastGroup.alpha = 0;
            toast = UIB.Text(tg.transform, "Text", "", 48, Color.white); UIB.Stretch(toast.gameObject, 10);

            // star banner
            var bn = UIB.Node(t, "Banner"); bannerRt = UIB.Place(bn, new Vector2(.5f, .8f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1400, 300));
            bannerGroup = bn.AddComponent<CanvasGroup>(); bannerGroup.alpha = 0;
            bannerTitle = UIB.Text(bn.transform, "Title", "", 120, UIB.Gold); UIB.Place(bannerTitle.gameObject, new Vector2(.5f, .62f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1400, 150));
            UIB.Outline(bannerTitle, .16f);
            bannerSub = UIB.Text(bn.transform, "Sub", "", 58, Color.white); UIB.Place(bannerSub.gameObject, new Vector2(.5f, .18f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1400, 90));
            UIB.Outline(bannerSub, .25f);

            // hint
            var hp = UIB.Box(t, "Hint", new Color(1, 1, 1, .92f), 34);
            hintRt = UIB.Place(hp.gameObject, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 46), new Vector2(980, 120));
            hintGroup = hp.gameObject.AddComponent<CanvasGroup>(); hintGroup.alpha = 0;
            hintGlyph = UIB.Image(hp.transform, "Glyph", null, Color.white);
            UIB.Place(hintGlyph.gameObject, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-26, 0), new Vector2(96, 96));
            hintText = UIB.Text(hp.transform, "Text", "", 42, UIB.Ink, TextAlignmentOptions.Right);
            var htr = (RectTransform)hintText.transform; htr.anchorMin = Vector2.zero; htr.anchorMax = Vector2.one; htr.offsetMin = new Vector2(30, 8); htr.offsetMax = new Vector2(-136, -8);

            // boss bar
            var bb = UIB.Node(t, "Boss"); bossRt = UIB.Place(bb, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(900, 110));
            bossGroup = bb.AddComponent<CanvasGroup>(); bossGroup.alpha = 0;
            bossName = UIB.Text(bb.transform, "Name", "", 46, Color.white); UIB.Place(bossName.gameObject, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(900, 56)); UIB.Outline(bossName);
            var back = UIB.Box(bb.transform, "Back", new Color(0, 0, 0, .55f), 20); UIB.Place(back.gameObject, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 6), new Vector2(860, 40));
            bossFill = UIB.Box(back.transform, "Fill", new Color(1, .35f, .3f), 16); UIB.Stretch(bossFill.gameObject, 6);
            bossFill.type = Image.Type.Sliced;

            GameInput.DeviceChanged += OnDevice;
        }

        void OnDevice(DeviceKind k) => RefreshHint();
        void OnDestroy() { GameInput.DeviceChanged -= OnDevice; }

        void Update()
        {
            if (Game.Save == null) return;
            shownCoins = Mathf.MoveTowards(shownCoins, Game.Save.coins, Mathf.Max(1, Mathf.Abs(Game.Save.coins - shownCoins)) * Time.unscaledDeltaTime * 8);
            if (Mathf.Abs(shownCoins - Game.Save.coins) < .5f) shownCoins = Game.Save.coins;
            coins.text = Mathf.RoundToInt(shownCoins).ToString();
            string lid = Level.I ? Level.I.levelId : "L1";
            int total = Level.I ? Level.I.starsInLevel : 5;
            stars.text = Level.I && Level.I.levelId == "Hub" ? Game.Save.stars.Count.ToString() : $"{Game.Save.StarCount(lid)}/{total}";
            coinBump = Mathf.MoveTowards(coinBump, 0, Time.unscaledDeltaTime * 4);
            coinIcon.localScale = Vector3.one * (1 + coinBump * .35f);
            coinIcon.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.unscaledTime * 3) * 25, 0);

            var p = PlayerController.I;
            int hp = p ? p.Health : 3;
            for (int i = 0; i < 3; i++)
            {
                bool full = i < hp;
                hearts[i].color = Color.Lerp(hearts[i].color, full ? Color.white : new Color(.2f, .2f, .25f, .45f), Time.unscaledDeltaTime * 10);
                float pulse = full && hp == 1 ? 1 + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6)) * .15f : 1;
                hearts[i].rectTransform.localScale = Vector3.Lerp(hearts[i].rectTransform.localScale, Vector3.one * pulse, Time.unscaledDeltaTime * 12);
            }
            if (hp < lastHealth && hp >= 0 && hp < 3) hearts[Mathf.Clamp(hp, 0, 2)].rectTransform.localScale = Vector3.one * 1.6f;
            lastHealth = hp;

            toastT -= Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, toastT > 0 ? 1 : 0, Time.unscaledDeltaTime * 4);
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, hintOwner ? 1 : 0, Time.unscaledDeltaTime * 5);
            var tc = UIRoot.I.Touch;
            hintRt.anchoredPosition = new Vector2(0, tc && tc.Visible ? 300 : 46);
        }

        public void CoinBump() => coinBump = 1;

        public void Toast(string alreadyFixed, float seconds = 2.2f)
        {
            toast.isRightToLeftText = true; toast.text = alreadyFixed; toastT = seconds;
        }

        public void ShowHint(string text, string glyph, Object owner)
        {
            hintOwner = owner; hintRaw = text; hintGlyphName = glyph; RefreshHint();
        }

        public void HideHint(Object owner) { if (hintOwner == owner) hintOwner = null; }

        void RefreshHint()
        {
            if (hintRaw == null) return;
            var kind = GameInput.I ? GameInput.I.Kind : DeviceKind.Keyboard;
            var sp = Glyphs.For(hintGlyphName, kind);
            hintGlyph.sprite = sp; hintGlyph.enabled = sp; hintGlyph.preserveAspect = true;
            string text = hintRaw;
            if (kind == DeviceKind.Touch && !string.IsNullOrEmpty(hintGlyphName)) text = text.Replace("{b}", Glyphs.TouchName(hintGlyphName));
            else text = text.Replace("{b}", "");
            UIB.SetText(hintText, text.Replace("  ", " ").Trim());
        }

        public void StarBanner(string title, bool isNew, int have, int total) => StartCoroutine(Banner(title, isNew, have, total));

        IEnumerator Banner(string title, bool isNew, int have, int total)
        {
            UIB.SetText(bannerTitle, "כוכב גדול!");
            UIB.SetText(bannerSub, isNew ? $"{title} · {have}/{total}" : $"{title} (כבר נאסף)");
            float t = 0;
            while (t < 3.2f)
            {
                t += Time.unscaledDeltaTime;
                float a = t < .3f ? t / .3f : t > 2.8f ? (3.2f - t) / .4f : 1;
                bannerGroup.alpha = a;
                float s = t < .4f ? Mathf.LerpUnclamped(.4f, 1, Back(t / .4f)) : 1;
                bannerRt.localScale = Vector3.one * s;
                bannerTitle.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 5) * 2.5f);
                yield return null;
            }
            bannerGroup.alpha = 0;
        }
        static float Back(float x) { const float c = 1.9f; return 1 + (c + 1) * Mathf.Pow(x - 1, 3) + c * Mathf.Pow(x - 1, 2); }

        public void BossBar(bool show, string name, float fraction)
        {
            StopCoroutine(nameof(BossFade));
            if (name != null) { bossName.isRightToLeftText = true; bossName.text = name; }
            var r = bossFill.rectTransform; r.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
            StartCoroutine(BossFade(show ? 1 : 0));
        }
        IEnumerator BossFade(float to) { while (!Mathf.Approximately(bossGroup.alpha, to)) { bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, to, Time.unscaledDeltaTime * 3); yield return null; } }
    }
}
