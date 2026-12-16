using System;
using System.Linq;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerClient
    {
        private readonly DinnerView view;
        private SeatUpdate state;
        private DatingProfile[] roster;
        private bool submitted;
        public Stage Phase => state?.phase ?? Stage.Lobby;

        public DinnerClient(DinnerView view, Action leave, Func<int, Intent, int, string, bool> send)
        {
            this.view = view;
            view.Leave = () =>
            {
                if (Phase == Stage.Lobby || Phase == Stage.Victory) leave();
            };
            view.Ready = () =>
            {
                if (state != null && !submitted)
                    send(state.version, Intent.Ready, state.ready[state.seat] ? 0 : 1, null);
            };
            view.Send = text =>
            {
                if (Phase == Stage.Chat) send(state.version, Intent.Message, 0, text);
            };
            view.Vote = value =>
            {
                if (Phase == Stage.Chat) send(state.version, Intent.Vote, value, null);
            };
            view.Order = target =>
            {
                if (Phase == Stage.Order && !submitted)
                    Submit(send, Intent.Order, target);
            };
            view.Continue = () =>
            {
                if (Phase == Stage.Check && !submitted)
                    Submit(send, Intent.Continue, 0);
            };
        }

        private void Submit(Func<int, Intent, int, string, bool> send, Intent intent, int value)
        {
            submitted = true;
            view.Waiting(intent == Intent.Order);
            // The master may immediately respond with the next phase.
            send(state.version, intent, value, null);
        }

        public void Reset()
        {
            state = null;
            submitted = false;
            roster = null;
            view.Hide();
        }

        // Validate guest snapshots before touching the scene, even for JSON that deserializes.
        public bool AcceptRemote(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 32768) return false;
            SeatUpdate update;
            try { update = JsonUtility.FromJson<SeatUpdate>(json); }
            catch (ArgumentException) { return false; }
            if (update == null || update.seat != 1 || update.ready?.Length != 2 ||
                update.completed < 0 || update.completed > DinnerMatch.Population) return false;

            bool ValidId(int id) => id >= 0 && id < DinnerMatch.Population;
            switch (update.phase)
            {
                case Stage.Lobby:
                    if (update.profile != -1) return false;
                    break;
                case Stage.Reservation:
                    if (!ValidId(update.profile) || update.roster?.Length != DinnerMatch.Population) return false;
                    for (int i = 0; i < update.roster.Length; i++)
                    {
                        var p = update.roster[i];
                        if (p == null || p.index != i || p.answers?.Length != 3 || p.prompts?.Length != 3)
                            return false;
                    }
                    break;
                case Stage.Reveal:
                case Stage.Chat:
                    if (roster == null || !ValidId(update.profile)) return false;
                    break;
                case Stage.Order:
                    if (roster == null || update.choices == null || !update.choices.All(ValidId) ||
                        update.choices.Length > 5 || update.choices.Length == 0) return false;
                    break;
                case Stage.Check:
                    if (roster == null || update.receipts?.Any(r => r?.victims == null || !r.victims.All(ValidId)) == true)
                        return false;
                    break;
                case Stage.Victory:
                    if (roster == null || (update.profile != -1 && !ValidId(update.profile))) return false;
                    break;
                default: return false;
            }
            Accept(update);
            return true;
        }

        public void Accept(SeatUpdate update)
        {
            if (state != null && update.version < state.version) return;
            if (state != null && update.version == state.version &&
                Phase != Stage.Lobby && Phase != Stage.Reservation) return;
            state = update;
            submitted = false;
            if (Phase == Stage.Reservation) roster = state.roster;
            DatingProfile profile = null;
            if (Phase == Stage.Reservation || Phase == Stage.Chat || Phase == Stage.Reveal ||
                (Phase == Stage.Victory && state.profile != -1)) profile = roster[state.profile];
            switch (Phase)
            {
                case Stage.Lobby:
                case Stage.Reservation:
                    view.Lobby(state.completed, state.ready, state.seat, profile);
                    break;
                case Stage.Reveal:
                case Stage.Chat:
                    view.Conversation(profile, Phase == Stage.Reveal);
                    break;
                case Stage.Order:
                    view.Orders(roster, state.choices, state.cooldown);
                    break;
                case Stage.Check:
                    view.Check(roster, state.receipts ?? Array.Empty<Receipt>());
                    break;
                case Stage.Victory:
                    view.Victory(profile);
                    break;
            }
        }

        public void Tick(int now)
        {
            if (Phase == Stage.Reveal || Phase == Stage.Chat)
                view.Timer(Mathf.Max(0, unchecked(state.deadline - now) / 1000f), Phase == Stage.Reveal);
        }

        public void Message(int version, string text, bool sent)
        {
            if (Phase == Stage.Chat && state.version == version)
                view.Message(text, sent);
        }
    }
}
