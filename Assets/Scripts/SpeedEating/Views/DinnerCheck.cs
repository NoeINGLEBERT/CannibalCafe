using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerCheck : MonoBehaviour, IDragHandler
    {
        const string OrdersPending = "Awaiting other clients’ orders…";
        const string PlayersPending = "Awaiting other clients…";
        GameObject round;
        RectTransform binder, cover;
        Transform rounds;
        CanvasGroup waiting, arrow;
        Button next;
        Action onContinue;
        bool canSwipe;

        internal void Initialize(GameObject checkRound, Action onContinue)
        {
            round = checkRound;
            this.onContinue = onContinue;
            binder = At<RectTransform>(transform, "CheckCase");
            cover = At<RectTransform>(binder, "CoverPanel");
            rounds = binder.Find("Check/RoundOrders");
            waiting = Group(transform.Find("WaitingText"));
            next = At<Button>(transform, "ContinueButton");
            arrow = Group(next.transform);
            next.onClick.AddListener(() =>
            {
                next.interactable = false;
                StartCoroutine(Close());
            });
        }

        internal void Waiting(bool submittedOrder)
        {
            StopAllCoroutines();
            canSwipe = false;
            binder.gameObject.SetActive(false);
            next.gameObject.SetActive(false);
            waiting.gameObject.SetActive(true);
            waiting.alpha = 1;
            CafeMotion.Rise(waiting.transform, 0, -18, 1, .22f, fade: false);
            Label(transform, "WaitingText", submittedOrder ? OrdersPending : PlayersPending);
        }

        internal void Display(DatingProfile[] profiles, Receipt[] receipts)
        {
            Waiting(true);
            Clear(rounds); // This also removes the editor's sample receipt.
            foreach (var receipt in receipts)
            {
                if (receipt.victims.Length == 0) continue;
                var row = (RectTransform)Instantiate(round, rounds).transform;
                CafeContour.Bind(row);
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 55 + 40 * receipt.victims.Length);
                Label(row, "RoundText", $"------- ROUND {receipt.round} -------");
                var template = Label(row, "NameText", "");
                template.textWrappingMode = TextWrappingModes.NoWrap;
                template.alignment = TextAlignmentOptions.MidlineLeft;
                for (int i = 0; i < receipt.victims.Length; i++)
                {
                    var person = profiles[receipt.victims[i]];
                    var name = i == 0 ? template : Instantiate(template, row);
                    name.text = person.FullName;
                    name.rectTransform.sizeDelta = new Vector2(342, 40);
                    name.rectTransform.anchoredPosition = new Vector2(171, -75 - 40 * i);
                    if (person.meatKg <= 0) continue;
                    var kg = Instantiate(template, row);
                    kg.name = "WeightText";
                    kg.text = $"{person.meatKg} kg";
                    kg.alignment = TextAlignmentOptions.MidlineRight;
                    kg.rectTransform.sizeDelta = new Vector2(115, 40);
                    kg.rectTransform.anchoredPosition = new Vector2(412, -75 - 40 * i);
                }
            }

            SetCover(0);
            SetPosition(0);
            binder.gameObject.SetActive(true);
            StartCoroutine(BringCheck());
        }

        void SetPosition(float visible) =>
            binder.anchoredPosition = new Vector2(Mathf.Lerp(-800, 0, visible), binder.anchoredPosition.y);

        void SetCover(float opened) =>
            cover.localRotation = Quaternion.Euler(0, Mathf.Lerp(10, 160, opened), 0);

        IEnumerator BringCheck()
        {
            yield return Tween(.2f, t => waiting.alpha = 1 - t);
            waiting.gameObject.SetActive(false);
            CafeMotion.Sound(Cue.Paper);
            yield return Tween(.5f, SetPosition);
            canSwipe = true;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!canSwipe || data.button != PointerEventData.InputButton.Left) return;
            Vector2 delta = data.position - data.pressPosition;
            float threshold = Mathf.Min(Screen.width * .1f, 90 * transform.lossyScale.x);
            if (-delta.x < threshold || -delta.x < Mathf.Abs(delta.y)) return;
            OpenCover();
        }

        internal void OpenCover()
        {
            if (!canSwipe || !isActiveAndEnabled) return;
            canSwipe = false;
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            CafeMotion.Sound(Cue.Paper);
            yield return Tween(.45f, SetCover);
            CafeMotion.Sound(Cue.Confirm, .7f);
            next.interactable = false;
            next.gameObject.SetActive(true);
            yield return Tween(.16f, t => arrow.alpha = t);
            next.interactable = true;
        }

        IEnumerator Close()
        {
            CafeMotion.Sound(Cue.Paper);
            next.gameObject.SetActive(false);
            yield return Tween(.3f, t => SetCover(1 - t));
            Label(transform, "WaitingText", PlayersPending);
            waiting.gameObject.SetActive(true);
            yield return Tween(.4f, t =>
            {
                SetPosition(1 - t);
                waiting.alpha = t;
            });
            binder.gameObject.SetActive(false);
            onContinue();
        }
    }
}
