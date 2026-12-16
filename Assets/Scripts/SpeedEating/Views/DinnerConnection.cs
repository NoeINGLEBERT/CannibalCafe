using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerConnection
    {
        readonly RectTransform veil;
        readonly TMP_Text title;
        readonly Button leave;

        internal DinnerConnection(Transform canvas, Action exit)
        {
            veil = CafeMotion.Paper(canvas, "Connection notice", new Color32(33, 1, 36, 241));
            veil.GetComponent<Image>().raycastTarget = true;
            title = UnityEngine.Object.Instantiate(
                DinnerUI.At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/WelcomeText"), veil);
            title.color = DinnerUI.Cream;
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 53;
            title.enableAutoSizing = false;
            Center(title.rectTransform, 0, 670, 280);
            leave = UnityEngine.Object.Instantiate(
                DinnerUI.At<Button>(canvas, "AccountPanel/CreateAccountPanel/CreateAccountButton"), veil);
            Center((RectTransform)leave.transform, -205, 400, 90);
            leave.GetComponentInChildren<TMP_Text>(true).text = "Leave table";
            leave.onClick.AddListener(() => exit());
            Hide();
        }

        static void Center(RectTransform rect, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(0, y);
        }

        public void Show(bool local, int seconds)
        {
            title.text = (local ? "Reconnecting to your table…" : "Waiting for the other diner…") +
                         "\n<size=70%>Your place is saved for " + seconds + "s.</size>";
            if (veil.gameObject.activeSelf) return;
            veil.SetAsLastSibling();
            veil.gameObject.SetActive(true);
            CafeMotion.Rise(title.transform);
        }

        public void Hide() => veil.gameObject.SetActive(false);
    }
}
