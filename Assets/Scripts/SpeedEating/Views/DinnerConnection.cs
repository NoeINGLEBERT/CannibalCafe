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
        readonly Button leave, retry;
        ModelState shown;

        internal DinnerConnection(Transform canvas, Action exit, Action reconnect)
        {
            veil = CafeMotion.Paper(canvas, "Connection notice", new Color32(33, 1, 36, 241));
            veil.GetComponent<Image>().raycastTarget = true;
            title = UnityEngine.Object.Instantiate(
                DinnerUI.At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/WelcomeText"), veil);
            title.color = DinnerUI.Cream;
            title.richText = true;
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 53;
            title.enableAutoSizing = false;
            Center(title.rectTransform, 0, 670, 280);
            var button = DinnerUI.At<Button>(canvas, "AccountPanel/CreateAccountPanel/CreateAccountButton");
            retry = UnityEngine.Object.Instantiate(button, veil);
            retry.name = "Retry";
            Center((RectTransform)retry.transform, -80, 410, 92);
            retry.GetComponentInChildren<TMP_Text>(true).text = "Try again";
            retry.onClick.AddListener(() => reconnect());
            leave = UnityEngine.Object.Instantiate(button, veil);
            leave.name = "Leave";
            Center((RectTransform)leave.transform, -205, 400, 90);
            leave.GetComponentInChildren<TMP_Text>(true).text = "Leave table";
            leave.image.color = new Color32(92, 48, 87, 255);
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
            shown = ModelState.Ready;
            Center(title.rectTransform, 0, 670, 280);
            retry.gameObject.SetActive(false);
            title.text = (local ? "Reconnecting to your table…" : "Waiting for the other diner…") +
                         "\n<size=70%>Your place is saved for " + seconds + "s.</size>";
            if (veil.gameObject.activeSelf) return;
            veil.SetAsLastSibling();
            veil.gameObject.SetActive(true);
            CafeMotion.Rise(title.transform);
        }

        public void ShowModel(ModelState model)
        {
            if (shown == model && veil.gameObject.activeSelf) return;
            shown = model;
            bool pending = model == ModelState.Retrying;
            title.text = pending
                ? "Reconnecting to Mater-IA…\n<size=70%>Your dinner is still paused.</size>"
                : "Dinner paused\n<size=70%>Mater-IA isn’t responding.\nYour table and messages are saved here.</size>";
            Center(title.rectTransform, 115, 690, 250);
            retry.gameObject.SetActive(true);
            retry.interactable = !pending;
            retry.GetComponentInChildren<TMP_Text>(true).text = pending ? "Trying…" : "Try again";
            if (veil.gameObject.activeSelf) return;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events) events.SetSelectedGameObject(null);
            veil.SetAsLastSibling();
            veil.gameObject.SetActive(true);
            CafeMotion.Rise(title.transform);
            CafeMotion.Rise(retry.transform, .08f);
            CafeMotion.Rise(leave.transform, .13f);
        }

        public void Hide()
        {
            if (!veil.gameObject.activeSelf) return;
            shown = ModelState.Ready;
            Center(title.rectTransform, 0, 670, 280);
            veil.gameObject.SetActive(false);
        }
    }
}
