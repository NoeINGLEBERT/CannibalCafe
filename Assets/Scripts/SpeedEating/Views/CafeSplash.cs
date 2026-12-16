using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // The title, café emblem and type are the ones already used by the game.
    internal static class CafeSplash
    {
        internal static IEnumerator Open(Transform canvas, bool restoring)
        {
            var root = canvas.Find("LoadingPanel");
            root.SetAsLastSibling();
            var backdrop = root.GetComponent<Image>();
            backdrop.color = DinnerUI.Ink;
            backdrop.sprite = null;
            var emblem = (RectTransform)root.Find("GameIcon");
            emblem.gameObject.SetActive(true);
            emblem.sizeDelta = new Vector2(656, 656);
            emblem.anchoredPosition = new Vector2(0, 100);
            var art = new GameObject("Porcelain", typeof(RectTransform), typeof(CafeSeal)).GetComponent<CafeSeal>();
            art.rectTransform.SetParent(root, false);
            art.rectTransform.anchoredPosition = emblem.anchoredPosition;
            art.rectTransform.sizeDelta = Vector2.one * 520;
            art.raycastTarget = false;
            var title = Object.Instantiate(DinnerUI.At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/WelcomeText"), root);
            title.name = "Wordmark";
            title.gameObject.SetActive(true);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = Vector2.one * .5f;
            title.rectTransform.anchoredPosition = Vector2.down * 233;
            title.rectTransform.sizeDelta = new Vector2(740, 152);
            title.text = "Cannibal Café";
            title.characterSpacing = 4;
            title.alignment = TextAlignmentOptions.Center;
            title.enableAutoSizing = false;
            title.fontSize = 112;
            title.color = DinnerUI.Cream;
            title.raycastTarget = false;
            var rule = CafeMotion.Paper(root, "Underline", DinnerUI.Red);
            rule.anchorMin = rule.anchorMax = Vector2.one * .5f;
            rule.anchoredPosition = new Vector2(0, -343);
            rule.sizeDelta = new Vector2(214, 3);

            bool skip = false;
            var tap = root.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(() => skip = true);
            CafeMotion.Sound(Cue.Open);
            CafeMotion.Rise(title.transform, .32f, -23, .95f, .52f);
            CafeMotion.Rise(emblem, .08f, -22, .76f, .61f, bounce: true);
            float start = Time.unscaledTime;
            while (true)
            {
                float elapsed = Time.unscaledTime - start;
                float t = CafeMotion.Reduced ? 1 : Mathf.Clamp01(elapsed / 1.12f);
                art.SetProgress(t);
                rule.localScale = new Vector3(Mathf.SmoothStep(0, 1, (t - .4f) * 2), 1, 1);
                if (elapsed >= (CafeMotion.Reduced ? .55f : 1.9f) || (elapsed > .32f && skip)) break;
                yield return null;
            }
            tap.enabled = false;
            if (restoring)
            {
                var status = Object.Instantiate(title, root);
                status.name = "Session";
                status.text = "Signing in…";
                status.rectTransform.anchoredPosition = Vector2.down * 447;
                status.fontSize = 44;
                CafeMotion.Rise(status.transform);
            }
        }
    }
}
