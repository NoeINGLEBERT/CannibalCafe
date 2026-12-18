using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    // Use the same framed portraits on the invitation and the final two-person match.
    internal sealed class DinnerPresentation
    {
        static readonly Color Gold = new Color32(237, 177, 139, 255);
        readonly Transform template, result;
        readonly TMP_FontAsset heading, display, body;
        readonly Sprite paper;
        readonly RectTransform invite, photo, first, second, heart, receipt;
        readonly TMP_Text date, title, left, right, order, message;
        readonly CafeSeal frame;

        internal DinnerPresentation(Transform canvas, Transform chat, Transform victory)
        {
            template = chat.Find("ProfileButton");
            result = victory;
            heading = At<TMP_Text>(canvas, "MainMenuPanel/ProfileTabPanel/Title").font;
            display = At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/WelcomeText").font;
            body = At<TMP_Text>(canvas, "AccountPanel/WelcomePanel/UserConditionsText").font;
            paper = At<Image>(canvas, "MainMenuPanel/TabsPanel").sprite;

            invite = GroupAt(chat.Find("RevealPanel"), "Introduction", 0, 0);
            Header(invite, "Your date", 456, 306);
            photo = Medal(invite, "Guest", 0, 44, 1.27f, out frame);
            date = Text(invite, "Name", "", display, 99, Cream, 0, -361, 716, 143);
            Place(CafeMotion.Paper(invite, "Underline", Red), 0, -468, 180, 4);
            invite.gameObject.SetActive(false);

            victory.GetComponent<Image>().color = Ink;
            victory.Find("Portrait").gameObject.SetActive(false);
            victory.Find("Panel").gameObject.SetActive(false);
            var backdrop = Object.Instantiate(canvas.Find("SpeedEatingPanel/OrderPanel/BackgroundGradient"), victory, false);
            backdrop.name = "BackgroundGradient";
            backdrop.SetAsFirstSibling();
            Header(victory, "Cannibal Café", 625, 370);
            title = Text(victory, "Outcome", "", display, 90, Cream, 0, 506, 718, 116);
            first = Medal(victory, "You", -190, 219, .74f, out _);
            second = Medal(victory, "Date", 190, 219, .74f, out _);
            heart = Shape(victory, "Match", 0, 219, 154, 154, Ink, 77);
            var icon = CafeMotion.Paper(heart, "Orders", Red);
            icon.GetComponent<Image>().sprite = At<Image>(canvas,
                "MainMenuPanel/TabsPanel/OrdersTabButton/OrdersTabIcon").sprite;
            Place(icon, 0, 0, 137, 137);
            left = Text(victory, "YourName", "", display, 52, Cream, -190, -20, 346, 74);
            right = Text(victory, "DateName", "", display, 52, Cream, 190, -20, 346, 74);
            Text(victory, "YourLabel", "You", heading, 31, Gold, -190, -82, 340, 49);
            order = Text(victory, "DateLabel", "", heading, 31, Gold, 190, -82, 340, 49);

            receipt = Shape(victory, "Receipt", 0, -355, 680, 372, Cream, 36);
            Place(CafeMotion.Paper(receipt, "Rule", Red), 0, 155, 176, 3);
            const int footerY = -139;
            Text(receipt, "Closing", "Bon appétit", heading, 34, Ink, 0, footerY, 242, 52);
            foreach (int side in new[] { -1, 1 })
                Place(CafeMotion.Paper(receipt, "ClosingRule", Red), side * 204, footerY, 132, 3);
            message = Text(receipt, "Message", "", body, 40, Ink, 0, 14, 606, 244);
            message.textWrappingMode = TextWrappingModes.Normal;
            victory.Find("SkipButton").SetAsLastSibling();
        }

        static RectTransform GroupAt(Transform parent, string name, float x, float y)
        {
            var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            group.SetParent(parent, false);
            Place(group, x, y, 500, 500);
            return group;
        }

        RectTransform Shape(Transform parent, string name, int x, int y, int w, int h, Color tint, float radius)
        {
            var rect = CafeMotion.Paper(parent, name, tint);
            Place(rect, x, y, w, h);
            var image = rect.GetComponent<Image>();
            image.sprite = paper;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 256 / radius;
            return rect;
        }

        void Header(Transform parent, string caption, int y, int width)
        {
            Text(parent, "Heading", caption, heading, 42, Gold, 0, y, width, 70);
            int length = (660 - width) / 2 - 20;
            foreach (int side in new[] { -1, 1 })
                Place(CafeMotion.Paper(parent, "Rule", Red), side * (330 - length / 2), y, length, 2);
        }

        RectTransform Medal(Transform parent, string name, int x, int y, float scale, out CafeSeal art)
        {
            var medal = GroupAt(parent, name, x, y);
            medal.localScale = Vector3.one * scale;
            PortraitCopy(template, medal, 375);
            art = new GameObject("Frame", typeof(RectTransform), typeof(CafeSeal)).GetComponent<CafeSeal>();
            art.rectTransform.SetParent(medal, false);
            Place(art.rectTransform, 0, 0, 520, 520);
            art.raycastTarget = false;
            art.SetProgress(1);
            return medal;
        }

        internal void Introduce(DatingProfile guest)
        {
            invite.gameObject.SetActive(true);
            Portrait(photo, guest, true);
            date.text = guest.FullName;
            frame.SetProgress(CafeMotion.Reduced ? 1 : 0);
            CafeMotion.Rise(photo, .035f, -22, .82f, .52f, bounce: true);
            CafeMotion.Rise(date.transform, .17f, -35, .97f, .41f);
        }

        internal void Advance(float remaining)
        {
            float elapsed = DinnerMatch.IntroductionMs * .001f - remaining;
            frame.SetProgress(CafeMotion.Reduced ? 1 : Mathf.Clamp01(elapsed / 1.04f));
        }

        internal void HideInvitation() => invite.gameObject.SetActive(false);

        internal void Finish(DatingProfile me, DatingProfile partner, int winner)
        {
            bool draw = winner == -1, won = winner == me.index;
            Portrait(first, me, true);
            Portrait(second, partner, true);
            left.text = me.FullName;
            right.text = partner.FullName;
            title.text = draw ? "Dinner for two" : won ? "Order confirmed" : "On the menu";
            order.text = draw ? "Your date" : won ? "Your order" : "Ordered you";
            message.text = draw
                ? $"You've decided to share a passionate meal with {partner.FullName}. Thank you for using our services."
                : won
                    ? $"Your order for {partner.FullName} has been successfully confirmed and will be delivered shortly. Thank you for using our services."
                    : "You've been selected as the main course. Don't disappoint your date! Thank you for using our services.";
            CafeMotion.Sound(Cue.Finale);
            CafeMotion.Rise(title.transform, .06f, 20, .95f, .38f);
            CafeMotion.Rise(first, .11f, 0, .87f, .48f, -74, true);
            CafeMotion.Rise(second, .15f, 0, .87f, .48f, 74, true);
            CafeMotion.Rise(heart, .39f, 0, .4f, .38f, bounce: true);
            CafeMotion.Rise(receipt, .35f, -43, .97f, .41f);
            CafeMotion.Rise(result.Find("SkipButton"), .54f, -20, .98f, .32f);
        }
    }
}
