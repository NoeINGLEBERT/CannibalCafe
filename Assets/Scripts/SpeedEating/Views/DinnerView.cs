using System;
using UnityEngine;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    // Binds the existing SpeedEatingPanel. All phase changes come from the room.
    public sealed class DinnerView : MonoBehaviour
    {
        public Action Leave, Ready, Continue;
        public Action<int> Vote, Order;
        public Func<string, bool> Send;
        internal Action<bool> Typing;

        Transform root, lobby, chat, orders, check, victory;
        DinnerChat conversation;
        DinnerOrders orderList;
        DinnerCheck receipt;
        DinnerProfile profile;
        internal DinnerEmoji Emoji { get; private set; }

        Button back, consent;
        Image[] slots;
        Sprite goBack, locked, dot, player, confirmed;
        Transform visible;
        CafeGlass glass;
        DinnerPresentation presentation;
        DatingProfile reservation;
        string roleHint;
        bool waitingForGlass;

        public void Initialize(Transform canvas, GameObject sent, GameObject received,
            GameObject contact, GameObject checkRound, AudioClip clink, Sprite locked, Sprite liked, Sprite disliked)
        {
            root = canvas.Find("SpeedEatingPanel");
            root.gameObject.SetActive(false);
            lobby = root.Find("LobbyPanel");
            chat = root.Find("ChatPanel");
            orders = root.Find("OrderPanel");
            check = root.Find("CheckPanel");
            victory = root.Find("VictoryPanel");
            presentation = new DinnerPresentation(canvas, chat, victory);

            // The original decorative images sit in front of several controls.
            foreach (Transform panel in new[] { lobby, chat, orders, check })
                At<Image>(panel, "BackgroundGradient").raycastTarget = false;
            glass = CafeGlass.Create(lobby);

            this.locked = locked;
            back = At<Button>(lobby, "BackButton");
            goBack = back.image.sprite;
            back.onClick.AddListener(() => Leave?.Invoke());
            consent = At<Button>(lobby, "ReadyButton");
            consent.transition = Selectable.Transition.None;
            consent.onClick.AddListener(() => Ready?.Invoke());

            slots = new[] { At<Image>(lobby, "ConnectedPlayers/Player1"), At<Image>(lobby, "ConnectedPlayers/Player2") };
            confirmed = slots[0].sprite;
            player = slots[1].sprite;
            dot = At<Image>(lobby, "ConnectedPlayers/Player3").sprite;

            Emoji = new DinnerEmoji();
            profile = new DinnerProfile(root.Find("SpeedEatingVillagerPanel"), Emoji);
            conversation = chat.Find("Messages").gameObject.AddComponent<DinnerChat>();
            conversation.Initialize(this, profile, presentation, sent, received, liked, disliked);
            orderList = new DinnerOrders(orders, contact, locked, index => Order?.Invoke(index));
            receipt = check.gameObject.AddComponent<DinnerCheck>();
            receipt.Initialize(checkRound, () => Continue?.Invoke());
            var navigation = canvas.GetComponent<CafeNavigation>();
            navigation.OpenCheck = receipt.OpenCover;
            navigation.Back += () =>
            {
                if (!root.gameObject.activeInHierarchy) return;
                if (profile.Collapse()) return;
                if (visible == chat) conversation.Back();
                else if (visible == orders) orderList.Back();
            };
            At<Button>(victory, "SkipButton").onClick.AddListener(() => Leave?.Invoke());
            Hide();
        }

        void Show(Transform panel)
        {
            bool change = visible != panel;
            visible = panel;
            if (panel != chat && panel != lobby) profile.Hide();
            lobby.gameObject.SetActive(panel == lobby);
            chat.gameObject.SetActive(panel == chat);
            orders.gameObject.SetActive(panel == orders);
            check.gameObject.SetActive(panel == check);
            victory.gameObject.SetActive(panel == victory);
            root.gameObject.SetActive(panel != null);
            if (!change || !panel) return;
            CafeMotion.Turn(panel == check ? -1 : 1, panel == check ? Cue.Paper : Cue.Page);
            if (panel == lobby)
            {
                CafeMotion.Rise(glass.transform, .06f, 0, .85f, .45f);
                CafeMotion.Rise(consent.transform, .15f);
            }
            if (panel == orders) CafeMotion.Rise(orders.Find("SkipButton"), .2f);
        }

        public void Hide()
        {
            Show(null);
            waitingForGlass = false;
            reservation = null;
            roleHint = null;
            glass.ResetLevel();
        }

        public void Lobby(int completed, bool[] ready, int localSeat, DatingProfile mine, string voice = null)
        {
            Show(lobby);
            glass.Level(completed);
            for (int i = 0; i < slots.Length; ++i)
            {
                bool joined = i < ready.Length;
                bool agreed = joined && ready[i];
                var icon = agreed ? confirmed : joined ? player : dot;
                if (slots[i].sprite != icon)
                {
                    if (agreed) CafeMotion.Sound(Cue.Confirm, .7f);
                    CafeMotion.Pop(slots[i].transform, .55f);
                }
                slots[i].sprite = icon;
                slots[i].color = agreed ? Red : new Color32(242, 242, 230, 64);
            }

            bool reserved = mine != null;
            bool present = localSeat >= 0 && localSeat < ready.Length;
            bool agreedHere = present && ready[localSeat];
            back.image.sprite = reserved ? locked : goBack;
            back.interactable = !reserved;
            consent.interactable = present && !(reserved && agreedHere);
            consent.image.color = agreedHere ? Red : Ink;
            At<Image>(consent.transform, "Border").color = Red;
            string text = reserved
                ? (agreedHere ? "Awaiting other participants…" : "Confirm Reservation")
                : (agreedHere ? "Withdraw" : "Consent");
            Label(consent.transform, "ButtonText", text).color = agreedHere ? Ink : Red;

            // The final card often arrives after both players already consented.
            // Keep the glass on screen for its toast before presenting the role.
            reservation = mine;
            roleHint = voice;
            waitingForGlass = reserved && !glass.Settled;
            if (waitingForGlass) consent.gameObject.SetActive(false);
            else
            {
                consent.gameObject.SetActive(true);
                if (reserved) profile.Show(mine, voice);
                else profile.Hide();
            }
        }

        void Update()
        {
            if (!waitingForGlass || visible != lobby || !glass.Settled) return;
            waitingForGlass = false;
            consent.gameObject.SetActive(true);
            CafeMotion.Rise(consent.transform, .08f);
            profile.Show(reservation, roleHint);
        }

        void OnDestroy()
        {
            Emoji?.Dispose();
        }

        internal void Conversation(DatingProfile partner, DatingProfile mine, string voice, bool reveal)
        {
            Show(chat);
            conversation.Display(partner, mine, voice, reveal);
        }

        public void Timer(float secondsLeft, bool reveal) => conversation.Timer(secondsLeft, reveal);

        public void Message(string text, bool sent) => conversation.Message(text, sent);

        internal void Indicate(bool writing) => conversation.Indicate(writing);
        internal void Restore(ChatNote[] messages, int vote) => conversation.Restore(messages, vote);

        public void Orders(DatingProfile[] profiles, int[] choices, bool cooldown)
        {
            Show(orders);
            orderList.Display(profiles, choices, cooldown);
        }

        public void Waiting(bool submittedOrder)
        {
            Show(check);
            receipt.Waiting(submittedOrder);
        }

        public void Check(DatingProfile[] profiles, Receipt[] receipts)
        {
            Show(check);
            receipt.Display(profiles, receipts);
        }

        internal void Victory(DatingProfile mine, DatingProfile partner, int winner)
        {
            if (visible == victory) return;
            Show(victory);
            presentation.Finish(mine, partner, winner);
        }
    }
}
