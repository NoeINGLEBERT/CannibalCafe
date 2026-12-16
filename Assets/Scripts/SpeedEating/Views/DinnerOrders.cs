using System;
using UnityEngine;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerOrders
    {
        const string Suspended = "Even the most distinguished palates require a moment between courses. " +
            "Our mandatory kill cooldown ensures that Speed Eating remains an experience of elegance and " +
            "refinement, rather than an undignified feeding frenzy.";
        const string Confirm = "Your kill cooldown has expired, and you're free to place another order. " +
            "Please note that confirming this order will initiate a new cooldown period. " +
            "Are you sure you wish to proceed? Cannibal Café encourages responsible consumption.";

        readonly GameObject contact;
        readonly Sprite locked;
        readonly ScrollRect contacts;
        readonly CanvasGroup list;
        readonly Transform popup;
        readonly Button skip, place;
        readonly Action<int> submit;
        int selected;

        internal DinnerOrders(Transform panel, GameObject contact, Sprite locked, Action<int> submit)
        {
            this.contact = contact;
            this.locked = locked;
            this.submit = submit;
            contacts = At<ScrollRect>(panel, "Contacts");
            list = Group(contacts.transform);
            skip = At<Button>(panel, "SkipButton");
            skip.onClick.AddListener(() => Submit(-1));

            popup = panel.Find("OrderPopUp");
            place = At<Button>(popup, "ContinueButton");
            place.onClick.AddListener(() => Submit(selected));
            var back = At<Button>(popup, "BackButton");
            back.onClick.AddListener(() => ShowPopup(false));

            // Keep the back arrow beside the title when the stretched popup grows on tall screens.
            var arrow = (RectTransform)back.transform;
            arrow.anchorMin = arrow.anchorMax = new Vector2(.5f, 1);
            arrow.anchoredPosition = new Vector2(arrow.anchoredPosition.x, -55);
            var title = At<RectTransform>(popup, "Title");
            title.offsetMin = new Vector2(110, title.offsetMin.y);
            title.offsetMax = new Vector2(-110, title.offsetMax.y);
            var body = At<RectTransform>(popup, "Text");
            body.anchorMin = Vector2.zero;
            body.offsetMin = new Vector2(30, 95);
            body.offsetMax = new Vector2(-30, -130);
        }

        internal void Display(DatingProfile[] profiles, int[] choices, bool cooldown)
        {
            Clear(contacts.content);
            ShowPopup(false);
            float delay = .075f;
            foreach (int index in choices)
            {
                var person = profiles[index];
                var row = UnityEngine.Object.Instantiate(contact, contacts.content).transform;
                CafeMotion.Bind(row);
                CafeMotion.Rise(row, delay += .052f, 0, .89f, .35f, bounce: true);
                Portrait(row, person, thumbnail: true);
                Label(row, "Name", person.FullName);
                Label(row, "Archetype", person.trait + " " + person.occupation);
                if (cooldown) At<Image>(row, "OrderIcon").sprite = locked;
                row.GetComponent<Button>().onClick.AddListener(() =>
                {
                    selected = index;
                    Label(popup, "Title", cooldown ? "Order Suspended" : $"Order {person.name} ?");
                    ShowPopup(true);
                });
            }
            contacts.StopMovement();
            contacts.content.anchoredPosition = Vector2.zero;
            Label(popup, "Text", cooldown ? Suspended : Confirm);
            place.interactable = !cooldown;
            place.image.color = At<Image>(place.transform, "Border").color = cooldown ? Ink : Red;
            Label(place.transform, "Text", cooldown ? "Off Menu this Round" : "Place order").color = Cream;
        }

        void ShowPopup(bool show)
        {
            popup.gameObject.SetActive(show);
            if (show)
            {
                CafeMotion.Sound(Cue.Paper);
                CafeMotion.Rise(popup, 0, -60, .89f, .36f, bounce: true);
            }
            // The authored confirmation button straddles the bottom border of the popup.
            // Hide the rows behind it without resetting the ScrollRect position.
            list.alpha = show ? 0 : 1;
            skip.interactable = list.interactable = list.blocksRaycasts = !show;
        }

        internal void Back()
        {
            if (popup.gameObject.activeInHierarchy) ShowPopup(false);
        }

        void Submit(int index)
        {
            place.interactable = skip.interactable = list.interactable = false;
            submit(index);
        }
    }
}
